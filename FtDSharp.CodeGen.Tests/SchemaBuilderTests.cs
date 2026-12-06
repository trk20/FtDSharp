using FtDSharp.CodeGen.Overrides;
using FtDSharp.CodeGen.SchemaBuilding;
using FtDSharp.CodeGen.Scanning;
using Shouldly;

namespace FtDSharp.CodeGen.Tests;

public class SchemaBuilderTests
{
    /// <summary>Builds the schema for the given types, giving each type a placable item.</summary>
    private static (Schema Schema, GenerationReport Report) Build(MappingOverrides overrides, params Type[] types) =>
        SchemaBuilder.Build(GameScanner.Scan(types, types.Select(t => Item(t.Name, t.Name))), overrides);

    private static ScannedItem Item(string className, string name, string description = "") => new(className, className, name, description, Shown: true);

    private static SdkBlockClass Type(Schema schema, string name) => schema.Types.Single(t => t.Name == name);

    private static IEnumerable<string> RootNames(SdkBlockClass type) => type.Layout.Select(n => n.Name);

    [Test]
    public async Task Members_belong_to_the_abstract_base_that_declares_them()
    {
        var (schema, report) = Build(new MappingOverrides(), typeof(FakeCannon), typeof(FakeLaser));

        report.Errors.ShouldBeEmpty();
        var weapon = Type(schema, nameof(FakeWeapon));
        weapon.IsAbstract.ShouldBeTrue();
        RootNames(weapon).ShouldBe(["Charge", "Strength", "Mode", "Target"], ignoreOrder: true);
        Type(schema, nameof(FakeCannon)).BaseName.ShouldBe(nameof(FakeWeapon));
        Type(schema, nameof(FakeCannon)).Members.ShouldBeEmpty();
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_concrete_block_type_with_nothing_of_its_own_under_Block_appears_as_Block()
    {
        var (schema, _) = Build(new MappingOverrides(), typeof(FakeArmour), typeof(FakeCannon));

        schema.Types.Select(t => t.Name).ShouldNotContain(nameof(FakeArmour));
        schema.Types.Select(t => t.Name).ShouldContain(nameof(FakeCannon));
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_package_type_that_repeats_on_a_block_type_needs_an_override()
    {
        var (_, report) = Build(new MappingOverrides(), typeof(FakeSpeaker));

        report.Errors.ShouldHaveSingleItem().Text.ShouldContain("Left, Right");
        await Task.CompletedTask;
    }

    [Test]
    public async Task Packages_placed_in_a_list_use_one_shared_class()
    {
        var overrides = new MappingOverrides()
            .Type<FakeSpeaker>(t => t.List("Channels", "SpeakerChannel", ["Left", "Right"]))
            .Summary("SpeakerChannel", "One channel.");
        var (schema, report) = Build(overrides, typeof(FakeSpeaker));

        report.Errors.ShouldBeEmpty();
        var list = Type(schema, nameof(FakeSpeaker)).Layout.OfType<SharedClassListNode>().ShouldHaveSingleItem();
        list.Items.Length.ShouldBe(2);
        list.Items[0].Single().Path.Package!.Name.ShouldBe("Left");
        schema.SharedClasses.ShouldHaveSingleItem().Name.ShouldBe("SpeakerChannel");
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_package_rule_lifts_the_value_and_a_derived_type_extends_the_base_nested_class()
    {
        var overrides = new MappingOverrides()
            .PackageType<ResponderData>(p => p
                .Alias(property => property.Replace("Control", ""))
                .SharedClass("ResponseSettings", name => ["PropulsionResponse", name])
                .Var(nameof(ResponderData.Value), m => m.Lift(name => name)))
            .Summary("ResponseSettings", "Response.")
            .Summary("PropulsionResponse", "Responses.");
        var (schema, report) = Build(overrides, typeof(FakeJoint));

        report.Errors.ShouldBeEmpty();
        var spinner = Type(schema, nameof(FakeSpinner));
        RootNames(spinner).ShouldBe(["Angle", "Rate", "PropulsionResponse"], ignoreOrder: true);
        var spinnerResponse = spinner.Layout.OfType<NestedClassNode>().ShouldHaveSingleItem();
        spinnerResponse.Children.Select(c => c.Name).ShouldBe(["Angle", "Rate"], ignoreOrder: true);

        var joint = Type(schema, nameof(FakeJoint));
        RootNames(joint).ShouldBe(["Tilt", "PropulsionResponse"], ignoreOrder: true);
        var jointResponse = joint.Layout.OfType<NestedClassNode>().ShouldHaveSingleItem();
        jointResponse.BaseClassName.ShouldBe(spinnerResponse.ClassName);
        jointResponse.Children.Select(c => c.Name).ShouldBe(["Tilt"]);
        schema.SharedClasses.ShouldHaveSingleItem().Members.Select(m => m.Name).ShouldBe(["YawScale"]);
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_collapsed_family_is_one_type_for_all_its_game_types()
    {
        var overrides = new MappingOverrides().Type<FakePad>(t => t.Collapse().Rename("Pad"));
        var (schema, report) = Build(overrides, typeof(FakeSmallPad), typeof(FakeLargePad));

        report.Errors.ShouldBeEmpty();
        var pad = Type(schema, "Pad");
        pad.IsAbstract.ShouldBeFalse();
        pad.Game.ShouldBe(typeof(FakePad));
        schema.Types.Select(t => t.Name).ShouldNotContain(nameof(FakeSmallPad));
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_member_on_one_type_of_a_collapsed_family_is_an_error()
    {
        var overrides = new MappingOverrides().Type<FakePad>(t => t.Collapse());
        var (_, report) = Build(overrides, typeof(FakeSmallPad), typeof(FakeOddPad));

        report.Errors.ShouldHaveSingleItem().Text.ShouldContain(nameof(FakeOddPad));
        await Task.CompletedTask;
    }

    [Test]
    public async Task An_override_that_matches_nothing_is_an_error_at_its_line()
    {
        var overrides = new MappingOverrides()
            .Type<FakeSpinner>(t => t
                .Package("AngleControl", p => p.Var("NoSuchVar", m => m.Rename("X")))
                .Package("RateControl", p => p.SharedClass("Responder", "Rate")))
            .Summary("Responder", "Responder.");
        var (_, report) = Build(overrides, typeof(FakeSpinner));

        var error = report.Errors.ShouldHaveSingleItem();
        error.Text.ShouldContain("NoSuchVar");
        error.Where.ShouldNotBeNull().File.ShouldEndWith(nameof(SchemaBuilderTests) + ".cs");
        await Task.CompletedTask;
    }

    [Test]
    public async Task Two_members_with_one_name_are_an_error_until_one_is_renamed()
    {
        var (_, before) = Build(new MappingOverrides(), typeof(FakeClash));
        before.Errors.ShouldHaveSingleItem().Text.ShouldContain("Strength");

        var overrides = new MappingOverrides().Type<FakeClash>(t => t.Readable(nameof(FakeClash.Strength), m => m.Rename("CurrentStrength")));
        var (_, after) = Build(overrides, typeof(FakeClash));
        after.Errors.ShouldBeEmpty();
        await Task.CompletedTask;
    }

    [Test]
    public async Task Enums_are_mirrored_without_the_game_prefix()
    {
        var (schema, _) = Build(new MappingOverrides(), typeof(FakeCannon));

        schema.Enums.ShouldHaveSingleItem().Name.ShouldBe("FakeMode");
        await Task.CompletedTask;
    }

    [Test]
    public async Task Shared_classes_of_different_shapes_cannot_share_a_name()
    {
        var overrides = new MappingOverrides()
            .Type<FakeSpinner>(t => t
                .Package("AngleControl", p => p.SharedClass("Shared", "Angle"))
                .Package("RateControl", p => p.SharedClass("Shared", "Rate").Var(nameof(ResponderData.YawScale), m => m.Skip())))
            .Summary("Shared", "Shared.");
        var (_, report) = Build(overrides, typeof(FakeSpinner));

        report.Errors.ShouldHaveSingleItem().Text.ShouldContain("different shape");
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_block_type_no_item_places_is_left_out()
    {
        var scanned = GameScanner.Scan([typeof(FakeCannon), typeof(FakeLaser)], [Item(nameof(FakeCannon), "Cannon")]);
        var (schema, _) = SchemaBuilder.Build(scanned, new MappingOverrides());

        schema.Types.Select(t => t.Name).ShouldNotContain(nameof(FakeLaser));
        Type(schema, nameof(FakeCannon)).Doc.ShouldNotBeNull().Summary.ShouldBe("Cannon.");
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_pushed_down_package_is_named_by_each_block_type_and_unnamed_is_an_error()
    {
        MappingOverrides MappingOverrides(bool nameFoil) => new MappingOverrides()
            .PackageType<ResponderData>(p => p
                .Alias(_ => null)
                .SharedClass("ResponseSettings", name => ["PropulsionResponse", name])
                .Var(nameof(ResponderData.Value), m => m.Lift(name => name)))
            .Summary("ResponseSettings", "Response.")
            .Summary("PropulsionResponse", "Responses.")
            .Type<FakeSurface>(t => t.Package(nameof(FakeSurface.Responder), p => p.PushDown()))
            .Type<FakeRudder>(t => t.Package(nameof(FakeSurface.Responder), p => p.Named("Deflection")))
            .Type<FakeFoil>(t =>
            {
                if (nameFoil) t.Package(nameof(FakeSurface.Responder), p => p.Named("Angle"));
            });

        var (schema, report) = Build(MappingOverrides(nameFoil: true), typeof(FakeRudder), typeof(FakeFoil));
        report.Errors.ShouldBeEmpty();
        schema.Types.Select(t => t.Name).ShouldNotContain(nameof(FakeSurface));
        RootNames(Type(schema, nameof(FakeRudder))).ShouldBe(["Deflection", "PropulsionResponse"], ignoreOrder: true);
        RootNames(Type(schema, nameof(FakeFoil))).ShouldBe(["Angle", "PropulsionResponse"], ignoreOrder: true);

        var (_, unnamed) = Build(MappingOverrides(nameFoil: false), typeof(FakeRudder), typeof(FakeFoil));
        unnamed.Errors.ShouldHaveSingleItem().Text.ShouldContain(nameof(FakeFoil));
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_member_pushed_to_concrete_block_types_stays_only_where_the_game_flag_is_true()
    {
        var overrides = new MappingOverrides().Type<FakeEngine>(t => t.Package(nameof(FakeEngine.Effects), p => p
            .PushDown(PushDownTo.Concrete)
            .Var(nameof(EffectData.DisplayFlame), m => m.OnlyWhere(nameof(FakeEngine.SupportFlame)))));
        var (schema, report) = Build(overrides, typeof(FakeJetEngine), typeof(FakeHugeJetEngine), typeof(FakePropellerEngine));

        report.Errors.ShouldBeEmpty();
        RootNames(Type(schema, nameof(FakeJetEngine))).ShouldBe(["DisplayFlame"]);
        RootNames(Type(schema, nameof(FakePropellerEngine))).ShouldBeEmpty();
        Type(schema, nameof(FakeHugeJetEngine)).Members.ShouldBeEmpty();
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_merged_block_type_appears_as_its_base_which_its_items_describe()
    {
        var overrides = new MappingOverrides().Type<FakePlacedController>(t => t.Merge());
        var scanned = GameScanner.Scan([typeof(FakePlacedController)], [Item(nameof(FakePlacedController), "Controller", "Directs fire.")]);
        var (schema, report) = SchemaBuilder.Build(scanned, overrides);

        report.Errors.ShouldBeEmpty();
        schema.Types.Select(t => t.Name).ShouldNotContain(nameof(FakePlacedController));
        var controller = Type(schema, nameof(FakeController));
        controller.IsAbstract.ShouldBeFalse();
        controller.Doc.ShouldNotBeNull().Summary.ShouldBe("Controller: Directs fire.");
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_block_type_the_build_menu_reaches_through_a_link_is_placeable_and_takes_the_menu_name()
    {
        ScannedItem[] items =
        [
            new("block", nameof(FakeCannon), "Cannon block", "Just the block.", Shown: false),
            new("menu", "FakeCannonSubConstruct", "Cannon", "Fires shells.", Shown: true, ActiveBlock: "block"),
            new("hidden", nameof(FakeLaser), "Laser", "", Shown: false),
        ];
        var (schema, _) = SchemaBuilder.Build(GameScanner.Scan([typeof(FakeCannon), typeof(FakeLaser)], items), new MappingOverrides());

        Type(schema, nameof(FakeCannon)).Doc.ShouldNotBeNull().Summary.ShouldBe("Cannon: Fires shells.");
        schema.Types.Select(t => t.Name).ShouldNotContain(nameof(FakeLaser));
        await Task.CompletedTask;
    }

    [Test]
    public async Task An_event_trigger_is_a_method_once_named_and_left_out_until_then()
    {
        var overrides = new MappingOverrides().Type<FakeDispenser>(t => t.Package(nameof(FakeDispenser.Data), p => p
            .Var(nameof(TriggerData.DeployNow), m => m.AsAction("Deploy", "Deploys now."))));
        var (schema, report) = Build(overrides, typeof(FakeDispenser));

        report.Errors.ShouldBeEmpty();
        var dispenser = Type(schema, nameof(FakeDispenser));
        var method = dispenser.Layout.OfType<MethodNode>().ShouldHaveSingleItem();
        method.Name.ShouldBe("Deploy");
        dispenser.Actions.ShouldBe([method.Action]);
        dispenser.Members.ShouldBeEmpty();
        report.OmittedMembers.ShouldContain(d => d.Member == "Data.ResetNow");
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_block_id_becomes_a_reference_to_the_SDK_class_of_its_block_type()
    {
        var overrides = new MappingOverrides()
            .Type<FakeLens>(t => t.Rename("Lens").Package(nameof(FakeLens.Data), p => p
                .Var(nameof(LensData.TargetLensId), m => m.AsBlockReference<FakeLens>(none: -1).Rename("Target"))));
        var (schema, report) = Build(overrides, typeof(FakeLens));

        report.Errors.ShouldBeEmpty();
        var target = Type(schema, "Lens").Members.Single(m => m.Path.Member.Name == nameof(LensData.TargetLensId));
        target.Value.ShouldBe(new BlockReferenceMemberType("Lens", typeof(FakeLens), -1));
        target.Value.SdkType.ShouldBe("Lens?");
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_block_reference_needs_an_int_id_and_a_target_with_an_SDK_class_of_its_own()
    {
        var overrides = new MappingOverrides()
            .Type<FakeMirrorLens>(t => t.Merge())
            .Type<FakeLens>(t => t.Package(nameof(FakeLens.Data), p => p
                .Var(nameof(LensData.TargetLensId), m => m.AsBlockReference<FakeMirrorLens>(none: -1))
                .Var(nameof(LensData.Range), m => m.AsBlockReference<FakeLens>(none: -1))));
        var (_, report) = Build(overrides, typeof(FakeLens), typeof(FakeMirrorLens));

        report.Errors.Select(e => e.Text).ShouldBe([
            $"{nameof(FakeLens)}.Data.{nameof(LensData.TargetLensId)} refers to {nameof(FakeMirrorLens)}, which has no SDK class of its own.",
            $"{nameof(FakeLens)}.Data.{nameof(LensData.Range)} holds Single, not an int block id.",
        ], ignoreOrder: true);
        await Task.CompletedTask;
    }

    [Test]
    public async Task An_inlined_base_moves_its_members_onto_its_generated_subclass()
    {
        var overrides = new MappingOverrides().Type<FakeTurretBase>(t => t.Inline());
        var (schema, report) = Build(overrides, typeof(FakeTurretBlock));

        report.Errors.ShouldBeEmpty();
        schema.Types.Select(t => t.Name).ShouldNotContain(nameof(FakeTurretBase));
        var turret = Type(schema, nameof(FakeTurretBlock));
        turret.BaseName.ShouldBe("Block");
        RootNames(turret).ShouldBe(["Strength", "Mode", "Target"], ignoreOrder: true);
        await Task.CompletedTask;
    }
}
