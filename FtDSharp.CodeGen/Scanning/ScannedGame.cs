using System.Collections.Immutable;
using System.Reflection;

namespace FtDSharp.CodeGen.Scanning;

/// <summary>Raw scan of game types and item files, before any overrides are applied.</summary>
internal sealed record ScannedGame(ImmutableArray<ScannedType> Types, ImmutableDictionary<Type, string> Stores, ImmutableArray<ScannedItem> Items)
{
    public ScannedType? Find(Type type) => Types.FirstOrDefault(t => t.Type == type);
}

/// <summary>
/// Block type (or an ancestor of one), with the members that it declares explicitly. <see cref="Unmarked"/> holds its other
/// public properties, which an override can expose. <see cref="Flags"/> holds the <c>bool</c> properties that it
/// declares or overrides with a constant getter, like <c>SupportFlame =&gt; true</c>.
/// </summary>
internal sealed record ScannedType(
    Type Type,
    ImmutableArray<ScannedReadable> Readables,
    ImmutableArray<ScannedPackage> Packages,
    ImmutableArray<PropertyInfo> Unmarked,
    ImmutableDictionary<string, bool> Flags);

/// <summary>Property marked with <c>[Readable]</c>: runtime state, read-only.</summary>
internal sealed record ScannedReadable(PropertyInfo Property, UiLabels UiLabels);

internal sealed record ScannedPackage(PropertyInfo Property, bool IsPublic, ImmutableArray<ScannedVar> Vars);

/// <summary>
/// Variable in a settings package. <see cref="ValueType"/> is the <c>Us</c> type of a <c>Var</c>, or uses the property's
/// type if it's not a <c>Var</c>.
/// </summary>
internal sealed record ScannedVar(PropertyInfo Property, Type ValueType, bool IsVar, bool Settable, UiLabels UiLabels, SliderRange? Range);

/// <summary>Name and description from a member's slider label and tooltip.</summary>
internal sealed record UiLabels(string? Name, string? Description);

/// <summary>Slider limits. Missing bounds indicate no limit. </summary>
internal sealed record SliderRange(double? Min, double? Max);

/// <summary>
/// Item from the game's item files. <see cref="Shown"/> items are in the build menu. A shown item can reach other items
/// through <see cref="ActiveBlock"/> (a turret's sub-construct item places its turret block), and a variant is reached
/// through its <see cref="VariantOf"/>.
/// </summary>
internal sealed record ScannedItem(string Guid, string ClassName, string DisplayName, string Description, bool Shown, string? ActiveBlock = null, string? VariantOf = null);
