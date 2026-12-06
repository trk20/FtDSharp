using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace FtDSharp.Protocol;

/// <summary>Little-endian writer over a fixed buffer. Running out of room is a bug in the caller's sizing, so it throws.</summary>
public ref struct MessageWriter
{
    private readonly Span<byte> _buffer;

    public MessageWriter(Span<byte> buffer)
    {
        _buffer = buffer;
        Position = 0;
    }

    public int Position { get; private set; }
    public readonly int Remaining => _buffer.Length - Position;

    public void Int(int value) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), value);
    public void Long(long value) => BinaryPrimitives.WriteInt64LittleEndian(Take(8), value);
    public void Bool(bool value) => Take(1)[0] = value ? (byte)1 : (byte)0;
    public void Double(double value) => Long(BitConverter.DoubleToInt64Bits(value));
    public void Float(float value) => Int(BitConverter.SingleToInt32Bits(value));

    public void Vector3(System.Numerics.Vector3 value)
    {
        Float(value.X);
        Float(value.Y);
        Float(value.Z);
    }

    public void Handle<TEntity>(EntityHandle<TEntity> handle)
    {
        Int(handle.Index);
        Int(handle.Generation);
    }

    /// <summary>Writes a single value as its bytes in memory, unaligned.</summary>
    public void Value<T>(T value) where T : unmanaged => MemoryMarshal.Write(Take(ElementSize<T>.Bytes), ref value);

    public void String(string value)
    {
        int length = Encoding.UTF8.GetByteCount(value);
        Int(length);
        Encoding.UTF8.GetBytes(value.AsSpan(), Take(length));
    }

    public void Bytes(ReadOnlySpan<byte> value)
    {
        Int(value.Length);
        value.CopyTo(Take(value.Length));
    }

    /// <summary>Writes a count and the records, aligned to 8 bytes so the reader can view them in place.</summary>
    public void Records<T>(ReadOnlySpan<T> records) where T : unmanaged
    {
        Int(records.Length);
        Take(Padding(Position));
        var bytes = MemoryMarshal.AsBytes(records);
        bytes.CopyTo(Take(bytes.Length));
    }

    internal static int Padding(int position) => (8 - position % 8) % 8;

    private Span<byte> Take(int count)
    {
        if (count > Remaining)
            throw new InvalidOperationException($"Message region full: needed {count} bytes, {Remaining} left.");
        var span = _buffer.Slice(Position, count);
        Position += count;
        return span;
    }
}

/// <summary>
/// Size of <typeparamref name="T"/> as an array element. 
/// <c>Marshal.SizeOf</c> gives the size when marshalled instead, which differs for <c>bool</c> (4 instead of 1).
/// </summary>
internal static class ElementSize<T> where T : unmanaged
{
    public static readonly int Bytes = Measure();

    private static int Measure()
    {
        Span<T> one = stackalloc T[1];
        return MemoryMarshal.AsBytes(one).Length;
    }
}

/// <summary>Reader for data written by <see cref="MessageWriter"/>.</summary>
public ref struct MessageReader
{
    private readonly ReadOnlySpan<byte> _buffer;
    private int _position;

    public MessageReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    public int Int() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
    public long Long() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));
    public bool Bool() => Take(1)[0] != 0;
    public double Double() => BitConverter.Int64BitsToDouble(Long());
    public float Float() => BitConverter.Int32BitsToSingle(Int());
    public System.Numerics.Vector3 Vector3() => new(Float(), Float(), Float());
    public EntityHandle<TEntity> Handle<TEntity>() => new(Int(), Int());
    public T Value<T>() where T : unmanaged => MemoryMarshal.Read<T>(Take(ElementSize<T>.Bytes));
    public string String() => Encoding.UTF8.GetString(Take(Int()));
    public byte[] Bytes() => Take(Int()).ToArray();

    public T[] Records<T>() where T : unmanaged
    {
        int count = Int();
        Take(MessageWriter.Padding(_position));
        return MemoryMarshal.Cast<byte, T>(Take(count * ElementSize<T>.Bytes)).ToArray();
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        var span = _buffer.Slice(_position, count);
        _position += count;
        return span;
    }
}
