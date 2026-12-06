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

    private static GameSnapshot At(long tick, params Request[] requests) =>
        new(new TickTime(tick, tick * ScriptClock.Interval, ScriptClock.Interval, tick * ScriptClock.Interval), [Ship], [], [], [], requests);

    private static string[] Logs(Reply reply) => [.. reply.Events.OfType<LogEvent>().Select(e => e.Text)];

    [Test]
    public async Task Redeploying_swaps_the_running_project_and_the_old_context_unloads()
    {
        using var project = TempProject.With("Beacon.cs", TempProject.Beacon("first"));
        var runtime = new ScriptRuntime(Compiler);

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
    public async Task A_deploy_that_does_not_compile_leaves_the_previous_project_running()
    {
        using var project = TempProject.With("Beacon.cs", TempProject.Beacon("good"));
        var runtime = new ScriptRuntime(Compiler);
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
