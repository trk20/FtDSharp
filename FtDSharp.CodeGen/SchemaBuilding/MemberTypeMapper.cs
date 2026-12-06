using System.Globalization;
using System.Reflection;
using BrilliantSkies.DataManagement.Vars;
using FtDSharp.CodeGen.Overrides;

namespace FtDSharp.CodeGen.SchemaBuilding;

internal abstract record MemberTypeResult;

internal sealed record SupportedMemberType(MemberType Value) : MemberTypeResult;

internal sealed record UnsupportedMemberType(string Reason) : MemberTypeResult;

/// <summary>
/// Maps game value types to member values. Each game enum and enum-like class is mirrored the first time it is met.
/// </summary>
internal sealed class MemberTypeMapper(IReadOnlyList<EnumOverride> enumOverrides, IReadOnlyList<EnumLikeClassOverride> enumLikeClasses)
{
    private static readonly Dictionary<Type, string> Primitives = new()
    {
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(short)] = "short",
        [typeof(byte)] = "byte",
        [typeof(bool)] = "bool",
    };

    private static readonly Dictionary<Type, string> IntegerKeywords = new()
    {
        [typeof(sbyte)] = "sbyte",
        [typeof(byte)] = "byte",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
    };

    /// <summary><c>Var</c> types whose integer or counter means something that a plain number would hide.</summary>
    private static readonly Dictionary<Type, string> Unmappable = new()
    {
        [typeof(VarId)] = "refers to an entity by id; references are not generated yet",
    };

    private readonly Dictionary<Type, EnumType> _enums = [];
    private readonly HashSet<object> _used = new(ReferenceEqualityComparer.Instance);

    public IEnumerable<EnumType> Enums => _enums.Values.OrderBy(e => e.Name, StringComparer.Ordinal);

    public IEnumerable<SourceLocation> UnusedOverrides =>
        enumOverrides.Where(e => !_used.Contains(e)).Select(e => e.SourceLocation)
            .Concat(enumLikeClasses.Where(e => !_used.Contains(e)).Select(e => e.SourceLocation));

    /// <param name="value">Type the member holds.</param>
    /// <param name="declared">Type that the game declares the member as. For a variable, this is its <c>Var</c>
    /// type.</param>
    public MemberTypeResult Map(Type value, Type declared)
    {
        if (Unmappable.TryGetValue(declared, out var reason)) return new UnsupportedMemberType(reason);
        if (declared == typeof(VarForceId)) return new SupportedMemberType(new ForceReferenceMemberType());
        if (declared == typeof(VarEventTrigger)) return new UnsupportedMemberType("event trigger outside a package; only package variables become actions");
        if (Primitives.TryGetValue(value, out var keyword)) return new SupportedMemberType(new PrimitiveMemberType(keyword));
        if (value == typeof(string)) return new SupportedMemberType(new TextMemberType());
        if (value == typeof(UnityEngine.Vector2)) return new SupportedMemberType(new NumericsMemberType("Vector2"));
        if (value == typeof(UnityEngine.Vector3)) return new SupportedMemberType(new NumericsMemberType("Vector3"));
        if (value == typeof(UnityEngine.Vector4)) return new SupportedMemberType(new NumericsMemberType("Vector4"));
        if (value == typeof(UnityEngine.Quaternion)) return new SupportedMemberType(new NumericsMemberType("Quaternion"));
        if (value == typeof(UnityEngine.Color)) return new SupportedMemberType(new ColorMemberType());
        if (enumLikeClasses.FirstOrDefault(e => e.Type == value) is { } set) return new SupportedMemberType(new EnumLikeClassMemberType(MirrorInstances(set)));
        if (value.IsEnum)
        {
            return value.IsPublic || value.IsNestedPublic
                ? new SupportedMemberType(new EnumMemberType(Mirror(value)))
                : new UnsupportedMemberType($"enum {value.Name} is not public");
        }
        return new UnsupportedMemberType($"no mapping for {TypeNames.Simple(value)}");
    }

    private EnumType Mirror(Type type)
    {
        if (_enums.TryGetValue(type, out var existing)) return existing;
        var enumOverride = enumOverrides.FirstOrDefault(e => e.Type == type);
        if (enumOverride is not null) _used.Add(enumOverride);
        var underlying = Enum.GetUnderlyingType(type);
        var values = Enum.GetNames(type).Select(name => new EnumValueMember(
            CSharpIdentifiers.Escape(name),
            name,
            Convert.ToString(Convert.ChangeType(Enum.Parse(type, name), underlying, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)!));
        return _enums[type] = new EnumType(
            type,
            enumOverride?.Name ?? WithoutEnumPrefix(TypeNames.Simple(type)),
            IntegerKeywords[underlying],
            type.IsDefined(typeof(FlagsAttribute), inherit: false),
            IsEnumLikeClass: false,
            [.. values]);
    }

    private EnumType MirrorInstances(EnumLikeClassOverride set)
    {
        _used.Add(set);
        if (_enums.TryGetValue(set.Type, out var existing)) return existing;
        var fields = set.Type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsInitOnly && f.FieldType == set.Type)
            .OrderBy(f => f.MetadataToken)
            .ToList();
        var values = fields.Select((f, i) => new EnumValueMember(
            CSharpIdentifiers.Escape(i < set.Names.Length ? set.Names[i] : f.Name),
            f.Name,
            i.ToString(CultureInfo.InvariantCulture)));
        return _enums[set.Type] = new EnumType(set.Type, TypeNames.Simple(set.Type), "int", IsFlags: false, IsEnumLikeClass: true, [.. values]);
    }

    /// <summary>Strips the <c>enum</c> prefix from enum names eg <c>enumShieldType</c> -> <c>ShieldType</c>.</summary>
    private static string WithoutEnumPrefix(string name) =>
        name.Length > 4 && name.StartsWith("enum", StringComparison.Ordinal) && char.IsUpper(name[4]) ? name[4..] : name;
}
