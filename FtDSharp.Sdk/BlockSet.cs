using System.Collections;
using FtDSharp.Hosting;
using FtDSharp.Protocol;

namespace FtDSharp;

/// <summary>
/// The living blocks of a construct. 
/// Maintained automatically: each enumeration gives the blocks alive on the current tick.
/// </summary>
public sealed class BlockSet : IEnumerable<Block>
{
    private readonly WorkerGameState _gameState;
    private readonly EntityHandle<ConstructEntity> _construct;

    internal BlockSet(WorkerGameState gameState, EntityHandle<ConstructEntity> construct)
    {
        _gameState = gameState;
        _construct = construct;
    }

    /// <summary>
    /// The living blocks of type <typeparamref name="T"/>, and of the types derived from it. 
    /// Prefer this to filtering the whole set: the game then only needs to send blocks of these types, but any other use of the set means it has to send every block.
    /// </summary>
    public IEnumerable<T> OfType<T>() where T : Block
    {
        foreach (var block in _gameState.BlocksOf(_construct))
        {
            if (block is T typed) yield return typed;
        }
    }

    /// <summary>Enumerates every living block. This makes the game send every block of the construct.</summary>
    public IEnumerator<Block> GetEnumerator() => _gameState.BlocksOf(_construct).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
