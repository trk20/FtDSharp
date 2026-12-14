using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace FtDSharp.Projects;

public static class PlatformReferences
{
    /// <summary>
    /// Runtime assemblies that scripts compile against: the core library and the collections, LINQ, numerics, text and memory assemblies.
    /// The rest of the runtime is left out because much of it reaches files, 
    /// the console or the network through ordinary string parameters, such as <c>XmlDocument.Load(path)</c>, which the banned-API list
    /// can't tell apart from safe calls. The banned-API list still applies to what is left.
    /// </summary>
    private static readonly string[] ScriptAssemblies =
    [
        "System.Private.CoreLib",
        "System.Runtime",
        "System.Collections",
        "System.Collections.Immutable",
        "System.Linq",
        "System.Memory",
        "System.Numerics.Vectors",
        "System.ObjectModel",
        "System.Runtime.Intrinsics",
        "System.Runtime.Numerics",
        "System.Text.RegularExpressions",
    ];

    public static ImmutableArray<MetadataReference> ForScripts()
    {
        string runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return [.. ScriptAssemblies.Select(name =>
            (MetadataReference)MetadataReference.CreateFromFile(Path.Combine(runtimeDirectory, name + ".dll")))];
    }
}
