using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Text;

namespace FtDSharp.Projects;

/// <summary>Serialization of a project snapshot for storage in a blueprint.</summary>
public static class ProjectArchive
{
    private const byte FormatVersion = 1;

    public static byte[] Pack(ProjectSnapshot snapshot)
    {
        var packed = new MemoryStream();
        packed.WriteByte(FormatVersion);
        using (var compressor = new ZstandardStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        using (var writer = new BinaryWriter(compressor, Encoding.UTF8))
        {
            writer.Write(snapshot.Files.Length);
            foreach (var file in snapshot.Files)
            {
                writer.Write(file.Path);
                writer.Write(file.Text);
            }
        }
        return packed.ToArray();
    }

    public static bool TryUnpack(byte[] packed, [NotNullWhen(true)] out ProjectSnapshot? snapshot)
    {
        snapshot = null;
        if (packed.Length == 0 || packed[0] != FormatVersion) return false;
        try
        {
            using var decompressor = new ZstandardStream(new MemoryStream(packed, 1, packed.Length - 1), CompressionMode.Decompress);
            using var reader = new BinaryReader(decompressor, Encoding.UTF8);
            int count = reader.ReadInt32();
            if (count < 0) return false;
            var files = new List<SourceFile>();
            for (int i = 0; i < count; i++)
                files.Add(new SourceFile(reader.ReadString(), reader.ReadString()));
            snapshot = ProjectSnapshot.Create(files);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or FormatException)
        {
            return false;
        }
    }
}
