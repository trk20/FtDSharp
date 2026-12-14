using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace FtDSharp.Generators;

/// <summary>
/// Analyzer that bans library members whose signature reaches past the banned-API list. 
/// The normal list bans naming a type, but a member that returns or takes a banned type hands it over without naming it like <c>Type.Assembly</c> does.
/// Namespaces and types banned in <c>BannedSymbols.txt</c> count, and so does <see cref="Type"/>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BannedSignatureAnalyzer : DiagnosticAnalyzer
{
    private const string BannedSymbolsFile = "BannedSymbols.txt";
    private const string SystemType = "T:System.Type";

    private static readonly DiagnosticDescriptor UsesBannedType = new(
        "FTD0003",
        "Member uses a banned type",
        "'{0}' is not available in scripts, because its signature uses '{1}', which is banned",
        "Banned APIs",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    // Scripts may name types (typeof, generics) but not hand a Type to a library: members that take one are how code gets
    // created or called by name (Activator, Delegate.CreateDelegate, TypeDescriptor.CreateInstance), and the runtime
    // keeps adding more of them.
    private static readonly DiagnosticDescriptor UsesSystemType = new(
        "FTD0004",
        "Member takes or returns a Type",
        "'{0}' is not available in scripts, because it takes or returns a System.Type. Use a type argument or a type pattern instead.",
        "Banned APIs",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [UsesBannedType, UsesSystemType];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var bannedTypes = BannedTypes.Read(start.Options.AdditionalFiles, start.CancellationToken);
            start.RegisterOperationAction(
                operation => Check(operation, bannedTypes),
                OperationKind.Invocation, OperationKind.ObjectCreation, OperationKind.MethodReference,
                OperationKind.PropertyReference, OperationKind.FieldReference, OperationKind.EventReference,
                OperationKind.Unary, OperationKind.Binary, OperationKind.Increment, OperationKind.Decrement,
                OperationKind.CompoundAssignment, OperationKind.Conversion);
        });
    }

    private static void Check(OperationAnalysisContext context, BannedTypes bannedTypes)
    {
        if (ReferencedMember(context.Operation) is not { } member) return;
        if (SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, context.Compilation.Assembly)) return;

        // The generic definition's signature, so that a List<Type> stays usable while a member declared with Type does not.
        var signature = SignatureOf(member.OriginalDefinition).ToArray();
        var location = context.Operation.Syntax.GetLocation();
        string memberName = member.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);
        if (signature.SelectMany(Mentioned).FirstOrDefault(bannedTypes.Contains) is { } banned)
        {
            context.ReportDiagnostic(Diagnostic.Create(UsesBannedType, location, memberName, banned.ToDisplayString()));
        }
        else if (signature.SelectMany(Mentioned).Any(IsSystemType))
        {
            context.ReportDiagnostic(Diagnostic.Create(UsesSystemType, location, memberName));
        }
    }

    private static ISymbol? ReferencedMember(IOperation operation) => operation switch
    {
        IInvocationOperation invocation => invocation.TargetMethod,
        IObjectCreationOperation creation => creation.Constructor,
        IMemberReferenceOperation reference => reference.Member,
        IUnaryOperation unary => unary.OperatorMethod,
        IBinaryOperation binary => binary.OperatorMethod,
        IIncrementOrDecrementOperation step => step.OperatorMethod,
        ICompoundAssignmentOperation compound => compound.OperatorMethod,
        IConversionOperation conversion => conversion.OperatorMethod,
        _ => null,
    };

    private static IEnumerable<ITypeSymbol> SignatureOf(ISymbol member) => member switch
    {
        IMethodSymbol method => method.Parameters.Select(p => p.Type).Prepend(method.ReturnType),
        IPropertySymbol property => property.Parameters.Select(p => p.Type).Prepend(property.Type),
        IFieldSymbol field => [field.Type],
        IEventSymbol @event => [@event.Type],
        _ => [],
    };

    /// <summary>The type and every type that it is built from: element types, pointed-at types and type arguments.</summary>
    private static IEnumerable<ITypeSymbol> Mentioned(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => Mentioned(array.ElementType),
        IPointerTypeSymbol pointer => Mentioned(pointer.PointedAtType),
        INamedTypeSymbol named => named.TypeArguments.SelectMany(Mentioned).Prepend(named),
        _ => [],
    };

    private static bool IsSystemType(ITypeSymbol type) =>
        DocumentationCommentId.CreateDeclarationId(type.OriginalDefinition) == SystemType;

    /// <summary>Namespaces and types banned by <c>N:</c> and <c>T:</c> entries. A banned namespace includes its children.</summary>
    private sealed class BannedTypes(ImmutableArray<string> namespaces, ImmutableHashSet<string> typeIds)
    {
        public static BannedTypes Read(ImmutableArray<AdditionalText> files, System.Threading.CancellationToken cancellation)
        {
            var entries = files
                .Where(file => string.Equals(Path.GetFileName(file.Path), BannedSymbolsFile, StringComparison.OrdinalIgnoreCase))
                .SelectMany(file => file.GetText(cancellation)?.Lines.Select(line => line.ToString()) ?? [])
                .Select(line => line.Split(';')[0].Trim())
                .ToArray();
            return new BannedTypes(
                [.. entries.Where(e => e.StartsWith("N:", StringComparison.Ordinal)).Select(e => e.Substring(2))],
                [.. entries.Where(e => e.StartsWith("T:", StringComparison.Ordinal))]);
        }

        public bool Contains(ITypeSymbol type)
        {
            for (var current = type.OriginalDefinition; current is not null; current = current.ContainingType)
            {
                if (DocumentationCommentId.CreateDeclarationId(current) is { } id && typeIds.Contains(id)) return true;
            }
            string ns = type.ContainingNamespace?.ToDisplayString() ?? "";
            return namespaces.Any(banned => ns == banned || ns.StartsWith(banned + ".", StringComparison.Ordinal));
        }
    }
}
