using System.Numerics;
using FtDSharp.Hosting;
using FtDSharp.Protocol;

namespace FtDSharp;

/// <summary>
/// A vehicle or fortress. Values are read from this tick's snapshot. 
/// Once the force is deleted, reads return the last known values and <see cref="IsAlive"/> is false.
/// </summary>
public sealed class Force
{
    private readonly WorkerGameState _gameState;

    internal Force(WorkerGameState gameState, EntityHandle<ForceEntity> handle)
    {
        _gameState = gameState;
        Handle = handle;
    }

    internal EntityHandle<ForceEntity> Handle { get; }

    /// <summary>False once the force is deleted, for example when its vehicle is destroyed.</summary>
    public bool IsAlive => _gameState.Forces.IsAlive(Handle);

    /// <summary>The force's construct if it's in play.</summary>
    public Construct? Construct => _gameState.ConstructOf(Handle);

    /// <summary>The name of the force's design.</summary>
    public string Name => _gameState.Forces.Record(Handle).Name;

    /// <summary>World position, in metres. Out of play, this is where the force is in its fleet.</summary>
    public Vector3 Position => _gameState.Forces.Record(Handle).Position;

    public override string ToString() => Name;
}
