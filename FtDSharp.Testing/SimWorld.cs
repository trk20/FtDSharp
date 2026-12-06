using System.Numerics;
using FtDSharp.Hosting;
using FtDSharp.Protocol;

namespace FtDSharp.Testing;

/// <summary>Log line written by a behaviour, with the tick number and game time when it was written.</summary>
public sealed record SimLog(long Tick, double Time, string Behaviour, string Text, bool IsError);

/// <summary>
/// Construct in a <see cref="SimWorld"/>. State is set by tests, and behaviours read it through the snapshot.
/// </summary>
public sealed class SimConstruct
{
    internal SimConstruct(EntityHandle handle) => Handle = handle;

    internal EntityHandle Handle { get; }

    /// <summary>World position, in metres.</summary>
    public Vector3 Position { get; set; }

    /// <summary>
    /// Velocity, in metres per second. The world moves the construct by this velocity every physics step.
    /// </summary>
    public Vector3 Velocity { get; set; }

    /// <summary>Orientation in world space.</summary>
    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    public bool InPlay { get; internal set; } = true;

    internal ConstructRecord Record => new(Handle, Position, Velocity, Rotation);
}

/// <summary>
/// A block in a <see cref="SimWorld"/>. 
/// Tests set its members like the game would and read what scripts wrote to them.
/// </summary>
public sealed class SimBlock
{
    private readonly MemberTable _values;

    internal SimBlock(EntityHandle handle, SimConstruct construct, EntityKind kind, MemberTable values)
    {
        Handle = handle;
        Construct = construct;
        Kind = kind;
        _values = values;
    }

    internal EntityHandle Handle { get; }

    public SimConstruct Construct { get; }

    public EntityKind Kind { get; }

    /// <summary>False while destroyed. A destroyed block keeps its values, and the same block comes back when repaired.</summary>
    public bool IsAlive { get; private set; } = true;

    public void Destroy() => IsAlive = false;

    public void Repair() => IsAlive = true;

    /// <summary>Value of a member as last set by the test or written by a script, default if read before either.</summary>
    public T Get<T>(MemberKey<T> member) => _values.Get(Handle, member);

    public void Set<T>(MemberKey<T> member, T value) => _values.Set(Handle, member, value);
}

/// <summary>
/// Simulated game for tests. It implements the same snapshot-and-command backend as the game link so behaviours run unchanged. 
/// Like the game, it takes 40 physics steps per real second, each covering <see cref="Speed"/>/40 of game time, 
/// and runs scripts on the steps picked by <see cref="ScriptClock"/>. Tick 0 is the state before the first run.
/// Snapshots carry every living block and every member value, and are encoded and decoded in the same message format that the game link uses.
/// </summary>
public sealed class SimWorld
{
    private const double RealStep = 1.0 / 40;

    private readonly BehaviourHost _host = new(new WorkerGameState());
    private readonly ScriptClock _clock = new();
    private readonly List<SimConstruct> _constructs = [];
    private readonly List<SimBlock> _blocks = [];
    private readonly MemberTable _values = new();
    private readonly byte[] _messageBuffer = new byte[16 << 20];
    private readonly List<SimLog> _logs = [];
    private TickTime _time;
    private double _gameTime;
    private double _realTime;

    /// <summary>Game speed: 1 is normal, 0.25 is quarter speed, 2 is double. It can change between runs.</summary>
    public double Speed { get; set; } = 1;

    public long Tick => _time.Number;

    /// <summary>Game time at the latest script tick, in seconds.</summary>
    public double Time => _time.GameTime;

    public IReadOnlyList<SimLog> Logs => _logs;

    public SimConstruct AddConstruct(Vector3 position = default, Vector3 velocity = default)
    {
        var construct = new SimConstruct(new EntityHandle(_constructs.Count, 0)) { Position = position, Velocity = velocity };
        _constructs.Add(construct);
        return construct;
    }

    /// <summary>Adds a living block of <paramref name="kind"/> to a construct.</summary>
    public SimBlock AddBlock(SimConstruct construct, EntityKind kind)
    {
        var block = new SimBlock(new EntityHandle(_blocks.Count, 0), construct, kind, _values);
        _blocks.Add(block);
        return block;
    }

    /// <summary>Removes a construct from the world, starting from the next script tick.</summary>
    public void Remove(SimConstruct construct) => construct.InPlay = false;

    /// <summary>Binds a behaviour from a compiled project's catalog to a construct, and starts it on the current tick.</summary>
    public void Bind(ConstructBehaviourFactory behaviour, SimConstruct anchor)
    {
        _host.Refresh(TakeSnapshot());
        _host.Bind(behaviour, anchor.Handle);
        Collect();
    }

    /// <summary>Binds a behaviour built by <paramref name="create"/> to a construct, and starts it on the current tick.</summary>
    public void Bind(string name, Func<Construct, Behaviour> create, SimConstruct anchor) =>
        Bind(new ConstructBehaviourFactory(name, create), anchor);

    /// <summary>Advances physics until <paramref name="duration"/> of game time has passed.</summary>
    public void Run(Duration duration)
    {
        double end = _gameTime + duration.Seconds;
        while (_gameTime < end - ScriptClock.Tolerance) Step();
    }

    /// <summary>Advances physics until <paramref name="ticks"/> more script ticks have run.</summary>
    public void Run(Ticks ticks)
    {
        long end = _time.Number + ticks.Count;
        while (_time.Number < end) Step();
    }

    private void Step()
    {
        // The game's step length is a float, so the simulated one is too, rounding and all.
        float step = (float)(Speed * RealStep);
        _gameTime += step;
        _realTime += RealStep;
        foreach (var construct in _constructs) construct.Position += construct.Velocity * step;
        if (!_clock.Advance(step)) return;
        _time = new TickTime(_time.Number + 1, _gameTime, _clock.TakeDeltaTime(), _realTime);
        _host.Tick(TakeSnapshot());
        Collect();
    }

    private GameSnapshot TakeSnapshot()
    {
        var living = _blocks.Where(b => b.IsAlive && b.Construct.InPlay).ToDictionary(b => b.Handle);
        var snapshot = new GameSnapshot(
            _time,
            [.. _constructs.Where(c => c.InPlay).Select(c => c.Record)],
            [.. living.Values.Select(b => new BlockRecord(b.Handle, b.Construct.Handle, b.Kind))],
            _values.ToColumns(living.ContainsKey),
            []);
        return GameSnapshot.Read(_messageBuffer.AsSpan(0, snapshot.Write(_messageBuffer)));
    }

    private void Collect()
    {
        var reply = new Reply([], _host.GameState.DrainWrites());
        foreach (var write in Reply.Read(_messageBuffer.AsSpan(0, reply.Write(_messageBuffer))).Writes) _values.Apply(write);

        foreach (var command in _host.GameState.DrainCommands())
            _logs.Add(new SimLog(_time.Number, _time.GameTime, _host.Describe(command.Behaviour).Name, command.Text, command.Level == LogLevel.Error));
    }
}
