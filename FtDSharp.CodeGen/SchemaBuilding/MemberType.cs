namespace FtDSharp.CodeGen.SchemaBuilding;

/// <summary>
/// Value type of a member on each side and the C# expressions that convert it.
/// Emitters call these instead of branching on the value types.
/// </summary>
internal abstract record MemberType
{
    public virtual string KeyType => $"Member<{ProtocolType}>";

    public abstract string ProtocolType { get; }

    public abstract string SdkType { get; }

    public virtual string ToSdk(string protocol) => protocol;

    public virtual string ToProtocol(string sdk) => sdk;

    public virtual string FromGame(string game) => game;

    public virtual string ToGame(string protocol) => protocol;
}

internal sealed record PrimitiveMemberType(string Keyword) : MemberType
{
    public override string ProtocolType => Keyword;
    public override string SdkType => Keyword;
}

/// <summary>Unity vector or quaternion turned into its <c>System.Numerics</c> counterpart.</summary>
internal sealed record NumericsMemberType(string Name) : MemberType
{
    public override string ProtocolType => $"System.Numerics.{Name}";
    public override string SdkType => $"System.Numerics.{Name}";
    public override string FromGame(string game) => $"UnityValues.ToNumerics({game})";
    public override string ToGame(string protocol) => $"UnityValues.ToUnity({protocol})";
}

/// <summary>Unity colour turned into four floats in the protocol, and the SDK's <c>Color</c> in scripts.</summary>
internal sealed record ColorMemberType : MemberType
{
    public override string ProtocolType => "System.Numerics.Vector4";
    public override string SdkType => "Color";
    public override string ToSdk(string protocol) => $"Color.FromVector({protocol})";
    public override string ToProtocol(string sdk) => $"{sdk}.ToVector()";
    public override string FromGame(string game) => $"UnityValues.ToNumerics({game})";
    public override string ToGame(string protocol) => $"UnityValues.ToUnityColor({protocol})";
}

/// <summary>Game enum turned into the underlying integer in the protocol, and a generated mirror in scripts.</summary>
internal sealed record EnumMemberType(EnumType Enum) : MemberType
{
    public override string ProtocolType => Enum.Underlying;
    public override string SdkType => Enum.Name;
    public override string ToSdk(string protocol) => $"({Enum.Name}){protocol}";
    public override string ToProtocol(string sdk) => $"({Enum.Underlying}){sdk}";
    public override string FromGame(string game) => $"({Enum.Underlying}){game}";
    public override string ToGame(string protocol) => $"({TypeNames.Global(Enum.Game)}){protocol}";
}

/// <summary>Event trigger turned into a counter. Writing a non-zero value to it makes the game fire the event.</summary>
internal sealed record TriggerMemberType : MemberType
{
    public override string ProtocolType => "uint";
    public override string SdkType => "void";
}

/// <summary>Text turned into a string, carried in the snapshot's string table.</summary>
internal sealed record TextMemberType : MemberType
{
    public override string KeyType => "TextMember";
    public override string ProtocolType => "string";
    public override string SdkType => "string";
}

/// <summary>Instance from a closed set turned into the index of its static field.</summary>
internal sealed record EnumLikeClassMemberType(EnumType Set) : MemberType
{
    public override string ProtocolType => "int";
    public override string SdkType => Set.Name;
    public override string ToSdk(string protocol) => $"({Set.Name}){protocol}";
    public override string ToProtocol(string sdk) => $"(int){sdk}";
    public override string FromGame(string game) => $"System.Array.IndexOf(GeneratedBlockAccess.{Set.Name}Values, {game})";
    public override string ToGame(string protocol) => $"GeneratedBlockAccess.{Set.Name}Values[{protocol}]";
}
