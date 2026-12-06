using FtDSharp.CodeGen.SchemaBuilding;

namespace FtDSharp.CodeGen.Emitting;

/// <summary>
/// Writes the game side: how each kind of block is found, and how each member is read from and written to the game.
/// </summary>
internal static class BlockAccessEmitter
{
    public static IReadOnlyList<GeneratedFile> Emit(Schema schema)
    {
        var w = FileHeader.Start(schema.Hash).Line("using FtDSharp.Protocol;").Line().Line("namespace FtDSharp.Mod;").Line();
        w.Summary("Game side of the generated schema.");
        w.Block("internal static partial class GeneratedBlockAccess", () =>
        {
            foreach (var set in schema.Enums.Where(e => e.IsEnumLikeClass))
            {
                var game = TypeNames.Global(set.Game);
                w.Line($"internal static readonly {game}[] {set.Name}Values = [{string.Join(", ", set.Values.Select(v => $"{game}.{v.GameName}"))}];");
                w.Line();
            }
            w.Block("internal static void Register(BlockAccessRegistry table)", () =>
            {
                foreach (var type in schema.Types) w.Line($"Register{Plain(type.Name)}(table);");
            });
            // One method per type, so that Mono never has to compile a single method with every member in it.
            foreach (var type in schema.Types)
            {
                w.Line();
                w.Block($"private static void Register{Plain(type.Name)}(BlockAccessRegistry table)", () => Register(w, type));
            }
        });
        return [new("GeneratedBlockAccess.g.cs", w.ToString())];
    }

    private static void Register(CodeWriter w, SdkBlockClass type)
    {
        var game = TypeNames.Global(type.Game);
        w.Line(type.Store is null
            ? $"table.Kind<{game}>(EntityKind.{Plain(type.Name)});"
            : $"table.Kind<{game}>(EntityKind.{Plain(type.Name)}, storage => storage.{type.Store});");
        foreach (var member in type.Members)
        {
            var path = member.Path;
            var access = "b."
                + (path.Package is null ? "" : CSharpIdentifiers.Escape(path.Package.Name) + ".")
                + CSharpIdentifiers.Escape(path.Member.Name)
                + (path.ThroughVar ? ".Us" : "");
            var read = $"({game} b) => {member.Value.FromGame(access)}";
            w.Line(member.Settable
                ? $"table.Member(Members.{member.Key}, {read}, (b, value) => {access} = {member.Value.ToGame("value")});"
                : $"table.Member(Members.{member.Key}, {read});");
        }
    }

    private static string Plain(string name) => name.TrimStart('@');
}
