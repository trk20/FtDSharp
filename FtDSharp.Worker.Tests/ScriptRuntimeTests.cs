using System.Numerics;
using System.Runtime.Loader;
using FtDSharp.Projects;
using FtDSharp.Protocol;
using Shouldly;

namespace FtDSharp.Worker.Tests;

public class ScriptRuntimeTests
{
    private static readonly ScriptCompiler Compiler = SdkToolchain.CreateCompiler();
    private static readonly EntityHandle<ConstructEntity> ConstructHandle = new(1, 0);
    private static readonly ConstructRecord Ship = new(ConstructHandle, default, Vector3.Zero, Vector3.Zero, Quaternion.Identity);

    private static GameSnapshot At(long tick, params Request[] requests) => With([Ship], tick, requests);

    private static GameSnapshot With(ConstructRecord[] constructs, long tick, params Request[] requests) =>
        new(new TickTime(tick, tick * ScriptClock.Interval, ScriptClock.Interval, tick * ScriptClock.Interval), constructs, [], [], [], requests);

    private static string[] Logs(Reply reply) => [.. reply.Events.OfType<LogEvent>().Select(e => e.Text)];

    [Test]
    public async Task Redeploying_swaps_the_running_project_and_the_old_context_unloads()
    {
        using var project = TempProject.With("Beacon.cs", TempProject.Beacon("first"));
        var runtime = new ScriptRuntime(Compiler, _ => { });

        runtime.Tick(At(1, new DeployRequest(1, ConstructHandle, project.Path)));
        await runtime.BuildsFinished;
        var deployed = runtime.Tick(At(2));
        var first = deployed.Events.OfType<DeployResult>().ShouldHaveSingleItem();
        first.Succeeded.ShouldBeTrue();
        first.Archive.ShouldNotBeEmpty();
        // The project starts on the next tick, whose snapshot carries what it reads.
        Logs(deployed).ShouldBeEmpty();
        Logs(runtime.Tick(At(3))).ShouldBe(["first"]);

        project.Write("Beacon.cs", TempProject.Beacon("second"));
        Logs(runtime.Tick(At(4, new DeployRequest(2, ConstructHandle, project.Path)))).ShouldBe(["first"]);
        await runtime.BuildsFinished;
        var redeployed = runtime.Tick(At(5));
        redeployed.Events.OfType<DeployResult>().ShouldHaveSingleItem().Succeeded.ShouldBeTrue();
        Logs(redeployed).ShouldBe(["first"]);
        // The old project runs its part of the tick, then the new one starts on the same tick.
        Logs(runtime.Tick(At(6))).ShouldBe(["first", "second"]);
        Logs(runtime.Tick(At(7))).ShouldBe(["second"]);

        ContextIsCollected(ScriptRuntime.ContextName(ConstructHandle, first.Hash)).ShouldBeTrue();
    }

    [Test]
    public async Task The_construct_whose_script_is_running_is_reported_and_cleared_once_its_code_returns()
    {
        using var project = TempProject.With("Beacon.cs", TempProject.Beacon("running"));
        var reports = new List<EntityHandle<ConstructEntity>>();
        var runtime = new ScriptRuntime(Compiler, reports.Add);
        runtime.Tick(At(1, new DeployRequest(1, ConstructHandle, project.Path)));
        await runtime.BuildsFinished;
        runtime.Tick(At(2));
        reports.Clear();

        Logs(runtime.Tick(At(3))).ShouldBe(["running"]);

        reports.ShouldContain(ConstructHandle);
        reports[^1].ShouldBe(default);
    }

    [Test]
    public async Task A_deploy_that_does_not_compile_leaves_the_previous_project_running()
    {
        using var project = TempProject.With("Beacon.cs", TempProject.Beacon("good"));
        var runtime = new ScriptRuntime(Compiler, _ => { });
        runtime.Tick(At(1, new DeployRequest(1, ConstructHandle, project.Path)));
        await runtime.BuildsFinished;
        runtime.Tick(At(2));
        runtime.Tick(At(3));

        project.Write("Beacon.cs", "namespace Demo; public sealed class Beacon(Construct ship) : Behaviour { protected override Routine Run() => ");
        runtime.Tick(At(4, new DeployRequest(2, ConstructHandle, project.Path)));
        await runtime.BuildsFinished;
        var refused = runtime.Tick(At(5));

        var result = refused.Events.OfType<DeployResult>().ShouldHaveSingleItem();
        result.Succeeded.ShouldBeFalse();
        result.Diagnostics.ShouldContain(d => d.StartsWith("Beacon.cs(", StringComparison.Ordinal));
        Logs(refused).ShouldBe(["good"]);
    }

    [Test]
    public async Task A_saved_project_runs_on_a_construct_restored_from_its_archive()
    {
        using var project = TempProject.With("Beacon.cs", TempProject.Beacon("saved"));
        var runtime = new ScriptRuntime(Compiler, _ => { });
        runtime.Tick(At(1, new DeployRequest(1, ConstructHandle, project.Path)));
        await runtime.BuildsFinished;
        var archive = runtime.Tick(At(2)).Events.OfType<DeployResult>().ShouldHaveSingleItem().Archive;

        // The copy comes into play as a new construct, after the folder it was deployed from has moved on.
        project.Write("Beacon.cs", TempProject.Beacon("edited"));
        var copyHandle = new EntityHandle<ConstructEntity>(2, 0);
        ConstructRecord[] both = [Ship, new(copyHandle, default, Vector3.Zero, Vector3.Zero, Quaternion.Identity)];
        var restored = await ResultOf(runtime, (tick, requests) => With(both, tick, requests), 3, new RestoreRequest(2, copyHandle, archive));
        restored.Succeeded.ShouldBeTrue();
        restored.Construct.ShouldBe(copyHandle);

        runtime.Tick(With(both, 5)).Events.OfType<LogEvent>().Where(e => e.Construct == copyHandle).Select(e => e.Text).ShouldBe(["saved"]);
    }

    [Test]
    public async Task An_unreadable_saved_project_is_refused()
    {
        var runtime = new ScriptRuntime(Compiler, _ => { });
        var result = await ResultOf(runtime, (tick, requests) => At(tick, requests), 1, new RestoreRequest(1, ConstructHandle, [1, 2, 3]));
        result.Succeeded.ShouldBeFalse();
        Logs(runtime.Tick(At(3))).ShouldBeEmpty();
    }

    /// <summary>Result of a request, which arrives on the tick that sends it when its build is already done, or on the next.</summary>
    private static async Task<DeployResult> ResultOf(ScriptRuntime runtime, Func<long, Request[], GameSnapshot> at, long tick, Request request)
    {
        var sent = runtime.Tick(at(tick, [request]));
        await runtime.BuildsFinished;
        var next = runtime.Tick(at(tick + 1, []));
        return sent.Events.Concat(next.Events).OfType<DeployResult>().ShouldHaveSingleItem();
    }

    private static bool ContextIsCollected(string name)
    {
        for (int attempt = 0; attempt < 20 && AssemblyLoadContext.All.Any(c => c.Name == name); attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        return AssemblyLoadContext.All.All(c => c.Name != name);
    }
}
