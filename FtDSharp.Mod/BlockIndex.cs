using System;
using System.Collections.Generic;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Handles for the game's blocks. 
/// A block keeps its handle through destruction and repair because the game revives the same object until it is removed from its construct.
/// </summary>
internal sealed class BlockHandles
{
    private readonly Dictionary<Block, EntityHandle<BlockEntity>> _handles = new();
    private readonly Dictionary<EntityHandle<BlockEntity>, Block> _blocks = new();
    private int _next = 1;

    public EntityHandle<BlockEntity> Of(Block block)
    {
        if (!_handles.TryGetValue(block, out var handle))
        {
            handle = new EntityHandle<BlockEntity>(_next++, 0);
            _handles[block] = handle;
            _blocks[handle] = block;
        }
        return handle;
    }

    public Block? Resolve(EntityHandle<BlockEntity> handle) => _blocks.TryGetValue(handle, out var block) ? block : null;

    public void Forget(Block block)
    {
        if (_handles.TryGetValue(block, out var handle))
        {
            _handles.Remove(block);
            _blocks.Remove(handle);
        }
    }
}

/// <summary>
/// Blocks of a construct and of its sub-constructs, grouped by kind. 
/// Destroyed blocks stay in it so a repaired block is resolved again. 
/// Readers can check <c>IsAlive</c> to see if a block is currently alive.
/// </summary>
internal sealed class ConstructBlockIndex
{
    private readonly Func<Block, EntityKind> _kindOf;
    private readonly Dictionary<EntityKind, List<Block>> _byKind = new();
    private readonly HashSet<Block> _blocks = new();

    public ConstructBlockIndex(MainConstruct construct, Func<Block, EntityKind> kindOf)
    {
        _kindOf = kindOf;
        AddAll(construct.AllBasics.AliveAndDead.Blocks);
        foreach (SubConstruct sub in construct.AllBasics.AllSubconstructsBelowUs) AddAll(sub.AllBasics.AliveAndDead.Blocks);
    }

    public IReadOnlyDictionary<EntityKind, List<Block>> ByKind => _byKind;

    public IEnumerable<Block> Blocks => _blocks;

    public void Add(Block block)
    {
        if (!_blocks.Add(block)) return;
        var kind = _kindOf(block);
        if (!_byKind.TryGetValue(kind, out var blocks)) _byKind[kind] = blocks = new List<Block>();
        blocks.Add(block);
    }

    public void Remove(Block block)
    {
        if (_blocks.Remove(block)) _byKind[_kindOf(block)].Remove(block);
    }

    private void AddAll(List<Block> blocks)
    {
        foreach (var block in blocks) Add(block);
    }
}

/// <summary>
/// Block indexes of the constructs whose projects read blocks, kept current from the game's block state changes.
/// </summary>
internal sealed class BlockIndexes(Func<Block, EntityKind> kindOf)
{
    private readonly Dictionary<MainConstruct, ConstructBlockIndex> _indexes = new();

    public BlockHandles Handles { get; } = new();

    /// <summary>The construct's index, built from its blocks the first time it is asked for.</summary>
    public ConstructBlockIndex For(MainConstruct construct)
    {
        if (!_indexes.TryGetValue(construct, out var index)) _indexes[construct] = index = new ConstructBlockIndex(construct, kindOf);
        return index;
    }

    public void OnStateChanged(Block block, IBlockStateChange change)
    {
        if (block.MainConstruct is not MainConstruct construct || !_indexes.TryGetValue(construct, out var index)) return;
        if (change.IsPermanentlyRemovedfromDesign)
        {
            index.Remove(block);
            Handles.Forget(block);
        }
        else if (change.IsAvailableToConstruct)
        {
            index.Add(block);
        }
    }

    /// <summary>Drops the indexes and block handles of constructs that are not <paramref name="inPlay"/>.</summary>
    public void KeepOnly(HashSet<MainConstruct> inPlay)
    {
        if (_indexes.Count == 0) return;
        var gone = new List<MainConstruct>();
        foreach (var construct in _indexes.Keys)
        {
            if (!inPlay.Contains(construct)) gone.Add(construct);
        }
        foreach (var construct in gone)
        {
            foreach (var block in _indexes[construct].Blocks) Handles.Forget(block);
            _indexes.Remove(construct);
        }
    }
}
