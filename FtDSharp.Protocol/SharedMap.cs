using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

namespace FtDSharp.Protocol;

/// <summary>
/// Memory shared by host and worker, with typed access to the header fields. On Windows it is a named map in memory.
/// .NET doesn't seem to have named maps on other platforms, so the fallback is a file.
/// The fallback file is placed in <c>/dev/shm</c> when that exists to keep it in memory instead of on disk.
/// </summary>
internal sealed unsafe class SharedMap : IDisposable
{
    private static readonly bool UsesNamedMaps = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly byte* _base;

    /// <summary>
    /// Name or path that the worker opens the map with. Map name on Windows, file path otherwise.
    /// </summary>
    internal string Location { get; }

    private SharedMap(MemoryMappedFile file, string location)
    {
        _file = file;
        _view = file.CreateViewAccessor();
        Location = location;
        byte* pointer = null;
        _view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
        _base = pointer;
    }

    // New named maps and newly extended files are zero-filled.
    internal static SharedMap Create(int hostProcessId)
    {
        string name = $"ftdsharp-{hostProcessId}-{Guid.NewGuid():N}";
        if (UsesNamedMaps) return new SharedMap(MemoryMappedFile.CreateNew(name, SharedMapLayout.MapBytes), name);

        string directory = Directory.Exists("/dev/shm") ? "/dev/shm" : Path.GetTempPath();
        string path = Path.Combine(directory, name + ".map");
        using (var stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite))
            stream.SetLength(SharedMapLayout.MapBytes);
        return OpenFile(path);
    }

    internal static SharedMap Open(string location) =>
        UsesNamedMaps
            ? new SharedMap(MemoryMappedFile.OpenExisting(location, MemoryMappedFileRights.ReadWrite), location)
            : OpenFile(location);

    private static SharedMap OpenFile(string path) =>
        new(MemoryMappedFile.CreateFromFile(path, FileMode.Open, null, SharedMapLayout.MapBytes, MemoryMappedFileAccess.ReadWrite), path);

    /// <summary>
    /// Deletes the map's file if it has one. 
    /// Mapping stays valid as long as either side has it open, and the memory is freed once both close it, even if they crash.
    /// </summary>
    internal void DeleteFile()
    {
        if (!UsesNamedMaps) File.Delete(Location);
    }

    internal Span<byte> Snapshot => new(_base + SharedMapLayout.SnapshotOffset, SharedMapLayout.SnapshotCapacity);
    internal Span<byte> Events => new(_base + SharedMapLayout.EventOffset, SharedMapLayout.EventCapacity);
    internal Span<byte> WorkerSchema => new(_base + SharedMapLayout.WorkerSchema, SharedMapLayout.WorkerSchemaCapacity);

    internal long ReadLong(int offset) => Volatile.Read(ref *(long*)(_base + offset));
    internal void WriteLong(int offset, long value) => Volatile.Write(ref *(long*)(_base + offset), value);
    internal int ReadInt(int offset) => Volatile.Read(ref *(int*)(_base + offset));
    internal void WriteInt(int offset, int value) => Volatile.Write(ref *(int*)(_base + offset), value);

    public void Dispose()
    {
        _view.SafeMemoryMappedViewHandle.ReleasePointer();
        _view.Dispose();
        _file.Dispose();
    }
}
