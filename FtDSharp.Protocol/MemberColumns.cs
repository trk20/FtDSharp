using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace FtDSharp.Protocol;

/// <summary>Values of a member for several blocks, with one value per handle and in the same order.</summary>
public abstract class MemberColumn
{
    private protected MemberColumn() { }

    public abstract MemberKey Key { get; }

    public abstract IReadOnlyList<EntityHandle<BlockEntity>> Handles { get; }

    internal abstract void Write(ref MessageWriter writer);

    internal abstract void CopyInto(MemberTable table);

    internal static void WriteAll(ref MessageWriter writer, IReadOnlyList<MemberColumn> columns)
    {
        writer.Int(columns.Count);
        foreach (var column in columns) column.Write(ref writer);
    }

    internal static MemberColumn[] ReadAll(ref MessageReader reader)
    {
        var columns = new MemberColumn[reader.Int()];
        for (int i = 0; i < columns.Length; i++)
        {
            ushort id = (ushort)reader.Int();
            columns[i] = Members.ById(id).ReadColumn(ref reader);
        }
        return columns;
    }
}

public sealed class MemberColumn<T> : MemberColumn
{
    private readonly EntityHandle<BlockEntity>[] _handles;
    private readonly T[] _values;

    public MemberColumn(MemberKey<T> key, EntityHandle<BlockEntity>[] handles, T[] values)
    {
        if (handles.Length != values.Length)
            throw new ArgumentException($"{key} has {handles.Length} handles but {values.Length} values.", nameof(values));
        TypedKey = key;
        _handles = handles;
        _values = values;
    }

    public MemberKey<T> TypedKey { get; }

    public override MemberKey Key => TypedKey;

    public override IReadOnlyList<EntityHandle<BlockEntity>> Handles => _handles;

    public IReadOnlyList<T> Values => _values;

    internal override void Write(ref MessageWriter writer)
    {
        writer.Int(TypedKey.Id);
        writer.Records<EntityHandle<BlockEntity>>(_handles);
        TypedKey.WriteValues(ref writer, _values);
    }

    internal override void CopyInto(MemberTable table)
    {
        for (int i = 0; i < _handles.Length; i++) table.Set(_handles[i], TypedKey, _values[i]);
    }
}

/// <summary>
/// Values of members by block with a dictionary per member. 
/// A dictionary's value type comes from its key, and there's exactly one key per id, so the cast in <see cref="Values{T}"/> can't fail.
/// </summary>
public sealed class MemberTable
{
    private readonly Dictionary<ushort, StoredValues> _members = new();

    public bool TryGet<T>(EntityHandle<BlockEntity> entity, MemberKey<T> key, out T value)
    {
        if (_members.TryGetValue(key.Id, out var stored) && ((StoredValues<T>)stored).TryGetValue(entity, out var found))
        {
            value = found;
            return true;
        }
        value = key.Default;
        return false;
    }

    /// <summary>Value of the member or its key's default.</summary>
    public T Get<T>(EntityHandle<BlockEntity> entity, MemberKey<T> key) => TryGet(entity, key, out var value) ? value : key.Default;

    public void Set<T>(EntityHandle<BlockEntity> entity, MemberKey<T> key, T value) => Values(key)[entity] = value;

    public void Apply(MemberColumn column) => column.CopyInto(this);

    /// <summary>Every member's values as columns in no particular order.</summary>
    public MemberColumn[] ToColumns() => ToColumns(_ => true);

    /// <summary>Every member's values for the entities that <paramref name="include"/> accepts, as columns.</summary>
    public MemberColumn[] ToColumns(Func<EntityHandle<BlockEntity>, bool> include)
    {
        var columns = new List<MemberColumn>(_members.Count);
        foreach (var stored in _members.Values)
        {
            if (stored.ToColumn(include) is { } column) columns.Add(column);
        }
        return [.. columns];
    }

    public void Clear() => _members.Clear();

    private StoredValues<T> Values<T>(MemberKey<T> key)
    {
        if (!_members.TryGetValue(key.Id, out var stored)) _members[key.Id] = stored = new StoredValues<T>(key);
        return (StoredValues<T>)stored;
    }

    private abstract class StoredValues
    {
        /// <summary>Values of the accepted entities when present.</summary>
        public abstract MemberColumn? ToColumn(Func<EntityHandle<BlockEntity>, bool> include);
    }

    private sealed class StoredValues<T>(MemberKey<T> key) : StoredValues
    {
        private readonly Dictionary<EntityHandle<BlockEntity>, T> _values = new();

        public bool TryGetValue(EntityHandle<BlockEntity> entity, [MaybeNullWhen(false)] out T value) => _values.TryGetValue(entity, out value);

        public T this[EntityHandle<BlockEntity> entity] { set => _values[entity] = value; }

        public override MemberColumn? ToColumn(Func<EntityHandle<BlockEntity>, bool> include)
        {
            var handles = new List<EntityHandle<BlockEntity>>(_values.Count);
            var values = new List<T>(_values.Count);
            foreach (var pair in _values)
            {
                if (!include(pair.Key)) continue;
                handles.Add(pair.Key);
                values.Add(pair.Value);
            }
            return handles.Count == 0 ? null : new MemberColumn<T>(key, handles.ToArray(), values.ToArray());
        }
    }
}
