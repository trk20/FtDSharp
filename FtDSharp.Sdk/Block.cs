using FtDSharp.Hosting;
using FtDSharp.Protocol;

namespace FtDSharp;

/// <summary>A block on a construct. Generated subclasses add the members of each game block type.</summary>
public partial class Block
{
    internal Block(WorkerGameState gameState, EntityHandle handle)
    {
        GameState = gameState;
        Handle = handle;
    }

    internal WorkerGameState GameState { get; }

    internal EntityHandle Handle { get; }

    internal T Read<T>(Member<T> member) where T : unmanaged => GameState.Read(Handle, member);

    internal void Write<T>(Member<T> member, T value) where T : unmanaged => GameState.Write(Handle, member, value);

    internal string Read(TextMember member) => GameState.Read(Handle, member);

    internal void Write(TextMember member, string value) => GameState.Write(Handle, member, value);
}
