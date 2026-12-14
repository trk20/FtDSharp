using System.Collections.Concurrent;
using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Protocol;

namespace FtDSharp.Worker;

/// <summary>
/// Runs each construct's deployed project against snapshots published by the game. 
/// Deploys and restores compile in the background, and a finished one is reported with what the project reads.
/// The project starts on the next tick, and a snapshot carries the reported reads. A failed deploy leaves the previous project running.
/// Builds are kept by content hash, so constructs that carry the same project compile it once.
/// <paramref name="runningScriptOf"/> receives the construct whose script code is about to run, and the default handle once none is.
/// </summary>
public sealed class ScriptRuntime(ScriptCompiler compiler, Action<EntityHandle<ConstructEntity>> runningScriptOf)
{
    private const int MaxLinesPerBehaviourPerTick = 100;
    private const int MaxLineLength = 2000;

    private readonly BehaviourHost _host = new(new WorkerGameState(), runningScriptOf);
    private readonly Dictionary<EntityHandle<ConstructEntity>, LoadedScript> _running = [];
    private readonly Dictionary<EntityHandle<ConstructEntity>, LoadedScript> _starting = [];
    private readonly List<PendingBuild> _pending = [];
    private readonly ConcurrentDictionary<ContentHash, Lazy<CompiledDeploy>> _builds = [];

    /// <summary>Completes when every deploy and restore accepted so far has finished compiling.</summary>
    public Task BuildsFinished => Task.WhenAll(_pending.Select(p => p.Build));

    public Reply Tick(GameSnapshot snapshot)
    {
        foreach (var request in snapshot.Requests)
        {
            switch (request)
            {
                case DeployRequest deploy:
                    _pending.Add(new(deploy.Id, deploy.Construct, Task.Run(() => BuildFolder(deploy.ProjectPath))));
                    break;
                case RestoreRequest restore:
                    _pending.Add(new(restore.Id, restore.Construct, Task.Run(() => BuildArchive(restore.Archive))));
                    break;
            }
        }

        _host.Tick(snapshot);
        var events = new List<WorkerEvent>();
        UnloadDeparted();
        StartDeployed();
        ApplyFinishedDeploys(events);
        CollectLogs(events);
        return new Reply(events, _host.GameState.DrainWrites(), _host.GameState.DrainCalls());
    }

    private void UnloadDeparted()
    {
        foreach (var scripts in new[] { _running, _starting })
        {
            foreach (var construct in scripts.Keys.Where(v => !_host.GameState.Constructs.IsAlive(v)).ToArray())
            {
                scripts[construct].Unload();
                scripts.Remove(construct);
            }
        }
    }

    private void StartDeployed()
    {
        foreach (var (construct, script) in _starting)
        {
            if (_running.Remove(construct, out var previous))
            {
                foreach (var instance in _host.BoundTo(construct)) _host.Unbind(instance);
                previous.Unload();
            }
            _running[construct] = script;
            foreach (var behaviour in script.Catalog.ConstructBehaviourFactories) _host.Bind(behaviour, construct);
        }
        _starting.Clear();
    }

    private void ApplyFinishedDeploys(List<WorkerEvent> events)
    {
        while (_pending is [var pending, ..] && pending.Build.IsCompleted)
        {
            _pending.RemoveAt(0);
            events.Add(Stage(pending.RequestId, pending.Construct, pending.Build.Result));
        }
    }

    private DeployResult Stage(int requestId, EntityHandle<ConstructEntity> construct, CompiledDeploy build)
    {
        var diagnostics = build.Diagnostics;
        if (build.Assembly is not { } assembly)
            return DeployResult.Refused(requestId, construct, build.Hash, diagnostics);
        if (!_host.GameState.Constructs.IsAlive(construct))
            return DeployResult.Refused(requestId, construct, build.Hash, [.. diagnostics, "The construct is not in play."]);

        if (_starting.Remove(construct, out var superseded)) superseded.Unload();
        // Loading runs the project's module initializers, which are script code.
        runningScriptOf(construct);
        try { _starting[construct] = LoadedScript.Load(ContextName(construct, build.Hash), assembly.AsSpan()); }
        finally { runningScriptOf(default); }
        return new DeployResult(requestId, construct, true, build.Hash, diagnostics, build.Archive, build.ReadSet);
    }

    public static string ContextName(EntityHandle<ConstructEntity> construct, string hash) => $"Script {construct} {hash}";

    private void CollectLogs(List<WorkerEvent> events)
    {
        foreach (var behaviour in _host.GameState.DrainCommands().GroupBy(c => c.Behaviour))
        {
            var (name, anchor) = _host.Describe(behaviour.Key);
            int written = 0;
            foreach (var command in behaviour)
            {
                if (written++ == MaxLinesPerBehaviourPerTick) break;
                string text = command.Text.Length > MaxLineLength ? command.Text[..MaxLineLength] + "…" : command.Text;
                events.Add(new LogEvent(anchor, name, command.Level == LogLevel.Error, text));
            }
            int dropped = behaviour.Count() - MaxLinesPerBehaviourPerTick;
            if (dropped > 0) events.Add(new LogEvent(anchor, name, true, $"{dropped} more lines this tick were dropped."));
        }
    }

    private CompiledDeploy BuildFolder(string projectPath) =>
        ProjectFolder.TryRead(projectPath, out var snapshot)
            ? Build(snapshot)
            : CompiledDeploy.Unreadable($"Could not read the project folder {projectPath}.");

    private CompiledDeploy BuildArchive(byte[] archive) =>
        ProjectArchive.TryUnpack(archive, out var snapshot)
            ? Build(snapshot)
            : CompiledDeploy.Unreadable("The project saved in this construct could not be read.");

    private CompiledDeploy Build(ProjectSnapshot snapshot) =>
        _builds.GetOrAdd(snapshot.Hash, _ => new Lazy<CompiledDeploy>(() => Compile(snapshot))).Value;

    private CompiledDeploy Compile(ProjectSnapshot snapshot)
    {
        var compiled = compiler.Compile(snapshot);
        return new CompiledDeploy(
            snapshot.Hash.Short,
            [.. compiled.Diagnostics.Select(d => d.ToString())],
            compiled.Assembly?.ToArray(),
            compiled.Succeeded ? ProjectArchive.Pack(snapshot) : [],
            compiled.ReadSet);
    }

    private sealed record PendingBuild(int RequestId, EntityHandle<ConstructEntity> Construct, Task<CompiledDeploy> Build);

    private sealed record CompiledDeploy(string Hash, string[] Diagnostics, byte[]? Assembly, byte[] Archive, ReadSet ReadSet)
    {
        public static CompiledDeploy Unreadable(string reason) => new("", [reason], null, [], ReadSet.Empty);
    }
}
