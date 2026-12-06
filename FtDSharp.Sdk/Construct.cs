using System.Numerics;
using FtDSharp.Hosting;
using FtDSharp.Protocol;

namespace FtDSharp;

/// <summary>
/// A construct (vehicle or fortress) while it is in play, with values read from this tick's snapshot. 
/// Once the construct is gone, any reads return the last known values, and <see cref="IsAlive"/> is false.
/// </summary>
public sealed class Construct
{
    private readonly WorkerGameState _gameState;

    internal Construct(WorkerGameState gameState, EntityHandle handle)
    {
        _gameState = gameState;
        Handle = handle;
    }

    internal EntityHandle Handle { get; }

    public bool IsAlive => _gameState.IsAlive(Handle);

    /// <summary>The force that the construct belongs to.</summary>
    public Force Force => _gameState.ForceFor(_gameState.Construct(Handle).Force);

    /// <summary>The construct's living blocks, including those on its turrets and other sub-constructs.</summary>
    public BlockSet Blocks => field ??= new BlockSet(_gameState, Handle);

    /// <summary>World position, in metres.</summary>
    public Vector3 Position => _gameState.Construct(Handle).Position;

    /// <summary>Velocity, in metres per second.</summary>
    public Vector3 Velocity => _gameState.Construct(Handle).Velocity;

    /// <summary>Orientation in world space.</summary>
    public Quaternion Rotation => _gameState.Construct(Handle).Rotation;

    /// <summary>Unit vector pointing the way the construct faces.</summary>
    public Vector3 Forward => Vector3.Transform(Vector3.UnitZ, Rotation);
}
