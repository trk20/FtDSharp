using System.Globalization;
using FtDSharp.Routines;

namespace FtDSharp;

/// <summary>
/// Length of game time, which runs faster or slower with game speed. Write it as <c>1.5.Seconds</c> and await it
/// directly: <c>await 1.5.Seconds;</c>. Use <see cref="Ticks"/> for a number of ticks, and <see cref="TimeSpan"/> for
/// wall-clock time.
/// </summary>
public readonly record struct Duration
{
    private Duration(double seconds) => Seconds = seconds;

    public double Seconds { get; }

    public static Duration FromSeconds(double seconds) => new(seconds);

    /// <summary>
    /// Awaiter that resumes on the first tick at or past this much game time, and returns how much actually passed.
    /// Ticks are about 1/40 s apart, so the wait can run over by up to one tick.
    /// </summary>
    public RoutineAwaiter<Duration> GetAwaiter() => new DelayRoutine(this).GetAwaiter();

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Seconds:0.###} s");
}

/// <summary>Number of ticks. Write it as <c>3.Ticks</c> and await it directly: <c>await 3.Ticks;</c></summary>
public readonly record struct Ticks
{
    private Ticks(int count) => Count = count;

    public int Count { get; }

    public static Ticks FromCount(int count) => new(count);

    /// <summary>Awaiter that resumes after this many ticks.</summary>
    public RoutineAwaiter GetAwaiter() => new TickDelayRoutine(this).GetAwaiter();

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Count} ticks");
}

/// <summary>
/// Literals for the three kinds of time, and awaiting them: <c>1.5.Seconds</c>, <c>3.Ticks</c>, and <see
/// cref="TimeSpan"/>.
/// </summary>
public static class TimeLiterals
{
    extension(int value)
    {
        public Ticks Ticks => FtDSharp.Ticks.FromCount(value);

        /// <summary>This many seconds of game time.</summary>
        public Duration Seconds => Duration.FromSeconds(value);
    }

    extension(double value)
    {
        /// <summary>This many seconds of game time.</summary>
        public Duration Seconds => Duration.FromSeconds(value);
    }

    extension(float value)
    {
        /// <summary>This many seconds of game time.</summary>
        public Duration Seconds => Duration.FromSeconds(value);
    }

    extension(TimeSpan span)
    {
        /// <summary>
        /// Awaiter that resumes on the first tick at or past this much wall-clock time, and returns how much actually
        /// passed. Use it for work that must follow the real clock at any game speed, such as an animation.
        /// </summary>
        public RoutineAwaiter<TimeSpan> GetAwaiter() => new RealDelayRoutine(span).GetAwaiter();
    }
}
