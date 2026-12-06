namespace FtDSharp.Protocol;

/// <summary>
/// Layout of the shared map. A header of sequence numbers and sizes, then the game's frame region, then the worker's
/// event region. Each side writes only its own fields and the sequence numbers are written last, with release semantics.
/// </summary>
internal static class SharedMapLayout
{
    internal const int FrameOffset = 4096;
    internal const int FrameCapacity = 16 << 20;
    internal const int EventOffset = FrameOffset + FrameCapacity;
    internal const int EventCapacity = 16 << 20;
    internal const long MapBytes = EventOffset + (long)EventCapacity;

    // Written by the game.
    internal const int PublishSeq = 0;
    internal const int FrameBytes = 8;
    internal const int Shutdown = 12;

    // Written by the worker on a separate cache line.
    internal const int DoneSeq = 64;
    internal const int EventBytes = 72;
    internal const int WorkerReady = 128;
}
