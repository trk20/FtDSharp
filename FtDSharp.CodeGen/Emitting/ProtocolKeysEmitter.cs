using FtDSharp.CodeGen.SchemaBuilding;

namespace FtDSharp.CodeGen.Emitting;

/// <summary>
/// Writes the keys that both ends share: entity kinds, member ids, typed member keys and the schema hash.
/// </summary>
internal static class ProtocolKeysEmitter
{
    public static IReadOnlyList<GeneratedFile> Emit(Schema schema) =>
    [
        new("EntityKind.g.cs", Kinds(schema)),
        new("Members.g.cs", Members(schema)),
        new("Actions.g.cs", Actions(schema)),
    ];

    private static string Kinds(Schema schema)
    {
        var w = FileHeader.Start(schema.Hash).Line("namespace FtDSharp.Protocol;").Line();
        w.Summary("Kind of block: one per SDK block class.");
        w.Block("public enum EntityKind : ushort", () =>
        {
            w.Line("None = 0,");
            for (int i = 0; i < schema.Types.Length; i++) w.Line($"{Plain(schema.Types[i].Name)} = {i + 1},");
        });
        w.Line();
        w.Block("public static partial class Schema", () =>
        {
            w.Summary("Hash of every kind and member key, compared by the game and the worker when the link opens.");
            w.Line($"public const string Hash = \"{schema.Hash}\";");
            w.Line();
            w.Summary("Kind whose members a kind inherits, or null for Block.");
            w.Block("public static EntityKind? BaseOf(EntityKind kind) => kind switch", () =>
            {
                foreach (var type in schema.Types.Where(t => t.BaseName is not null))
                    w.Line($"EntityKind.{Plain(type.Name)} => EntityKind.{Plain(type.BaseName!)},");
                w.Line("_ => null,");
            }, close: "};");
        });
        return w.ToString();
    }

    private static string Members(Schema schema)
    {
        var w = FileHeader.Start(schema.Hash).Line("namespace FtDSharp.Protocol;").Line();
        var members = schema.Members.OrderBy(m => m.Key, StringComparer.Ordinal).ToList();
        w.Summary("Member ids as constants for attributes.");
        w.Block("public static class MemberIds", () =>
        {
            foreach (var m in members) w.Line($"public const ushort {m.Key} = {schema.Ids[m.Key]};");
        });
        w.Line();
        w.Block("public static partial class Members", () =>
        {
            foreach (var m in members)
                w.Line($"public static readonly {m.Value.KeyType} {m.Key} = new(MemberIds.{m.Key}, EntityKind.{Plain(m.Owner)});");
            w.Line();
            w.Summary("Key with the given id so a column gets the correct value type.");
            w.Block("public static MemberKey ById(ushort id) => id switch", () =>
            {
                foreach (var m in members) w.Line($"MemberIds.{m.Key} => {m.Key},");
                w.Line("_ => throw new System.ArgumentOutOfRangeException(nameof(id), id, \"No member has this id.\"),");
            }, close: "};");
        });
        return w.ToString();
    }

    private static string Actions(Schema schema)
    {
        var w = FileHeader.Start(schema.Hash).Line("namespace FtDSharp.Protocol;").Line();
        var actions = schema.Actions.OrderBy(a => a.Key, StringComparer.Ordinal).ToList();
        w.Block("public static partial class Actions", () =>
        {
            foreach (var a in actions)
                w.Line($"public static readonly ActionKey<NoArgument> {a.Key} = new({schema.ActionIds[a.Key]}, EntityKind.{Plain(a.Owner)});");
            w.Line();
            w.Block("private static partial ActionKey? GeneratedById(ushort id) => id switch", () =>
            {
                foreach (var a in actions) w.Line($"{schema.ActionIds[a.Key]} => {a.Key},");
                w.Line("_ => null,");
            }, close: "};");
        });
        return w.ToString();
    }

    private static string Plain(string name) => name.TrimStart('@');
}
