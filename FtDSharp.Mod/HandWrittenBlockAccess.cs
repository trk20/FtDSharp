using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>Game side of the SDK's hand-written block members and actions.</summary>
internal static class HandWrittenBlockAccess
{
    public static void Register(BlockAccessRegistry table)
    {
        // As the warp responder does for a negative input: a request for that fraction of the most the drives can jump now.
        table.Action(Actions.WarpDriveController_Warp, (WarpDriveController b, float fraction) => b.RequestWarp(b.MaxTotalDistance() * fraction));
    }
}
