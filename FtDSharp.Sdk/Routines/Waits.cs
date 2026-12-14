namespace FtDSharp.Routines;

/// <summary>Routine that finishes on the first tick where its check passes, which can be the tick it starts on.</summary>
internal abstract class WaitRoutine : Routine
{
    private protected override void OnStart()
    {
        Tick start = Scheduler.Tick;
        if (Passed(start, start)) Complete();
        else Scheduler.Register(new TickCheck(this, tick => Passed(start, tick) && Done()));
    }

    private protected abstract bool Passed(Tick start, Tick now);

    private bool Done()
    {
        Complete();
        return true;
    }
}

/// <summary>Routine that finishes with a value on the first tick where one is available, which can be the tick it starts on.</summary>
internal abstract class WaitRoutine<T> : Routine<T>
{
    private protected override void OnStart()
    {
        Tick start = Scheduler.Tick;
        if (TryGet(start, start, out var value)) Complete(value);
        else Scheduler.Register(new TickCheck(this, tick => TryGet(start, tick, out var found) && Done(found)));
    }

    private protected abstract bool TryGet(Tick start, Tick now, out T value);

    private bool Done(T value)
    {
        Complete(value);
        return true;
    }
}

internal sealed class DelayRoutine(Duration duration) : WaitRoutine<Duration>
{
    private protected override bool TryGet(Tick start, Tick now, out Duration waited)
    {
        waited = Duration.FromSeconds(now.Time - start.Time);
        return Elapsed.Reached(waited.Seconds, duration.Seconds);
    }
}

internal sealed class RealDelayRoutine(TimeSpan span) : WaitRoutine<TimeSpan>
{
    private protected override bool TryGet(Tick start, Tick now, out TimeSpan waited)
    {
        double seconds = now.RealTime - start.RealTime;
        waited = TimeSpan.FromSeconds(seconds);
        return Elapsed.Reached(seconds, span.TotalSeconds);
    }
}

internal sealed class TickDelayRoutine(Ticks ticks) : WaitRoutine
{
    private protected override bool Passed(Tick start, Tick now) => now.Number - start.Number >= ticks.Count;
}

internal sealed class ConditionRoutine(Func<bool> condition, ConditionHoldTimer hold, string text) : WaitRoutine
{
    private ConditionHoldTimer _hold = hold;

    internal string Text => text;

    private protected override bool Passed(Tick start, Tick now) => _hold.Observe(condition(), now);
}

internal sealed class NextTickRoutine : WaitRoutine<Tick>
{
    private protected override bool TryGet(Tick start, Tick now, out Tick value)
    {
        value = now;
        return now.Number > start.Number;
    }
}

internal sealed class NotNullRoutine<T>(Func<T?> source, string text) : WaitRoutine<T>
    where T : class
{
    internal string Text => text;

    private protected override bool TryGet(Tick start, Tick now, out T value)
    {
        value = source()!;
        return value is not null;
    }
}
