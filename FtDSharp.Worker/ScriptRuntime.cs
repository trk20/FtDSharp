using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Protocol;

namespace FtDSharp.Worker;

/// <summary>
/// Runs each construct's deployed project against snapshots published by the game. 
/// Deploys compile in the background and a finished deploy is reported with what the project reads
/// The project starts on the next tick, and a snapshot carries the reported reads. A failed deploy leaves the previous project running.
/// </summary>
public sealed class ScriptRuntime(ScriptCompiler compiler)
{
    private const int MaxLinesPerBehaviourPerTick = 100;
    private const int MaxLineLength = 2000;

    private readonly BehaviourHost _host = new(new WorkerGameState());
    private readonly Dictionary<EntityHandle<ConstructEntity>, LoadedScript> _running = [];
    private readonly Dictionary<EntityHandle<ConstructEntity>, LoadedScript> _starting = [];
    private readonly List<(DeployRequest Request, Task<CompiledDeploy> Build)> _pending = [];

    /// <summary>Completes when every deploy accepted so far has finished compiling.</summary>
    public Task BuildsFinished => Task.WhenAll(_pending.Select(p => p.Build));

    public Reply Tick(GameSnapshot snapshot)
    {
        foreach (var request in snapshot.Requests)
        {
            if (request is DeployRequest deploy) _pending.Add((deploy, Task.Run(() => BuildProject(deploy.ProjectPath))));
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
        while (_pending is [var (request, build), ..] && build.IsCompleted)
        {
            _pending.RemoveAt(0);
            events.Add(Stage(request, build.Result));
        }
    }

    private DeployResult Stage(DeployRequest request, CompiledDeploy build)
    {
        var diagnostics = build.Diagnostics;
        if (build.Assembly is not { } assembly)
            return DeployResult.Refused(request.Id, request.Construct, build.Hash, diagnostics);
        if (!_host.GameState.Constructs.IsAlive(request.Construct))
            return DeployResult.Refused(request.Id, request.Construct, build.Hash, [.. diagnostics, "The construct is not in play."]);

        if (_starting.Remove(request.Construct, out var superseded)) superseded.Unload();
        _starting[request.Construct] = LoadedScript.Load(ContextName(request.Construct, build.Hash), assembly.AsSpan());
        return new DeployResult(request.Id, request.Construct, true, build.Hash, diagnostics, build.Archive, build.ReadSet);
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

    private CompiledDeploy BuildProject(string projectPath)
    {
        if (!ProjectFolder.TryRead(projectPath, out var snapshot))
            return new CompiledDeploy("", [$"Could not read the project folder {projectPath}."], null, [], ReadSet.Empty);
        var compiled = compiler.Compile(snapshot);
        return new CompiledDeploy(
            snapshot.Hash.Short,
            [.. compiled.Diagnostics.Select(d => d.ToString())],
            compiled.Assembly?.ToArray(),
            compiled.Succeeded ? ProjectArchive.Pack(snapshot) : [],
            compiled.ReadSet);
    }

    private sealed record CompiledDeploy(string Hash, string[] Diagnostics, byte[]? Assembly, byte[] Archive, ReadSet ReadSet);
}
