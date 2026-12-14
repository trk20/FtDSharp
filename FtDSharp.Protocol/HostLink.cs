using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace FtDSharp.Protocol;

/// <summary>
/// Host end of the worker link. Starts the worker process, publishes a snapshot per tick and collects the reply. 
/// Worker gets woken up through stdin and exits when that channel closes.
/// </summary>
public sealed class HostLink : IDisposable
{
    private readonly SharedMap _map;
    private readonly Process _process;
    private readonly Stream _wake;
    private long _seq;

    private HostLink(SharedMap map, Process process)
    {
        _map = map;
        _process = process;
        _wake = process.StandardInput.BaseStream;
    }

    public bool WorkerAlive => !_process.HasExited;

    public bool ReplyReady => _map.ReadLong(SharedMapLayout.DoneSeq) == _seq;

    /// <summary>
    /// Construct whose script code the worker was running when it last reported, or the default handle if none was.
    /// Still readable after the worker has died.
    /// </summary>
    public EntityHandle<ConstructEntity> RunningScriptOf =>
        SharedMapLayout.RunningScript.Unpack(_map.ReadLong(SharedMapLayout.RunningScriptOf));

    /// <summary>
    /// Starts the worker and waits until it has opened the map. 
    /// Appends the map's location to <paramref name="arguments"/> and forwards the worker's stderr to <paramref name="log"/>.
    /// </summary>
    public static HostLink Start(string fileName, string arguments, Action<string> log, TimeSpan startupTimeout)
    {
        int processId;
        using (var current = Process.GetCurrentProcess()) processId = current.Id;
        var map = SharedMap.Create(processId);

        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = $"{arguments} \"{map.Location}\"",
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            },
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null) log(e.Data);
        };
        process.Start();
        process.BeginErrorReadLine();

        var waited = Stopwatch.StartNew();
        while (map.ReadLong(SharedMapLayout.WorkerReady) == 0)
        {
            if (process.HasExited || waited.Elapsed > startupTimeout)
            {
                if (!process.HasExited) process.Kill();
                map.DeleteFile();
                map.Dispose();
                throw new IOException(process.HasExited
                    ? $"Worker exited during startup with code {process.ExitCode}."
                    : $"Worker did not open the map within {startupTimeout.TotalSeconds} s.");
            }
            Thread.Sleep(5);
        }
        map.DeleteFile();
        string workerSchema = new MessageReader(map.WorkerSchema).String();
        if (workerSchema != Schema.Hash)
        {
            process.Kill();
            map.Dispose();
            throw new IOException(
                $"The worker was built for game schema {workerSchema} but the mod for {Schema.Hash}. Build and deploy both together.");
        }
        return new HostLink(map, process);
    }

    public void Publish(GameSnapshot snapshot)
    {
        _map.WriteInt(SharedMapLayout.SnapshotBytes, snapshot.Write(_map.Snapshot));
        _map.WriteLong(SharedMapLayout.PublishSeq, ++_seq);
        _wake.WriteByte(1);
        _wake.Flush();
    }

    public bool WaitForReply(TimeSpan timeout)
    {
        var waited = Stopwatch.StartNew();
        var spinner = new SpinWait();
        while (!ReplyReady)
        {
            if (waited.Elapsed > timeout || !WorkerAlive) return false;
            spinner.SpinOnce();
        }
        return true;
    }

    /// <summary>Reply to the last snapshot. Valid only once <see cref="ReplyReady"/> is true.</summary>
    public Reply ReadReply() => Reply.Read(_map.Events.Slice(0, _map.ReadInt(SharedMapLayout.EventBytes)));

    /// <summary>Ends the worker at once, without asking it to shut down. For a worker that has stopped answering.</summary>
    public void Kill()
    {
        if (WorkerAlive) _process.Kill();
        Dispose();
    }

    public void Dispose()
    {
        if (WorkerAlive)
        {
            _map.WriteInt(SharedMapLayout.Shutdown, 1);
            _wake.Dispose();
            if (!_process.WaitForExit(2000)) _process.Kill();
        }
        _process.Dispose();
        _map.Dispose();
    }
}
