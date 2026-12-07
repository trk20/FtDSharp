using BrilliantSkies.Blocks.BreadBoards.GenericGetter;
using BrilliantSkies.DataManagement.Attributes;
using BrilliantSkies.DataManagement.Packages;
using BrilliantSkies.DataManagement.Vars;

namespace FtDSharp.CodeGen.Tests;

// Game-shaped types for Resolve tests. Nothing actually uses them, the scanner just reads their declarations.

#pragma warning disable IDE1006 // Naming Styles
public enum enumFakeMode { Off, On }
#pragma warning restore IDE1006 // Naming Styles

public class StrengthData(uint id) : DataPackage(id)
{
    [UserEditable]
    [Variable(0, "Strength {0}", "How strong the effect is")]
    public VarFloatClamp Strength { get; } = new(1, 0, 10);

    [Variable(1, "Mode", "")]
    public Var<enumFakeMode> Mode { get; } = new(enumFakeMode.Off);

    [UserEditable]
    [Variable(2, "Target", "")]
    public VarForceId Target { get; } = new(-1);
}

public class ResponderData(uint id) : DataPackage(id)
{
    [UserEditable]
    [Variable(0, "Value", "The value now")]
    public VarFloatClamp Value { get; } = new(0, 0, 1);

    [UserEditable]
    [Variable(1, "Yaw scale", "")]
    public VarFloatClamp YawScale { get; } = new(0, -1, 1);
}

public class ChannelData(uint id) : DataPackage(id)
{
    [UserEditable]
    [Variable(0, "Volume", "")]
    public VarFloatClamp Volume { get; } = new(1, 0, 1);
}

public abstract class FakeWeapon : Block
{
    public StrengthData Settings { get; set; } = new(1);

    [Readable(0, "Charge", "Stored charge")]
    public float Charge => 0;
}

public class FakeCannon : FakeWeapon;

public class FakeLaser : FakeWeapon;

public class FakeArmour : Block;

public class FakeSpinner : Block
{
    public ResponderData AngleControl { get; set; } = new(1);
    public ResponderData RateControl { get; set; } = new(2);
}

public class FakeJoint : FakeSpinner
{
    public ResponderData TiltControl { get; set; } = new(3);
}

public class FakeSpeaker : Block
{
    public ChannelData Left { get; set; } = new(1);
    public ChannelData Right { get; set; } = new(2);
}

public abstract class FakePad : Block
{
    public StrengthData Settings { get; set; } = new(1);
}

public class FakeSmallPad : FakePad;

public class FakeLargePad : FakePad;

public class FakeOddPad : FakePad
{
    public ChannelData Extra { get; set; } = new(9);
}

public class FakeClash : Block
{
    public StrengthData Settings { get; set; } = new(1);

    [Readable(0, "Strength", "")]
    public float Strength => 0;
}

public abstract class FakeSurface : Block
{
    public ResponderData Responder { get; set; } = new(1);
}

public class FakeRudder : FakeSurface;

public class FakeFoil : FakeSurface;

public class EffectData(uint id) : DataPackage(id)
{
    [UserEditable]
    [Variable(0, "Flame", "")]
    public Var<bool> DisplayFlame { get; } = new(true);
}

public abstract class FakeEngine : Block
{
    public EffectData Effects { get; set; } = new(1);

    public virtual bool SupportFlame => false;
}

public class FakeJetEngine : FakeEngine
{
    public override bool SupportFlame => true;
}

public class FakeHugeJetEngine : FakeJetEngine;

public class FakePropellerEngine : FakeEngine;

public class FakeController : Block
{
    public StrengthData Settings { get; set; } = new(1);
}

public class FakePlacedController : FakeController;

public class TriggerData(uint id) : DataPackage(id)
{
    [Variable(0, "Deploy now", "Any input other than 0 will trigger this")]
    public VarEventTrigger DeployNow { get; } = new();

    [Variable(1, "Reset now", "Any input other than 0 will trigger this")]
    public VarEventTrigger ResetNow { get; } = new();
}

public class FakeDispenser : Block
{
    public TriggerData Data { get; set; } = new(1);
}

public class FakeTurretBase : Block
{
    public StrengthData Settings { get; set; } = new(1);
}

public class FakeTurretBlock : FakeTurretBase;

public class LensData(uint id) : DataPackage(id)
{
    [UserEditable]
    [Variable(0, "Target lens ID", "The lens to connect to")]
    public VarIntClamp TargetLensId { get; } = new(-1, -1, int.MaxValue);

    [UserEditable]
    [Variable(1, "Range", "")]
    public VarFloatClamp Range { get; } = new(1, 0, 10);
}

public class FakeLens : Block
{
    public LensData Data { get; set; } = new(1);
}

public class FakeMirrorLens : FakeLens;
