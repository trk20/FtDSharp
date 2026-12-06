using System.Numerics;
using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Protocol;
using FtDSharp.Testing;
using Shouldly;

namespace FtDSharp.Sdk.Tests;

public class ForceReferenceTests
{
    private static readonly ScriptCompiler Compiler = SdkToolchain.CreateCompiler();

    private static (SimWorld World, SimConstruct Ship, LoadedScript Script) Run(SourceFile file)
    {
        var build = Compiler.Compile(ProjectSnapshot.Create([file]));
        build.Errors.ShouldBeEmpty();
        var script = LoadedScript.Load(file.Path, build.Assembly!.Value.AsSpan());
        var world = new SimWorld();
        return (world, world.AddConstruct(name: "Carrier"), script);
    }

    [Test]
    public void A_script_reads_the_force_a_setting_refers_to_and_the_game_receives_what_it_writes()
    {
        var retarget = new SourceFile("Retarget.cs", """
            namespace Demo;

            public sealed class Retarget(Construct ship) : Behaviour
            {
                protected override async Routine Run()
                {
                    var beam = ship.Blocks.OfType<TractorBeam>().First();
                    var drone = beam.Target!;
                    Log($"{drone.Name} at {drone.Construct!.Position.X}, own force {ship.Force.Name}");
                    beam.Target = null;
                    Log($"cleared {beam.Target is null}");
                    await Tick.Next;
                    Log($"still cleared {beam.Target is null}");
                    beam.Target = drone;
                    Log($"same force {beam.Target == drone}");
                }
            }
            """);
        var (world, ship, script) = Run(retarget);
        var beam = world.AddBlock(ship, EntityKind.TractorBeam);
        var drone = world.AddConstruct(new Vector3(30, 0, 0), name: "Drone");
        beam.Set(Members.TractorBeam_Data_Target, drone.Force);

        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);
        beam.Get(Members.TractorBeam_Data_Target).ShouldBeNull();
        world.Run(1.Ticks);
        beam.Get(Members.TractorBeam_Data_Target).ShouldBe(drone.Force);

        world.Logs.Select(log => log.Text).ShouldBe(["Drone at 30, own force Carrier", "cleared True", "still cleared True", "same force True"]);
        script.Unload();
    }

    [Test]
    public void A_force_out_of_play_keeps_its_position_and_a_deleted_one_leaves_the_settings_that_refer_to_it()
    {
        var watch = new SourceFile("Watch.cs", """
            namespace Demo;

            public sealed class Watch(Construct ship) : Behaviour
            {
                private Force? _first;

                protected override Routine Run() => Repeat(() =>
                {
                    var target = ship.Blocks.OfType<TractorBeam>().First().Target;
                    var first = _first ??= target!;
                    Log($"{target?.Name ?? "none"}, alive {first.IsAlive}, in play {first.Construct is not null}, x {first.Position.X}");
                });
            }
            """);
        var (world, ship, script) = Run(watch);
        var beam = world.AddBlock(ship, EntityKind.TractorBeam);
        var drone = world.AddConstruct(new Vector3(30, 0, 0), name: "Drone");
        beam.Set(Members.TractorBeam_Data_Target, drone.Force);
        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);

        world.Remove(drone);
        world.Run(1.Ticks);
        drone.Force.Delete();
        world.Run(1.Ticks);

        world.Logs.Select(log => log.Text).ShouldBe([
            "Drone, alive True, in play True, x 30",
            "Drone, alive True, in play False, x 30",
            "none, alive False, in play False, x 30",
        ]);
        script.Unload();
    }
}
