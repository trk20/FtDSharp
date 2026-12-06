using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.BannedApiAnalyzers;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace FtDSharp.Projects;

/// <summary>
/// Symbols banned inside scripts, checked with the banned-API analyzer. Every finding is an error. 
/// Generated code is exempted to allow the SDK's generator to use runtime types.
/// </summary>
public sealed class BannedApis(string bannedSymbols)
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers = [new CSharpSymbolIsBannedAnalyzer()];

    private readonly AnalyzerOptions _options = new([new InMemoryText("BannedSymbols.txt", bannedSymbols)]);

    public static BannedApis Default { get; } = new(ReadEmbedded("BannedSymbols.txt"));

    internal ImmutableArray<Diagnostic> Check(Compilation compilation, IEnumerable<SyntaxTree> scriptTrees)
    {
        var checkedTrees = scriptTrees.ToHashSet();
        return [.. compilation.WithAnalyzers(Analyzers, _options)
            .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult()
            .Where(d => d.Id is "RS0030" or "RS0031" && d.Location.SourceTree is { } tree && checkedTrees.Contains(tree))];
    }

    private static string ReadEmbedded(string name)
    {
        using var stream = typeof(BannedApis).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Resource {name} is missing from {typeof(BannedApis).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed class InMemoryText(string path, string text) : AdditionalText
    {
        public override string Path => path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }
}
