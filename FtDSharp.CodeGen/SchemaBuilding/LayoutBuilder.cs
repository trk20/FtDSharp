using System.Collections.Immutable;

namespace FtDSharp.CodeGen.SchemaBuilding;

/// <summary>
/// Names used by a type's SDK class (both its own and inherited), with where the name came from. Also holds the class's
/// nested classes.
/// </summary>
internal sealed record TypeLayout(ImmutableDictionary<string, NameOrigin> Names, ImmutableDictionary<string, NestedClassLayout> NestedClasses);

internal sealed record NestedClassLayout(string ClassName, ImmutableDictionary<string, NameOrigin> Names);

/// <summary>
/// Where a name came from, for collision messages. <see cref="PackageType"/> is set for members flattened out of a
/// package.
/// </summary>
internal sealed record NameOrigin(string Text, Type? PackageType = null)
{
    public override string ToString() => Text;
}

/// <summary>
/// Collects a type's layout, checking each name against the type's other names and the names it inherits.
/// </summary>
internal sealed class LayoutBuilder(PendingSdkType type, TypeLayout? inherited, List<GenerationError> errors)
{
    private readonly List<Draft> _root = [];
    private readonly Dictionary<string, NameOrigin> _names = [];
    private readonly Dictionary<string, NestedClassDraft> _nestedClasses = [];
    private readonly Dictionary<string, SharedClassListDraft> _lists = [];

    private abstract record Draft(string Name);

    private sealed record PropertyDraft(string Name, GameMember Member) : Draft(Name);

    private sealed record MethodDraft(string Name, GameAction Action) : Draft(Name);

    private sealed record SharedClassDraft(string Name, string ClassName, IReadOnlyList<(string Name, GameMember Member)> Members, string Where) : Draft(Name);

    private sealed record SharedClassListDraft(string Name, string ClassName, SortedDictionary<int, IReadOnlyList<(string Name, GameMember Member)>> Items, string Where) : Draft(Name);

    private sealed record NestedClassDraft(string Name, string ClassName, NestedClassLayout? Base, List<Draft> Children, Dictionary<string, NameOrigin> Names) : Draft(Name);

    public void AddProperty(ImmutableArray<string> nestedClassPath, string name, GameMember member, string origin) =>
        Add(nestedClassPath, new PropertyDraft(name, member), new NameOrigin(origin));

    public void AddProperty(ImmutableArray<string> nestedClassPath, string name, GameMember member, NameOrigin origin) =>
        Add(nestedClassPath, new PropertyDraft(name, member), origin);

    public void AddAction(string name, GameAction action, string origin) =>
        Add([], new MethodDraft(name, action), new NameOrigin(origin));

    public void AddSharedClass(ImmutableArray<string> nestedClassPath, string name, string className, IReadOnlyList<(string Name, GameMember Member)> members, string origin) =>
        Add(nestedClassPath, new SharedClassDraft(name, className, members, $"{type.Name}.{string.Join(".", nestedClassPath.Add(name))}"), new NameOrigin(origin));

    public void AddListItem(string name, string className, int index, IReadOnlyList<(string Name, GameMember Member)> members, string origin)
    {
        if (!_lists.TryGetValue(name, out var list))
        {
            list = new SharedClassListDraft(name, className, [], $"{type.Name}.{name}");
            if (!Claim(_names, inherited?.Names, name, new NameOrigin(origin), type.Name)) return;
            _lists[name] = list;
            _root.Add(list);
        }
        if (list.ClassName != className) errors.Add(new GenerationError($"{type.Name}.{name}: list items name different classes, {list.ClassName} and {className}."));
        if (!list.Items.TryAdd(index, members)) errors.Add(new GenerationError($"{type.Name}.{name}: two packages at index {index}."));
    }

    private void Add(ImmutableArray<string> nestedClassPath, Draft draft, NameOrigin origin)
    {
        if (nestedClassPath.IsEmpty)
        {
            if (Claim(_names, inherited?.Names, draft.Name, origin, type.Name)) _root.Add(draft);
            return;
        }
        var nestedClass = NestedClass(nestedClassPath[0], origin);
        if (nestedClass is not null && Claim(nestedClass.Names, nestedClass.Base?.Names, draft.Name, origin, nestedClass.ClassName))
            nestedClass.Children.Add(draft);
    }

    private NestedClassDraft? NestedClass(string name, NameOrigin origin)
    {
        if (_nestedClasses.TryGetValue(name, out var existing)) return existing;
        var baseNestedClass = inherited?.NestedClasses.GetValueOrDefault(name);
        if (baseNestedClass is null && !Claim(_names, inherited?.Names, name, origin, type.Name)) return null;
        if (baseNestedClass is not null) _names[name] = origin;
        var nestedClass = new NestedClassDraft(name, type.Name + name, baseNestedClass, [], []);
        _nestedClasses[name] = nestedClass;
        _root.Add(nestedClass);
        return nestedClass;
    }

    /// <summary>Claims <paramref name="name"/> for a certain scope, or reports why it can't.</summary>
    private bool Claim(Dictionary<string, NameOrigin> own, ImmutableDictionary<string, NameOrigin>? inheritedNames, string name, NameOrigin origin, string className)
    {
        if (name.TrimStart('@') == className)
        {
            errors.Add(new GenerationError($"{className}: member {name} from {origin} has its class's name; rename it."));
            return false;
        }
        if (own.TryGetValue(name, out var taken))
        {
            errors.Add(new GenerationError(taken.PackageType is { } repeated && repeated == origin.PackageType
                ? $"{className}: package type {repeated.Name} appears more than once ({taken} and {origin}), so flattening collides on {name}; give these packages a layout override."
                : $"{className}: {name} comes from both {taken} and {origin}; rename, move into a shared class, or skip one."));
            return false;
        }
        if (inheritedNames is not null && inheritedNames.TryGetValue(name, out var inheritedOrigin))
        {
            errors.Add(new GenerationError($"{className}: {name} from {origin} would hide the inherited {name} from {inheritedOrigin}; rename one."));
            return false;
        }
        own[name] = origin;
        return true;
    }

    public (ImmutableArray<GameMember> Members, ImmutableArray<GameAction> Actions, ImmutableArray<LayoutNode> Nodes, TypeLayout Info) Build(SchemaBuildState resolution)
    {
        var members = new List<GameMember>();
        var nodes = _root.Select(d => Materialize(d, resolution, members)).OfType<LayoutNode>().ToImmutableArray();
        var actions = _root.OfType<MethodDraft>().Select(m => m.Action).ToImmutableArray();
        var names = (inherited?.Names ?? ImmutableDictionary<string, NameOrigin>.Empty).SetItems(_names);
        var nestedClasses = inherited?.NestedClasses ?? ImmutableDictionary<string, NestedClassLayout>.Empty;
        foreach (var nestedClass in _nestedClasses.Values)
        {
            var childNames = (nestedClass.Base?.Names ?? ImmutableDictionary<string, NameOrigin>.Empty).SetItems(nestedClass.Names);
            nestedClasses = nestedClasses.SetItem(nestedClass.Name, new NestedClassLayout(nestedClass.ClassName, childNames));
        }
        return ([.. members], actions, nodes, new TypeLayout(names, nestedClasses));
    }

    private LayoutNode? Materialize(Draft draft, SchemaBuildState resolution, List<GameMember> members)
    {
        switch (draft)
        {
            case PropertyDraft propertyNode:
                members.Add(propertyNode.Member);
                return new PropertyNode(propertyNode.Name, propertyNode.Member);
            case MethodDraft action:
                return new MethodNode(action.Name, action.Action);
            case SharedClassDraft sharedClass:
                {
                    var shared = resolution.ShareClass(sharedClass.ClassName, sharedClass.Members, sharedClass.Where);
                    var keys = Align(shared, sharedClass.Members);
                    members.AddRange(keys);
                    return new SharedClassNode(sharedClass.Name, shared, keys);
                }
            case SharedClassListDraft list:
                {
                    if (list.Items.Keys.Select((index, position) => index == position).Any(ok => !ok))
                        errors.Add(new GenerationError($"{list.Where}: list indices must run from 0 without gaps, not {string.Join(", ", list.Items.Keys)}."));
                    var items = list.Items.Values.Select(item =>
                    {
                        var shared = resolution.ShareClass(list.ClassName, item, list.Where);
                        var keys = Align(shared, item);
                        members.AddRange(keys);
                        return keys;
                    }).ToImmutableArray();
                    var cls = resolution.ShareClass(list.ClassName, list.Items.Values.First(), list.Where);
                    return new SharedClassListNode(list.Name, cls, items);
                }
            case NestedClassDraft nestedClass:
                return new NestedClassNode(
                    nestedClass.Name,
                    nestedClass.ClassName,
                    nestedClass.Base?.ClassName,
                    resolution.SummaryOf(nestedClass.Name),
                    [.. nestedClass.Children.Select(c => Materialize(c, resolution, members)).OfType<LayoutNode>()]);
            default:
                return null;
        }
    }

    /// <summary>This place's members, in the shared class's member order.</summary>
    private static ImmutableArray<GameMember> Align(SharedClass shared, IReadOnlyList<(string Name, GameMember Member)> place) =>
        [.. shared.Members.Select(m => place.FirstOrDefault(p => p.Name == m.Name).Member).OfType<GameMember>()];
}
