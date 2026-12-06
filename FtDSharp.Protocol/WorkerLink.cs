using System;
using System.Collections.Generic;
using System.IO;

namespace FtDSharp.Protocol;

/// <summary>Worker end of the link. Waits for each frame and writes the reply.</summary>
public sealed class WorkerLink : IDisposable
{
    private readonly SharedMap _map;
    private readonly Stream _wake;
    private long _handled;

    private WorkerLink(SharedMap map, Stream wake)
    {
        _map = map;
        _wake = wake;
    }

    /// <summary>Opens the map that the game created, and tells the game the worker is ready.</summary>
    public static WorkerLink Open(string mapLocation, Stream wake, int processId)
    {
        var map = SharedMap.Open(mapLocation);
        map.WriteLong(SharedMapLayout.WorkerReady, processId);
        return new WorkerLink(map, wake);
    }

    /// <summary>
    /// Blocks until the game publishes a new frame. Returns null when the game shuts the link down or its process is
    /// gone, which closes the wake pipe.
    /// </summary>
    public Frame? NextFrame()
    {
        while (true)
        {
            if (_wake.ReadByte() < 0 || _map.ReadInt(SharedMapLayout.Shutdown) != 0) return null;
            long seq = _map.ReadLong(SharedMapLayout.PublishSeq);
            if (seq == _handled) continue;
            _handled = seq;
            return Frame.Read(_map.Frame.Slice(0, _map.ReadInt(SharedMapLayout.FrameBytes)));
        }
    }

    /// <summary>Writes the reply to the frame last returned by <see cref="NextFrame"/>.</summary>
    public void Reply(IReadOnlyList<WorkerEvent> events)
    {
        _map.WriteInt(SharedMapLayout.EventBytes, EventSerializer.Write(_map.Events, events));
        _map.WriteLong(SharedMapLayout.DoneSeq, _handled);
    }

    public void Dispose() => _map.Dispose();
}
