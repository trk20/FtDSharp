using FtDSharp.CodeGen.SchemaBuilding;

namespace FtDSharp.CodeGen.Emitting;

/// <summary>
/// Writes the game side: the kind of each block type, how each member is read from and written to the game, and how each action runs.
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
            w.Block("internal static void Register(BlockAccessRegistry table, BlockReferences blockReferences)", () =>
            {
                foreach (var type in schema.Types) w.Line($"Register{Plain(type.Name)}(table, blockReferences);");
            });
            // One method per type, so that Mono never has to compile a single method with every member in it.
            foreach (var type in schema.Types)
            {
                w.Line();
                w.Block($"private static void Register{Plain(type.Name)}(BlockAccessRegistry table, BlockReferences blockReferences)", () => Register(w, type));
            }
        });
        return [new("GeneratedBlockAccess.g.cs", w.ToString())];
    }

    private static void Register(CodeWriter w, SdkBlockClass type)
    {
        var game = TypeNames.Global(type.Game);
        w.Line($"table.Kind<{game}>(EntityKind.{Plain(type.Name)});");
        foreach (var member in type.Members.Where(m => !m.Path.IsPackagePrivate)) Member(w, game, member, $"b.{PublicPackage(member.Path)}");
        foreach (var action in type.Actions.Where(a => !a.Path.IsPackagePrivate)) Action(w, game, action, $"b.{PublicPackage(action.Path)}");
        // The game hides these packages, so their getters are built by name when the mod loads. 
        // A getter that fails to build only leaves out the members and actions behind it.
        var hiddenPackages = type.Members.Select(m => m.Path).Concat(type.Actions.Select(a => a.Path))
            .Where(p => p.IsPackagePrivate).Select(p => p.Package!).Distinct();
        foreach (var package in hiddenPackages)
        {
            var getter = $"get{package.Name}";
            w.Block($"if (table.TryPrivateGetter<{TypeNames.Global(package.DeclaringType!)}, {TypeNames.Global(package.PropertyType)}>(\"{package.Name}\", out var {getter}))", () =>
            {
                foreach (var member in type.Members.Where(m => m.Path.Package == package)) Member(w, game, member, $"{getter}(b).");
                foreach (var action in type.Actions.Where(a => a.Path.Package == package)) Action(w, game, action, $"{getter}(b).");
            });
        }
    }

    private static string PublicPackage(GamePath path) => path.Package is null ? "" : CSharpIdentifiers.Escape(path.Package.Name) + ".";

    /// <param name="owner">Expression for what holds the member, ending in a dot.</param>
    private static void Member(CodeWriter w, string game, GameMember member, string owner)
    {
        var path = member.Path;
        var access = owner + CSharpIdentifiers.Escape(path.Member.Name) + (path.ThroughVar ? "." + member.Value.VarProperty : "");
        var read = $"({game} b) => {member.Value.FromGame(access, "b")}";
        w.Line(member.Settable
            ? $"table.Member(Members.{member.Key}, {read}, (b, value) => {access} = {member.Value.ToGame("value", "b")});"
            : $"table.Member(Members.{member.Key}, {read});");
    }

    /// <summary>Writes the runner of an event trigger, which fires it by writing a non-zero value.</summary>
    /// <param name="owner">Expression for what holds the trigger, ending in a dot.</param>
    private static void Action(CodeWriter w, string game, GameAction action, string owner) =>
        w.Line($"table.Action(Actions.{action.Key}, ({game} b) => {owner}{CSharpIdentifiers.Escape(action.Path.Member.Name)}.Us = 1u);");

    private static string Plain(string name) => name.TrimStart('@');
}
