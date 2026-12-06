using FtDSharp.Routines;

namespace FtDSharp;

/// <summary>
/// Script tick: the point at which scripts run. Ticks are about 1/40 of a game second apart at normal speed and in slow motion. 
/// When the game runs faster than normal (if ever), there is one tick per physics step.
/// </summary>
public readonly record struct Tick
{
    internal Tick(long number, double time, float deltaTime, double realTime)
    {
        Number = number;
        Time = time;
        DeltaTime = deltaTime;
        RealTime = realTime;
    }

    /// <summary>Ticks counted since the game started.</summary>
    public long Number { get; }

    /// <summary>Game time in seconds. It runs faster or slower with game speed and stops while the game is paused.</summary>
    public double Time { get; }

    /// <summary>Game time in seconds since the previous tick.</summary>
    public float DeltaTime { get; }

    /// <summary>Wall-clock seconds since the game started, unaffected by game speed.</summary>
    public double RealTime { get; }

    /// <summary>Waits for the next tick and returns it.</summary>
    public static Routine<Tick> Next => new NextTickRoutine();
}
