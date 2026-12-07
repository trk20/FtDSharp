using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using BrilliantSkies.DataManagement.Vars;
using FtDSharp.CodeGen.Overrides;
using FtDSharp.CodeGen.Scanning;

namespace FtDSharp.CodeGen.SchemaBuilding;

internal sealed record GenerationReport(ImmutableArray<GenerationError> Errors, ImmutableArray<OmittedMember> OmittedMembers, ImmutableArray<string> Notes)
{
    public bool HasErrors => Errors.Length > 0;
}

/// <summary>
/// Error in the scanned game or in the overrides. <see cref="Where"/> is the override that the error is about.
/// </summary>
internal sealed record GenerationError(string Text, SourceLocation? Where = null)
{
    public override string ToString() => Where is { } where ? $"{where}: {Text}" : Text;
}

/// <summary>Game member left out of the SDK, and why.</summary>
internal sealed record OmittedMember(string Type, string Member, string Reason);

/// <summary>Builds the schema from scanned game and overrides. All generation rules live here.</summary>
internal static class SchemaBuilder
{
    /// <summary>Ids below this are for hand-written members and actions.</summary>
    public const ushort FirstGeneratedId = 1000;

    public static (Schema Schema, GenerationReport Report) Build(ScannedGame scanned, MappingOverrides overrides) =>
        new SchemaBuildState(scanned, overrides).Run();
}

/// <summary>
/// <summary>
/// Generated type whose members are not resolved yet. <see cref="Sources"/> holds its own scanned type, the scanned
/// types of its generic ancestors, and the packages that are pushed down to it.
/// </summary>
internal sealed record PendingSdkType(Type Game, string Name, PendingSdkType? Base, bool IsCollapsed, ImmutableArray<ScannedType> Sources);

/// <summary>State of one schema build.</summary>
internal sealed class SchemaBuildState(ScannedGame scanned, MappingOverrides overrides)
{
    /// <summary>
    /// Members of the hand-written <c>Block</c> class and of <c>object</c>. Generated members must not hide them.
    /// </summary>
    private static readonly HashSet<string> ReservedMembers = ["IsAlive", "Equals", "GetHashCode", "ToString", "GetType", "GameState", "Handle", "Read", "Write", "Invoke"];

    /// <summary>Hand-written SDK types. Generated types must not use the same names.</summary>
    private static readonly string[] ReservedTypes = ["Behaviour", "Construct", "Duration", "Routine", "Script", "Tick", "Ticks", "Color", "ReadsAttribute"];

    private readonly List<GenerationError> _errors = [];
    private readonly List<OmittedMember> _omittedMembers = [];
    private readonly List<string> _notes = [];
    private readonly List<string> _undocumented = [];
    private readonly HashSet<object> _used = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<string> _missingSummaries = [];
    private readonly HashSet<string> _merged = [];
    private readonly Dictionary<PackageOverride, List<PackageOverride>> _combinedFrom = new(ReferenceEqualityComparer.Instance);
    private readonly MemberTypeMapper _values = new(overrides.Enums, overrides.EnumLikeClasses);
    private readonly Dictionary<string, (SharedClass Class, string FirstSeen)> _sharedClasses = [];
    private readonly Dictionary<string, TypeLayout> _layouts = [];
    private Dictionary<Type, MergedTypeOverrides> _typeOverrides = [];
    private List<ScannedItem> _placed = [];
    private List<PendingSdkType> _planned = [];

    public (Schema, GenerationReport) Run()
    {
        _typeOverrides = IndexTypeOverrides();
        _placed = PlacedItems();
        var planned = Plan();
        _planned = planned;
        var appearing = ItemsByKind(planned);
        var types = planned.Select(p =>
        {
            bool isAbstract = p.Game != typeof(Block) && !p.IsCollapsed && appearing[p].Count == 0;
            bool isSealed = !isAbstract && planned.All(other => other.Base != p);
            return Build(p, isAbstract, isSealed, TypeDoc(p, appearing[p], planned, _merged));
        }).ToList();
        ReportUnusedOverrides();
        var ids = AssignIds(types.SelectMany(t => t.Members).Select(m => m.Key), "members");
        var actionIds = AssignIds(types.SelectMany(t => t.Actions).Select(a => a.Key), "actions");
        var schema = new Schema(
            [.. types],
            [.. _sharedClasses.Values.Select(g => g.Class).OrderBy(g => g.Name, StringComparer.Ordinal)],
            [.. _values.Enums],
            ids,
            actionIds,
            EnumSummaries(types),
            Hash(types, ids, actionIds));
        CheckTypeNames(schema);
        if (_undocumented.Count > 0)
            _notes.Add($"{_undocumented.Distinct().Count()} members have no text in the game, so their summary is their name: {string.Join(", ", _undocumented.Distinct())}.");
        return (schema, new GenerationReport([.. _errors], [.. _omittedMembers], [.. _notes]));
    }

    /// <summary>
    /// All the overrides written for one type, merged into one. Overrides are organised by concern, so one type can
    /// have overrides in several sections.
    /// </summary>
    internal sealed record MergedTypeOverrides(
        ImmutableArray<TypeOverride> Overrides,
        string? Name,
        bool IsSkipped,
        bool IsMerged,
        bool IsInlined,
        bool IsCollapsed,
        ImmutableDictionary<string, MemberOverride> Readables,
        ImmutableDictionary<string, PackageOverride> Packages,
        ImmutableDictionary<string, ExposeOverride> Exposed);

    private Dictionary<Type, MergedTypeOverrides> IndexTypeOverrides() =>
        overrides.Types.GroupBy(e => e.Type).ToDictionary(g => g.Key, g => Merge([.. g]));

    private MergedTypeOverrides Merge(ImmutableArray<TypeOverride> typeOverrides)
    {
        var names = typeOverrides.Where(e => e.Name is not null).ToList();
        if (names.Count > 1)
            _errors.Add(new GenerationError($"{typeOverrides[0].Type.Name} is renamed twice, to {names[0].Name} at {names[0].SourceLocation} and to {names[1].Name}.", names[1].SourceLocation));
        return new MergedTypeOverrides(
            typeOverrides,
            names.FirstOrDefault()?.Name,
            typeOverrides.Any(e => e.IsSkipped),
            typeOverrides.Any(e => e.IsMerged),
            typeOverrides.Any(e => e.IsInlined),
            typeOverrides.Any(e => e.IsCollapsed),
            Union(typeOverrides, e => e.Readables, "readable"),
            Packages(typeOverrides),
            Union(typeOverrides, e => e.Exposed, "exposed property"));
    }

    /// <summary>
    /// Package overrides keyed by package property. Overrides for the same package from several sections are combined
    /// into one.
    /// </summary>
    private ImmutableDictionary<string, PackageOverride> Packages(ImmutableArray<TypeOverride> typeOverrides) =>
        typeOverrides.SelectMany(e => e.Packages).GroupBy(p => p.Key, StringComparer.Ordinal).ToImmutableDictionary(
            g => g.Key,
            g =>
            {
                var written = g.Select(p => p.Value).ToList();
                if (written.Count == 1) return written[0];
                var combined = PackageOverride.Combine(written, (what, source) => _errors.Add(new GenerationError($"{typeOverrides[0].Type.Name}.{g.Key}: an override {what}.", source)));
                _combinedFrom[combined] = written;
                return combined;
            },
            StringComparer.Ordinal);

    private ImmutableDictionary<string, T> Union<T>(ImmutableArray<TypeOverride> typeOverrides, Func<TypeOverride, IReadOnlyDictionary<string, T>> part, string what)
    {
        var merged = ImmutableDictionary.CreateBuilder<string, T>(StringComparer.Ordinal);
        foreach (var typeOverride in typeOverrides)
        foreach (var (key, value) in part(typeOverride))
        {
            if (!merged.TryAdd(key, value)) _errors.Add(new GenerationError($"{typeOverride.Type.Name} has a second override for {what} {key}; merge them.", typeOverride.SourceLocation));
        }
        return merged.ToImmutable();
    }

    /// <summary>
    /// Items that players can place: the items in the build menu, the items that a reached item places through its
    /// active-block link, and the variants of reached items. An item reached through a link takes the name and
    /// description of the item that links to it. For example, the menu item "Ball joint (2m)" places the item "Ball
    /// joint block (2m)".
    /// </summary>
    private List<ScannedItem> PlacedItems()
    {
        var reached = scanned.Items.Where(i => i.Shown).GroupBy(i => i.Guid).ToDictionary(g => g.Key, g => g.First());
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach (var item in scanned.Items.Where(i => !reached.ContainsKey(i.Guid)))
            {
                if (!reached.Values.Any(r => r.ActiveBlock == item.Guid) && (item.VariantOf is null || !reached.ContainsKey(item.VariantOf))) continue;
                reached[item.Guid] = item;
                changed = true;
            }
        }
        return [.. reached.Values.Select(item => reached.Values.FirstOrDefault(r => r.ActiveBlock == item.Guid) is { } linking
            ? item with { DisplayName = linking.DisplayName, Description = linking.Description }
            : item)];
    }

    /// <summary>
    /// Picks the types to generate, with ancestors before their descendants. Only types that an item places, and their
    /// ancestors, are considered, because a block type that no item places can never be on a construct.
    /// </summary>
    private List<PendingSdkType> Plan()
    {
        var placed = _placed.Select(i => i.ClassName).ToHashSet(StringComparer.Ordinal);
        var needed = scanned.Types.Select(t => t.Type).Where(t => !t.IsAbstract && placed.Contains(t.Name)).SelectMany(Ancestors).ToHashSet();
        needed.Add(typeof(Block));
        var unplaced = scanned.Types.Select(t => t.Type).Where(t => !t.IsAbstract && !needed.Contains(t)).Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
        _notes.Add($"{unplaced.Count} block types that no build-menu item places are left out: {string.Join(", ", unplaced)}.");

        var planned = new Dictionary<Type, PendingSdkType>();
        var asBlock = new List<string>();
        foreach (var type in needed.OrderBy(Depth).ThenBy(t => t.FullName, StringComparer.Ordinal))
        {
            var typeOverrides = _typeOverrides.GetValueOrDefault(type);
            foreach (var written in typeOverrides?.Overrides ?? []) _used.Add(written);
            if (scanned.Find(type) is not { } scannedType) continue;
            var own = WithoutPushedDown(scannedType);

            if (typeOverrides is { IsSkipped: true })
            {
                DropAll(own, TypeNames.Simple(type), "type skipped");
                continue;
            }
            if (typeOverrides is { IsMerged: true })
            {
                if (DeclaresMembers(own)) _errors.Add(new GenerationError($"{type.Name} is merged into its base but declares members of its own.", typeOverrides.Overrides[0].SourceLocation));
                _merged.Add(type.Name);
                continue;
            }
            if (CollapsedAncestor(type) is { } root)
            {
                if (DeclaresMembers(own))
                    _errors.Add(new GenerationError($"{type.Name} is collapsed into {root.Name} but declares members of its own; skip them or stop collapsing."));
                continue;
            }
            if (type.IsGenericType) continue;
            if (typeOverrides is { IsInlined: true })
            {
                if (placed.Contains(type.Name)) _errors.Add(new GenerationError($"{type.Name} is inlined, but items place it, so its blocks would lose their members.", typeOverrides.Overrides[0].SourceLocation));
                continue;
            }

            var nearest = NearestPlanned(type, planned);
            var received = Received(type, nearest, planned).ToList();
            // Generic and inlined ancestors between this type and its nearest generated ancestor are not generated, so
            // their members move onto this type.
            var folded = Ancestors(type).Skip(1)
                .TakeWhile(t => nearest is null || t != nearest.Game)
                .Where(t => t.IsGenericType || _typeOverrides.GetValueOrDefault(t) is { IsInlined: true })
                .Select(scanned.Find)
                .OfType<ScannedType>()
                .Select(WithoutPushedDown)
                .ToList();
            bool collapsed = typeOverrides is { IsCollapsed: true };
            bool generate = type == typeof(Block)
                || collapsed
                || DeclaresMembers(own)
                || received.Count > 0
                || folded.Any(DeclaresMembers)
                || (placed.Contains(type.Name) && nearest is not null && nearest.Game != typeof(Block));
            if (!generate)
            {
                if (!type.IsAbstract) asBlock.Add(type.Name);
                continue;
            }

            planned[type] = new PendingSdkType(type, typeOverrides?.Name ?? TypeNames.Simple(type), nearest, collapsed, [own, .. folded, .. received]);
        }
        _notes.Add($"{asBlock.Count} block types declare nothing of their own and have no generated ancestor but Block, so they appear as Block: {string.Join(", ", asBlock.Order(StringComparer.Ordinal))}.");
        return [.. planned.Values];
    }

    private PushDownTo PushDownOf(Type declaring, ScannedPackage package)
    {
        if (_typeOverrides.GetValueOrDefault(declaring)?.Packages.GetValueOrDefault(package.Property.Name) is not { PushedDownTo: not PushDownTo.None } packageOverride)
            return PushDownTo.None;
        _used.Add(packageOverride);
        return packageOverride.PushedDownTo;
    }

    private ScannedType WithoutPushedDown(ScannedType scannedType) =>
        scannedType with { Packages = [.. scannedType.Packages.Where(p => PushDownOf(scannedType.Type, p) == PushDownTo.None)] };

    /// <summary>
    /// Packages that ancestors push down to this type. A package pushed to the nearest generated type reaches this type
    /// when it comes from an ancestor at or below the nearest generated ancestor. A package pushed to concrete types
    /// reaches this type when the type is concrete and no generated concrete type sits between it and the ancestor.
    /// Types further down inherit the copy from this type.
    /// </summary>
    private IEnumerable<ScannedType> Received(Type type, PendingSdkType? nearest, IReadOnlyDictionary<Type, PendingSdkType> planned)
    {
        bool pastNearest = false, pastConcrete = false;
        for (var ancestor = type.BaseType; ancestor is not null; ancestor = ancestor.BaseType)
        {
            if (scanned.Find(ancestor) is { } scannedAncestor)
            {
                var pushed = scannedAncestor.Packages.Where(p => PushDownOf(ancestor, p) switch
                {
                    PushDownTo.Nearest => !pastNearest,
                    PushDownTo.Concrete => !type.IsAbstract && !pastConcrete,
                    _ => false,
                }).ToImmutableArray();
                if (pushed.Length > 0) yield return new ScannedType(ancestor, [], pushed, [], ImmutableDictionary<string, bool>.Empty);
            }
            pastNearest |= ancestor == nearest?.Game;
            pastConcrete |= planned.ContainsKey(ancestor) && !ancestor.IsAbstract;
        }
    }

    /// <summary>
    /// Value of a constant <c>bool</c> property on the type, from the declaration or override that is nearest to the
    /// type.
    /// </summary>
    private bool? Flag(Type type, string name) =>
        Ancestors(type).Select(scanned.Find).Select(f => f?.Flags.TryGetValue(name, out var value) == true ? value : (bool?)null).FirstOrDefault(v => v is not null);

    private static bool DeclaresMembers(ScannedType scannedType) => scannedType.Readables.Length > 0 || scannedType.Packages.Any(p => p.Vars.Length > 0);

    private Type? CollapsedAncestor(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (_typeOverrides.TryGetValue(current, out var typeOverrides) && typeOverrides.IsCollapsed) return current;
        }
        return null;
    }

    private static PendingSdkType? NearestPlanned(Type type, IReadOnlyDictionary<Type, PendingSdkType> planned) =>
        Ancestors(type).Skip(1).Select(planned.GetValueOrDefault).FirstOrDefault(p => p is not null);

    private static IEnumerable<Type> Ancestors(Type type)
    {
        for (Type? current = type; current is not null; current = current.BaseType) yield return current;
    }

    private static int Depth(Type type) => Ancestors(type).Count();

    /// <summary>
    /// Items that each generated type stands for: its own items, plus the items of every type below it that is not
    /// generated or is collapsed into it.
    /// </summary>
    private Dictionary<PendingSdkType, List<ScannedItem>> ItemsByKind(List<PendingSdkType> planned)
    {
        var byGame = planned.ToDictionary(p => p.Game);
        // Items name classes by simple name. Generic types are left out, because no item names them and they can share
        // a simple name with another type.
        var classes = scanned.Types.Select(t => t.Type).Where(t => !t.IsGenericType)
            .GroupBy(t => t.Name, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var result = planned.ToDictionary(p => p, _ => new List<ScannedItem>());
        foreach (var item in _placed)
        {
            if (!classes.TryGetValue(item.ClassName, out var type)) continue;
            if (Ancestors(type).Select(byGame.GetValueOrDefault).FirstOrDefault(p => p is not null) is { } kind) result[kind].Add(item);
        }
        return result;
    }

    /// <summary>
    /// Doc for a type, from its own items, or from every item of a collapsed family. Failing that, a type with
    /// generated subclasses lists those subclasses, because the items of skipped types below it would describe
    /// something that the type is not. Otherwise the doc comes from every item that the type stands for.
    /// </summary>
    private static DocComment? TypeDoc(PendingSdkType type, List<ScannedItem> items, List<PendingSdkType> planned, HashSet<string> merged)
    {
        if (type.Game == typeof(Block)) return null;
        var own = type.IsCollapsed ? items : [.. items.Where(i => i.ClassName == type.Game.Name || merged.Contains(i.ClassName))];
        if (DocComments.ForItems(own) is { } fromItems) return fromItems;
        var derived = planned.Where(p => p.Base == type).Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
        return derived.Count > 0 ? DocComments.BaseOf(derived) : DocComments.ForItems(items);
    }

    private SdkBlockClass Build(PendingSdkType type, bool isAbstract, bool isSealed, DocComment? doc)
    {
        var layout = new LayoutBuilder(type, type.Base is null ? null : _layouts[type.Base.Name], _errors);
        var ownOverrides = _typeOverrides.GetValueOrDefault(type.Game);
        // Two packages of the same type only collide when more than one of them would be flattened.
        var repeated = type.Sources.SelectMany(s => s.Packages)
            .Where(p => PlacementOf(ownOverrides, p) is FlattenPlacement)
            .GroupBy(p => p.Property.PropertyType)
            .Where(g => g.Count() > 1)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(p => p.Property.Name)));
        foreach (var (packageType, names) in repeated)
            _errors.Add(new GenerationError($"{type.Name}: package type {packageType.Name} appears more than once ({names}), so flattening would collide; give these packages a layout override."));
        foreach (var source in type.Sources)
        {
            foreach (var readable in source.Readables) AddReadable(type, ownOverrides, readable, layout);
            foreach (var package in source.Packages) AddPackage(type, ownOverrides, package, layout, repeated);
        }
        foreach (var (property, expose) in ownOverrides?.Exposed ?? ImmutableDictionary<string, ExposeOverride>.Empty)
            AddExposed(type, type.Sources[0], property, expose, layout);
        var built = layout.Build(this);
        _layouts[type.Name] = built.Info;
        foreach (var reserved in built.Nodes.Select(n => n.Name.TrimStart('@')).Where(ReservedMembers.Contains))
            _errors.Add(new GenerationError($"{type.Name}: member {reserved} would hide a member of the hand-written Block; rename it."));
        return new SdkBlockClass(type.Name, type.Game, type.Base?.Name, isAbstract, isSealed, doc, built.Members, built.Actions, built.Nodes);
    }

    private void AddReadable(PendingSdkType type, MergedTypeOverrides? owner, ScannedReadable readable, LayoutBuilder layout)
    {
        var property = readable.Property;
        var memberOverride = owner?.Readables.GetValueOrDefault(property.Name);
        if (memberOverride is not null) _used.Add(memberOverride);
        if (Excluded(type, property.Name, memberOverride)) return;
        if (!TryMap(type, property.Name, property.PropertyType, property.PropertyType, out var value)) return;
        var name = CSharpIdentifiers.Escape(memberOverride?.Name ?? WithoutReaderSuffix(property.Name));
        if (memberOverride?.ReplacedSummary is null) NoteIfUndocumented(type, name, readable.UiLabels);
        var member = new GameMember(
            $"{TypeNames.Simple(type.Game)}_{property.Name}",
            type.Name,
            value,
            new GamePath(type.Game, null, property, ThroughVar: false),
            Settable: false,
            memberOverride?.ReplacedSummary is { } replaced ? new DocComment(replaced) : DocComments.ForMember(readable.UiLabels, null, name));
        layout.AddProperty([], name, member, $"readable {property.Name}");
    }

    /// <summary>
    /// Strips the <c>Reader</c> suffix that the game gives readables (<c>AzimuthReader</c>), because the suffix adds
    /// nothing in C#.
    /// </summary>
    private static string WithoutReaderSuffix(string name) =>
        name.Length > "Reader".Length && name.EndsWith("Reader", StringComparison.Ordinal) ? name[..^"Reader".Length] : name;

    private void AddExposed(PendingSdkType type, ScannedType own, string propertyName, ExposeOverride expose, LayoutBuilder layout)
    {
        var property = own.Unmarked.FirstOrDefault(p => p.Name == propertyName);
        if (property is null)
        {
            _errors.Add(new GenerationError($"{type.Game.Name} declares no unmarked public property {propertyName} to expose.", expose.SourceLocation));
            return;
        }
        _used.Add(expose);
        if (!TryMap(type, propertyName, property.PropertyType, property.PropertyType, out var value)) return;
        var name = CSharpIdentifiers.Escape(expose.Name ?? propertyName);
        var member = new GameMember(
            $"{TypeNames.Simple(type.Game)}_{propertyName}",
            type.Name,
            value,
            new GamePath(type.Game, null, property, ThroughVar: false),
            Settable: false,
            new DocComment(expose.Summary));
        layout.AddProperty([], name, member, $"exposed {propertyName}");
    }

    private Placement PlacementOf(MergedTypeOverrides? owner, ScannedPackage package) =>
        owner?.Packages.GetValueOrDefault(package.Property.Name)?.Placement
        ?? RuleFor(package)?.Placement
        ?? new FlattenPlacement();

    private PackageTypeOverride? RuleFor(ScannedPackage package) =>
        overrides.PackageRules.FirstOrDefault(r => r.PackageType == package.Property.PropertyType);

    private void AddPackage(PendingSdkType type, MergedTypeOverrides? owner, ScannedPackage package, LayoutBuilder layout, Dictionary<Type, string> repeated)
    {
        var property = package.Property;
        var packageOverride = owner?.Packages.GetValueOrDefault(property.Name);
        if (packageOverride is not null) _used.Add(packageOverride);
        // An override on the type that declares a pushed-down package can still set the package's variables.
        var declaring = property.DeclaringType == type.Game ? null : _typeOverrides.GetValueOrDefault(property.DeclaringType!)?.Packages.GetValueOrDefault(property.Name);
        var rule = RuleFor(package);
        var placement = PlacementOf(owner, package);
        if (rule is not null && packageOverride?.Placement is null) _used.Add(rule);

        if (placement is SkipPlacement || (placement is FlattenPlacement && repeated.ContainsKey(property.PropertyType)))
        {
            if (placement is SkipPlacement) foreach (var v in package.Vars) OmittedMember(type, $"{property.Name}.{v.Property.Name}", "package skipped");
            MarkVarOverrides(packageOverride, declaring, rule, package);
            return;
        }

        var alias = packageOverride?.Alias ?? (rule is null ? property.Name : rule.AliasFrom(property.Name));
        if (alias is null)
        {
            _errors.Add(new GenerationError($"{type.Name}: the {rule!.PackageType.Name} rule needs a name for package {property.Name}; add .Package(\"{property.Name}\", p => p.Named(...)) to {type.Game.Name}.", rule.SourceLocation));
            MarkVarOverrides(packageOverride, declaring, rule, package);
            return;
        }

        var grouped = new List<(string Name, GameMember Member)>();
        foreach (var v in package.Vars)
        {
            var varOverride = packageOverride?.Vars.GetValueOrDefault(v.Property.Name)
                ?? declaring?.Vars.GetValueOrDefault(v.Property.Name)
                ?? rule?.Vars.GetValueOrDefault(v.Property.Name);
            if (varOverride is not null) _used.Add(varOverride);
            var path = $"{property.Name}.{v.Property.Name}";
            if (Excluded(type, path, varOverride) || !Supported(type, path, varOverride)) continue;
            if (v.Property.PropertyType == typeof(VarEventTrigger))
            {
                AddAction(type, property, v, varOverride, layout, path);
                continue;
            }
            if (!TryMap(type, path, v.ValueType, v.Property.PropertyType, varOverride, out var value)) continue;
            var name = CSharpIdentifiers.Escape(varOverride?.Name ?? v.Property.Name);
            var lifted = varOverride?.LiftedName is { } lift ? CSharpIdentifiers.Escape(lift(alias)) : null;
            if (varOverride?.ReplacedSummary is null) NoteIfUndocumented(type, lifted ?? name, v.UiLabels);
            var doc = DocComments.ForMember(v.UiLabels, v.Range, lifted ?? name);
            if (lifted is not null && (packageOverride?.LiftedSummary ?? varOverride?.LiftedSummary?.Invoke(alias)) is { } liftedSummary)
                doc = doc with { Summary = liftedSummary };
            if (varOverride?.ReplacedSummary is { } replaced) doc = doc with { Summary = replaced };
            var member = new GameMember(
                $"{TypeNames.Simple(type.Game)}_{property.Name}_{v.Property.Name}",
                type.Name,
                value,
                new GamePath(type.Game, property, v.Property, v.IsVar),
                v.Settable,
                doc);
            if (lifted is not null) layout.AddProperty([], lifted, member, $"{path}, lifted");
            else if (varOverride?.NestedClass is { } nestedClass) layout.AddProperty([nestedClass], name, member, $"{path}, in {nestedClass}");
            else grouped.Add((name, member));
        }

        var origin = $"package {property.Name} ({property.PropertyType.Name})";
        switch (placement)
        {
            case FlattenPlacement:
                foreach (var (name, member) in grouped) layout.AddProperty([], name, member, new NameOrigin(origin, property.PropertyType));
                break;
            case SharedClassPlacement sharedClass:
                var parts = sharedClass.Path(alias);
                if (parts.Length is < 1 or > 2)
                {
                    _errors.Add(new GenerationError($"{type.Game.Name}.{property.Name}: a shared class path has one or two parts, not {parts.Length}."));
                    break;
                }
                layout.AddSharedClass(parts[..^1], CSharpIdentifiers.Escape(parts[^1]), sharedClass.ClassName, grouped, origin);
                break;
            case SharedClassListPlacement list:
                layout.AddListItem(list.Name, list.ClassName, list.Index, grouped, origin);
                break;
        }
    }

    /// <summary>An event trigger becomes a method only when a mapping override names it.</summary>
    private void AddAction(PendingSdkType type, System.Reflection.PropertyInfo package, ScannedVar v, MemberOverride? memberOverride, LayoutBuilder layout, string path)
    {
        if (memberOverride?.Action is not { } action)
        {
            OmittedMember(type, path, "event trigger; becomes a method when overrides names it");
            return;
        }
        var gameAction = new GameAction(
            $"{TypeNames.Simple(type.Game)}_{package.Name}_{v.Property.Name}",
            type.Name,
            new GamePath(type.Game, package, v.Property, v.IsVar),
            new DocComment(action.Summary));
        layout.AddAction(CSharpIdentifiers.Escape(action.Name), gameAction, $"{path}, as a method");
    }

    private void MarkVarOverrides(PackageOverride? packageOverride, PackageOverride? declaring, PackageTypeOverride? rule, ScannedPackage package)
    {
        foreach (var v in package.Vars)
        {
            if (packageOverride?.Vars.GetValueOrDefault(v.Property.Name) is { } a) _used.Add(a);
            if (declaring?.Vars.GetValueOrDefault(v.Property.Name) is { } b) _used.Add(b);
            if (rule?.Vars.GetValueOrDefault(v.Property.Name) is { } c) _used.Add(c);
        }
    }

    /// <summary>
    /// Whether the block type supports the member, according to the game flag that the member's override names.
    /// </summary>
    private bool Supported(PendingSdkType type, string member, MemberOverride? memberOverride)
    {
        foreach (var flag in memberOverride?.OnlyWhereFlags ?? [])
        {
            switch (Flag(type.Game, flag))
            {
                case null:
                    _errors.Add(new GenerationError($"{type.Game.Name} has no constant {flag} property to decide {member} by.", memberOverride!.SourceLocation));
                    return false;
                case false:
                    OmittedMember(type, member, $"{flag} is false on this block type");
                    return false;
            }
        }
        return true;
    }

    private bool TryMap(PendingSdkType type, string member, Type valueType, Type declared, out MemberType value) =>
        TryMap(type, member, valueType, declared, memberOverride: null, out value);

    private bool TryMap(PendingSdkType type, string member, Type valueType, Type declared, MemberOverride? memberOverride, out MemberType value)
    {
        if (memberOverride?.BlockReference is { } reference) return TryMapBlockReference(type, member, valueType, reference, memberOverride.SourceLocation, out value);
        switch (_values.Map(valueType, declared))
        {
            case SupportedMemberType mapped:
                value = mapped.Value;
                return true;
            case UnsupportedMemberType unmapped:
                OmittedMember(type, member, unmapped.Reason);
                break;
        }
        value = null!;
        return false;
    }

    private bool TryMapBlockReference(PendingSdkType type, string member, Type valueType, (Type Target, int None) reference, SourceLocation source, out MemberType value)
    {
        value = null!;
        if (valueType != typeof(int))
        {
            _errors.Add(new GenerationError($"{type.Game.Name}.{member} holds {TypeNames.Simple(valueType)}, not an int block id.", source));
            return false;
        }
        // Only a type with an SDK class of its own, because the game side finds the block by testing each kind's blocks against the target type.
        if (_planned.FirstOrDefault(p => p.Game == reference.Target) is not { } target)
        {
            _errors.Add(new GenerationError($"{type.Game.Name}.{member} refers to {reference.Target.Name}, which has no SDK class of its own.", source));
            return false;
        }
        value = new BlockReferenceMemberType(target.Name, reference.Target, reference.None);
        return true;
    }

    private bool Excluded(PendingSdkType type, string member, MemberOverride? memberOverride)
    {
        if (memberOverride is { IsSkipped: true }) OmittedMember(type, member, "skipped");
        else if (memberOverride is { IsHandWritten: true }) OmittedMember(type, member, "replaced by a hand-written member");
        else return false;
        return true;
    }

    private void NoteIfUndocumented(PendingSdkType type, string name, UiLabels labels)
    {
        if (DocComments.IsUndocumented(labels)) _undocumented.Add($"{type.Name}.{name.TrimStart('@')}");
    }

    private void OmittedMember(PendingSdkType type, string member, string reason) => _omittedMembers.Add(new OmittedMember(type.Name, member, reason));

    private void DropAll(ScannedType scannedType, string typeName, string reason)
    {
        foreach (var r in scannedType.Readables) _omittedMembers.Add(new OmittedMember(typeName, r.Property.Name, reason));
        foreach (var p in scannedType.Packages)
        foreach (var v in p.Vars) _omittedMembers.Add(new OmittedMember(typeName, $"{p.Property.Name}.{v.Property.Name}", reason));
    }

    /// <summary>Records a shared class's shape the first time it is seen and checks every later place against it.</summary>
    internal SharedClass ShareClass(string className, IReadOnlyList<(string Name, GameMember Member)> members, string where)
    {
        var shape = new SharedClass(className, SummaryOf(className), [.. members.Select(m => new SharedClassMember(m.Name, m.Member.Value, m.Member.Settable, m.Member.Doc))]);
        foreach (var _ in shape.Members.Where(m => m.Name.TrimStart('@') == className))
            _errors.Add(new GenerationError($"Shared class {className} at {where} has a member of the same name; rename the class or the member."));
        if (!_sharedClasses.TryGetValue(className, out var existing))
        {
            _sharedClasses[className] = (shape, where);
            return shape;
        }
        if (!SameShape(existing.Class, shape))
            _errors.Add(new GenerationError($"Shared class {className} has a different shape at {where} than at {existing.FirstSeen}: {Describe(shape)} against {Describe(existing.Class)}."));
        return existing.Class;
    }

    /// <summary>
    /// Summary of a shared class or nested class. The overrides name these classes, so they must also give each one a
    /// summary.
    /// </summary>
    internal string SummaryOf(string name)
    {
        if (overrides.Summaries.TryGetValue(name, out var summary)) return summary;
        if (_missingSummaries.Add(name)) _errors.Add(new GenerationError($"{name} has no summary; add .Summary(\"{name}\", ...) to the overrides."));
        return "";
    }

    private static bool SameShape(SharedClass a, SharedClass b) =>
        a.Members.Length == b.Members.Length
        && a.Members.Zip(b.Members).All(p => p.First.Name == p.Second.Name && p.First.Value.SdkType == p.Second.Value.SdkType && p.First.Settable == p.Second.Settable);

    private static string Describe(SharedClass sharedClass) => "[" + string.Join(", ", sharedClass.Members.Select(m => $"{m.Value.SdkType} {m.Name}")) + "]";

    /// <summary>
    /// Summary of each enum: the one written in the overrides, or else a list of the members that hold the enum.
    /// </summary>
    private ImmutableDictionary<string, string> EnumSummaries(List<SdkBlockClass> types)
    {
        var holders = new Dictionary<string, List<string>>();
        void Note(MemberType value, string holder)
        {
            var name = value switch
            {
                EnumMemberType e => e.Enum.Name,
                EnumLikeClassMemberType s => s.Set.Name,
                _ => null,
            };
            if (name is not null) (holders.TryGetValue(name, out var list) ? list : holders[name] = []).Add(holder);
        }
        foreach (var type in types)
        foreach (var propertyNode in PropertyNodes(type.Layout)) Note(propertyNode.Member.Value, $"{type.Name}.{propertyNode.Name.TrimStart('@')}");
        foreach (var (sharedClass, _) in _sharedClasses.Values)
        foreach (var member in sharedClass.Members) Note(member.Value, $"{sharedClass.Name}.{member.Name.TrimStart('@')}");

        var summaries = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var e in _values.Enums)
        {
            if (overrides.Summaries.TryGetValue(e.Name, out var summary)) summaries[e.Name] = summary;
            else if (holders.TryGetValue(e.Name, out var list)) summaries[e.Name] = DocComments.ValuesOf(ByClass(list));
        }
        return summaries.ToImmutable();
    }

    /// <summary>
    /// Groups "Class.Member" holders by class. A class with several holders is named once, as "the Class members".
    /// </summary>
    private static List<string> ByClass(IEnumerable<string> holders) =>
        [.. holders.Distinct().GroupBy(h => h[..h.IndexOf('.')]).Select(g => g.Count() > 1 ? $"the {g.Key} members" : g.Single())];

    private static IEnumerable<PropertyNode> PropertyNodes(IEnumerable<LayoutNode> nodes) =>
        nodes.SelectMany(n => n switch
        {
            PropertyNode propertyNode => [propertyNode],
            NestedClassNode nestedClass => PropertyNodes(nestedClass.Children),
            _ => [],
        });

    private void ReportUnusedOverrides()
    {
        foreach (var typeOverride in overrides.Types)
        {
            if (!_used.Contains(typeOverride))
            {
                _errors.Add(new GenerationError($"{typeOverride.Type.Name} is not a scanned block type that an item uses, or an ancestor of one.", typeOverride.SourceLocation));
                continue;
            }
            foreach (var (name, readable) in typeOverride.Readables)
                if (!_used.Contains(readable)) _errors.Add(new GenerationError($"{typeOverride.Type.Name} has no readable {name} of its own.", readable.SourceLocation));
            foreach (var (name, package) in typeOverride.Packages)
            {
                if (!_used.Contains(package) && !_combinedFrom.Any(c => c.Value.Contains(package) && _used.Contains(c.Key)))
                {
                    _errors.Add(new GenerationError($"{typeOverride.Type.Name} has no package {name}, of its own or pushed down to it.", package.SourceLocation));
                    continue;
                }
                foreach (var (varName, v) in package.Vars)
                    if (!_used.Contains(v)) _errors.Add(new GenerationError($"Package {typeOverride.Type.Name}.{name} has no variable {varName}.", v.SourceLocation));
            }
        }
        foreach (var rule in overrides.PackageRules)
        {
            if (!_used.Contains(rule)) _errors.Add(new GenerationError($"No block type has a {rule.PackageType.Name} package for the rule to place.", rule.SourceLocation));
            foreach (var (varName, v) in rule.Vars)
                if (!_used.Contains(v)) _errors.Add(new GenerationError($"{rule.PackageType.Name} has no variable {varName}.", v.SourceLocation));
        }
        foreach (var source in _values.UnusedOverrides)
            _errors.Add(new GenerationError("The enum or enum-like class is not used by any generated member.", source));
    }

    /// <param name="what">Plural of what the keys belong to, for the error message.</param>
    private ImmutableDictionary<string, ushort> AssignIds(IEnumerable<string> keys, string what)
    {
        var ids = ImmutableDictionary.CreateBuilder<string, ushort>(StringComparer.Ordinal);
        ushort next = SchemaBuilder.FirstGeneratedId;
        foreach (var key in keys.Order(StringComparer.Ordinal))
        {
            if (!ids.TryAdd(key, next++)) _errors.Add(new GenerationError($"Two {what} share the protocol key {key}; rename one of their types."));
        }
        return ids.ToImmutable();
    }

    private static string Hash(List<SdkBlockClass> types, IReadOnlyDictionary<string, ushort> ids, IReadOnlyDictionary<string, ushort> actionIds)
    {
        var text = new StringBuilder();
        foreach (var type in types) text.Append("kind ").Append(type.Name).Append(' ').Append(type.BaseName).Append('\n');
        foreach (var member in types.SelectMany(t => t.Members).OrderBy(m => m.Key, StringComparer.Ordinal))
            text.Append(ids.GetValueOrDefault(member.Key)).Append(' ').Append(member.Key).Append(' ').Append(member.Value.KeyType).Append('\n');
        foreach (var action in types.SelectMany(t => t.Actions).OrderBy(a => a.Key, StringComparer.Ordinal))
            text.Append("action ").Append(actionIds.GetValueOrDefault(action.Key)).Append(' ').Append(action.Key).Append('\n');
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    private void CheckTypeNames(Schema schema)
    {
        var owners = ReservedTypes.ToDictionary(n => n, n => $"the hand-written {n}", StringComparer.Ordinal);
        void Claim(string name, string what)
        {
            if (owners.TryGetValue(name, out var other)) _errors.Add(new GenerationError($"SDK type name {name} is used by {other} and by {what}; rename one."));
            else owners[name] = what;
        }
        foreach (var type in schema.Types) Claim(type.Name, $"block type {type.Game.FullName}");
        foreach (var sharedClass in schema.SharedClasses) Claim(sharedClass.Name, $"shared class {sharedClass.Name}");
        foreach (var e in schema.Enums) Claim(e.Name, $"enum {e.Game.FullName}");
        foreach (var type in schema.Types)
        foreach (var nestedClass in type.Layout.OfType<NestedClassNode>())
            Claim(nestedClass.ClassName, $"nested class {type.Name}.{nestedClass.Name}");
    }
}
