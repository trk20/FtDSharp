using System.Numerics;
using System.Runtime.CompilerServices;
using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Testing;
using Shouldly;

namespace FtDSharp.Sdk.Tests;

public class CompiledProjectTests
{
    private static readonly ScriptCompiler Compiler = SdkToolchain.CreateCompiler();

    private static ProjectSnapshot Project(params SourceFile[] files) => ProjectSnapshot.Create(files);

    private static readonly SourceFile Beacon = new("Beacon.cs", """
        namespace Demo;

        public sealed class Beacon(Construct ship) : Behaviour
        {
            protected override async Routine Run()
            {
                while (true)
                {
                    Log(Format.Position(ship));
                    await 1.Seconds;
                }
            }
        }
        """);

    private static readonly SourceFile Format = new("Text/Format.cs", """
        namespace Demo;

        static class Format
        {
            public static string Position(Construct construct) => $"at {construct.Position.X:0}";
        }
        """);

    [Test]
    public void A_two_file_project_runs_its_behaviour_in_the_simulated_world()
    {
        var build = Compiler.Compile(Project(Beacon, Format));
        build.Errors.ShouldBeEmpty();
        var script = LoadedScript.Load("beacon", build.Assembly!.Value.AsSpan());

        var world = new SimWorld();
        var ship = world.AddConstruct(velocity: new Vector3(40, 0, 0));
        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);
        world.Run(3.Seconds);

        world.Logs.Select(log => (log.Tick, log.Behaviour, log.Text)).ShouldBe(
        [
            (0, "Demo.Beacon", "at 0"),
            (40, "Demo.Beacon", "at 40"),
            (80, "Demo.Beacon", "at 80"),
            (120, "Demo.Beacon", "at 120"),
        ]);
        script.Unload();
    }

    [Test]
    public void The_example_project_shipped_with_the_mod_logs_the_construct_position_every_second()
    {
        ProjectFolder.TryRead(ExampleProjectFolder(), out var example).ShouldBeTrue();
        var build = Compiler.Compile(example);
        build.Errors.ShouldBeEmpty();
        var script = LoadedScript.Load("example", build.Assembly!.Value.AsSpan());

        var world = new SimWorld();
        var ship = world.AddConstruct(velocity: new Vector3(40, 0, 0));
        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);
        world.Run(2.Seconds);

        world.Logs.Select(log => (log.Tick, log.Text)).ShouldBe(
        [
            (0, "0 s: at (0, 0, 0), 40 m/s"),
            (40, "1 s: at (40, 0, 0), 40 m/s"),
            (80, "2 s: at (80, 0, 0), 40 m/s"),
        ]);
        script.Unload();
    }

    private static string ExampleProjectFolder([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "FtDSharp.Mod", "ExampleProject");

    [Test]
    [Arguments("System.IO.File.ReadAllText(\"secrets.txt\")", "System.IO")]
    [Arguments("new FtDSharp.Hosting.ConstructBehaviourFactory(\"x\", c => null!).Name", "FtDSharp.Hosting")]
    public void A_project_using_a_banned_symbol_is_refused(string expression, string banned)
    {
        var leak = new SourceFile("Leak.cs", $"namespace Demo; static class Leak {{ public static object Get() => {expression}; }}");

        var build = Compiler.Compile(Project(leak));

        build.Succeeded.ShouldBeFalse();
        build.Errors.ShouldContain(e => e.Id == "RS0030" && e.Path == "Leak.cs" && e.Message.Contains(banned));
    }

    [Test]
    public void A_behaviour_the_player_could_not_bind_is_a_compile_error()
    {
        var lost = new SourceFile("Lost.cs", """
            namespace Demo;

            public sealed class Lost : Behaviour
            {
                protected override Routine Run() => Repeat(() => { });
            }
            """);

        var build = Compiler.Compile(Project(lost));

        build.Succeeded.ShouldBeFalse();
        build.Errors.ShouldContain(e => e.Id == "FTD0001" && e.Path == "Lost.cs");
    }
}
