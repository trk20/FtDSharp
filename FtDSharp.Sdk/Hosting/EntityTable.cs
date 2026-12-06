using FtDSharp.Protocol;

namespace FtDSharp.Hosting;

/// <summary>
/// Entities of a specific kind as snapshots list them: the last record of each, which of them are alive, and the SDK object of each.
/// An entity missing from a snapshot keeps its last record, so its object reads frozen values instead of throwing.
/// Each entity gets a single object, so scripts can compare them by reference.
/// </summary>
internal sealed class EntityTable<TEntity, TRecord, TObject>(Func<TRecord, TObject> create)
    where TRecord : IEntityRecord<TEntity>
    where TObject : class
{
    private readonly Dictionary<EntityHandle<TEntity>, TRecord> _records = [];
    private readonly HashSet<EntityHandle<TEntity>> _living = [];
    private readonly Dictionary<EntityHandle<TEntity>, TObject> _objects = [];

    /// <summary>Takes the records of a snapshot, in which every living entity of the kind is listed.</summary>
    public void Apply(IReadOnlyList<TRecord> records)
    {
        _living.Clear();
        foreach (var record in records)
        {
            _records[record.Handle] = record;
            _living.Add(record.Handle);
        }
    }

    public bool IsAlive(EntityHandle<TEntity> handle) => _living.Contains(handle);

    /// <summary>Last record of an entity that a snapshot has listed.</summary>
    public TRecord Record(EntityHandle<TEntity> handle) =>
        _records.TryGetValue(handle, out var record) ? record : throw new ArgumentException($"No snapshot has listed {handle}.", nameof(handle));

    /// <summary>Object for an entity that a snapshot has listed if it exists.</summary>
    public TObject? Get(EntityHandle<TEntity> handle)
    {
        if (_objects.TryGetValue(handle, out var existing)) return existing;
        if (!_records.TryGetValue(handle, out var record)) return null;
        return _objects[handle] = create(record);
    }

    /// <summary>Object for an entity that a snapshot has listed.</summary>
    public TObject this[EntityHandle<TEntity> handle] =>
        Get(handle) ?? throw new ArgumentException($"No snapshot has listed {handle}.", nameof(handle));
}
