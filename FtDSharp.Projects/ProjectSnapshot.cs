using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace FtDSharp.Projects;

public readonly record struct SourceFile(string Path, string Text);

public readonly record struct ContentHash(string Hex)
{
    /// <summary>Git-style short hash (eg 3fa9c2e81b07).</summary>
    public string Short => Hex[..12]; // note: maybe an integrated git interface would be useful (script VCS?)
}

public sealed class ProjectSnapshot
{
    private ProjectSnapshot(ImmutableArray<SourceFile> files, ContentHash hash)
    {
        Files = files;
        Hash = hash;
    }

    public ImmutableArray<SourceFile> Files { get; }
    public ContentHash Hash { get; }

    /// <summary>Snapshot in canonical order so the same files produce the same hash on any OS and in any enumeration order.</summary>
    public static ProjectSnapshot Create(IEnumerable<SourceFile> files)
    {
        var ordered = files
            .Select(file => file with { Path = file.Path.Replace('\\', '/') })
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToImmutableArray();
        return new ProjectSnapshot(ordered, HashOf(ordered));
    }

    private static ContentHash HashOf(ImmutableArray<SourceFile> files)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[sizeof(int)];
        foreach (var file in files)
        {
            foreach (string part in (ReadOnlySpan<string>)[file.Path, file.Text])
            {
                byte[] bytes = Encoding.UTF8.GetBytes(part);
                // Length prefix to prevent ("ab", "c") and ("a", "bc") from producing the same hash.
                BitConverter.TryWriteBytes(length, bytes.Length);
                sha.AppendData(length);
                sha.AppendData(bytes);
            }
        }
        return new ContentHash(Convert.ToHexStringLower(sha.GetHashAndReset()));
    }
}
