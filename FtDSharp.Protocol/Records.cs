using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace FtDSharp.Protocol;

/// <summary>Identity of an entity across ticks. The generation changes when an index is reused.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct EntityHandle : IEquatable<EntityHandle>
{
    public EntityHandle(int index, int generation)
    {
        Index = index;
        Generation = generation;
    }

    public int Index { get; }
    public int Generation { get; }

    public bool Equals(EntityHandle other) => Index == other.Index && Generation == other.Generation;
    public override bool Equals(object? obj) => obj is EntityHandle other && Equals(other);
    public override int GetHashCode() => (Index * 397) ^ Generation;
    public override string ToString() => $"#{Index}.{Generation}";
    public static bool operator ==(EntityHandle left, EntityHandle right) => left.Equals(right);
    public static bool operator !=(EntityHandle left, EntityHandle right) => !left.Equals(right);
}

/// <summary>Snapshot record for an in-play construct, written by the game every tick.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct ConstructRecord
{
    public ConstructRecord(EntityHandle handle, EntityHandle force, Vector3 position, Vector3 velocity, Quaternion rotation)
    {
        Handle = handle;
        Force = force;
        Position = position;
        Velocity = velocity;
        Rotation = rotation;
    }

    public EntityHandle Handle { get; }
    public EntityHandle Force { get; }
    public Vector3 Position { get; }
    public Vector3 Velocity { get; }
    public Quaternion Rotation { get; }
}

/// <summary>Snapshot record for a living block of a construct whose project reads that kind of blocks.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct BlockRecord
{
    public BlockRecord(EntityHandle handle, EntityHandle construct, EntityKind kind)
    {
        Handle = handle;
        Construct = construct;
        Kind = kind;
    }

    public EntityHandle Handle { get; }
    public EntityHandle Construct { get; }
    public EntityKind Kind { get; }
}

/// <summary>
/// Snapshot record for a force. 
/// <see cref="Construct"/> is default while it is out of play.
/// </summary>
public readonly struct ForceRecord
{
    public ForceRecord(EntityHandle handle, EntityHandle construct, string name, Vector3 position)
    {
        Handle = handle;
        Construct = construct;
        Name = name;
        Position = position;
    }

    public EntityHandle Handle { get; }
    public EntityHandle Construct { get; }
    public string Name { get; }
    public Vector3 Position { get; }

    internal void Write(ref MessageWriter writer)
    {
        writer.Handle(Handle);
        writer.Handle(Construct);
        writer.String(Name);
        writer.Vector3(Position);
    }

    internal static ForceRecord Read(ref MessageReader reader) => new(reader.Handle(), reader.Handle(), reader.String(), reader.Vector3());
}
