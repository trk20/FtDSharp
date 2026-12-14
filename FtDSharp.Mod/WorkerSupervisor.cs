using System;
using System.Diagnostics;
using System.Threading.Tasks;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Owner of the worker process. 
/// Starts a worker in the background so the game does not wait on it, and starts a new one after it is stopped. 
/// The wait before a restart doubles with each stop in a row, and after <see cref="MaxStopsInARow"/> it gives up. 
/// A worker that fails to start is not retried, because the cause (a missing file or a mismatched build) does not go away by itself.
/// </summary>
internal sealed class WorkerSupervisor(Func<HostLink> startWorker, Action<string> log) : IDisposable
{
    private const int MaxStopsInARow = 5;

    /// <summary>A worker that runs this long before it stops resets the count of stops in a row.</summary>
    private static readonly TimeSpan HealthyRun = TimeSpan.FromMinutes(1);

    private readonly Stopwatch _sinceChange = Stopwatch.StartNew();
    private Task<HostLink>? _starting;
    private TimeSpan _restartDelay;
    private int _stopsInARow;
    private string? _startFailure;

    /// <summary>The running worker's link when it exists. Null while a worker is starting or waiting to restart.</summary>
    public HostLink? Link { get; private set; }

    /// <summary>Count of workers that have started. Each increment is a new worker.</summary>
    public int Generation { get; private set; }

    public string? Problem =>
        _startFailure is not null ? $"The script worker did not start: {_startFailure}"
        : _stopsInARow >= MaxStopsInARow ? $"The script worker stopped {MaxStopsInARow} times in a row. Restart the game to start it again."
        : Link is null ? "The script worker is starting."
        : null;

    /// <summary>Takes up a worker that finished starting, or starts one when it is due.</summary>
    public void Update()
    {
        if (Link is not null) return;
        if (_starting is { IsCompleted: true } started)
        {
            _starting = null;
            if (started.Status == TaskStatus.RanToCompletion)
            {
                Link = started.Result;
                Generation++;
                _sinceChange.Restart();
                log($"Worker {Generation} started.");
            }
            else
            {
                Exception failure = started.Exception?.GetBaseException() ?? new OperationCanceledException();
                _startFailure = failure.Message;
                log($"The worker did not start: {failure}");
            }
            return;
        }
        if (_starting is null && _startFailure is null && _stopsInARow < MaxStopsInARow && _sinceChange.Elapsed >= _restartDelay)
        {
            _starting = Task.Run(startWorker);
        }
    }

    /// <summary>
    /// Ends the running worker, killing it if it is still alive, and schedules a new one.
    /// Returns the construct whose script code the worker was running, or the default handle if none was.
    /// </summary>
    public EntityHandle<ConstructEntity> Stop()
    {
        if (Link is not { } link) return default;
        EntityHandle<ConstructEntity> running = link.RunningScriptOf;
        link.Kill();
        Link = null;
        _stopsInARow = _sinceChange.Elapsed >= HealthyRun ? 1 : _stopsInARow + 1;
        _restartDelay = TimeSpan.FromSeconds(1 << (_stopsInARow - 1));
        _sinceChange.Restart();
        return running;
    }

    public void Dispose()
    {
        Link?.Dispose();
        _starting?.ContinueWith(started =>
        {
            if (started.Status == TaskStatus.RanToCompletion) started.Result.Dispose();
        });
    }
}
