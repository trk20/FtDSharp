using System.Collections.Concurrent;
using System.Numerics;
using FtDSharp.Protocol;
using Shouldly;

namespace FtDSharp.Worker.Tests;

/// <summary>Tests for the worker running as a separate process driven through the shared map.</summary>
public class WorkerProcessTests
{
    private static readonly EntityHandle<ConstructEntity> ConstructHandle = new(1, 0);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    [Test]
    public void The_worker_process_runs_a_deployed_project_and_then_a_redeployed_one()
    {
        using var project = TempProject.With("Beacon.cs", TempProject.Beacon("first"));
        var workerLog = new ConcurrentQueue<string>();
        using var link = HostLink.Start(
            "dotnet",
            $"\"{Path.Combine(AppContext.BaseDirectory, "FtDSharp.Worker.dll")}\" host",
            workerLog.Enqueue,
            Patience);
        var game = new FakeGame(link);

        game.Tick(new DeployRequest(1, ConstructHandle, project.Path));
        game.RunUntil(e => e is DeployResult).ShouldBeOfType<DeployResult>().Succeeded.ShouldBeTrue(string.Join("\n", workerLog));
        game.RunUntil(e => e is LogEvent).ShouldBeOfType<LogEvent>().Text.ShouldBe("first");

        project.Write("Beacon.cs", TempProject.Beacon("second"));
        game.Tick(new DeployRequest(2, ConstructHandle, project.Path));
        game.RunUntil(e => e is DeployResult).ShouldBeOfType<DeployResult>().RequestId.ShouldBe(2);
        game.RunUntil(e => e is LogEvent { Text: "second" });
        game.Tick();
        game.TakeReceived().OfType<LogEvent>().Select(e => e.Text).ShouldBe(["second"]);
    }

    /// <summary>Stand-in for the game: one construct, a snapshot per tick, and the events from each reply.</summary>
    private sealed class FakeGame(HostLink link)
    {
        private readonly Queue<WorkerEvent> _received = [];
        private long _tick;

        public void Tick(params Request[] requests)
        {
            double time = ++_tick * ScriptClock.Interval;
            var tickTime = new TickTime(_tick, time, ScriptClock.Interval, time);
            link.Publish(new GameSnapshot(tickTime, [new ConstructRecord(ConstructHandle, default, Vector3.Zero, Vector3.Zero, Quaternion.Identity)], [], [], [], requests));
            link.WaitForReply(Patience).ShouldBeTrue($"no reply to tick {_tick}");
            foreach (var e in link.ReadReply().Events) _received.Enqueue(e);
        }

        public WorkerEvent[] TakeReceived()
        {
            var events = _received.ToArray();
            _received.Clear();
            return events;
        }

        /// <summary>Ticks until an event matching <paramref name="match"/> arrives, discarding the ones before it.</summary>
        public WorkerEvent RunUntil(Func<WorkerEvent, bool> match)
        {
            var deadline = DateTime.UtcNow + Patience;
            while (DateTime.UtcNow < deadline)
            {
                while (_received.TryDequeue(out var e))
                {
                    if (match(e)) return e;
                }
                Thread.Sleep(5);
                Tick();
            }
            throw new TimeoutException("The expected event did not arrive.");
        }
    }
}
