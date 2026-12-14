using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Protocol;
using FtDSharp.Testing;
using Shouldly;

namespace FtDSharp.Sdk.Tests;

public class ActionTests
{
    private static readonly ScriptCompiler Compiler = SdkToolchain.CreateCompiler();

    private static (SimWorld World, SimConstruct Ship, LoadedScript Script) Run(SourceFile file)
    {
        var build = Compiler.Compile(ProjectSnapshot.Create([file]));
        build.Errors.ShouldBeEmpty();
        var script = LoadedScript.Load(file.Path, build.Assembly!.Value.AsSpan());
        var world = new SimWorld();
        return (world, world.AddConstruct(), script);
    }

    [Test]
    public void Every_call_reaches_the_game_with_its_argument_in_the_order_it_was_made()
    {
        var jump = new SourceFile("Jump.cs", """
            namespace Demo;

            public sealed class Jump(Construct ship) : Behaviour
            {
                protected override async Routine Run()
                {
                    var warp = ship.Blocks.OfType<WarpDriveController>().First();
                    var gun = ship.Blocks.OfType<ConstructableWeapon>().First();
                    warp.Warp(0.25f);
                    gun.Fire();
                    gun.Fire();
                    warp.Warp(1f);
                    await Tick.Next;
                    warp.Warp(0.5f);
                }
            }
            """);
        var (world, ship, script) = Run(jump);
        var warp = world.AddBlock(ship, EntityKind.WarpDriveController);
        var gun = world.AddBlock(ship, EntityKind.CramFiringPiece);

        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);
        warp.CallsOf(Actions.WarpDriveController_Warp).ShouldBe([0.25f, 1f]);
        gun.CallsOf(Actions.ConstructableWeapon_WeaponData_FireNow).Count.ShouldBe(2);
        world.Run(1.Ticks);

        warp.CallsOf(Actions.WarpDriveController_Warp).ShouldBe([0.25f, 1f, 0.5f]);
        world.Logs.ShouldBeEmpty();
        script.Unload();
    }

    [Test]
    public void A_call_to_a_destroyed_block_is_ignored_and_reported_once()
    {
        var keep = new SourceFile("Keep.cs", """
            namespace Demo;

            public sealed class Keep(Construct ship) : Behaviour
            {
                protected override async Routine Run()
                {
                    var gun = ship.Blocks.OfType<ConstructableWeapon>().First();
                    await Repeat(gun.Fire);
                }
            }
            """);
        var (world, ship, script) = Run(keep);
        var gun = world.AddBlock(ship, EntityKind.CramFiringPiece);
        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);
        gun.Destroy();

        world.Run(3.Ticks);

        gun.CallsOf(Actions.ConstructableWeapon_WeaponData_FireNow).Count.ShouldBe(1);
        world.Logs.ShouldHaveSingleItem().IsError.ShouldBeTrue();
        script.Unload();
    }
}
