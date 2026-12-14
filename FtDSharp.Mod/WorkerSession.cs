using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Host end of the worker link. Publishes a snapshot after the physics step of each script tick and collects the reply
/// at the start of the next physics step (where the Lua box normally runs) so the worker can do its work during game rendering.
/// Starting early means scripts have less (often effectively zero) impact on game performance.
/// A worker that dies or stops answering is replaced, and the new one restores every construct's project except the one
/// that was running at the time, so a broken project cannot stop the worker over and over.
/// </summary>
internal sealed class WorkerSession(WorkerSupervisor worker, BlockAccessRegistry registry, BlockIndexes blocks, string defaultProjectFolder, Action<string> log)
    : IDisposable
{
    /// <summary>
    /// Longest blocking wait for a reply. After one timeout the session polls each tick instead, so a worker that
    /// never answers costs the game a single wait instead of one each tick.
    /// </summary>
    private static readonly TimeSpan ReplyPatience = TimeSpan.FromMilliseconds(20);

    /// <summary>How long the worker may take to reply before it is treated as hung and killed.</summary>
    private static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(5);

    private readonly ScriptClock _clock = new();
    private readonly List<Request> _requests = new();
    private readonly Dictionary<EntityHandle<ConstructEntity>, ConstructScriptsModule> _modulesInLastSnapshot = new();
    private HashSet<EntityHandle<ConstructEntity>> _constructsInLastSnapshot = new();
    private HashSet<EntityHandle<ConstructEntity>> _constructsInThisSnapshot = new();
    private readonly HashSet<ushort> _failedMembers = [];
    private readonly HashSet<ushort> _failedActions = [];
    private readonly HashSet<string> _projectsThatStoppedTheWorker = [];
    private readonly Stopwatch _sincePublish = new();
    private int _workerGeneration;
    private long _tick;
    private int _nextRequestId = 1;
    private bool _awaitingReply;
    private bool _late;

    public string DefaultProjectFolder => defaultProjectFolder;

    public string? Problem => worker.Problem;

    public bool IsReady => worker.Link is { WorkerAlive: true };

    /// <returns>The request id carried by the matching <see cref="DeployResult"/>.</returns>
    public int Deploy(ConstructScriptsModule scripts)
    {
        string folder = scripts.ProjectFolder(defaultProjectFolder);
        int id = _nextRequestId++;
        _requests.Add(new DeployRequest(id, scripts.Handle, folder));
        scripts.Console.Deploying(folder);
        return id;
    }

    private void Restore(ConstructScriptsModule scripts, byte[] archive)
    {
        _requests.Add(new RestoreRequest(_nextRequestId++, scripts.Handle, archive));
        scripts.Console.Restoring();
    }

    public void PublishSnapshotIfDue(IReadOnlyList<MainConstruct> constructs, double stepSeconds, double gameTime, double realTime)
    {
        worker.Update();
        if (!_clock.Advance(stepSeconds) || _awaitingReply || worker.Link is not { } link) return;
        if (!link.WorkerAlive)
        {
            WorkerStopped("crashed");
            return;
        }
        if (worker.Generation != _workerGeneration) StartOver();
        _modulesInLastSnapshot.Clear();
        _constructsInThisSnapshot.Clear();
        var records = new ConstructRecord[constructs.Count];
        var inPlay = new HashSet<MainConstruct>();
        var blockRecords = new List<BlockRecord>();
        var columns = new Dictionary<ushort, MemberColumnBuilder>();
        for (int i = 0; i < constructs.Count; i++)
        {
            MainConstruct construct = constructs[i];
            EntityHandle<ConstructEntity> handle = ConstructHandles.Handle(construct);
            UnityEngine.Transform transform = construct.myTransform;
            records[i] = new ConstructRecord(handle, ForceHandles.Of(construct.GetForceID()), UnityValues.ToNumerics(transform.position), UnityValues.ToNumerics(VelocityOf(construct)), UnityValues.ToNumerics(transform.rotation));
            inPlay.Add(construct);
            _constructsInThisSnapshot.Add(handle);
            if (construct.MainModuleDictionary.Get<ConstructScriptsModule>() is not { } module) continue;
            _modulesInLastSnapshot[handle] = module;
            // Constructs get a new handle every time they come into play so this covers loading a save, spawning a blueprint and returning to play.
            if (!_constructsInLastSnapshot.Contains(handle) && module.SavedArchive is { Length: > 0 } archive)
            {
                if (_projectsThatStoppedTheWorker.Contains(module.SavedHash)) module.Console.StoppedTheWorker();
                else Restore(module, archive);
            }
            if (module.ReadSet.Kinds.Count > 0) AddBlocks(construct, handle, module.ReadSet, blockRecords, columns);
        }
        blocks.KeepOnly(inPlay);
        (_constructsInLastSnapshot, _constructsInThisSnapshot) = (_constructsInThisSnapshot, _constructsInLastSnapshot);
        var time = new TickTime(++_tick, gameTime, _clock.TakeDeltaTime(), realTime);
        try
        {
            link.Publish(new GameSnapshot(time, records, ForceRecords(), [.. blockRecords], BuildColumns(columns), [.. _requests]));
        }
        catch (IOException) when (!link.WorkerAlive)
        {
            WorkerStopped("crashed");
            return;
        }
        _requests.Clear();
        _awaitingReply = true;
        _sincePublish.Restart();
    }

    /// <summary>
    /// Clear worker memory so every construct in the next snapshot is new to the worker and restores the current project. 
    /// </summary>
    private void StartOver()
    {
        _workerGeneration = worker.Generation;
        _constructsInLastSnapshot.Clear();
        _requests.RemoveAll(request => request is RestoreRequest);
    }

    /// <summary>
    /// Ends the worker and marks the project that was running (if any) so it's not restored for the next worker.
    /// </summary>
    private void WorkerStopped(string problem)
    {
        EntityHandle<ConstructEntity> running = worker.Stop();
        _awaitingReply = false;
        _late = false;
        string? culprit = _modulesInLastSnapshot.TryGetValue(running, out ConstructScriptsModule? runningModule) ? runningModule.SavedHash : null;
        if (culprit is { Length: > 0 }) _projectsThatStoppedTheWorker.Add(culprit);
        log(culprit is { Length: > 0 }
            ? $"The worker {problem} while running project {culprit} on construct {running}."
            : $"The worker {problem} outside any project's code.");
        foreach (ConstructScriptsModule module in _modulesInLastSnapshot.Values)
        {
            if (module.SavedHash == culprit) module.Console.StoppedTheWorker();
            else module.Console.WorkerStopped(problem);
        }
    }

    private static ForceRecord[] ForceRecords()
    {
        var records = new List<ForceRecord>();
        foreach (Force force in ForceManager.Instance.forces)
        {
            if (force.Deleted || IsAboutToBeDeleted(force)) continue;
            MainConstruct? construct = force.IsInPlay ? force.C : null;
            records.Add(construct is null
                ? new ForceRecord(ForceHandles.Of(force), default, force.Name, UnityValues.ToNumerics(force.GetGamePositionOfForce()))
                : new ForceRecord(ForceHandles.Of(force), ConstructHandles.Handle(construct), force.Name, UnityValues.ToNumerics(construct.myTransform.position)));
        }
        return [.. records];
    }

    /// <summary>
    /// Whether the game deletes the force at the start of the next frame, as <c>Force.CheckEverythingIsOK</c> decides.
    /// Until then its construct or fleet is already cleaned up, so reading its position throws.
    /// </summary>
    private static bool IsAboutToBeDeleted(Force force) =>
        force.Fleet is null or { Deleted: true } || (force.IsInPlay && (force.C is null || force.C.Destroyed));

    /// <summary>Adds the construct's living blocks of the kinds it reads and their values of the members it reads.</summary>
    private void AddBlocks(MainConstruct construct, EntityHandle<ConstructEntity> constructHandle, ReadSet reads, List<BlockRecord> records, Dictionary<ushort, MemberColumnBuilder> columns)
    {
        var builders = new List<(ushort Id, MemberColumnBuilder Column)>();
        foreach (ushort id in reads.Members)
        {
            if (_failedMembers.Contains(id) || registry.Access(id) is not { } access) continue;
            if (!columns.TryGetValue(id, out var column)) columns[id] = column = access.StartColumn();
            builders.Add((id, column));
        }

        foreach (var pair in blocks.For(construct).ByKind)
        {
            if (!reads.Lists(pair.Key)) continue;
            foreach (Block block in pair.Value)
            {
                if (!block.IsAlive) continue;
                EntityHandle<BlockEntity> handle = blocks.Handles.Of(block);
                records.Add(new BlockRecord(handle, constructHandle, pair.Key));
                foreach (var (id, column) in builders)
                {
                    if (_failedMembers.Contains(id)) continue;
                    try { column.Add(block, handle); }
                    catch (Exception ex) { TurnOffMember(id, $"reading it from {block.GetType().Name}", ex); }
                }
            }
        }
    }

    private MemberColumn[] BuildColumns(Dictionary<ushort, MemberColumnBuilder> columns)
    {
        var built = new List<MemberColumn>(columns.Count);
        foreach (var pair in columns)
        {
            if (!_failedMembers.Contains(pair.Key) && pair.Value.Build() is { } column) built.Add(column);
        }
        return built.ToArray();
    }

    /// <summary>Stops reading and writing a member whose game access failed so the rest keep working.</summary>
    private void TurnOffMember(ushort member, string doing, Exception ex)
    {
        if (_failedMembers.Add(member)) log($"Member {member} failed while {doing} and is turned off: {ex}");
    }

    /// <summary>Stops running an action whose game access failed so the rest keep working.</summary>
    private void TurnOffAction(ushort action, Exception ex)
    {
        if (_failedActions.Add(action)) log($"Action {action} failed and is turned off: {ex}");
    }

    /// <summary>
    /// Rigidbody velocity. Falls back to the construct's <c>Velocity</c>, which the game caches at the start of the
    /// fixed step, so by now it is a step old.
    /// </summary>
    private static UnityEngine.Vector3 VelocityOf(MainConstruct construct)
    {
        UnityEngine.Rigidbody body = construct.MyRigidbody;
        // Unity's != also catches a destroyed body, which a C# null check does not.
        return body != null ? body.linearVelocity : construct.Velocity;
    }

    public void Collect()
    {
        if (!_awaitingReply || worker.Link is not { } link) return;
        bool ready = _late ? link.ReplyReady : link.WaitForReply(ReplyPatience);
        if (!ready)
        {
            if (!link.WorkerAlive) WorkerStopped("crashed");
            else if (_sincePublish.Elapsed > HangLimit) WorkerStopped($"did not reply within {HangLimit.TotalSeconds} s");
            else
            {
                if (!_late) log($"No reply to tick {_tick} within {ReplyPatience.TotalMilliseconds} ms.");
                _late = true;
            }
            return;
        }
        _awaitingReply = false;
        _late = false;
        Reply reply = link.ReadReply();
        foreach (WorkerEvent e in reply.Events) Route(e);
        foreach (MemberColumn write in reply.Writes) Apply(write);
        foreach (ActionCall call in reply.Calls) Run(call);
    }

    private void Apply(MemberColumn write)
    {
        ushort id = write.Key.Id;
        if (_failedMembers.Contains(id) || registry.Access(id) is not { } access) return;
        try { access.Apply(write, blocks.Handles.Resolve); }
        catch (Exception ex) { TurnOffMember(id, "writing it", ex); }
    }

    private void Run(ActionCall call)
    {
        ushort id = call.Key.Id;
        if (_failedActions.Contains(id) || registry.Runner(id) is not { } runner) return;
        try { runner.Run(call, blocks.Handles.Resolve); }
        catch (Exception ex) { TurnOffAction(id, ex); }
    }

    private void Route(WorkerEvent e)
    {
        switch (e)
        {
            case LogEvent entry when _modulesInLastSnapshot.TryGetValue(entry.Construct, out ConstructScriptsModule? scripts):
                scripts.Console.Add(entry);
                break;
            case DeployResult result when _modulesInLastSnapshot.TryGetValue(result.Construct, out ConstructScriptsModule? scripts):
                if (result.Succeeded) _projectsThatStoppedTheWorker.Remove(result.Hash);
                scripts.Apply(result);
                break;
        }
    }

    public void Dispose() => worker.Dispose();
}
