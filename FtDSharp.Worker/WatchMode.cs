using FtDSharp.Projects;

namespace FtDSharp.Worker;

/// <summary>
/// Worker mode for manual runs against a project folder. It checks every change, and deploys when <c>deploy</c> is
/// typed on standard input, standing in for the block UI and an editor command.
/// </summary>
internal static class WatchMode
{
    // note: this feels a bit jank, maybe wants something like a VSCode extension and/or an in-game editor.
    internal static int Run(string folder)
    {
        var session = new EditingSession(SdkToolchain.CreateCompiler());
        var gate = new Lock();

        void Refresh()
        {
            lock (gate)
            {
                if (!ProjectFolder.TryRead(folder, out var snapshot))
                {
                    Console.WriteLine("could not read the project just now; waiting for the next change");
                    return;
                }
                var check = session.UpdateWorkingCopy(snapshot);
                foreach (var diagnostic in check.Diagnostics) Console.WriteLine(diagnostic);
                Console.WriteLine(Describe(session, snapshot));
            }
        }

        using var watcher = new ProjectWatcher(folder);
        watcher.Changed += Refresh;
        Refresh();
        Console.WriteLine("commands: deploy, quit");

        while (Console.ReadLine() is { } line)
        {
            switch (line.Trim())
            {
                case "deploy":
                    lock (gate)
                    {
                        var outcome = session.Deploy();
                        string detail = outcome == DeployOutcome.Deployed
                            ? $": {session.Deployed!.Source.Hash.Short}, {ProjectArchive.Pack(session.Deployed.Source).Length} bytes in the blueprint"
                            : "";
                        Console.WriteLine(outcome + detail);
                    }
                    break;
                case "quit":
                    return 0;
            }
        }
        return 0;
    }

    private static string Describe(EditingSession session, ProjectSnapshot working)
    {
        var status = session.Status;
        string deployed = session.Deployed is { } d ? "running " + d.Source.Hash.Short : "nothing deployed";
        string state = status.HasErrors ? "has errors" : status.HasUndeployedChanges ? "ready to deploy" : "matches what is running";
        return $"working copy {working.Hash.Short} ({working.Files.Length} files) {state}; {deployed}";
    }
}
