using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace FtDSharp.Routines;

/// <summary>Builder used by the compiler for <c>async Routine</c> methods. Not called by scripts.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public struct RoutineMethodBuilder
{
    private AsyncRoutine? _routine;

    public static RoutineMethodBuilder Create() => default;

    public readonly Routine Task => _routine!;

    /// <summary>
    /// Captures the state machine without running it, because routines only start when first awaited or handed to a combiner.
    /// </summary>
    public void Start<TStateMachine>(ref TStateMachine stateMachine)
        where TStateMachine : IAsyncStateMachine
    {
#pragma warning disable IDE0017 // An object initializer would box the state machine before _routine is assigned.
        _routine = new AsyncRoutine(MethodName(typeof(TStateMachine).Name))
        {
#pragma warning restore IDE0017
            StateMachine = stateMachine
        };
    }

    /// <summary>Unused; the state machine is captured in <see cref="Start{TStateMachine}"/>.</summary>
    public readonly void SetStateMachine(IAsyncStateMachine stateMachine) { }

    public readonly void SetResult() => _routine!.Finish();

    public readonly void SetException(Exception exception) => _routine!.Fail(ExceptionDispatchInfo.Capture(exception));

    public readonly void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
        where TAwaiter : INotifyCompletion
        where TStateMachine : IAsyncStateMachine => Suspend(ref awaiter);

    public readonly void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
        where TAwaiter : ICriticalNotifyCompletion
        where TStateMachine : IAsyncStateMachine => Suspend(ref awaiter);

    private readonly void Suspend<TAwaiter>(ref TAwaiter awaiter)
    {
        if (awaiter is not IRoutineAwaiter routineAwaiter)
            throw new NotSupportedException(
                $"A Routine can only await routines, ticks, durations and conditions; {typeof(TAwaiter).Name} runs outside the tick loop.");
        routineAwaiter.Suspend(_routine!.Resume);
    }

    private static string MethodName(string stateMachineName) =>
        stateMachineName is ['<', ..] && stateMachineName.IndexOf('>') is > 1 and var end
            ? stateMachineName[1..end]
            : stateMachineName;
}
