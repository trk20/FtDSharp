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
    [Arguments("System.IO.File.ReadAllText(\"secrets.txt\");")]
    [Arguments("new FtDSharp.Hosting.ConstructBehaviourFactory(\"x\", c => null!);")]
    [Arguments("Type.GetType(\"System.IO.File\", null, null, false, false);")]
    [Arguments("Delegate.CreateDelegate(typeof(Func<string, string>), typeof(string), \"Copy\");")]
    [Arguments("typeof(string).InvokeMember(\"Copy\", default, null, null, null);")]
    [Arguments("var assembly = typeof(string).Assembly;")]
    [Arguments("var type = \"\".GetType();")]
    [Arguments("Func<int> f = () => 1; var method = f.Method;")]
    [Arguments("System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(string));")]
    [Arguments("AppContext.SetSwitch(\"x\", true);")]
    [Arguments("GC.Collect();")]
    [Arguments("System.Threading.Tasks.Task.Run(() => { });")]
    [Arguments("System.Threading.ThreadPool.QueueUserWorkItem(_ => { });")]
    [Arguments("new System.Threading.Timer(_ => { }, null, 0, 1);")]
    [Arguments("System.ComponentModel.TypeDescriptor.CreateInstance(null, typeof(string), null, null);")]
    [Arguments("System.Linq.Expressions.Expression<Func<int>> e = () => 1; e.Compile();")]
    [Arguments("new System.Xml.XmlDocument().Load(\"secrets.xml\");")]
    [Arguments("new System.Resources.ResourceReader(\"secrets.resources\");")]
    [Arguments("Console.ReadLine();")]
    public void A_project_reaching_outside_the_script_surface_is_refused(string statement)
    {
        var leak = new SourceFile("Leak.cs", $"namespace Demo; static class Leak {{ public static void Run() {{ {statement} }} }}");

        var build = Compiler.Compile(Project(leak));

        build.Succeeded.ShouldBeFalse();
        build.Errors.ShouldContain(e => e.Path == "Leak.cs");
    }

    [Test]
    public void Everyday_language_and_library_features_are_allowed_in_scripts()
    {
        var everyday = new SourceFile("Everyday.cs", """
            using System.Collections.Immutable;
            using System.Text;
            using System.Text.RegularExpressions;

            namespace Demo;

            public sealed record Reading(string Name, float Value);

            public sealed class Everyday(Construct ship) : Behaviour
            {
                private readonly Dictionary<Type, int> _counts = new() { [typeof(Reading)] = 0 };

                protected override async Routine Run()
                {
                    int[] values = [3, 1, 2, ..Enumerable.Range(4, 3)];
                    var middle = values[1..^1];
                    var (low, high) = (values.Min(), values.Max());
                    var readings = values.Select(v => new Reading($"r{v}", MathF.Sqrt(v))).OrderBy(r => r.Value).ToList();
                    var names = readings.Select(r => r.Name).ToImmutableArray();
                    var text = new StringBuilder().AppendJoin(", ", names).ToString();
                    bool numbered = Regex.IsMatch(text, @"r\d");
                    Span<int> buffer = stackalloc int[4];
                    buffer.Fill(Random.Shared.Next(10));
                    var lazy = new Lazy<Vector3>(() => Vector3.Normalize(ship.Velocity + Vector3.UnitY));
                    string kind = readings[0] switch { { Value: > 1 } => "big", _ => "small" };
                    var parsed = int.Parse("42") + (int)System.Numerics.BigInteger.Pow(2, 3);
                    foreach (var reading in readings) _counts[typeof(Reading)]++;
                    Log($"{middle.Length} {low}-{high} {text} {numbered} {buffer[0]} {lazy.Value.Y:0.0} {kind} {parsed} {nameof(Reading)}");
                    await 1.Seconds;
                }
            }
            """);

        var build = Compiler.Compile(Project(everyday));

        build.Errors.ShouldBeEmpty();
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
