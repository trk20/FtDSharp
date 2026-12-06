using System.Diagnostics.CodeAnalysis;

namespace FtDSharp.Projects;

/// <summary>Saved copy of a user's project.</summary>
public static class ProjectFolder
{
    private static readonly string[] BuildOutputFolders = ["bin", "obj"];

    public static bool IsSource(string relativePath)
    {
        string[] parts = relativePath.Split('/', '\\');
        return relativePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            && !parts.SkipLast(1).Any(folder => folder.StartsWith('.') || BuildOutputFolders.Contains(folder, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Snapshot of the folder's source files, skipping hidden folders, <c>bin</c> and <c>obj</c>. Returns false when a
    /// file cannot be read (happens a lot while an editor is in the middle of saving).
    /// </summary>
    public static bool TryRead(string root, [NotNullWhen(true)] out ProjectSnapshot? snapshot)
    {
        snapshot = null;
        try
        {
            var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Select(path => (Full: path, Relative: Path.GetRelativePath(root, path)))
                .Where(file => IsSource(file.Relative))
                .Select(file => new SourceFile(file.Relative, File.ReadAllText(file.Full)))
                .ToList();
            snapshot = ProjectSnapshot.Create(files);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
