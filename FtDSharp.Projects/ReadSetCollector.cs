using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using FtDSharp.Protocol;

namespace FtDSharp.Projects;

/// <summary>
/// Finds what a project reads from the game. Members come from <see cref="ReadsAttribute"/> on the properties it references.
/// Block kinds come from its <see cref="BlockSet.OfType{T}"/> calls, and any other use of a <see cref="BlockSet"/> lists every block. 
/// A property that returns a block, such as a setting that refers to another block, lists blocks of its type, so the block it returns is in the snapshot. 
/// Reflection is banned in scripts so nothing can reach the game otherwise.
/// </summary>
internal static class ReadSetCollector
{
    public static ReadSet Collect(Compilation compilation)
    {
        var symbols = new SdkSymbols(compilation);
        var kinds = new HashSet<EntityKind>();
        var members = new HashSet<ushort>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var node in tree.GetRoot().DescendantNodesAndSelf())
            {
                if (model.GetOperation(node) is not { } operation || operation.Syntax != node) continue;
                if (operation is IPropertyReferenceOperation property)
                {
                    members.UnionWith(symbols.ReadsOf(property.Property));
                    if (property.Property.Type is INamedTypeSymbol returned && symbols.KindOf(returned) is { } kind) kinds.Add(kind);
                }
                if (SymbolEqualityComparer.Default.Equals(operation.Type, symbols.BlockSet)) kinds.Add(symbols.KindListedBy(operation));
            }
        }
        return new ReadSet(kinds, members);
    }

    private sealed class SdkSymbols(Compilation compilation)
    {
        private readonly INamedTypeSymbol? _reads = compilation.GetTypeByMetadataName(typeof(ReadsAttribute).FullName!);
        private readonly INamedTypeSymbol? _blockKind = compilation.GetTypeByMetadataName(typeof(BlockKindAttribute).FullName!);

        public INamedTypeSymbol? BlockSet { get; } = compilation.GetTypeByMetadataName(typeof(BlockSet).FullName!);

        public IEnumerable<ushort> ReadsOf(IPropertySymbol property) =>
            property.OriginalDefinition.GetAttributes()
                .Where(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, _reads))
                .SelectMany(a => a.ConstructorArguments[0].Values)
                .Select(v => (ushort)v.Value!);

        /// <summary>
        /// Kind of block that a use of a block set lists: <c>T</c> when the set's <c>OfType&lt;T&gt;</c> is called on it
        /// with a block type, and every block for any other use.
        /// </summary>
        public EntityKind KindListedBy(IOperation blockSet)
        {
            if (blockSet.Parent is IInvocationOperation { TargetMethod: { Name: nameof(FtDSharp.BlockSet.OfType) } method } invocation
                && invocation.Instance == blockSet
                && SymbolEqualityComparer.Default.Equals(method.ContainingType, BlockSet)
                && method.TypeArguments[0] is INamedTypeSymbol type
                && KindOf(type) is { } kind)
                return kind;
            return EntityKind.Block;
        }

        public EntityKind? KindOf(INamedTypeSymbol type) =>
            type.GetAttributes().FirstOrDefault(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, _blockKind)) is { } attribute
                ? (EntityKind)(ushort)attribute.ConstructorArguments[0].Value!
                : null;
    }
}
