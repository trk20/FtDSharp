using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using FtDSharp.Protocol;

// Stand-in for the game: one construct flying along X at 40 m/s, a snapshot every 25 ms, printing the worker's events.
// Type "deploy" to deploy the project folder again, "quit" to stop.

if (args is not [var projectFolder] || !Directory.Exists(projectFolder))
{
    Console.Error.WriteLine("usage: FtDSharp.Driver <project folder>");
    return 2;
}
projectFolder = Path.GetFullPath(projectFolder);

var construct = new EntityHandle<ConstructEntity>(1, 0);
var commands = new BlockingCollection<string>();
var input = new Thread(() =>
{
    while (Console.ReadLine() is { } line) commands.Add(line.Trim());
    commands.Add("quit");
})
{ IsBackground = true };
input.Start();

using var link = HostLink.Start(
    "dotnet",
    $"\"{Path.Combine(AppContext.BaseDirectory, "FtDSharp.Worker.dll")}\" host",
    line => Console.WriteLine($"[worker] {line}"),
    TimeSpan.FromSeconds(30));
Console.WriteLine($"deploying {projectFolder}; commands: deploy, quit");

long tick = 0;
int nextRequest = 1;
var pending = new List<Request> { new DeployRequest(nextRequest++, construct, projectFolder) };
var clock = Stopwatch.StartNew();

while (true)
{
    while (commands.TryTake(out var command))
    {
        switch (command)
        {
            case "deploy":
                pending.Add(new DeployRequest(nextRequest++, construct, projectFolder));
                break;
            case "quit":
                return 0;
        }
    }

    tick++;
    var position = new Vector3(tick, 0, 0);
    var time = new TickTime(tick, tick * ScriptClock.Interval, ScriptClock.Interval, clock.Elapsed.TotalSeconds);
    link.Publish(new GameSnapshot(time, [new ConstructRecord(construct, default, position, new Vector3(40, 0, 0), Quaternion.Identity)], [], [], [], [.. pending]));
    pending.Clear();
    if (!link.WaitForReply(TimeSpan.FromSeconds(1)))
    {
        Console.WriteLine(link.WorkerAlive ? $"tick {tick}: no reply within 1 s" : "worker exited");
        if (!link.WorkerAlive) return 1;
        continue;
    }
    foreach (var e in link.ReadReply().Events) Console.WriteLine($"tick {tick}: {e}");

    var wait = TimeSpan.FromMilliseconds(25 * tick) - clock.Elapsed;
    if (wait > TimeSpan.Zero) Thread.Sleep(wait);
}
