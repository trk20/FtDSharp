using System.Collections.Immutable;
using System.Reflection;

namespace FtDSharp.CodeGen.SchemaBuilding;

/// <summary>Model read by the emitters.</summary>
internal sealed record Schema(
    ImmutableArray<SdkBlockClass> Types,
    ImmutableArray<SharedClass> SharedClasses,
    ImmutableArray<EnumType> Enums,
    ImmutableDictionary<string, ushort> Ids,
    ImmutableDictionary<string, ushort> ActionIds,
    ImmutableDictionary<string, string> EnumSummaries,
    string Hash)
{
    public IEnumerable<GameMember> Members => Types.SelectMany(t => t.Members);

    public IEnumerable<GameAction> Actions => Types.SelectMany(t => t.Actions);
}

/// <summary>
/// SDK class for one game type, or for a collapsed family of them. <see cref="Game"/> is the type that the game side
/// tests blocks against.
/// </summary>
internal sealed record SdkBlockClass(
    string Name,
    Type Game,
    string? BaseName,
    bool IsAbstract,
    bool IsSealed,
    DocComment? Doc,
    ImmutableArray<GameMember> Members,
    ImmutableArray<GameAction> Actions,
    ImmutableArray<LayoutNode> Layout);

/// <summary>
/// Game value exposed to scripts. <see cref="Key"/> comes from the game path so it doesn't change when the SDK layout
/// changes. <see cref="Owner"/> is the owning SDK type.
/// </summary>
internal sealed record GameMember(string Key, string Owner, MemberType Value, GamePath Path, bool Settable, DocComment Doc);

/// <summary>Event trigger that scripts call as a method. <see cref="Key"/> and <see cref="Owner"/> work as on <see cref="GameMember"/>.</summary>
internal sealed record GameAction(string Key, string Owner, GamePath Path, DocComment Doc);

/// <summary>Route from a block type to a value: an optional package property, then the member.</summary>
internal sealed record GamePath(Type BlockType, PropertyInfo? Package, PropertyInfo Member, bool ThroughVar)
{
    /// <summary>True when the package is missing a public getter, so the game side reaches it through a constructed accessor.</summary>
    public bool IsPackagePrivate => Package is not null && Package.GetMethod is not { IsPublic: true };
}

internal sealed record DocComment(string Summary, string? Remarks = null);

/// <summary>Node in an SDK class's layout: a property, method, shared class or nested class.</summary>
internal abstract record LayoutNode(string Name);

internal sealed record PropertyNode(string Name, GameMember Member) : LayoutNode(Name);

/// <summary>Method that calls an action.</summary>
internal sealed record MethodNode(string Name, GameAction Action) : LayoutNode(Name);

/// <summary>
/// Property that holds a shared class. <see cref="Keys"/> are the keys of this place's members, in the shared class's
/// member order.
/// </summary>
internal sealed record SharedClassNode(string Name, SharedClass Class, ImmutableArray<GameMember> Keys) : LayoutNode(Name);

internal sealed record SharedClassListNode(string Name, SharedClass Class, ImmutableArray<ImmutableArray<GameMember>> Items) : LayoutNode(Name);

/// <summary>
/// Property that holds a class of its own like a <c>PropulsionResponse</c>. When a derived type adds
/// members to its base's nested class, it gets a class that derives from the base's, and <see cref="BaseClassName"/>
/// names that base.
/// </summary>
internal sealed record NestedClassNode(string Name, string ClassName, string? BaseClassName, string Summary, ImmutableArray<LayoutNode> Children) : LayoutNode(Name);

/// <summary>SDK class reused everywhere that a package of this shape appears. Each place has its own keys.</summary>
internal sealed record SharedClass(string Name, string Summary, ImmutableArray<SharedClassMember> Members);

internal sealed record SharedClassMember(string Name, MemberType Value, bool Settable, DocComment Doc);

/// <summary>
/// SDK mirror of a game enum, or of a class with a closed set of instances (<see cref="IsEnumLikeClass"/>). For such a
/// class, each value is the index of one of its static fields.
/// </summary>
internal sealed record EnumType(Type Game, string Name, string Underlying, bool IsFlags, bool IsEnumLikeClass, ImmutableArray<EnumValueMember> Values);

/// <summary>
/// Enum value. <see cref="GameName"/> differs from <see cref="Name"/> when a field of an enum-like class has been
/// renamed.
/// </summary>
internal sealed record EnumValueMember(string Name, string GameName, string Value);
