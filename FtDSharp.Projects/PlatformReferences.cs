using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace FtDSharp.Projects;

public static class PlatformReferences
{
    /// <summary>
    /// Compile references to every managed System assembly of the running runtime. 
    /// Scripts compile against all of them but the banned-API list limits what they can actually use.
    /// </summary>
    public static ImmutableArray<MetadataReference> OfRunningRuntime()
    {
        string runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return [.. Directory.EnumerateFiles(runtimeDirectory, "System*.dll")
            .Append(Path.Combine(runtimeDirectory, "netstandard.dll"))
            .Where(IsManaged)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
    }

    private static bool IsManaged(string path)
    {
        try
        {
            System.Reflection.AssemblyName.GetAssemblyName(path);
            return true;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }
}
