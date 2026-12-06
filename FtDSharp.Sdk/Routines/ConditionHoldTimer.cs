namespace FtDSharp.Routines;

/// <summary>
/// Tracks whether a condition has held for long enough. A break of up to the grace period does not restart the clock.
/// </summary>
internal struct ConditionHoldTimer(Duration heldFor, Duration grace)
{
    private double? _since;
    private double _lastHeld;

    internal bool Observe(bool holds, Tick tick)
    {
        if (holds)
        {
            _since ??= tick.Time;
            _lastHeld = tick.Time;
            return Elapsed.Reached(tick.Time - _since.Value, heldFor.Seconds);
        }
        if (_since is not null && Elapsed.Exceeds(tick.Time - _lastHeld, grace.Seconds)) _since = null;
        return false;
    }
}
