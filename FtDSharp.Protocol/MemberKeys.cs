namespace FtDSharp.Protocol;

/// <summary>
/// Key of a member that holds a <typeparamref name="T"/>, so that the SDK and the game side can agree on its type. Keys for
/// game members are generated. Keys for hand-written members are declared manually with ids below the generated range.
/// </summary>
public sealed class Member<T>(ushort id, EntityKind owner) where T : unmanaged
{
    public ushort Id => id;

    /// <summary>Kind of block that holds the member, along with the kinds derived from it.</summary>
    public EntityKind Owner => owner;

    public override string ToString() => $"member {id} of {owner}";
}

public sealed class TextMember(ushort id, EntityKind owner)
{
    public ushort Id => id;

    /// <inheritdoc cref="Member{T}.Owner"/>
    public EntityKind Owner => owner;

    public override string ToString() => $"text member {id} of {owner}";
}
