using System;
using System.Collections.Generic;

namespace FtDSharp.Protocol;

/// <summary>Request from the game to the worker for a frame.</summary>
public abstract class Request
{
    private protected Request() { }

    private protected abstract int Kind { get; }

    private protected abstract void WritePayload(ref WireWriter writer);

    internal void Write(ref WireWriter writer)
    {
        writer.Int(Kind);
        WritePayload(ref writer);
    }

    internal static Request Read(ref WireReader reader) => reader.Int() switch
    {
        DeployRequest.KindId => DeployRequest.ReadPayload(ref reader),
        var kind => throw new InvalidOperationException($"Unknown request kind {kind}."),
    };
}

/// <summary>Request to compile the project at <see cref="ProjectPath"/> and (if it builds) replace the running script for that <see cref="Construct"/>.</summary>
public sealed class DeployRequest(int id, EntityHandle construct, string projectPath) : Request
{
    internal const int KindId = 1;

    public int Id => id;
    public EntityHandle Construct => construct;
    public string ProjectPath => projectPath;

    private protected override int Kind => KindId;

    private protected override void WritePayload(ref WireWriter writer)
    {
        writer.Int(id);
        writer.Handle(construct);
        writer.String(projectPath);
    }

    internal static DeployRequest ReadPayload(ref WireReader reader) => new(reader.Int(), reader.Handle(), reader.String());
}

/// <summary>Event from the worker to the game, sent in its reply for a frame.</summary>
public abstract class WorkerEvent
{
    private protected WorkerEvent() { }

    private protected abstract int Kind { get; }

    private protected abstract void WritePayload(ref WireWriter writer);

    internal void Write(ref WireWriter writer)
    {
        writer.Int(Kind);
        WritePayload(ref writer);
    }

    internal static WorkerEvent Read(ref WireReader reader) => reader.Int() switch
    {
        LogEvent.KindId => LogEvent.ReadPayload(ref reader),
        DeployResult.KindId => DeployResult.ReadPayload(ref reader),
        var kind => throw new InvalidOperationException($"Unknown event kind {kind}."),
    };
}

/// <summary>Log line from a behaviour running on <see cref="Construct"/>.</summary>
public sealed class LogEvent(EntityHandle construct, string behaviour, bool isError, string text) : WorkerEvent
{
    internal const int KindId = 1;

    public EntityHandle Construct => construct;
    public string Behaviour => behaviour;
    public bool IsError => isError;
    public string Text => text;

    private protected override int Kind => KindId;

    private protected override void WritePayload(ref WireWriter writer)
    {
        writer.Handle(construct);
        writer.String(behaviour);
        writer.Bool(isError);
        writer.String(text);
    }

    internal static LogEvent ReadPayload(ref WireReader reader) => new(reader.Handle(), reader.String(), reader.Bool(), reader.String());

    public override string ToString() => $"{construct} {behaviour}{(isError ? " error" : "")}: {text}";
}

/// <summary>
/// Outcome of a <see cref="DeployRequest"/>. On success, <see cref="Archive"/> holds the packed source for the game to
/// store in the construct. On failure, the previous script keeps running and <see cref="Diagnostics"/> shows the reason(s).
/// </summary>
public sealed class DeployResult(int requestId, EntityHandle construct, bool succeeded, string hash, IReadOnlyList<string> diagnostics, byte[] archive)
    : WorkerEvent
{
    internal const int KindId = 2;

    public int RequestId => requestId;
    public EntityHandle Construct => construct;
    public bool Succeeded => succeeded;
    public string Hash => hash;
    public IReadOnlyList<string> Diagnostics => diagnostics;
    public byte[] Archive => archive;

    private protected override int Kind => KindId;

    private protected override void WritePayload(ref WireWriter writer)
    {
        writer.Int(requestId);
        writer.Handle(construct);
        writer.Bool(succeeded);
        writer.String(hash);
        writer.Int(diagnostics.Count);
        foreach (var diagnostic in diagnostics) writer.String(diagnostic);
        writer.Bytes(archive);
    }

    internal static DeployResult ReadPayload(ref WireReader reader)
    {
        int requestId = reader.Int();
        var construct = reader.Handle();
        bool succeeded = reader.Bool();
        string hash = reader.String();
        var diagnostics = new string[reader.Int()];
        for (int i = 0; i < diagnostics.Length; i++) diagnostics[i] = reader.String();
        return new DeployResult(requestId, construct, succeeded, hash, diagnostics, reader.Bytes());
    }

    public override string ToString() =>
        succeeded ? $"deploy {requestId} on {construct}: running {hash}" : $"deploy {requestId} on {construct} refused: {string.Join("; ", diagnostics)}";
}

/// <summary>Message the game publishes for each script tick.</summary>
public sealed class Frame(TickTime time, ConstructRecord[] constructs, IReadOnlyList<Request> requests)
{
    public TickTime Time => time;
    public ConstructRecord[] Constructs => constructs;
    public IReadOnlyList<Request> Requests => requests;

    internal int Write(Span<byte> region)
    {
        var writer = new WireWriter(region);
        writer.Long(time.Number);
        writer.Double(time.GameTime);
        writer.Double(time.DeltaTime);
        writer.Double(time.RealTime);
        writer.Records<ConstructRecord>(constructs);
        writer.Int(requests.Count);
        foreach (var request in requests) request.Write(ref writer);
        return writer.Position;
    }

    internal static Frame Read(ReadOnlySpan<byte> region)
    {
        var reader = new WireReader(region);
        var time = new TickTime(reader.Long(), reader.Double(), reader.Double(), reader.Double());
        var constructs = reader.Records<ConstructRecord>();
        var requests = new Request[reader.Int()];
        for (int i = 0; i < requests.Length; i++) requests[i] = Request.Read(ref reader);
        return new Frame(time, constructs, requests);
    }
}

internal static class EventSerializer
{
    internal static int Write(Span<byte> region, IReadOnlyList<WorkerEvent> events)
    {
        var writer = new WireWriter(region);
        writer.Int(events.Count);
        foreach (var e in events) e.Write(ref writer);
        return writer.Position;
    }

    internal static WorkerEvent[] Read(ReadOnlySpan<byte> region)
    {
        var reader = new WireReader(region);
        var events = new WorkerEvent[reader.Int()];
        for (int i = 0; i < events.Length; i++) events[i] = WorkerEvent.Read(ref reader);
        return events;
    }
}
