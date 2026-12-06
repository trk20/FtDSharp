using FtDSharp.CodeGen.SchemaBuilding;

namespace FtDSharp.CodeGen.Emitting;

/// <summary>
/// Writes the game side: the kind of each block type, and how each member is read from and written to the game.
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
        w.Line($"table.Kind<{game}>(EntityKind.{Plain(type.Name)});");
        foreach (var member in type.Members.Where(m => !m.Path.IsPackagePrivate))
        {
            var package = member.Path.Package is null ? "" : CSharpIdentifiers.Escape(member.Path.Package.Name) + ".";
            Member(w, game, member, $"b.{package}");
        }
        // The game hides these packages, so their getters are built by name when the mod loads. 
        // A getter that fails to build only leaves out the members behind it.
        foreach (var byPackage in type.Members.Where(m => m.Path.IsPackagePrivate).GroupBy(m => m.Path.Package!))
        {
            var package = byPackage.Key;
            var getter = $"get{package.Name}";
            w.Block($"if (table.TryPrivateGetter<{TypeNames.Global(package.DeclaringType!)}, {TypeNames.Global(package.PropertyType)}>(\"{package.Name}\", out var {getter}))", () =>
            {
                foreach (var member in byPackage) Member(w, game, member, $"{getter}(b).");
            });
        }
    }

    /// <param name="owner">Expression for what holds the member, ending in a dot.</param>
    private static void Member(CodeWriter w, string game, GameMember member, string owner)
    {
        var path = member.Path;
        var access = owner + CSharpIdentifiers.Escape(path.Member.Name) + (path.ThroughVar ? "." + member.Value.VarProperty : "");
        var read = $"({game} b) => {member.Value.FromGame(access)}";
        w.Line(member.Settable
            ? $"table.Member(Members.{member.Key}, {read}, (b, value) => {access} = {member.Value.ToGame("value")});"
            : $"table.Member(Members.{member.Key}, {read});");
    }

    private static string Plain(string name) => name.TrimStart('@');
}
