using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FtDSharp.Routines;

/// <summary>
/// Awaiter that the routine builder hands the continuation to directly instead of through <see cref="INotifyCompletion"/>.
/// </summary>
internal interface IRoutineAwaiter
{
    void Suspend(Action resume);
}

/// <summary>Awaiter for <see cref="Routine"/>. Used by <c>await</c> but not by scripts.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct RoutineAwaiter : ICriticalNotifyCompletion, IRoutineAwaiter
{
    private readonly Routine _routine;

    internal RoutineAwaiter(Routine routine) => _routine = routine;

    /// <summary>Starts the routine under the awaiting one and reports whether it already finished.</summary>
    public bool IsCompleted => AwaiterStart.StartAndCheck(_routine);

    /// <summary>Rethrows the routine's failure if it failed.</summary>
    public void GetResult() => _routine.ThrowIfFaulted();

    void IRoutineAwaiter.Suspend(Action resume) => _routine.SetContinuation(resume);

    /// <summary>Not supported: routines resume only on the tick loop.</summary>
    public void OnCompleted(Action continuation) => throw AwaiterStart.OutsideRoutine();

    /// <summary>Not supported: routines resume only on the tick loop.</summary>
    public void UnsafeOnCompleted(Action continuation) => throw AwaiterStart.OutsideRoutine();
}

/// <summary>Awaiter for <see cref="Routine{T}"/>. Used by <c>await</c> but not by scripts.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct RoutineAwaiter<T> : ICriticalNotifyCompletion, IRoutineAwaiter
{
    private readonly Routine<T> _routine;

    internal RoutineAwaiter(Routine<T> routine) => _routine = routine;

    /// <summary>Starts the routine under the awaiting one and reports whether it already finished.</summary>
    public bool IsCompleted => AwaiterStart.StartAndCheck(_routine);

    /// <summary>The routine's value, or its failure rethrown.</summary>
    public T GetResult() => _routine.Result;

    void IRoutineAwaiter.Suspend(Action resume) => _routine.SetContinuation(resume);

    /// <summary>Not supported: routines resume only on the tick loop.</summary>
    public void OnCompleted(Action continuation) => throw AwaiterStart.OutsideRoutine();

    /// <summary>Not supported: routines resume only on the tick loop.</summary>
    public void UnsafeOnCompleted(Action continuation) => throw AwaiterStart.OutsideRoutine();
}

internal static class AwaiterStart
{
    internal static bool StartAndCheck(Routine routine)
    {
        if (routine.IsCreated)
        {
            var awaiting = CurrentRoutine.Routine ?? throw OutsideRoutine();
            routine.StartUnder(awaiting);
        }
        return routine.IsFinished;
    }

    internal static InvalidOperationException OutsideRoutine() =>
        new("Routines, ticks and durations can only be awaited inside a method returning Routine.");
}
