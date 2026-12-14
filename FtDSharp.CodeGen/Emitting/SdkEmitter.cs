using FtDSharp.CodeGen.SchemaBuilding;

namespace FtDSharp.CodeGen.Emitting;

/// <summary>Writes the script-facing SDK: a class per block type, the shared classes, the enum mirrors and the factory.</summary>
internal static class SdkEmitter
{
    private const string Usings = "using FtDSharp.Hosting;\nusing FtDSharp.Protocol;\n";

    public static IReadOnlyList<GeneratedFile> Emit(Schema schema)
    {
        var context = new SdkContext(schema);
        var files = new List<GeneratedFile>();
        foreach (var type in schema.Types) files.Add(new($"Blocks/{Plain(type.Name)}.g.cs", EntityFile(type, context)));
        foreach (var sharedClass in schema.SharedClasses) files.Add(new($"SharedClasses/{sharedClass.Name}.g.cs", SharedClassFile(sharedClass, context)));
        files.Add(new("Enums.g.cs", EnumsFile(schema)));
        files.Add(new("BlockFactory.g.cs", FactoryFile(schema)));
        return files;
    }

    private sealed class SdkContext(Schema schema)
    {
        public Schema Schema => schema;

        /// <summary>Base classes of other nested classes, so they are virtual and not sealed.</summary>
        public HashSet<string> ExtendedNestedClasses { get; } =
            [.. schema.Types.SelectMany(t => t.Layout).OfType<NestedClassNode>().Select(c => c.BaseClassName).OfType<string>()];

        public IEnumerable<IReadOnlyList<GameMember>> PlacesOf(SharedClass sharedClass) =>
            schema.Types.SelectMany(t => Flatten(t.Layout)).SelectMany(node => node switch
            {
                SharedClassNode g when g.Class.Name == sharedClass.Name => [g.Keys],
                SharedClassListNode l when l.Class.Name == sharedClass.Name => l.Items.Select(i => (IReadOnlyList<GameMember>)i),
                _ => [],
            });

        private static IEnumerable<LayoutNode> Flatten(IEnumerable<LayoutNode> nodes) =>
            nodes.SelectMany(n => n is NestedClassNode c ? Flatten(c.Children) : [n]);
    }

    private static string EntityFile(SdkBlockClass type, SdkContext context)
    {
        var w = FileHeader.Start(context.Schema.Hash).Line(Usings).Line("namespace FtDSharp;").Line();
        if (type.Doc is { } doc) w.Doc(doc);
        var modifiers = type.IsAbstract ? "abstract " : type.IsSealed ? "sealed " : "";
        if (type.BaseName is not null) w.Line($"[BlockKind((ushort)EntityKind.{Plain(type.Name)})]");
        w.Block(type.BaseName is null ? $"public partial class {type.Name}" : $"public {modifiers}partial class {type.Name} : {type.BaseName}", () =>
        {
            if (type.BaseName is not null)
                w.Line($"{(type.IsAbstract ? "private protected" : "internal")} {type.Name}(WorkerGameState gameState, EntityHandle<BlockEntity> handle) : base(gameState, handle) {{ }}");
            foreach (var node in Ordered(type.Layout))
            {
                w.Line();
                Node(w, node, receiver: null, context);
            }
        });
        foreach (var nestedClass in type.Layout.OfType<NestedClassNode>())
        {
            w.Line();
            NestedClass(w, nestedClass, context);
        }
        return w.ToString();
    }

    private static void NestedClass(CodeWriter w, NestedClassNode nestedClass, SdkContext context)
    {
        w.Summary(nestedClass.Summary);
        var modifiers = context.ExtendedNestedClasses.Contains(nestedClass.ClassName) ? "" : "sealed ";
        var header = nestedClass.BaseClassName is null
            ? $"public {modifiers}partial class {nestedClass.ClassName}"
            : $"public {modifiers}partial class {nestedClass.ClassName} : {nestedClass.BaseClassName}";
        w.Block(header, () =>
        {
            if (nestedClass.BaseClassName is null)
            {
                w.Line($"internal {nestedClass.ClassName}(Block block) => Block = block;");
                w.Line();
                w.Line("internal Block Block { get; }");
            }
            else
            {
                w.Line($"internal {nestedClass.ClassName}(Block block) : base(block) {{ }}");
            }
            foreach (var child in Ordered(nestedClass.Children))
            {
                w.Line();
                Node(w, child, receiver: "Block", context);
            }
        });
    }

    /// <param name="receiver">Expression for the block to read members from; null inside the block's own class.</param>
    private static void Node(CodeWriter w, LayoutNode node, string? receiver, SdkContext context)
    {
        var block = receiver ?? "this";
        var on = receiver is null ? "" : receiver + ".";
        switch (node)
        {
            case PropertyNode propertyNode:
                Property(w, propertyNode.Name, propertyNode.Member.Value, propertyNode.Member.Settable, propertyNode.Member.Doc, [propertyNode.Member.Key], block,
                    $"{on}Read(Members.{propertyNode.Member.Key})", value => $"{on}Write(Members.{propertyNode.Member.Key}, {value})");
                break;
            case MethodNode method:
                w.Doc(method.Action.Doc);
                w.Line($"public void {method.Name}() => {on}Invoke(Actions.{method.Action.Key});");
                break;
            case SharedClassNode sharedClass:
                SharedClassKeys(w, sharedClass.Name, sharedClass.Class, sharedClass.Keys);
                w.Summary(sharedClass.Class.Summary);
                w.Line($"public {sharedClass.Class.Name} {sharedClass.Name} => field ??= new({block}, {Plain(sharedClass.Name)}SharedClassKeys);");
                break;
            case SharedClassListNode list:
                for (int i = 0; i < list.Items.Length; i++) SharedClassKeys(w, $"{Plain(list.Name)}{i}", list.Class, list.Items[i]);
                w.Summary(list.Class.Summary);
                var items = string.Join(", ", Enumerable.Range(0, list.Items.Length).Select(i => $"new({block}, {Plain(list.Name)}{i}SharedClassKeys)"));
                w.Line($"public IReadOnlyList<{list.Class.Name}> {list.Name} => field ??= [{items}];");
                break;
            case NestedClassNode nestedClass:
                var isOverride = nestedClass.BaseClassName is not null;
                var modifier = isOverride ? "override " : context.ExtendedNestedClasses.Contains(nestedClass.ClassName) ? "virtual " : "";
                w.Summary(nestedClass.Summary);
                w.Line($"public {modifier}{nestedClass.ClassName} {nestedClass.Name} => field ??= new({block});");
                break;
        }
    }

    private static void SharedClassKeys(CodeWriter w, string name, SharedClass sharedClass, IReadOnlyList<GameMember> keys) =>
        w.Line($"private static readonly {sharedClass.Name}.SharedClassKeys {Plain(name)}SharedClassKeys = new({string.Join(", ", keys.Select(k => $"Members.{k.Key}"))});");

    /// <param name="block">Expression for the block instance that holds the member.</param>
    private static void Property(CodeWriter w, string name, MemberType value, bool settable, DocComment doc, IEnumerable<string> keys, string block, string read, Func<string, string> write)
    {
        w.Doc(doc);
        w.Line($"[Reads({string.Join(", ", keys.Select(k => $"MemberIds.{k}"))})]");
        w.Block($"public {value.SdkType} {name}", () =>
        {
            w.Line($"get => {value.ToSdk(read, block)};");
            if (settable) w.Line($"set => {write(value.ToProtocol("value"))};");
        });
    }

    private static string SharedClassFile(SharedClass sharedClass, SdkContext context)
    {
        var w = FileHeader.Start(context.Schema.Hash).Line(Usings).Line("namespace FtDSharp;").Line();
        var places = context.PlacesOf(sharedClass).ToList();
        w.Summary(sharedClass.Summary);
        w.Block($"public sealed partial class {sharedClass.Name}", () =>
        {
            w.Line("private readonly Block _block;");
            w.Line("private readonly SharedClassKeys _slots;");
            w.Line();
            w.Block($"internal {sharedClass.Name}(Block block, SharedClassKeys slots)", () =>
            {
                w.Line("_block = block;");
                w.Line("_slots = slots;");
            });
            for (int i = 0; i < sharedClass.Members.Length; i++)
            {
                var member = sharedClass.Members[i];
                var keys = places.Where(p => p.Count > i).Select(p => p[i].Key);
                w.Line();
                Property(w, member.Name, member.Value, member.Settable, member.Doc, keys, "_block",
                    $"_block.Read(_slots.{Plain(member.Name)})", value => $"_block.Write(_slots.{Plain(member.Name)}, {value})");
            }
            w.Line();
            w.Summary("Keys of this shared class's members in one of the places it appears.");
            w.Line($"internal sealed record SharedClassKeys({string.Join(", ", sharedClass.Members.Select(m => $"{m.Value.KeyType} {Plain(m.Name)}"))});");
        });
        return w.ToString();
    }

    private static string EnumsFile(Schema schema)
    {
        var w = FileHeader.Start(schema.Hash).Line("namespace FtDSharp;").Line();
        // The game names enum values but doesn't describe them.
        w.Line("#pragma warning disable CS1591").Line();
        foreach (var e in schema.Enums)
        {
            if (schema.EnumSummaries.TryGetValue(e.Name, out var summary)) w.Summary(summary);
            if (e.IsFlags) w.Line("[System.Flags]");
            w.Block($"public enum {e.Name} : {e.Underlying}", () =>
            {
                foreach (var value in e.Values) w.Line($"{value.Name} = {value.Value},");
            });
            w.Line();
        }
        return w.ToString();
    }

    private static string FactoryFile(Schema schema)
    {
        var w = FileHeader.Start(schema.Hash).Line(Usings).Line("namespace FtDSharp;").Line();
        w.Summary("Makes the SDK object for a block of each kind, so the runtime needs no reflection.");
        w.Block("internal static class BlockFactory", () =>
        {
            w.Block("internal static Block Create(EntityKind kind, WorkerGameState gameState, EntityHandle<BlockEntity> handle) => kind switch", () =>
            {
                foreach (var type in schema.Types.Where(t => !t.IsAbstract && t.BaseName is not null))
                    w.Line($"EntityKind.{Plain(type.Name)} => new {type.Name}(gameState, handle),");
                w.Line("_ => new Block(gameState, handle),");
            }, close: "};");
        });
        return w.ToString();
    }

    /// <summary>Properties first, then methods, then everything else (shared classes, lists, nested classes), each group sorted by name.</summary>
    private static IEnumerable<LayoutNode> Ordered(IEnumerable<LayoutNode> nodes) =>
        nodes.OrderBy(n => n switch { PropertyNode => 0, MethodNode => 1, _ => 2 }).ThenBy(n => Plain(n.Name), StringComparer.Ordinal);

    private static string Plain(string name) => name.TrimStart('@');
}
