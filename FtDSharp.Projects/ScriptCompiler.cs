using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace FtDSharp.Projects;

public enum Severity { Warning, Error }

public readonly record struct ScriptDiagnostic(Severity Severity, string Id, string Message, string Path, int Line, int Column)
{
    public override string ToString() => $"{Path}({Line},{Column}): {Severity.ToString().ToLowerInvariant()} {Id}: {Message}";
}

/// <summary>Outcome of a compile. <see cref="ReadSet"/> is what the project reads from the game, empty when it failed.</summary>
public sealed record CompileResult(ImmutableArray<ScriptDiagnostic> Diagnostics, ImmutableArray<byte>? Assembly, FtDSharp.Protocol.ReadSet ReadSet)
{
    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(Assembly))]
    public bool Succeeded => Assembly is not null;

    public IEnumerable<ScriptDiagnostic> Errors => Diagnostics.Where(d => d.Severity == Severity.Error);
}

/// <summary>
/// Compiles a project snapshot: generators -> banned-API -> emit -> read set. 
/// Projects that use a banned API don't produce an assembly even if they compile successfully.
/// </summary>
public sealed class ScriptCompiler(
    ImmutableArray<MetadataReference> references,
    ImmutableArray<IIncrementalGenerator> generators,
    BannedApis bannedApis)
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        nullableContextOptions: NullableContextOptions.Enable,
        allowUnsafe: false);

    public CompileResult Compile(ProjectSnapshot snapshot)
    {
        var trees = snapshot.Files
            .Select(file => CSharpSyntaxTree.ParseText(SourceText.From(file.Text, System.Text.Encoding.UTF8), ParseOptions, file.Path))
            .ToArray();
        var compilation = CSharpCompilation.Create("Script_" + snapshot.Hash.Short, trees, references, CompilationOptions);

        CSharpGeneratorDriver
            .Create([.. generators.Select(GeneratorExtensions.AsSourceGenerator)], parseOptions: ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var generatorDiagnostics);
        var bannedApiDiagnostics = bannedApis.Check(generated, trees);

        using var image = new MemoryStream();
        var emitted = generated.Emit(image);
        var diagnostics = generatorDiagnostics
            .Select(d => Describe(d, d.Severity == DiagnosticSeverity.Error))
            .Concat(bannedApiDiagnostics.Select(d => Describe(d, isError: true)))
            .Concat(emitted.Diagnostics
                .Where(d => d.Severity >= DiagnosticSeverity.Warning)
                .Select(d => Describe(d, d.Severity == DiagnosticSeverity.Error)))
            .ToImmutableArray();
        bool succeeded = emitted.Success && diagnostics.All(d => d.Severity != Severity.Error);
        return succeeded
            ? new CompileResult(diagnostics, [.. image.ToArray()], ReadSetCollector.Collect(generated))
            : new CompileResult(diagnostics, null, FtDSharp.Protocol.ReadSet.Empty);
    }

    private static ScriptDiagnostic Describe(Diagnostic diagnostic, bool isError)
    {
        var span = diagnostic.Location.GetLineSpan();
        return new ScriptDiagnostic(
            isError ? Severity.Error : Severity.Warning,
            diagnostic.Id,
            diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture),
            span.Path,
            span.StartLinePosition.Line + 1,
            span.StartLinePosition.Character + 1);
    }
}
