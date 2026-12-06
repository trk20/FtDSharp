using System;
using System.Collections.Generic;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Host end of the worker link. Publishes a frame after the physics step of each script tick and collects the reply
/// at the start of the next physics step (where the Lua box normally runs) so the worker can do its work during game rendering.
/// Starting early means scripts have less (often effectively zero) impact on game performance.
/// </summary>
internal sealed class WorkerSession(HostLink link, string defaultProjectFolder, Action<string> log) : IDisposable
{
    /// <summary>
    /// Longest blocking wait for a reply. After one timeout the session polls each tick instead, so a worker that
    /// never answers costs the game a single wait instead of one each tick.
    /// </summary>
    private static readonly TimeSpan ReplyPatience = TimeSpan.FromMilliseconds(20);

    private readonly ScriptClock _clock = new();
    private readonly List<Request> _requests = new();
    private readonly Dictionary<EntityHandle, ConstructScriptsModule> _modulesInLastFrame = new();
    private long _tick;
    private int _nextRequestId = 1;
    private bool _awaitingReply;
    private bool _late;

    public string DefaultProjectFolder => defaultProjectFolder;

    public string? Problem => link.WorkerAlive ? null : "The script worker has stopped. Restart the game to start it again.";

    public void Deploy(ConstructScriptsModule scripts)
    {
        string folder = scripts.ProjectFolder(defaultProjectFolder);
        _requests.Add(new DeployRequest(_nextRequestId++, scripts.Handle, folder));
        scripts.Console.Deploying(folder);
    }

    public void PublishFrameIfDue(IReadOnlyList<MainConstruct> constructs, double stepSeconds, double gameTime, double realTime)
    {
        if (!_clock.Advance(stepSeconds) || _awaitingReply || !link.WorkerAlive) return;
        _modulesInLastFrame.Clear();
        var records = new ConstructRecord[constructs.Count];
        for (int i = 0; i < constructs.Count; i++)
        {
            MainConstruct construct = constructs[i];
            EntityHandle handle = ConstructHandles.Handle(construct);
            UnityEngine.Transform transform = construct.myTransform;
            records[i] = new ConstructRecord(handle, UnityValues.ToNumerics(transform.position), UnityValues.ToNumerics(VelocityOf(construct)), UnityValues.ToNumerics(transform.rotation));
            if (construct.MainModuleDictionary.Get<ConstructScriptsModule>() is { } module) _modulesInLastFrame[handle] = module;
        }
        var time = new TickTime(++_tick, gameTime, _clock.TakeDeltaTime(), realTime);
        link.Publish(new Frame(time, records, _requests.ToArray()));
        _requests.Clear();
        _awaitingReply = true;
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
        if (!_awaitingReply) return;
        bool ready = _late ? link.ReplyReady : link.WaitForReply(ReplyPatience);
        if (!ready)
        {
            if (!_late) log(link.WorkerAlive ? $"No reply to tick {_tick} within {ReplyPatience.TotalMilliseconds} ms." : "The worker has exited.");
            _late = true;
            return;
        }
        _awaitingReply = false;
        _late = false;
        foreach (WorkerEvent e in link.ReadEvents()) Route(e);
    }

    private void Route(WorkerEvent e)
    {
        switch (e)
        {
            case LogEvent entry when _modulesInLastFrame.TryGetValue(entry.Construct, out ConstructScriptsModule? scripts):
                scripts.Console.Add(entry);
                break;
            case DeployResult result when _modulesInLastFrame.TryGetValue(result.Construct, out ConstructScriptsModule? scripts):
                scripts.Apply(result);
                break;
        }
    }

    public void Dispose() => link.Dispose();
}
