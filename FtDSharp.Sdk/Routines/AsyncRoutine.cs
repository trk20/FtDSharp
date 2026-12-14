using System.Runtime.CompilerServices;

namespace FtDSharp.Routines;

/// <summary>Routine backed by an <c>async Routine</c> method's state machine.</summary>
internal sealed class AsyncRoutine(string name) : Routine
{
    private Action? _resume;

    internal IAsyncStateMachine StateMachine { get; set; } = null!;
    internal string Name => name;
    internal Action Resume => _resume ??= Step;

    internal void Finish() => Complete();

    private protected override void OnStart() => Step();

    private void Step()
    {
        if (!IsRunning) return;
        using (CurrentRoutine.Enter(this))
            StateMachine.MoveNext();
    }
}
