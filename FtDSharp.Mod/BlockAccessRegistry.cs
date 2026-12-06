using System;
using System.Collections.Generic;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Registry of each block type's kind and block store, and of each member's reader and writer. 
/// Filled by the generated <see cref="GeneratedBlockAccess"/>.
/// </summary>
internal sealed class BlockAccessRegistry
{
    private readonly Dictionary<Type, EntityKind> _kinds = new();
    private readonly Dictionary<EntityKind, Func<IBlockToConstructBlockTypeStorage, IReadOnlyList<Block?>>> _stores = new();
    private readonly Dictionary<ushort, MemberAccess> _members = new();

    public int KindCount => _kinds.Count;

    public int MemberCount => _members.Count;

    public void Kind<TBlock>(EntityKind kind, Func<IBlockToConstructBlockTypeStorage, BlockStore<TBlock>>? store = null)
        where TBlock : Block
    {
        _kinds.Add(typeof(TBlock), kind);
        if (store is not null) _stores.Add(kind, storage => store(storage).Blocks);
    }

    public void Member<TBlock, T>(Member<T> key, Func<TBlock, T> read, Action<TBlock, T>? write = null)
        where TBlock : Block
        where T : unmanaged =>
        _members.Add(key.Id, new MemberAccess<TBlock, T>(read, write));

    public void Member<TBlock>(TextMember key, Func<TBlock, string> read, Action<TBlock, string>? write = null)
        where TBlock : Block =>
        _members.Add(key.Id, new MemberAccess<TBlock, string>(read, write));

    public EntityKind KindOf(Block block)
    {
        for (var type = block.GetType(); type is not null; type = type.BaseType)
        {
            if (_kinds.TryGetValue(type, out var kind)) return kind;
        }
        return EntityKind.Block;
    }

    private abstract class MemberAccess
    {
        public abstract bool Settable { get; }
    }

    private sealed class MemberAccess<TBlock, T>(Func<TBlock, T> read, Action<TBlock, T>? write) : MemberAccess
        where TBlock : Block
    {
        public Func<TBlock, T> Read => read;

        public Action<TBlock, T>? Write => write;

        public override bool Settable => write is not null;
    }
}
