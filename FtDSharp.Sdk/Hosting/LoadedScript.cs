using System.Reflection;
using System.Runtime.Loader;

namespace FtDSharp.Hosting;

/// <summary>
/// Compiled script project loaded into its own collectible context. The SDK resolves from the default context, so
/// scripts and the runtime share one copy of the SDK's types.
/// </summary>
internal sealed class LoadedScript
{
    private readonly AssemblyLoadContext _context;

    private LoadedScript(AssemblyLoadContext context, IBehaviourCatalog catalog)
    {
        _context = context;
        Catalog = catalog;
    }

    internal IBehaviourCatalog Catalog { get; }

    internal static LoadedScript Load(string name, ReadOnlySpan<byte> image)
    {
        var context = new AssemblyLoadContext(name, isCollectible: true);
        using var stream = new MemoryStream(image.ToArray());
        var assembly = context.LoadFromStream(stream);
        var marker = assembly.GetCustomAttribute<BehaviourCatalogAttribute>()
            ?? throw new InvalidOperationException($"{name} has no behaviour catalog; it was not compiled with the SDK generator.");
        return new LoadedScript(context, (IBehaviourCatalog)Activator.CreateInstance(marker.Catalog)!);
    }

    internal void Unload() => _context.Unload();
}
