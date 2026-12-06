using Microsoft.CodeAnalysis.CSharp;

namespace FtDSharp.CodeGen.SchemaBuilding;

internal static class CSharpIdentifiers
{
    public static string Escape(string name) =>
        SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

    public static bool IsValid(string name) => SyntaxFacts.IsValidIdentifier(name.TrimStart('@'));
}
