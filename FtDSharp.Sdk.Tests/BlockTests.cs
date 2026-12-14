using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Protocol;
using FtDSharp.Testing;
using Shouldly;

namespace FtDSharp.Sdk.Tests;

public class BlockTests
{
    private static readonly ScriptCompiler Compiler = SdkToolchain.CreateCompiler();

    private static readonly SourceFile StepShields = new("StepShields.cs", """
        namespace Demo;

        public sealed class StepShields(Construct ship) : Behaviour
        {
            protected override Routine Run() => Repeat(() =>
            {
                foreach (var shield in ship.Blocks.OfType<ShieldProjector>())
                {
                    shield.Strength += 1;
                    Log($"{shield.Strength}");
                }
            }, every: 1.Seconds);
        }
        """);

    private static (SimWorld World, SimConstruct Ship, LoadedScript Script) Run(SourceFile file)
    {
        var build = Compiler.Compile(ProjectSnapshot.Create([file]));
        build.Errors.ShouldBeEmpty();
        var script = LoadedScript.Load(file.Path, build.Assembly!.Value.AsSpan());
        var world = new SimWorld();
        return (world, world.AddConstruct(), script);
    }

    [Test]
    public void A_script_reads_back_its_own_write_in_the_same_tick_and_the_game_keeps_it()
    {
        var (world, ship, script) = Run(StepShields);
        var shield = world.AddBlock(ship, EntityKind.ShieldProjector);
        shield.Set(Members.ShieldProjector_ShieldData_ExcessDrive, 2f);
        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);

        world.Run(1.Seconds);
        shield.Get(Members.ShieldProjector_ShieldData_ExcessDrive).ShouldBe(4f);
        // The game changes the value between ticks like a player would.
        shield.Set(Members.ShieldProjector_ShieldData_ExcessDrive, 7f);
        world.Run(1.Seconds);

        world.Logs.Select(log => (log.Tick, log.Text)).ShouldBe([(0, "3"), (40, "4"), (80, "8")]);
        script.Unload();
    }

    [Test]
    public void A_destroyed_block_leaves_the_set_with_its_values_kept_and_returns_when_repaired()
    {
        var (world, ship, script) = Run(StepShields);
        var shield = world.AddBlock(ship, EntityKind.ShieldProjector);
        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);

        shield.Destroy();
        world.Run(1.Seconds);
        shield.Repair();
        world.Run(1.Seconds);

        world.Logs.Select(log => (log.Tick, log.Text)).ShouldBe([(0, "1"), (80, "2")]);
        script.Unload();
    }

    [Test]
    public void A_write_to_a_destroyed_block_is_ignored_and_reported_once()
    {
        var keep = new SourceFile("Keep.cs", """
            namespace Demo;

            public sealed class Keep(Construct ship) : Behaviour
            {
                protected override async Routine Run()
                {
                    var shield = ship.Blocks.OfType<ShieldProjector>().First();
                    await Repeat(() => shield.Strength = 5);
                }
            }
            """);
        var (world, ship, script) = Run(keep);
        var shield = world.AddBlock(ship, EntityKind.ShieldProjector);
        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);
        shield.Set(Members.ShieldProjector_ShieldData_ExcessDrive, 1f);
        shield.Destroy();

        world.Run(3.Ticks);

        shield.Get(Members.ShieldProjector_ShieldData_ExcessDrive).ShouldBe(1f);
        world.Logs.ShouldHaveSingleItem().IsError.ShouldBeTrue();
        script.Unload();
    }

    [Test]
    [Arguments("ship.Blocks.OfType<ShieldProjector>().Count()", new[] { EntityKind.ShieldProjector })]
    [Arguments("ship.Blocks.Count()", new[] { EntityKind.Block })]
    [Arguments("ship.Blocks.OfType<ShieldProjector>().Count() + ship.Blocks.OfType<SpinBlock>().Count()", new[] { EntityKind.ShieldProjector, EntityKind.SpinBlock })]
    [Arguments("ship.Position.X", new EntityKind[0])]
    public void The_read_set_lists_the_kinds_a_project_takes_from_a_construct(string expression, EntityKind[] kinds)
    {
        var file = new SourceFile("Reads.cs", $$"""
            namespace Demo;

            static class Reads
            {
                public static object Get(Construct ship) => {{expression}};
            }
            """);

        var build = Compiler.Compile(ProjectSnapshot.Create([file]));

        build.Errors.ShouldBeEmpty();
        build.ReadSet.Kinds.ShouldBe(kinds, ignoreOrder: true);
    }

    [Test]
    public void A_block_type_the_compiler_cannot_name_lists_every_block()
    {
        var file = new SourceFile("Reads.cs", """
            namespace Demo;

            static class Reads
            {
                public static int Count<T>(Construct ship) where T : Block => ship.Blocks.OfType<T>().Count();
            }
            """);

        var build = Compiler.Compile(ProjectSnapshot.Create([file]));

        build.Errors.ShouldBeEmpty();
        build.ReadSet.Kinds.ShouldBe([EntityKind.Block]);
    }

    [Test]
    public void The_read_set_lists_the_members_a_project_references_including_in_shared_classes()
    {
        var file = new SourceFile("Reads.cs", """
            namespace Demo;

            static class Reads
            {
                public static object Get(ShieldProjector shield, BallJoint joint) => (shield.Strength, joint.PropulsionResponse.Tilt.YawScale);
            }
            """);

        var build = Compiler.Compile(ProjectSnapshot.Create([file]));

        build.Errors.ShouldBeEmpty();
        build.ReadSet.Members.ShouldContain(MemberIds.ShieldProjector_ShieldData_ExcessDrive);
        build.ReadSet.Members.ShouldContain(MemberIds.BallJoint_TiltControl_YawScale);
        build.ReadSet.Kinds.ShouldBeEmpty();
    }
}
