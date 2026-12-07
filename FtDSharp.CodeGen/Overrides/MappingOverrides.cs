using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using BrilliantSkies.DataManagement.Packages;
namespace FtDSharp.CodeGen.Overrides;

/// <summary>File and line of an override so that errors can point to it.</summary>
internal readonly record struct SourceLocation(string File, int Line)
{
    public override string ToString() => $"{Path.GetFileName(File)}:{Line}";
}

/// <summary>
/// Overrides for how game types get mapped to SDK classes. An override needs to name a type, member or package
/// that matches something that actually exists in the game.
/// </summary>
internal sealed class MappingOverrides
{
    private readonly List<TypeOverride> _types = [];
    private readonly List<PackageTypeOverride> _packageRules = [];
    private readonly List<EnumOverride> _enums = [];
    private readonly List<EnumLikeClassOverride> _enumLikeClasses = [];
    private readonly Dictionary<string, string> _summaries = [];

    public IReadOnlyList<TypeOverride> Types => _types;
    public IReadOnlyList<PackageTypeOverride> PackageRules => _packageRules;
    public IReadOnlyList<EnumOverride> Enums => _enums;
    public IReadOnlyList<EnumLikeClassOverride> EnumLikeClasses => _enumLikeClasses;

    /// <summary>Doc summaries for SDK types named by the overrides (shared classes, nested classes, enums).</summary>
    public IReadOnlyDictionary<string, string> Summaries => _summaries;

    public MappingOverrides Type<T>(Action<TypeOverride> configure, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : Block
    {
        var typeOverride = new TypeOverride(typeof(T), new SourceLocation(file, line));
        configure(typeOverride);
        _types.Add(typeOverride);
        return this;
    }

    /// <summary>Applies to every package property of exactly this package type, on any block type.</summary>
    public MappingOverrides PackageType<T>(Action<PackageTypeOverride> configure, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : DataPackage
    {
        var rule = new PackageTypeOverride(typeof(T), new SourceLocation(file, line));
        configure(rule);
        _packageRules.Add(rule);
        return this;
    }

    public MappingOverrides Enum<T>(string name, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : struct, Enum
    {
        _enums.Add(new EnumOverride(typeof(T), name, new SourceLocation(file, line)));
        return this;
    }

    /// <summary>
    /// Mirrors a class that looks like an enum - values are its own static readonly instances, with <paramref name="names"/>
    /// for its fields in declaration order.
    /// </summary>
    public MappingOverrides EnumLikeClass<T>(IReadOnlyList<string> names, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : class
    {
        _enumLikeClasses.Add(new EnumLikeClassOverride(typeof(T), [.. names], new SourceLocation(file, line)));
        return this;
    }

    public MappingOverrides Summary(string sdkName, string summary)
    {
        _summaries.Add(sdkName, summary);
        return this;
    }
}

/// <summary>Override for a game block type. Several overrides for one type get merged.</summary>
internal sealed class TypeOverride(Type type, SourceLocation source)
{
    private readonly Dictionary<string, MemberOverride> _readables = [];
    private readonly Dictionary<string, PackageOverride> _packages = [];
    private readonly Dictionary<string, ExposeOverride> _exposed = [];

    public Type Type => type;
    public SourceLocation SourceLocation => source;
    public string? Name { get; private set; }
    public bool IsSkipped { get; private set; }
    public bool IsMerged { get; private set; }
    public bool IsInlined { get; private set; }
    public bool IsCollapsed { get; private set; }
    public IReadOnlyDictionary<string, MemberOverride> Readables => _readables;
    public IReadOnlyDictionary<string, PackageOverride> Packages => _packages;
    public IReadOnlyDictionary<string, ExposeOverride> Exposed => _exposed;

    public TypeOverride Rename(string name)
    {
        Name = name;
        return this;
    }

    /// <summary>Leave the type out. Types derived from it attach to the nearest generated ancestor.</summary>
    public TypeOverride Skip()
    {
        IsSkipped = true;
        return this;
    }

    /// <summary>
    /// Force blocks of this type to appear as their nearest generated ancestor. 
    /// Only applicable to types that don't add anything, so applying a type that declares members throws during generation.
    /// </summary>
    public TypeOverride Merge()
    {
        IsMerged = true;
        return this;
    }

    /// <summary>
    /// Move this type's members onto its nearest generated derived type. 
    /// </summary>
    public TypeOverride Inline()
    {
        IsInlined = true;
        return this;
    }

    /// <summary>Collapse this type and every type derived from it into a single SDK class.</summary>
    public TypeOverride Collapse()
    {
        IsCollapsed = true;
        return this;
    }

    public TypeOverride Readable(string property, Action<MemberOverride> configure, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var memberOverride = new MemberOverride(new SourceLocation(file, line));
        configure(memberOverride);
        _readables.Add(property, memberOverride);
        return this;
    }

    public TypeOverride Package(string property, Action<PackageOverride> configure, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var packageOverride = new PackageOverride(new SourceLocation(file, line));
        configure(packageOverride);
        _packages.Add(property, packageOverride);
        return this;
    }

    /// <summary>Create a read-only member from a public property that isn't marked by the game.</summary>
    public TypeOverride Expose(string property, string summary, string? name = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        _exposed.Add(property, new ExposeOverride(summary, name, new SourceLocation(file, line)));
        return this;
    }

    /// <summary>Place several packages of one type in an indexed list in the specified order.</summary>
    public TypeOverride List(string name, string className, IReadOnlyList<string> properties, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        for (int i = 0; i < properties.Count; i++)
        {
            var packageOverride = new PackageOverride(new SourceLocation(file, line));
            packageOverride.Place(new SharedClassListPlacement(name, className, i));
            _packages.Add(properties[i], packageOverride);
        }
        return this;
    }
}

/// <summary>Override for a package property on a block type.</summary>
internal sealed class PackageOverride(SourceLocation source)
{
    private readonly Dictionary<string, MemberOverride> _vars = [];

    public SourceLocation SourceLocation => source;
    public Placement? Placement { get; private set; }
    public string? Alias { get; private set; }

    /// <summary>Summary for a member lifted out of this package.</summary>
    public string? LiftedSummary { get; private set; }

    public PushDownTo PushedDownTo { get; private set; }
    public IReadOnlyDictionary<string, MemberOverride> Vars => _vars;

    /// <summary>Alias a package rule names this package by, in place of the one it derives.</summary>
    public PackageOverride Named(string alias, string? liftedSummary = null)
    {
        Alias = alias;
        LiftedSummary = liftedSummary;
        return this;
    }

    /// <summary>
    /// Gives derived types their own copy of the package, for a base whose package means something different on each block type. 
    /// Overrides on the derived types name and place their copy.
    /// </summary>
    public PackageOverride PushDown(PushDownTo to = PushDownTo.Nearest)
    {
        PushedDownTo = to;
        return this;
    }

    public PackageOverride SharedClass(string className, params string[] path) => Place(new SharedClassPlacement(className, _ => [.. path]));

    public PackageOverride Flatten() => Place(new FlattenPlacement());

    public PackageOverride Skip() => Place(new SkipPlacement());

    public PackageOverride Var(string name, Action<MemberOverride> configure, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var memberOverride = new MemberOverride(new SourceLocation(file, line));
        configure(memberOverride);
        _vars.Add(name, memberOverride);
        return this;
    }

    internal PackageOverride Place(Placement placement)
    {
        Placement = placement;
        return this;
    }

    /// <summary>Combine override duplicates written for the same package.</summary>
    internal static PackageOverride Combine(IReadOnlyList<PackageOverride> written, Action<string, SourceLocation> conflict)
    {
        var combined = new PackageOverride(written[0].SourceLocation);
        foreach (var packageOverride in written)
        {
            if (packageOverride.Placement is not null)
            {
                if (combined.Placement is not null) conflict("places the package twice", packageOverride.SourceLocation);
                combined.Placement = packageOverride.Placement;
            }
            if (packageOverride.Alias is not null)
            {
                if (combined.Alias is not null) conflict("names the package twice", packageOverride.SourceLocation);
                combined.Alias = packageOverride.Alias;
                combined.LiftedSummary = packageOverride.LiftedSummary;
            }
            if (packageOverride.PushedDownTo != PushDownTo.None) combined.PushedDownTo = packageOverride.PushedDownTo;
            foreach (var (name, v) in packageOverride.Vars)
            {
                if (!combined._vars.TryAdd(name, v)) conflict($"has a second override for variable {name}", v.SourceLocation);
            }
        }
        return combined;
    }
}

/// <summary>
/// Rule for every package property of one package type. Names come from an alias derived from the package property,
/// with a null alias meaning the block type's own override has to name the package.
/// </summary>
internal sealed class PackageTypeOverride(Type packageType, SourceLocation source)
{
    private readonly Dictionary<string, MemberOverride> _vars = [];

    public Type PackageType => packageType;
    public SourceLocation SourceLocation => source;
    public Func<string, string?> AliasFrom { get; private set; } = property => property;
    public Placement? Placement { get; private set; }
    public IReadOnlyDictionary<string, MemberOverride> Vars => _vars;

    public PackageTypeOverride Alias(Func<string, string?> fromProperty)
    {
        AliasFrom = fromProperty;
        return this;
    }

    public PackageTypeOverride SharedClass(string className, Func<string, ImmutableArray<string>> path)
    {
        Placement = new SharedClassPlacement(className, path);
        return this;
    }

    public PackageTypeOverride Var(string name, Action<MemberOverride> configure, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var memberOverride = new MemberOverride(new SourceLocation(file, line));
        configure(memberOverride);
        _vars.Add(name, memberOverride);
        return this;
    }
}

/// <summary>Override for one readable or package variable.</summary>
internal sealed class MemberOverride(SourceLocation source)
{
    public SourceLocation SourceLocation => source;
    public string? Name { get; private set; }
    public bool IsSkipped { get; private set; }
    public bool IsHandWritten { get; private set; }

    /// <summary>Constant <c>bool</c> properties of the block type that must all be true for the type to have the member.</summary>
    public ImmutableArray<string> OnlyWhereFlags { get; private set; } = [];

    /// <summary>Nested class the member gets moved into.</summary>
    public string? NestedClass { get; private set; }

    /// <summary>Method that replaces a 'trigger' property (that has an instantaneous effect when set). Reuses the game's description.</summary>
    public (string Name, string Summary)? Action { get; private set; }

    /// <summary>Name the member takes when it moves out of its shared class, built from the package's alias.</summary>
    public Func<string, string>? LiftedName { get; private set; }

    public Func<string, string>? LiftedSummary { get; private set; }

    /// <summary>Summary that replaces the one from the game's label.</summary>
    public string? ReplacedSummary { get; private set; }

    /// <summary>Block type that the member's id refers to, and the id that the game stores for no block.</summary>
    public (Type Target, int None)? BlockReference { get; private set; }

    public MemberOverride Rename(string name)
    {
        Name = name;
        return this;
    }

    /// <summary>Replace the summary from the game's label for labels that don't fit a member.</summary>
    public MemberOverride Summary(string summary)
    {
        ReplacedSummary = summary;
        return this;
    }

    public MemberOverride Skip()
    {
        IsSkipped = true;
        return this;
    }

    /// <summary>Leave the generated member out in favor of a hand-written one in the SDK.</summary>
    public MemberOverride HandWritten()
    {
        IsHandWritten = true;
        return this;
    }

    /// <summary>Keep the member only on block types whose constant <paramref name="flags"/> properties are all true.</summary>
    public MemberOverride OnlyWhere(params string[] flags)
    {
        OnlyWhereFlags = [.. flags];
        return this;
    }

    /// <summary>
    /// Treat the member's integer as the id of a <typeparamref name="TTarget"/> on the same construct, so scripts get the block itself. 
    /// <paramref name="none"/> is the id that the game stores for no block.
    /// </summary>
    public MemberOverride AsBlockReference<TTarget>(int none) where TTarget : Block
    {
        BlockReference = (typeof(TTarget), none);
        return this;
    }

    public MemberOverride AsAction(string name, string summary)
    {
        Action = (name, summary);
        return this;
    }

    public MemberOverride IntoNestedClass(string nestedClass, string? name = null)
    {
        NestedClass = nestedClass;
        if (name is not null) Name = name;
        return this;
    }

    public MemberOverride Lift(string name) => Lift(_ => name);

    public MemberOverride Lift(Func<string, string> name, Func<string, string>? summary = null)
    {
        LiftedName = name;
        LiftedSummary = summary;
        return this;
    }
}

internal enum PushDownTo
{
    None,

    /// <summary>Closest derived type.</summary>
    Nearest,

    /// <summary>Closest and concrete derived type, for members that differ between concrete types.</summary>
    Concrete,
}

internal sealed record EnumOverride(Type Type, string Name, SourceLocation SourceLocation);

internal sealed record EnumLikeClassOverride(Type Type, ImmutableArray<string> Names, SourceLocation SourceLocation);

internal sealed record ExposeOverride(string Summary, string? Name, SourceLocation SourceLocation);

/// <summary>Placement of a package's members in the SDK.</summary>
internal abstract record Placement;

internal sealed record FlattenPlacement : Placement;

internal sealed record SkipPlacement : Placement;

/// <summary>Shared class at a path built from the package's alias. Every part save the last one is a nested class.</summary>
internal sealed record SharedClassPlacement(string ClassName, Func<string, ImmutableArray<string>> Path) : Placement;

internal sealed record SharedClassListPlacement(string Name, string ClassName, int Index) : Placement;
