using System.Runtime.CompilerServices;
using FtDSharp.Hosting;
using FtDSharp.Routines;

namespace FtDSharp;

/// <summary>
/// Functions that scripts call by bare name: <c>Until</c>, <c>UntilNotNull</c>, <c>Repeat</c>, <c>Log</c>. 
/// The SDK's generator imports them into every script project to avoid having to manually include them, and to avoid weirdness with transitive dependencies. 
/// </summary>
public static class Script
{
    /// <summary>Waits until the <paramref name="condition"/> holds.</summary>
    /// <param name="condition">Condition to wait for, checked once per tick.</param>
    /// <param name="heldFor">How long the condition must hold without a break to finish. 
    /// Zero (default) means it will finish on the first tick where the condition holds.</param>
    /// <param name="grace">How long the condition may stop holding before the <paramref name="heldFor"/> clock
    /// restarts.</param>
    /// <param name="text">Source text of the condition, filled in by the compiler.</param>
    public static Routine Until(
        Func<bool> condition,
        Duration heldFor = default,
        Duration grace = default,
        [CallerArgumentExpression(nameof(condition))] string? text = null) =>
        new ConditionRoutine(condition, new ConditionHoldTimer(heldFor, grace), text ?? "");

    /// <summary>Waits until a nullable <paramref name="source"/> has a value, and returns it.</summary>
    /// <param name="source">Value to wait for, read once per tick.</param>
    /// <param name="text">Source text of the value, filled in by the compiler.</param>
    public static Routine<T> UntilNotNull<T>(
        Func<T?> source,
        [CallerArgumentExpression(nameof(source))] string? text = null)
        where T : class =>
        new NotNullRoutine<T>(source, text ?? "");

    /// <summary>
    /// Runs <paramref name="action"/> now and every subsequent tick (or every <paramref name="every"/> interval of game time). 
    /// Runs land on ticks, so each one can be up to a tick late, but the lateness doesn't build up. 
    /// Never finishes on its own, so end it with <see cref="Routine.Until"/>, <see cref="Routine.For"/>, or let its owner end it.
    /// </summary>
    public static Routine Repeat(Action action, Duration every = default) => new RepeatRoutine(_ => action(), every);

    /// <inheritdoc cref="Repeat(Action, Duration)"/>
    public static Routine Repeat(Action<Tick> action, Duration every = default) => new RepeatRoutine(action, every);

    /// <summary>Writes a line to the log of the running behaviour.</summary>
    public static void Log(string message) =>
        (CurrentRoutine.Owner ?? throw new InvalidOperationException("Log can only be called while a behaviour is running."))
            .Log(LogLevel.Info, message);
}
