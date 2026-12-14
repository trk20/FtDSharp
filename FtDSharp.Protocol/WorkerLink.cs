using System;
using System.IO;

namespace FtDSharp.Protocol;

/// <summary>Worker end of the link. Waits for each snapshot and writes the reply.</summary>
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
        var schema = new MessageWriter(map.WorkerSchema);
        schema.String(Schema.Hash);
        map.WriteLong(SharedMapLayout.WorkerReady, processId);
        return new WorkerLink(map, wake);
    }

    /// <summary>
    /// Blocks until the game publishes a new snapshot. Returns null when the game shuts the link down or its process is
    /// gone, which closes the wake pipe.
    /// </summary>
    public GameSnapshot? NextSnapshot()
    {
        while (true)
        {
            if (_wake.ReadByte() < 0 || _map.ReadInt(SharedMapLayout.Shutdown) != 0) return null;
            long seq = _map.ReadLong(SharedMapLayout.PublishSeq);
            if (seq == _handled) continue;
            _handled = seq;
            return GameSnapshot.Read(_map.Snapshot.Slice(0, _map.ReadInt(SharedMapLayout.SnapshotBytes)));
        }
    }

    /// <summary>Records the construct whose script code is about to run, or the default handle once none is.</summary>
    public void ReportRunningScript(EntityHandle<ConstructEntity> construct) =>
        _map.WriteLong(SharedMapLayout.RunningScriptOf, SharedMapLayout.RunningScript.Pack(construct));

    /// <summary>Writes the reply to the snapshot last returned by <see cref="NextSnapshot"/>.</summary>
    public void Reply(Reply reply)
    {
        _map.WriteInt(SharedMapLayout.EventBytes, reply.Write(_map.Events));
        _map.WriteLong(SharedMapLayout.DoneSeq, _handled);
    }

    public void Dispose() => _map.Dispose();
}
