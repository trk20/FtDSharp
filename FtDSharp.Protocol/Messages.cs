using System;
using System.Collections.Generic;

namespace FtDSharp.Protocol;

/// <summary>Request from the game to the worker, sent with a snapshot.</summary>
public abstract class Request
{
    private protected Request() { }

    private protected abstract int Kind { get; }

    private protected abstract void WritePayload(ref MessageWriter writer);

    internal void Write(ref MessageWriter writer)
    {
        writer.Int(Kind);
        WritePayload(ref writer);
    }

    internal static Request Read(ref MessageReader reader) => reader.Int() switch
    {
        DeployRequest.KindId => DeployRequest.ReadPayload(ref reader),
        RestoreRequest.KindId => RestoreRequest.ReadPayload(ref reader),
        var kind => throw new InvalidOperationException($"Unknown request kind {kind}."),
    };
}

/// <summary>Request to compile the project at <see cref="ProjectPath"/> and (if it builds) replace the running script for that <see cref="Construct"/>.</summary>
public sealed class DeployRequest(int id, EntityHandle<ConstructEntity> construct, string projectPath) : Request
{
    internal const int KindId = 1;

    public int Id => id;
    public EntityHandle<ConstructEntity> Construct => construct;
    public string ProjectPath => projectPath;

    private protected override int Kind => KindId;

    private protected override void WritePayload(ref MessageWriter writer)
    {
        writer.Int(id);
        writer.Handle(construct);
        writer.String(projectPath);
    }

    internal static DeployRequest ReadPayload(ref MessageReader reader) => new(reader.Int(), reader.Handle<ConstructEntity>(), reader.String());
}

/// <summary>
/// Request to compile the project saved in a construct's <see cref="Archive"/> and run it on that <see cref="Construct"/>.
/// The game sends it when a construct carrying a saved project comes into play. The worker answers with a <see cref="DeployResult"/>.
/// </summary>
public sealed class RestoreRequest(int id, EntityHandle<ConstructEntity> construct, byte[] archive) : Request
{
    internal const int KindId = 2;

    public int Id => id;
    public EntityHandle<ConstructEntity> Construct => construct;
    public byte[] Archive => archive;

    private protected override int Kind => KindId;

    private protected override void WritePayload(ref MessageWriter writer)
    {
        writer.Int(id);
        writer.Handle(construct);
        writer.Bytes(archive);
    }

    internal static RestoreRequest ReadPayload(ref MessageReader reader) => new(reader.Int(), reader.Handle<ConstructEntity>(), reader.Bytes());
}

/// <summary>Event from the worker to the game, sent in its reply to a snapshot.</summary>
public abstract class WorkerEvent
{
    private protected WorkerEvent() { }

    private protected abstract int Kind { get; }

    private protected abstract void WritePayload(ref MessageWriter writer);

    internal void Write(ref MessageWriter writer)
    {
        writer.Int(Kind);
        WritePayload(ref writer);
    }

    internal static WorkerEvent Read(ref MessageReader reader) => reader.Int() switch
    {
        LogEvent.KindId => LogEvent.ReadPayload(ref reader),
        DeployResult.KindId => DeployResult.ReadPayload(ref reader),
        var kind => throw new InvalidOperationException($"Unknown event kind {kind}."),
    };
}

/// <summary>Log line from a behaviour running on <see cref="Construct"/>.</summary>
public sealed class LogEvent(EntityHandle<ConstructEntity> construct, string behaviour, bool isError, string text) : WorkerEvent
{
    internal const int KindId = 1;

    public EntityHandle<ConstructEntity> Construct => construct;
    public string Behaviour => behaviour;
    public bool IsError => isError;
    public string Text => text;

    private protected override int Kind => KindId;

    private protected override void WritePayload(ref MessageWriter writer)
    {
        writer.Handle(construct);
        writer.String(behaviour);
        writer.Bool(isError);
        writer.String(text);
    }

    internal static LogEvent ReadPayload(ref MessageReader reader) => new(reader.Handle<ConstructEntity>(), reader.String(), reader.Bool(), reader.String());

    public override string ToString() => $"{construct} {behaviour}{(isError ? " error" : "")}: {text}";
}

/// <summary>
/// Outcome of a <see cref="DeployRequest"/> or <see cref="RestoreRequest"/>.
/// On success, <see cref="Archive"/> holds the packed source for the game to store in the construct, and <see cref="ReadSet"/> what snapshots must carry for it. 
/// The project starts on the first snapshot after this result, so that snapshot already carries what it reads. 
/// On failure, the previous script keeps running and <see cref="Diagnostics"/> shows the reason(s).
/// </summary>
public sealed class DeployResult(int requestId, EntityHandle<ConstructEntity> construct, bool succeeded, string hash, IReadOnlyList<string> diagnostics, byte[] archive, ReadSet readSet)
    : WorkerEvent
{
    internal const int KindId = 2;

    public int RequestId => requestId;
    public EntityHandle<ConstructEntity> Construct => construct;
    public bool Succeeded => succeeded;
    public string Hash => hash;
    public IReadOnlyList<string> Diagnostics => diagnostics;
    public byte[] Archive => archive;
    public ReadSet ReadSet => readSet;

    public static DeployResult Refused(int requestId, EntityHandle<ConstructEntity> construct, string hash, IReadOnlyList<string> diagnostics) =>
        new(requestId, construct, false, hash, diagnostics, [], ReadSet.Empty);

    private protected override int Kind => KindId;

    private protected override void WritePayload(ref MessageWriter writer)
    {
        writer.Int(requestId);
        writer.Handle(construct);
        writer.Bool(succeeded);
        writer.String(hash);
        writer.Int(diagnostics.Count);
        foreach (var diagnostic in diagnostics) writer.String(diagnostic);
        writer.Bytes(archive);
        readSet.Write(ref writer);
    }

    internal static DeployResult ReadPayload(ref MessageReader reader)
    {
        int requestId = reader.Int();
        var construct = reader.Handle<ConstructEntity>();
        bool succeeded = reader.Bool();
        string hash = reader.String();
        var diagnostics = new string[reader.Int()];
        for (int i = 0; i < diagnostics.Length; i++) diagnostics[i] = reader.String();
        var archive = reader.Bytes();
        return new DeployResult(requestId, construct, succeeded, hash, diagnostics, archive, ReadSet.Read(ref reader));
    }

    public override string ToString() =>
        succeeded ? $"deploy {requestId} on {construct}: running {hash}" : $"deploy {requestId} on {construct} refused: {string.Join("; ", diagnostics)}";
}

/// <summary>
/// Snapshot of game state that the game publishes at each script tick, with the requests made since the last one.
/// <see cref="Forces"/> lists every force, in play or not, so that references to forces can be resolved.
/// <see cref="Blocks"/> lists the living blocks that projects read, and <see cref="Columns"/> holds the values of the members they read.
/// </summary>
public sealed class GameSnapshot(
    TickTime time, ConstructRecord[] constructs, ForceRecord[] forces, BlockRecord[] blocks, IReadOnlyList<MemberColumn> columns, IReadOnlyList<Request> requests)
{
    public TickTime Time => time;
    public ConstructRecord[] Constructs => constructs;
    public ForceRecord[] Forces => forces;
    public BlockRecord[] Blocks => blocks;
    public IReadOnlyList<MemberColumn> Columns => columns;
    public IReadOnlyList<Request> Requests => requests;

    internal int Write(Span<byte> region)
    {
        var writer = new MessageWriter(region);
        writer.Long(time.Number);
        writer.Double(time.GameTime);
        writer.Double(time.DeltaTime);
        writer.Double(time.RealTime);
        writer.Records(constructs);
        writer.Int(forces.Length);
        foreach (var force in forces) force.Write(ref writer);
        writer.Records(blocks);
        MemberColumn.WriteAll(ref writer, columns);
        writer.Int(requests.Count);
        foreach (var request in requests) request.Write(ref writer);
        return writer.Position;
    }

    internal static GameSnapshot Read(ReadOnlySpan<byte> region)
    {
        var reader = new MessageReader(region);
        var time = new TickTime(reader.Long(), reader.Double(), reader.Double(), reader.Double());
        var constructs = reader.Records<ConstructRecord>();
        var forces = new ForceRecord[reader.Int()];
        for (int i = 0; i < forces.Length; i++) forces[i] = ForceRecord.Read(ref reader);
        var blocks = reader.Records<BlockRecord>();
        var columns = MemberColumn.ReadAll(ref reader);
        var requests = new Request[reader.Int()];
        for (int i = 0; i < requests.Length; i++) requests[i] = Request.Read(ref reader);
        return new GameSnapshot(time, constructs, forces, blocks, columns, requests);
    }
}

/// <summary>
/// Worker's answer to a snapshot: its events, the member values that scripts wrote, and the actions they called in call order.
/// The game applies the writes and then runs the calls, before the next physics step.
/// </summary>
public sealed class Reply(IReadOnlyList<WorkerEvent> events, IReadOnlyList<MemberColumn> writes, IReadOnlyList<ActionCall> calls)
{
    public static Reply Empty { get; } = new([], [], []);

    public IReadOnlyList<WorkerEvent> Events => events;
    public IReadOnlyList<MemberColumn> Writes => writes;
    public IReadOnlyList<ActionCall> Calls => calls;

    internal int Write(Span<byte> region)
    {
        var writer = new MessageWriter(region);
        writer.Int(events.Count);
        foreach (var e in events) e.Write(ref writer);
        MemberColumn.WriteAll(ref writer, writes);
        ActionCall.WriteAll(ref writer, calls);
        return writer.Position;
    }

    internal static Reply Read(ReadOnlySpan<byte> region)
    {
        var reader = new MessageReader(region);
        var events = new WorkerEvent[reader.Int()];
        for (int i = 0; i < events.Length; i++) events[i] = WorkerEvent.Read(ref reader);
        var writes = MemberColumn.ReadAll(ref reader);
        return new Reply(events, writes, ActionCall.ReadAll(ref reader));
    }
}
