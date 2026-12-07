using FtDSharp.Protocol;

namespace FtDSharp;

public partial class WarpDriveController
{
    /// <summary>
    /// Warps the construct the way this controller faces, using a fraction of the energy stored in every warp drive on the construct that faces the same way.
    /// The jump stops short of terrain and of other constructs in its path, and the construct's weapons hold fire for a second afterwards.
    /// Nothing happens while any of those drives is still stabilising after its last warp, or within <see cref="MinWarpDelay"/> (at least 1.5 seconds) of a warp by drives that face another way.
    /// </summary>
    /// <param name="fraction">Fraction of the stored energy to use, from 0 to 1. Values above 1 use all of it.</param>
    public void Warp(float fraction) => Invoke(Actions.WarpDriveController_Warp, fraction);
}
