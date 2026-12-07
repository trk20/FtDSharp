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

    internal Construct(WorkerGameState gameState, EntityHandle<ConstructEntity> handle)
    {
        _gameState = gameState;
        Handle = handle;
    }

    internal EntityHandle<ConstructEntity> Handle { get; }

    public bool IsAlive => _gameState.Constructs.IsAlive(Handle);

    /// <summary>The force that the construct belongs to.</summary>
    public Force Force => _gameState.Forces[Record.Force];

    /// <summary>The construct's living blocks, including those on its turrets and other sub-constructs.</summary>
    public BlockSet Blocks => field ??= new BlockSet(_gameState, Handle);

    /// <summary>World position, in metres.</summary>
    public Vector3 Position => Record.Position;

    /// <summary>Velocity, in metres per second.</summary>
    public Vector3 Velocity => Record.Velocity;

    /// <summary>Orientation in world space.</summary>
    public Quaternion Rotation => Record.Rotation;

    /// <summary>Unit vector pointing the way the construct faces.</summary>
    public Vector3 Forward => Vector3.Transform(Vector3.UnitZ, Rotation);

    private ConstructRecord Record => _gameState.Constructs.Record(Handle);
}
