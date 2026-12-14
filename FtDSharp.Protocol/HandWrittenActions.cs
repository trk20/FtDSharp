namespace FtDSharp.Protocol;

// Ids below the generated range, which starts at 1000.
public static partial class Actions
{
    /// <summary>Argument: the fraction of stored warp energy to use.</summary>
    public static readonly ActionKey<float> WarpDriveController_Warp = new(1, EntityKind.WarpDriveController);

    private static partial ActionKey? HandWrittenById(ushort id) => id switch
    {
        1 => WarpDriveController_Warp,
        _ => null,
    };
}
