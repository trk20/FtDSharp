using FtDSharp.Projects;
using FtDSharp.Protocol;

namespace FtDSharp.Worker;

/// <summary>
/// Worker mode used when the game launches the worker. 
/// Answers one snapshot per script tick over the shared map until the game closes the link. 
/// stdin is the wake-up signal and stderr goes to the game's log.
/// </summary>
internal static class HostMode
{
    internal static int Run(string mapLocation)
    {
        using var link = WorkerLink.Open(mapLocation, Console.OpenStandardInput(), Environment.ProcessId);
        var runtime = new ScriptRuntime(SdkToolchain.CreateCompiler(), link.ReportRunningScript);
        Console.Error.WriteLine($"worker ready, pid {Environment.ProcessId}, .NET {Environment.Version}");

        while (link.NextSnapshot() is { } snapshot)
        {
            Reply reply;
            try
            {
                reply = runtime.Tick(snapshot);
            }
            catch (Exception e)
            {
                // An exception from the runtime itself: log and try to keep serving ticks to avoid stopping every construct's scripts.
                Console.Error.WriteLine($"tick {snapshot.Time.Number} failed: {e}");
                reply = Reply.Empty;
            }
            link.Reply(reply);
        }
        return 0;
    }
}
