namespace FtDSharp.Protocol;

/// <summary>Clock value for one script tick in seconds.</summary>
public readonly struct TickTime
{
    public TickTime(long number, double gameTime, double deltaTime, double realTime)
    {
        Number = number;
        GameTime = gameTime;
        DeltaTime = deltaTime;
        RealTime = realTime;
    }

    /// <summary>Script ticks since the game side started counting.</summary>
    public long Number { get; }

    /// <summary>Game time, which runs faster or slower with game speed and stops while paused.</summary>
    public double GameTime { get; }

    /// <summary>Game time since the previous script tick.</summary>
    public double DeltaTime { get; }

    /// <summary>Wall-clock time, unaffected by game speed.</summary>
    public double RealTime { get; }
}

/// <summary>
/// Controls which physics steps are script ticks. The game runs about 40 physics steps per real second at any speed, so
/// in slow motion each step covers less actual game time. A step is a script tick when waiting one more step of the same
/// length would take the game time since the last script tick past <see cref="Interval"/>. So at or below normal speed,
/// scripts run about 40 times per game second: sometimes slightly more often, never noticeably less. 
/// If the game is running faster than normal for some reason, every step is a script tick.<br/>
/// This keeps a roughly consistent script tick rate which should make it easier to reason about game logic and timing.
/// </summary>
public sealed class ScriptClock
{
    public const double Interval = 1.0 / 40;

    /// <summary>
    /// Allowance for rounding in sums of step lengths, so that steps which divide the interval exactly don't make a tick come a step early. 
    /// The SDK also uses it when comparing elapsed time against a target.
    /// </summary>
    public const double Tolerance = 1e-6;

    private double _sinceTick;

    /// <summary>Adds a physics step of <paramref name="seconds"/> of game time. True when it is a script tick.</summary>
    public bool Advance(double seconds)
    {
        _sinceTick += seconds;
        return _sinceTick + seconds > Interval + Tolerance;
    }

    public double TakeDeltaTime()
    {
        double since = _sinceTick;
        _sinceTick = 0;
        return since;
    }
}
