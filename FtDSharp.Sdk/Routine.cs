using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using FtDSharp.Hosting;
using FtDSharp.Routines;

namespace FtDSharp;

/// <summary>
/// Work that runs across game ticks. A routine starts when it is first awaited or handed to a combiner like <see cref="Together"/>. 
/// Runs as part of whatever started it: when that ends, the routine ends too, without resuming or running <c>finally</c> blocks.
/// </summary>
[AsyncMethodBuilder(typeof(RoutineMethodBuilder))]
public abstract class Routine
{
    private RoutineState _state;
    private Routine? _parent;
    private List<Routine>? _children;
    private Action? _continuation;
    private ExceptionDispatchInfo? _fault;

    private protected Routine() { }

    internal Scheduler Scheduler { get; private set; } = null!;
    internal BoundBehaviour Owner { get; private set; } = null!;
    internal bool IsRunning => _state == RoutineState.Running;
    internal bool IsFinished => _state is RoutineState.Completed or RoutineState.Faulted;
    internal bool IsCreated => _state == RoutineState.Created;
    internal ExceptionDispatchInfo? Fault => _fault;

    /// <summary>
    /// Ends this routine when <paramref name="condition"/> holds. 
    /// The condition is checked at the start of each tick before the routine resumes.
    /// </summary>
    /// <param name="condition">Condition that ends the routine.</param>
    /// <param name="heldFor">How long the condition must hold without a break. 
    /// Zero ends the routine on the first tick that the condition holds.</param>
    /// <param name="grace">How long the condition may stop holding before the <paramref name="heldFor"/> clock
    /// restarts.</param>
    /// <param name="text">Source text of the condition, filled in by the compiler.</param>
    public Routine Until(
        Func<bool> condition,
        Duration heldFor = default,
        Duration grace = default, // note: might want better handling of grace period - what about consecutive versus intermittent breaks?
        [CallerArgumentExpression(nameof(condition))] string? text = null) =>
        new UntilRoutine(this, condition, new ConditionHoldTimer(heldFor, grace), text ?? "");

    /// <summary>Ends this routine once <paramref name="duration"/> of game time has passed since it started.</summary>
    public Routine For(Duration duration) => new ForRoutine(this, duration);

    /// <summary>
    /// Runs every routine at once, and finishes when all of them have. If one fails, the others end and the failure
    /// carries on to whatever awaited this.
    /// </summary>
    public static Routine Together(params Routine[] routines) => new TogetherRoutine(routines);

    public RoutineAwaiter GetAwaiter() => new(this);

    internal static Routine? Current => CurrentRoutine.Routine;

    internal void Start(Scheduler scheduler, BoundBehaviour owner, Routine? parent)
    {
        if (_state != RoutineState.Created)
        {
            if (_state == RoutineState.Ended) return;
            throw new InvalidOperationException("A routine can only be started once.");
        }
        Scheduler = scheduler;
        Owner = owner;
        _parent = parent;
        if (parent is not null) (parent._children ??= []).Add(this);
        _state = RoutineState.Running;
        using (CurrentRoutine.Enter(this))
        {
            try { OnStart(); }
            catch (Exception e) { Fail(ExceptionDispatchInfo.Capture(e)); }
        }
    }

    internal void StartUnder(Routine parent) => Start(parent.Scheduler, parent.Owner, parent);

    internal void SetContinuation(Action continuation) => _continuation = continuation;

    /// <summary>Ends this routine and everything it started. Nothing resumes and <c>finally</c> blocks don't run.</summary>
    internal void End()
    {
        if (_state is RoutineState.Completed or RoutineState.Faulted or RoutineState.Ended) return;
        _state = RoutineState.Ended;
        Detach();
    }

    internal void ThrowIfFaulted() => _fault?.Throw();

    private protected abstract void OnStart();

    /// <summary>
    /// Starts an inner routine. When the inner routine finishes or fails, this one finishes or fails the same way.
    /// </summary>
    private protected void RunInner(Routine inner)
    {
        inner.SetContinuation(() =>
        {
            if (inner.Fault is { } fault) Fail(fault);
            else Complete();
        });
        inner.StartUnder(this);
    }

    private protected void Complete()
    {
        if (_state != RoutineState.Running) return;
        _state = RoutineState.Completed;
        Finish();
    }

    internal void Fail(ExceptionDispatchInfo fault)
    {
        if (_state != RoutineState.Running) return;
        _fault = fault;
        _state = RoutineState.Faulted;
        Finish();
    }

    private void Finish()
    {
        Detach();
        var continuation = _continuation;
        _continuation = null;
        continuation?.Invoke();
    }

    private void Detach()
    {
        _parent?._children?.Remove(this);
        if (_children is { Count: > 0 } children)
        {
            foreach (var child in children.ToArray()) child.End();
            children.Clear();
        }
        if (_state == RoutineState.Ended) _continuation = null;
    }

    private enum RoutineState { Created, Running, Completed, Faulted, Ended }
}

public abstract class Routine<T> : Routine
{
    private T _result = default!;

    private protected Routine() { }

    public new RoutineAwaiter<T> GetAwaiter() => new(this);

    private protected void Complete(T result)
    {
        _result = result;
        Complete();
    }

    internal T Result
    {
        get
        {
            ThrowIfFaulted();
            return _result;
        }
    }
}
