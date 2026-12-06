using System.Text;
using FtDSharp.CodeGen.SchemaBuilding;

namespace FtDSharp.CodeGen.Reporting;

/// <summary>Writes the generation report: first the errors if any, then every type and its layout, then what was left out.</summary>
internal static class ReportWriter
{
    public static string Write(Schema schema, GenerationReport report)
    {
        var text = new StringBuilder();
        text.Append("# Generation report\n\n");
        text.Append($"Schema {schema.Hash}: {schema.Types.Length} types, {schema.Members.Count()} members, {schema.SharedClasses.Length} shared classes, {schema.Enums.Length} enums.\n\n");

        text.Append($"## Errors ({report.Errors.Length})\n\n");
        foreach (var error in report.Errors) text.Append("- ").Append(error).Append('\n');

        text.Append("\n## Types\n\n");
        foreach (var type in schema.Types)
        {
            text.Append($"### {type.Name}");
            if (type.BaseName is not null) text.Append($" : {type.BaseName}");
            text.Append($" ({type.Game.FullName}{(type.IsAbstract ? ", abstract" : "")}{(type.Store is null ? "" : $", store {type.Store}")})\n\n");
            foreach (var node in type.Layout) Node(text, node, "");
            text.Append('\n');
        }

        text.Append("## Shared classes\n\n");
        foreach (var sharedClass in schema.SharedClasses)
            text.Append($"- {sharedClass.Name}: {string.Join(", ", sharedClass.Members.Select(m => $"{m.Value.SdkType} {m.Name}"))}\n");

        text.Append("\n## Enums\n\n");
        foreach (var e in schema.Enums) text.Append($"- {e.Name} ({e.Game.FullName}{(e.IsFlags ? ", flags" : "")})\n");

        text.Append($"\n## Left out ({report.OmittedMembers.Length})\n\n");
        foreach (var byReason in report.OmittedMembers.GroupBy(d => d.Reason).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            text.Append($"### {byReason.Key} ({byReason.Count()})\n\n");
            foreach (var omitted in byReason) text.Append($"- {omitted.Type}.{omitted.Member}\n");
            text.Append('\n');
        }

        text.Append("## Notes\n\n");
        foreach (var note in report.Notes) text.Append("- ").Append(note).Append('\n');
        return text.ToString();
    }

    private static void Node(StringBuilder text, LayoutNode node, string indent)
    {
        switch (node)
        {
            case PropertyNode propertyNode:
                text.Append($"{indent}- {propertyNode.Member.Value.SdkType} {propertyNode.Name}{(propertyNode.Member.Settable ? " (settable)" : "")} ← {Path(propertyNode.Member.Path)}\n");
                break;
            case MethodNode action:
                text.Append($"{indent}- void {action.Name}() ← {Path(action.Member.Path)}\n");
                break;
            case SharedClassNode sharedClass:
                text.Append($"{indent}- {sharedClass.Class.Name} {sharedClass.Name} ← {string.Join(", ", sharedClass.Keys.Select(k => k.Path.Package?.Name).Distinct())}\n");
                break;
            case SharedClassListNode list:
                text.Append($"{indent}- {list.Class.Name}[{list.Items.Length}] {list.Name} ← {string.Join(", ", list.Items.Select(i => i.FirstOrDefault()?.Path.Package?.Name))}\n");
                break;
            case NestedClassNode nestedClass:
                text.Append($"{indent}- {nestedClass.ClassName} {nestedClass.Name}{(nestedClass.BaseClassName is null ? "" : $" : {nestedClass.BaseClassName}")}\n");
                foreach (var child in nestedClass.Children) Node(text, child, indent + "  ");
                break;
        }
    }

    private static string Path(GamePath path) =>
        path.Package is null ? path.Member.Name : $"{path.Package.Name}.{path.Member.Name}";
}
