using FtDSharp.Projects;
using FtDSharp.Protocol;

namespace FtDSharp.Worker;

/// <summary>
/// Worker mode used when the game launches the worker. 
/// Answers one frame per script tick over the shared map until the game closes the link. 
/// stdin is the wake-up signal and stderr goes to the game's log.
/// </summary>
internal static class HostMode
{
    internal static int Run(string mapLocation)
    {
        using var link = WorkerLink.Open(mapLocation, Console.OpenStandardInput(), Environment.ProcessId);
        var runtime = new ScriptRuntime(SdkToolchain.CreateCompiler());
        Console.Error.WriteLine($"worker ready, pid {Environment.ProcessId}, .NET {Environment.Version}");

        while (link.NextFrame() is { } frame)
        {
            IReadOnlyList<WorkerEvent> events;
            try
            {
                events = runtime.Tick(frame);
            }
            catch (Exception e)
            {
                // An exception from the runtime itself: log and try to keep serving ticks to avoid stopping every construct's scripts.
                Console.Error.WriteLine($"tick {frame.Time.Number} failed: {e}");
                events = [];
            }
            link.Reply(events);
        }
        return 0;
    }
}
