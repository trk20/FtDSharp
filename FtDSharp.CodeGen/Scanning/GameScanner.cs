using System.Collections.Immutable;
using System.Reflection;
using BrilliantSkies.Blocks.BreadBoards.GenericGetter;
using BrilliantSkies.Core.Help;
using BrilliantSkies.DataManagement.Attributes;
using BrilliantSkies.DataManagement.Packages;
using BrilliantSkies.DataManagement.Vars;

namespace FtDSharp.CodeGen.Scanning;

/// <summary>Reads every public concrete subclass of <see cref="Block"/> and all its ancestors up to <see cref="Block"/>.</summary>
internal static class GameScanner
{
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public static ScannedGame Scan(IEnumerable<Type> types, Type? storeInterface, IEnumerable<ScannedItem> items)
    {
        var scanned = types
            .Where(IsPublicConcreteBlock)
            .SelectMany(Ancestry)
            .Distinct()
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(Describe);
        return new ScannedGame([.. scanned], Stores(storeInterface), [.. items]);
    }

    private static bool IsPublicConcreteBlock(Type type) =>
        type.IsClass && !type.IsAbstract && (type.IsPublic || type.IsNestedPublic) && typeof(Block).IsAssignableFrom(type);

    private static IEnumerable<Type> Ancestry(Type type)
    {
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            yield return current;
            if (current == typeof(Block)) yield break;
        }
    }

    private static ScannedType Describe(Type type)
    {
        var properties = type.GetProperties(Declared).Where(p => !IsObsolete(p)).ToArray();
        var readables = properties
            .Where(p => p.GetMethod is { IsPublic: true } && p.GetCustomAttribute<ReadableAttribute>(inherit: false) is not null)
            .Where(p => !OverridesReadable(p))
            .Select(p => new ScannedReadable(p, LabelsOf(p.GetCustomAttribute<ReadableAttribute>(inherit: false)!)));
        var packages = properties
            .Where(p => typeof(DataPackage).IsAssignableFrom(p.PropertyType) && !OverridesWithSameType(p))
            .Select(p => new ScannedPackage(p, p.GetMethod is { IsPublic: true }, VarsOf(p.PropertyType)));
        var unmarked = properties
            .Where(p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
            .Where(p => p.GetCustomAttribute<ReadableAttribute>() is null && !typeof(DataPackage).IsAssignableFrom(p.PropertyType))
            .Where(p => BaseProperty(p) is null);
        return new ScannedType(
            type,
            [.. readables.OrderBy(r => r.Property.Name, StringComparer.Ordinal)],
            [.. packages.OrderBy(p => p.Property.Name, StringComparer.Ordinal)],
            [.. unmarked.OrderBy(p => p.Name, StringComparer.Ordinal)],
            ConstantFlags(properties));
    }

    /// <summary>Getters that compile to <c>ldc.i4.0</c> or <c>ldc.i4.1</c> followed by <c>ret</c>.</summary>
    private static ImmutableDictionary<string, bool> ConstantFlags(IEnumerable<PropertyInfo> properties)
    {
        var flags = ImmutableDictionary.CreateBuilder<string, bool>(StringComparer.Ordinal);
        foreach (var property in properties.Where(p => p.PropertyType == typeof(bool) && p.GetIndexParameters().Length == 0))
        {
            if (property.GetMethod?.GetMethodBody()?.GetILAsByteArray() is [var load and (0x16 or 0x17), 0x2A])
                flags[property.Name] = load == 0x17;
        }
        return flags.ToImmutable();
    }

    private static ImmutableArray<ScannedVar> VarsOf(Type package) =>
        [.. package.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => !IsObsolete(p))
            .Select(Var)
            .OfType<ScannedVar>()
            .OrderBy(v => v.Property.Name, StringComparer.Ordinal)];

    private static ScannedVar? Var(PropertyInfo property)
    {
        var attributes = property.GetCustomAttributes().ToArray();
        if (attributes.OfType<UnreadableVariableAttribute>().Any()) return null;
        var variable = attributes.OfType<BrilliantSkies.DataManagement.Attributes.IVariable>().FirstOrDefault();
        var readable = attributes.OfType<ReadableAttribute>().FirstOrDefault();
        if (variable is null && readable is null) return null;

        var labels = readable is not null ? LabelsOf(readable) : new UiLabels(variable!.Name, variable.Description);
        bool editable = attributes.OfType<UserEditableAttribute>().Any();
        if (typeof(Var).IsAssignableFrom(property.PropertyType) && property.PropertyType.GetProperty("Us") is { } us)
            return new ScannedVar(property, us.PropertyType, IsVar: true, editable && us.SetMethod is { IsPublic: true }, labels, RangeOf(attributes));
        return new ScannedVar(property, property.PropertyType, IsVar: false, editable && property.SetMethod is { IsPublic: true }, labels, RangeOf(attributes));
    }

    private static SliderRange? RangeOf(Attribute[] attributes)
    {
        if (attributes.OfType<ISlider>().FirstOrDefault() is { } slider)
        {
            return new SliderRange(
                (slider.NoLimit & NoLimitMode.Min) == 0 ? slider.Min : null,
                (slider.NoLimit & NoLimitMode.Max) == 0 ? slider.Max : null);
        }
        return attributes.OfType<IIntSlider>().FirstOrDefault() is { } ints ? new SliderRange(ints.Min, ints.Max) : null;
    }

    private static UiLabels LabelsOf(ReadableAttribute readable) => new(readable.Name, readable.Description);

    private static bool IsObsolete(PropertyInfo property) => property.GetCustomAttribute<ObsoleteAttribute>() is not null;

    /// <summary>
    /// Whether the property overrides a readable property. A readable property belongs to the type that declared it first.
    /// </summary>
    private static bool OverridesReadable(PropertyInfo property) =>
        BaseProperty(property) is { } baseProperty && baseProperty.GetCustomAttribute<ReadableAttribute>() is not null;

    private static bool OverridesWithSameType(PropertyInfo property) =>
        BaseProperty(property) is { } baseProperty && baseProperty.PropertyType == property.PropertyType;

    private static PropertyInfo? BaseProperty(PropertyInfo property)
    {
        var accessor = property.GetMethod ?? property.SetMethod;
        var baseDefinition = accessor?.GetBaseDefinition();
        if (accessor is null || baseDefinition is null || baseDefinition.DeclaringType == accessor.DeclaringType) return null;
        return baseDefinition.DeclaringType!.GetProperty(property.Name, Declared);
    }

    private static ImmutableDictionary<Type, string> Stores(Type? storeInterface)
    {
        if (storeInterface is null) return ImmutableDictionary<Type, string>.Empty;
        var stores = ImmutableDictionary.CreateBuilder<Type, string>();
        foreach (var property in storeInterface.GetProperties())
        {
            var type = property.PropertyType;
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(BlockStore<>)) continue;
            var block = type.GetGenericArguments()[0];
            if (block != typeof(Block) && !block.IsInterface) stores.TryAdd(block, property.Name);
        }
        return stores.ToImmutable();
    }
}
