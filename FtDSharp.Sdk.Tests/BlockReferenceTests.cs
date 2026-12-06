using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Protocol;
using FtDSharp.Testing;
using Shouldly;

namespace FtDSharp.Sdk.Tests;

public class BlockReferenceTests
{
    private static readonly ScriptCompiler Compiler = SdkToolchain.CreateCompiler();

    [Test]
    public void A_script_reads_the_block_a_setting_refers_to_and_the_game_receives_what_it_writes()
    {
        var pair = new SourceFile("Pair.cs", """
            namespace Demo;

            public sealed class Pair(Construct ship) : Behaviour
            {
                protected override async Routine Run()
                {
                    var lenses = ship.Blocks.OfType<MeleePacLens>().ToList();
                    var (first, second, third) = (lenses[0], lenses[1], lenses[2]);
                    Log($"first connects to second {first.ConnectedLens == second}");
                    first.ConnectedLens = null;
                    Log($"cleared {first.ConnectedLens is null}");
                    await Tick.Next;
                    first.ConnectedLens = third;
                    Log($"first connects to third {first.ConnectedLens == third}");
                }
            }
            """);
        var build = Compiler.Compile(ProjectSnapshot.Create([pair]));
        build.Errors.ShouldBeEmpty();
        var script = LoadedScript.Load(pair.Path, build.Assembly!.Value.AsSpan());
        var world = new SimWorld();
        var ship = world.AddConstruct();
        var first = world.AddBlock(ship, EntityKind.MeleePacLens);
        var second = world.AddBlock(ship, EntityKind.MeleePacLens);
        var third = world.AddBlock(ship, EntityKind.MeleePacLens);
        first.Set(Members.ParticleCannonMeleeLens_Data_TargetMeleeLensId, second);

        world.Bind(script.Catalog.ConstructBehaviourFactories.ShouldHaveSingleItem(), ship);
        first.Get(Members.ParticleCannonMeleeLens_Data_TargetMeleeLensId).ShouldBeNull();
        world.Run(1.Ticks);
        first.Get(Members.ParticleCannonMeleeLens_Data_TargetMeleeLensId).ShouldBe(third);

        world.Logs.Select(log => log.Text).ShouldBe(["first connects to second True", "cleared True", "first connects to third True"]);
        script.Unload();
    }

    [Test]
    public void Reading_a_setting_that_refers_to_a_block_lists_blocks_of_its_type()
    {
        var file = new SourceFile("Reads.cs", """
            namespace Demo;

            static class Reads
            {
                public static object? Get(MeleePacLens lens) => lens.ConnectedLens;
            }
            """);

        var build = Compiler.Compile(ProjectSnapshot.Create([file]));

        build.Errors.ShouldBeEmpty();
        build.ReadSet.Kinds.ShouldBe([EntityKind.MeleePacLens]);
        build.ReadSet.Members.ShouldBe([MemberIds.ParticleCannonMeleeLens_Data_TargetMeleeLensId]);
    }
}
