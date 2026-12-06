namespace FtDSharp.Routines;

/// <summary>
/// Runs an inner routine until a condition holds. The condition is registered before the inner routine starts, so on
/// the tick that the condition holds, the inner routine does not run.
/// </summary>
internal sealed class UntilRoutine(Routine inner, Func<bool> condition, ConditionHoldTimer hold, string text) : Routine
{
    private ConditionHoldTimer _hold = hold;

    internal string Text => text;

    private protected override void OnStart()
    {
        if (_hold.Observe(condition(), Scheduler.Tick))
        {
            inner.End();
            Complete();
            return;
        }
        Scheduler.Register(new TickCheck(this, tick => _hold.Observe(condition(), tick) && Stop()));
        RunInner(inner);
    }

    private bool Stop()
    {
        Complete();
        return true;
    }
}

internal sealed class ForRoutine(Routine inner, Duration duration) : Routine
{
    private protected override void OnStart()
    {
        if (Elapsed.Reached(0, duration.Seconds))
        {
            inner.End();
            Complete();
            return;
        }
        double start = Scheduler.Tick.Time;
        Scheduler.Register(new TickCheck(this, tick => Elapsed.Reached(tick.Time - start, duration.Seconds) && Stop()));
        RunInner(inner);
    }

    private bool Stop()
    {
        Complete();
        return true;
    }
}

internal sealed class TogetherRoutine(Routine[] routines) : Routine
{
    private int _remaining;

    private protected override void OnStart()
    {
        _remaining = routines.Length;
        if (_remaining == 0)
        {
            Complete();
            return;
        }
        foreach (var routine in routines)
        {
            routine.SetContinuation(() => OnFinished(routine));
            routine.StartUnder(this);
            if (!IsRunning) return;
        }
    }

    private void OnFinished(Routine routine)
    {
        if (routine.Fault is { } fault) Fail(fault);
        else if (--_remaining == 0) Complete();
    }
}

/// <summary>
/// Runs an action now, and then every tick or at an interval of game time, until whatever started it ends it. Each run
/// is due one interval after the previous run was due (not after it actually ran) so overshoot from tick spacing doesn't build up. 
/// Runs that fall behind more than an interval are skipped.
/// </summary>
internal sealed class RepeatRoutine(Action<Tick> action, Duration every) : Routine // skipping probably won't happen in practice
{
    private protected override void OnStart()
    {
        Tick start = Scheduler.Tick;
        action(start);
        if (Elapsed.Reached(0, every.Seconds))
        {
            Scheduler.Register(new TickCheck(this, tick =>
            {
                action(tick);
                return false;
            }));
            return;
        }
        double due = start.Time + every.Seconds;
        Scheduler.Register(new TickCheck(this, tick =>
        {
            if (!Elapsed.Reached(tick.Time, due)) return false;
            while (Elapsed.Reached(tick.Time, due)) due += every.Seconds;
            action(tick);
            return false;
        }));
    }
}
