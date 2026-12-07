using FtDSharp.Hosting;

namespace FtDSharp.Routines;

/// <summary>
/// Routine and behaviour currently running on this thread. Only the runtime uses it: it's how <c>await</c> finds the
/// scheduler and how <see cref="Script.Log"/> and drawing find their owner.
/// </summary>
internal static class CurrentRoutine
{
    [ThreadStatic] private static Routine? t_routine;
    [ThreadStatic] private static BoundBehaviour? t_owner;

    internal static Routine? Routine => t_routine;
    internal static BoundBehaviour? Owner => t_owner;

    internal static RestoreOnDispose Enter(Routine routine) => Enter(routine, routine.Owner);

    internal static RestoreOnDispose Enter(BoundBehaviour owner) => Enter(null, owner);

    private static RestoreOnDispose Enter(Routine? routine, BoundBehaviour owner)
    {
        var scope = new RestoreOnDispose(t_routine, t_owner, owner);
        t_routine = routine;
        t_owner = owner;
        owner.ReportRunning(true);
        return scope;
    }

    internal readonly struct RestoreOnDispose(Routine? routine, BoundBehaviour? owner, BoundBehaviour entered) : IDisposable
    {
        public void Dispose()
        {
            t_routine = routine;
            t_owner = owner;
            if (owner is not null) owner.ReportRunning(true);
            else entered.ReportRunning(false);
        }
    }
}
