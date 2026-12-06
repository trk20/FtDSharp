using FtDSharp.Hosting;
using FtDSharp.Projects;
using FtDSharp.Protocol;

namespace FtDSharp.Worker;

/// <summary>
/// Runs each construct's deployed project against frames published by the game. 
/// Deploys compile in the background and take effect on the first tick after they finish. 
/// A failed deploy leaves the previous project running.
/// </summary>
public sealed class ScriptRuntime(ScriptCompiler compiler)
{
    private const int MaxLinesPerBehaviourPerTick = 100;
    private const int MaxLineLength = 2000;

    private readonly BehaviourHost _host = new(new WorkerGameState());
    private readonly Dictionary<EntityHandle, LoadedScript> _running = [];
    private readonly List<(DeployRequest Request, Task<CompiledDeploy> Build)> _pending = [];

    /// <summary>Completes when every deploy accepted so far has finished compiling.</summary>
    public Task BuildsFinished => Task.WhenAll(_pending.Select(p => p.Build));

    public IReadOnlyList<WorkerEvent> Tick(Frame frame)
    {
        foreach (var request in frame.Requests)
        {
            if (request is DeployRequest deploy) _pending.Add((deploy, Task.Run(() => BuildProject(deploy.ProjectPath))));
        }

        _host.Tick(frame.Time, frame.Constructs);
        var events = new List<WorkerEvent>();
        UnloadDeparted();
        ApplyFinishedDeploys(events);
        CollectLogs(events);
        return events;
    }

    private void UnloadDeparted()
    {
        foreach (var construct in _running.Keys.Where(v => !_host.GameState.IsAlive(v)).ToArray())
        {
            _running[construct].Unload();
            _running.Remove(construct);
        }
    }

    private void ApplyFinishedDeploys(List<WorkerEvent> events)
    {
        while (_pending is [var (request, build), ..] && build.IsCompleted)
        {
            _pending.RemoveAt(0);
            events.Add(Apply(request, build.Result));
        }
    }

    private DeployResult Apply(DeployRequest request, CompiledDeploy build)
    {
        var diagnostics = build.Diagnostics;
        if (build.Assembly is not { } assembly)
            return new DeployResult(request.Id, request.Construct, false, build.Hash, diagnostics, []);
        if (!_host.GameState.IsAlive(request.Construct))
            return new DeployResult(request.Id, request.Construct, false, build.Hash, [.. diagnostics, "The construct is not in play."], []);

        var script = LoadedScript.Load(ContextName(request.Construct, build.Hash), assembly.AsSpan());
        if (_running.Remove(request.Construct, out var previous))
        {
            foreach (var instance in _host.BoundTo(request.Construct)) _host.Unbind(instance);
            previous.Unload();
        }
        _running[request.Construct] = script;
        foreach (var behaviour in script.Catalog.ConstructBehaviourFactories) _host.Bind(behaviour, request.Construct);
        return new DeployResult(request.Id, request.Construct, true, build.Hash, diagnostics, build.Archive);
    }

    public static string ContextName(EntityHandle construct, string hash) => $"Script {construct} {hash}";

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
            return new CompiledDeploy("", [$"Could not read the project folder {projectPath}."], null, []);
        var compiled = compiler.Compile(snapshot);
        return new CompiledDeploy(
            snapshot.Hash.Short,
            [.. compiled.Diagnostics.Select(d => d.ToString())],
            compiled.Assembly?.ToArray(),
            compiled.Succeeded ? ProjectArchive.Pack(snapshot) : []);
    }

    private sealed record CompiledDeploy(string Hash, string[] Diagnostics, byte[]? Assembly, byte[] Archive);
}
