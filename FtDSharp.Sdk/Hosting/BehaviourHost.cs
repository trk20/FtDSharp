using FtDSharp.Protocol;
using FtDSharp.Routines;

namespace FtDSharp.Hosting;

internal sealed class BoundBehaviour(
    int id, string name, EntityHandle<ConstructEntity> anchor, WorkerGameState gameState, Action<EntityHandle<ConstructEntity>> runningScriptOf)
{
    private Routine? _body;

    internal int Id => id;
    internal string Name => name;
    internal EntityHandle<ConstructEntity> Anchor => anchor;
    internal bool IsRunning => _body is { IsRunning: true };

    /// <summary>Reports that this behaviour's code is about to run, or with <paramref name="running"/> false, that it has stopped.</summary>
    internal void ReportRunning(bool running) => runningScriptOf(running ? anchor : default);

    internal void Log(LogLevel level, string text) => gameState.Add(new LogCommand(id, level, text));

    internal void Start(Routine body, Scheduler scheduler)
    {
        _body = body;
        body.SetContinuation(() =>
        {
            if (body.Fault is { } fault) ReportFault(fault.SourceException);
        });
        body.Start(scheduler, this, parent: null);
    }

    internal void End() => _body?.End();

    internal void ReportFault(Exception exception) =>
        Log(LogLevel.Error, $"{name} stopped: {exception.GetType().Name}: {exception.Message}");
}

/// <summary>
/// Runs bound behaviours against a <see cref="WorkerGameState"/>. The backend (game link or a simulated world)
/// writes each snapshot through <see cref="Tick"/> and drains the commands afterwards.
/// <paramref name="runningScriptOf"/> receives the anchor whose behaviour's code is about to run, and the default handle
/// once none is, so a worker that hangs or dies can be traced to a project.
/// </summary>
internal sealed class BehaviourHost(WorkerGameState gameState, Action<EntityHandle<ConstructEntity>> runningScriptOf)
{
    internal BehaviourHost(WorkerGameState gameState) : this(gameState, static _ => { }) { }

    private readonly Scheduler _scheduler = new();
    private readonly List<BoundBehaviour> _instances = [];
    private readonly Dictionary<int, (string Name, EntityHandle<ConstructEntity> Anchor)> _bound = [];
    private int _nextId;

    internal WorkerGameState GameState => gameState;

    /// <summary>
    /// Constructs a behaviour for a construct in the latest snapshot, and starts its body on the current tick.
    /// </summary>
    internal BoundBehaviour Bind(ConstructBehaviourFactory behaviour, EntityHandle<ConstructEntity> anchor)
    {
        var instance = new BoundBehaviour(++_nextId, behaviour.Name, anchor, gameState, runningScriptOf);
        _instances.Add(instance);
        _bound[instance.Id] = (instance.Name, anchor);
        using (CurrentRoutine.Enter(instance))
        {
            Routine body;
            try
            {
                body = behaviour.Create(gameState.Constructs[anchor]).Run();
            }
            catch (Exception e)
            {
                instance.ReportFault(e);
                return instance;
            }
            instance.Start(body, _scheduler);
        }
        return instance;
    }

    internal void Unbind(BoundBehaviour instance)
    {
        instance.End();
        _instances.Remove(instance);
    }

    /// <summary>
    /// Applies a snapshot and runs one tick. 
    /// Behaviours whose anchor are gone are ended beforehand so a behaviour doesn't run with a dead anchor entity.
    /// </summary>
    internal void Tick(GameSnapshot snapshot)
    {
        var time = snapshot.Time;
        gameState.Apply(snapshot);
        foreach (var instance in _instances.ToArray())
        {
            if (gameState.Constructs.IsAlive(instance.Anchor)) continue;
            instance.End();
            _instances.Remove(instance);
        }
        _scheduler.Advance(new Tick(time.Number, time.GameTime, (float)time.DeltaTime, time.RealTime));
    }

    /// <summary>Applies a snapshot without running a tick, so behaviours can be bound to constructs in it.</summary>
    internal void Refresh(GameSnapshot snapshot) => gameState.Apply(snapshot);

    /// <summary>
    /// Name and anchor of every behaviour that has been bound, so that its last commands can still be routed after it ends.
    /// </summary>
    internal (string Name, EntityHandle<ConstructEntity> Anchor) Describe(int behaviourId) => _bound[behaviourId];

    internal IReadOnlyList<BoundBehaviour> BoundTo(EntityHandle<ConstructEntity> anchor) => _instances.FindAll(i => i.Anchor == anchor);
}
