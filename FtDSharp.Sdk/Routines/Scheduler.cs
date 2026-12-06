using System.Runtime.ExceptionServices;

namespace FtDSharp.Routines;

/// <summary>
/// Tick loop for one host. Each tick runs the checks that were registered before it began, in registration order, so a
/// routine's checks always run before the checks of routines that it started afterwards.
/// </summary>
internal sealed class Scheduler
{
    private readonly List<TickCheck> _checks = [];

    internal Tick Tick { get; private set; }

    internal void Register(TickCheck check) => _checks.Add(check);

    internal void Advance(Tick tick)
    {
        Tick = tick;
        int count = _checks.Count;
        for (int i = 0; i < count; i++)
        {
            var check = _checks[i];
            if (check.IsActive) check.Run();
        }
        _checks.RemoveAll(static check => !check.IsActive);
    }
}

/// <summary>
/// Per-tick check owned by a routine. It becomes inactive once it returns true, or once its routine stops running.
/// </summary>
internal sealed class TickCheck(Routine owner, Func<Tick, bool> onTick)
{
    private bool _removed;

    internal bool IsActive => !_removed && owner.IsRunning;

    internal void Run()
    {
        using (CurrentRoutine.Enter(owner))
        {
            try
            {
                if (onTick(owner.Scheduler.Tick)) _removed = true;
            }
            catch (Exception e)
            {
                _removed = true;
                owner.Fail(ExceptionDispatchInfo.Capture(e));
            }
        }
    }
}

/// <summary>Comparisons of elapsed time, allowing for rounding in summed step lengths.</summary>
internal static class Elapsed
{
    internal static bool Reached(double elapsed, double target) => elapsed >= target - Protocol.ScriptClock.Tolerance;

    internal static bool Exceeds(double elapsed, double limit) => elapsed > limit + Protocol.ScriptClock.Tolerance;
}
