using System;

namespace FtDSharp.Protocol;

/// <summary>
/// Key of a game member, generated for game members.
/// Keys for hand-written members are declared manually with ids below the generated range.
/// </summary>
public abstract class MemberKey
{
    private protected MemberKey(ushort id, EntityKind owner)
    {
        Id = id;
        Owner = owner;
    }

    public ushort Id { get; }

    /// <summary>Kind of block that holds the member, along with the kinds derived from it.</summary>
    public EntityKind Owner { get; }

    internal abstract MemberColumn ReadColumn(ref MessageReader reader);
}

/// <summary>Key of a member that holds a <typeparamref name="T"/>, so that the SDK and the game side agree on its type.</summary>
public abstract class MemberKey<T> : MemberKey
{
    private protected MemberKey(ushort id, EntityKind owner) : base(id, owner) { }

    /// <summary>Value read before the game has sent one.</summary>
    public abstract T Default { get; }

    internal abstract void WriteValues(ref MessageWriter writer, T[] values);

    internal abstract T[] ReadValues(ref MessageReader reader, int count);

    internal sealed override MemberColumn ReadColumn(ref MessageReader reader)
    {
        var handles = reader.Records<EntityHandle<BlockEntity>>();
        return new MemberColumn<T>(this, handles, ReadValues(ref reader, handles.Length));
    }
}

public sealed class Member<T>(ushort id, EntityKind owner) : MemberKey<T>(id, owner) where T : unmanaged
{
    public override T Default => default;

    internal override void WriteValues(ref MessageWriter writer, T[] values) => writer.Records<T>(values);

    internal override T[] ReadValues(ref MessageReader reader, int count)
    {
        var values = reader.Records<T>();
        if (values.Length != count)
            throw new InvalidOperationException($"{this} has {count} handles but {values.Length} values.");
        return values;
    }

    public override string ToString() => $"member {Id} of {Owner}";
}

public sealed class TextMember(ushort id, EntityKind owner) : MemberKey<string>(id, owner)
{
    public override string Default => "";

    internal override void WriteValues(ref MessageWriter writer, string[] values)
    {
        foreach (var value in values) writer.String(value);
    }

    internal override string[] ReadValues(ref MessageReader reader, int count)
    {
        var values = new string[count];
        for (int i = 0; i < count; i++) values[i] = reader.String();
        return values;
    }

    public override string ToString() => $"text member {Id} of {Owner}";
}
