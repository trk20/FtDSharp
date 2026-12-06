using System;
using System.Collections.Generic;
using System.Reflection;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Registry of each block type's kind, and of each member's reader and writer.
/// Filled by the generated <see cref="GeneratedBlockAccess"/>.
/// </summary>
internal sealed class BlockAccessRegistry
{
    private readonly Dictionary<Type, EntityKind> _kinds = [];
    private readonly Dictionary<Type, EntityKind> _kindsOfBlockTypes = [];
    private readonly Dictionary<ushort, MemberAccess> _members = [];
    private readonly List<string> _privateGetterFailures = [];

    public int KindCount => _kinds.Count;

    public int MemberCount => _members.Count;

    /// <summary>Private properties whose getters could not be built, each with the reason.</summary>
    public IReadOnlyList<string> PrivateGetterFailures => _privateGetterFailures;

    public void Kind<TBlock>(EntityKind kind) where TBlock : Block => _kinds.Add(typeof(TBlock), kind);

    public void Member<TBlock, T>(MemberKey<T> key, Func<TBlock, T> read, Action<TBlock, T>? write = null)
        where TBlock : Block =>
        _members.Add(key.Id, new MemberAccess<TBlock, T>(key, read, write));

    /// <summary>
    /// Builds a getter for a property that the game doesn't make public. 
    /// A game update could rename or remove it so a failure gets recorded in <see cref="PrivateGetterFailures"/> and the members behind it are left out.
    /// </summary>
    public bool TryPrivateGetter<TOwner, TValue>(string property, out Func<TOwner, TValue> getter)
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo? method = typeof(TOwner).GetProperty(property, Instance)?.GetGetMethod(nonPublic: true);
        if (method is null || method.ReturnType != typeof(TValue))
        {
            _privateGetterFailures.Add(method is null
                ? $"{typeof(TOwner).Name}.{property}: no such property with a getter"
                : $"{typeof(TOwner).Name}.{property}: returns {method.ReturnType.Name}, not {typeof(TValue).Name}");
            getter = null!;
            return false;
        }
        getter = (Func<TOwner, TValue>)Delegate.CreateDelegate(typeof(Func<TOwner, TValue>), method);
        return true;
    }

    /// <summary>Kind of the nearest registered type of the block, or <see cref="EntityKind.Block"/>.</summary>
    public EntityKind KindOf(Block block)
    {
        var blockType = block.GetType();
        if (_kindsOfBlockTypes.TryGetValue(blockType, out var known)) return known;
        var kind = EntityKind.Block;
        for (var type = blockType; type is not null; type = type.BaseType)
        {
            if (_kinds.TryGetValue(type, out kind)) break;
            kind = EntityKind.Block;
        }
        _kindsOfBlockTypes[blockType] = kind;
        return kind;
    }

    public MemberAccess? Access(ushort id) => _members.TryGetValue(id, out var access) ? access : null;
}

/// <summary>Reader and writer of a member on the game's blocks.</summary>
internal abstract class MemberAccess
{
    public abstract MemberKey Key { get; }

    /// <summary>Starts a column of this member's values, filled one block at a time.</summary>
    public abstract MemberColumnBuilder StartColumn();

    /// <summary>
    /// Writes a column of values from the worker to living blocks. 
    /// Handles that no longer resolve to a living block are skipped since the block can die between the snapshot message and its reply.
    /// </summary>
    public abstract void Apply(MemberColumn column, Func<EntityHandle, Block?> resolve);
}

internal abstract class MemberColumnBuilder
{
    /// <summary>Adds the block's value when the block is of the member's type.</summary>
    public abstract void Add(Block block, EntityHandle handle);

    /// <summary>The values added, or null when there are none.</summary>
    public abstract MemberColumn? Build();
}

internal sealed class MemberAccess<TBlock, T>(MemberKey<T> key, Func<TBlock, T> read, Action<TBlock, T>? write) : MemberAccess
    where TBlock : Block
{
    public override MemberKey Key => key;

    public override MemberColumnBuilder StartColumn() => new Builder(key, read);

    public override void Apply(MemberColumn column, Func<EntityHandle, Block?> resolve)
    {
        // Columns are decoded by their key's id, and this access is registered under the same id.
        if (column is not MemberColumn<T> typed)
            throw new InvalidOperationException($"Column for {key} holds {column.GetType().Name}, not {typeof(T).Name}.");
        if (write is null) throw new InvalidOperationException($"The worker wrote {key}, which is read-only.");
        for (int i = 0; i < typed.Handles.Count; i++)
        {
            if (resolve(typed.Handles[i]) is TBlock { IsAlive: true } block) write(block, typed.Values[i]);
        }
    }

    private sealed class Builder(MemberKey<T> key, Func<TBlock, T> read) : MemberColumnBuilder
    {
        private readonly List<EntityHandle> _handles = new();
        private readonly List<T> _values = new();

        public override void Add(Block block, EntityHandle handle)
        {
            if (block is not TBlock typed) return;
            _handles.Add(handle);
            _values.Add(read(typed));
        }

        public override MemberColumn? Build() =>
            _handles.Count == 0 ? null : new MemberColumn<T>(key, _handles.ToArray(), _values.ToArray());
    }
}
