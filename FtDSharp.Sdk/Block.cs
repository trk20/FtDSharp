using FtDSharp.Hosting;
using FtDSharp.Protocol;

namespace FtDSharp;

/// <summary>
/// A block on a construct. Generated subclasses add the members of each game block type. 
/// Once the block is destroyed, reads return its last known values, writes are ignored and <see cref="IsAlive"/> is false. 
/// A repaired block is the same block with its <see cref="IsAlive"/> true again.
/// </summary>
[BlockKind((ushort)EntityKind.Block)]
public partial class Block
{
    internal Block(WorkerGameState gameState, EntityHandle handle)
    {
        GameState = gameState;
        Handle = handle;
    }

    internal WorkerGameState GameState { get; }

    internal EntityHandle Handle { get; }

    /// <summary>False while the block is destroyed, or once it is removed from its construct.</summary>
    public bool IsAlive => GameState.IsBlockAlive(Handle);

    internal T Read<T>(MemberKey<T> member) => GameState.Read(Handle, member);

    internal void Write<T>(MemberKey<T> member, T value) => GameState.Write(Handle, member, value);
}
