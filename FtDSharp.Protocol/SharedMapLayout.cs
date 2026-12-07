namespace FtDSharp.Protocol;

/// <summary>
/// Layout of the shared map. A header of sequence numbers and sizes, then the game's snapshot region, then the worker's
/// event region. Each side writes only its own fields and the sequence numbers are written last, with release semantics.
/// </summary>
internal static class SharedMapLayout
{
    internal const int SnapshotOffset = 4096;
    internal const int SnapshotCapacity = 16 << 20;
    internal const int EventOffset = SnapshotOffset + SnapshotCapacity;
    internal const int EventCapacity = 16 << 20;
    internal const long MapBytes = EventOffset + (long)EventCapacity;

    // Written by the game.
    internal const int PublishSeq = 0;
    internal const int SnapshotBytes = 8;
    internal const int Shutdown = 12;

    // Written by the worker on a separate cache line.
    internal const int DoneSeq = 64;
    internal const int EventBytes = 72;
    /// <summary>Handle of the construct whose script code the worker is running, packed by <see cref="RunningScript"/>.</summary>
    internal const int RunningScriptOf = 80;
    internal const int WorkerReady = 128;

    /// <summary>Worker's <see cref="Schema.Hash"/>, written before <see cref="WorkerReady"/>.</summary>
    internal const int WorkerSchema = 192;
    internal const int WorkerSchemaCapacity = 256;

    internal static class RunningScript
    {
        internal static long Pack(EntityHandle<ConstructEntity> construct) => ((long)construct.Index << 32) | (uint)construct.Generation;

        internal static EntityHandle<ConstructEntity> Unpack(long packed) => new((int)(packed >> 32), (int)packed);
    }
}
