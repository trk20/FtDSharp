using System;
using System.Collections.Generic;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>Player-facing deploy status, compiler messages and recent log lines for a construct.</summary>
public sealed class ScriptConsole
{
    public const int MaxLines = 30;

    private readonly List<string> _lines = new();

    public string Status { get; private set; } = "Nothing deployed this session.";

    public IReadOnlyList<string> Diagnostics { get; private set; } = Array.Empty<string>();

    public IReadOnlyList<string> Lines => _lines;

    public DeployResult? LastResult { get; private set; }

    public void Deploying(string folder)
    {
        Status = $"Compiling {folder} ...";
        Diagnostics = [];
    }

    public void Restoring()
    {
        Status = "Compiling the project saved with this construct ...";
        Diagnostics = [];
    }

    public void WorkerStopped(string what)
    {
        Status = $"The script worker {what}. Restarting it ...";
        Diagnostics = [];
    }

    public void StoppedTheWorker()
    {
        Status = "Not running: the script worker crashed or hung while running this project. Deploy to run it again.";
        Diagnostics = [];
    }

    public void Apply(DeployResult result)
    {
        LastResult = result;
        Status = result.Succeeded
            ? $"Running project {result.Hash}."
            : "Project refused; the previous project, if any, keeps running.";
        Diagnostics = result.Diagnostics;
    }

    public void Add(LogEvent log)
    {
        _lines.Add((log.IsError ? "error " : "") + log.Behaviour + ": " + log.Text);
        if (_lines.Count > MaxLines) _lines.RemoveRange(0, _lines.Count - MaxLines);
    }
}
