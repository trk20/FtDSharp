using FtDSharp.Projects;

namespace FtDSharp.Worker;

/// <summary>Notifier for source-file changes, raised once a burst of saves has finished.</summary>
public sealed class ProjectWatcher : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(150);

    private readonly FileSystemWatcher _watcher;
    private readonly Timer _settle;

    public ProjectWatcher(string root)
    {
        _settle = new Timer(_ => Changed?.Invoke());
        _watcher = new FileSystemWatcher(root) { IncludeSubdirectories = true };
        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Deleted += OnFileEvent;
        _watcher.Renamed += (_, e) =>
        {
            if (IsSourceEvent(e.Name) || IsSourceEvent(e.OldName)) Restart();
        };
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>Raised on a thread-pool thread.</summary>
    public event Action? Changed;

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        if (IsSourceEvent(e.Name)) Restart();
    }

    private static bool IsSourceEvent(string? relativePath) => relativePath is not null && ProjectFolder.IsSource(relativePath);

    private void Restart() => _settle.Change(Quiet, Timeout.InfiniteTimeSpan);

    public void Dispose()
    {
        _watcher.Dispose();
        _settle.Dispose();
    }
}
