using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace FtDSharp.Protocol;

/// <summary>Marker for handles to constructs. Never instantiated.</summary>
public abstract class ConstructEntity
{
    private ConstructEntity() { }
}

/// <summary>Marker for handles to forces. Never instantiated.</summary>
public abstract class ForceEntity
{
    private ForceEntity() { }
}

/// <summary>Marker for handles to blocks. Never instantiated.</summary>
public abstract class BlockEntity
{
    private BlockEntity() { }
}

/// <summary>
/// Identity of an entity across ticks.
/// <typeparamref name="TEntity"/> is a marker type such as <see cref="ForceEntity"/>, so a handle to one kind of entity can't be passed where another kind is expected.
/// The default handle refers to no entity. The generation changes when an index is reused.
/// </summary>
// The marker can't be the entity's record: a record that holds a handle to its own type fails to load on .NET.
[StructLayout(LayoutKind.Sequential)]
public readonly struct EntityHandle<TEntity> : IEquatable<EntityHandle<TEntity>>
{
    public EntityHandle(int index, int generation)
    {
        Index = index;
        Generation = generation;
    }

    public int Index { get; }
    public int Generation { get; }

    public bool Equals(EntityHandle<TEntity> other) => Index == other.Index && Generation == other.Generation;
    public override bool Equals(object? obj) => obj is EntityHandle<TEntity> other && Equals(other);
    public override int GetHashCode() => (Index * 397) ^ Generation;
    public override string ToString() => $"#{Index}.{Generation}";
    public static bool operator ==(EntityHandle<TEntity> left, EntityHandle<TEntity> right) => left.Equals(right);
    public static bool operator !=(EntityHandle<TEntity> left, EntityHandle<TEntity> right) => !left.Equals(right);
}

/// <summary>Snapshot record of an entity, which the worker keeps under its handle.</summary>
public interface IEntityRecord<TEntity>
{
    EntityHandle<TEntity> Handle { get; }
}

/// <summary>Snapshot record for an in-play construct, written by the game every tick.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct ConstructRecord : IEntityRecord<ConstructEntity>
{
    public ConstructRecord(EntityHandle<ConstructEntity> handle, EntityHandle<ForceEntity> force, Vector3 position, Vector3 velocity, Quaternion rotation)
    {
        Handle = handle;
        Force = force;
        Position = position;
        Velocity = velocity;
        Rotation = rotation;
    }

    public EntityHandle<ConstructEntity> Handle { get; }
    public EntityHandle<ForceEntity> Force { get; }
    public Vector3 Position { get; }
    public Vector3 Velocity { get; }
    public Quaternion Rotation { get; }
}

/// <summary>Snapshot record for a living block of a construct whose project reads that kind of blocks.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct BlockRecord : IEntityRecord<BlockEntity>
{
    public BlockRecord(EntityHandle<BlockEntity> handle, EntityHandle<ConstructEntity> construct, EntityKind kind)
    {
        Handle = handle;
        Construct = construct;
        Kind = kind;
    }

    public EntityHandle<BlockEntity> Handle { get; }
    public EntityHandle<ConstructEntity> Construct { get; }
    public EntityKind Kind { get; }
}

/// <summary>
/// Snapshot record for a force.
/// <see cref="Construct"/> is default while it is out of play.
/// </summary>
public readonly struct ForceRecord : IEntityRecord<ForceEntity>
{
    public ForceRecord(EntityHandle<ForceEntity> handle, EntityHandle<ConstructEntity> construct, string name, Vector3 position)
    {
        Handle = handle;
        Construct = construct;
        Name = name;
        Position = position;
    }

    public EntityHandle<ForceEntity> Handle { get; }
    public EntityHandle<ConstructEntity> Construct { get; }
    public string Name { get; }
    public Vector3 Position { get; }

    internal void Write(ref MessageWriter writer)
    {
        writer.Handle(Handle);
        writer.Handle(Construct);
        writer.String(Name);
        writer.Vector3(Position);
    }

    internal static ForceRecord Read(ref MessageReader reader) =>
        new(reader.Handle<ForceEntity>(), reader.Handle<ConstructEntity>(), reader.String(), reader.Vector3());
}
