using FtDSharp.Testing;
using Shouldly;
using static FtDSharp.Script;

namespace FtDSharp.Sdk.Tests;

public class RoutineTests
{
    private sealed class TestBehaviour(Func<Routine> body) : Behaviour
    {
        protected internal override Routine Run() => body();
    }

    private static (SimWorld World, SimConstruct Ship) Running(Func<SimWorld, Func<Routine>> body)
    {
        var world = new SimWorld();
        var ship = world.AddConstruct();
        world.Bind("TestBehaviour", _ => new TestBehaviour(body(world)), ship);
        return (world, ship);
    }

    private static long[] TicksOf(SimWorld world, string text) =>
        [.. world.Logs.Where(log => log.Text == text).Select(log => log.Tick)];

    [Test]
    [Arguments(2, 11)]
    [Arguments(3, 17)]
    public void Until_heldFor_restarts_its_clock_only_after_a_break_longer_than_grace(int breakTicks, long expectedTick)
    {
        bool Holds(long tick) => tick >= 1 && (tick < 4 || tick >= 4 + breakTicks);
        var (world, _) = Running(world => async () =>
        {
            await Until(() => Holds(world.Tick), heldFor: 0.25.Seconds, grace: 0.05.Seconds);
            Log("held");
        });

        world.Run(1.Seconds);

        TicksOf(world, "held").ShouldBe([expectedTick]);
    }

    [Test]
    public void A_routine_ended_by_Until_does_not_run_on_the_tick_the_condition_holds()
    {
        var (world, _) = Running(world => async () =>
        {
            await Repeat(() => Log("repeat")).Until(() => world.Tick >= 3);
            Log("after");
        });

        world.Run(10.Ticks);

        TicksOf(world, "repeat").ShouldBe([0, 1, 2]);
        TicksOf(world, "after").ShouldBe([3]);
    }

    [Test]
    public void For_runs_a_repeat_once_per_tick_for_exactly_its_duration()
    {
        var (world, _) = Running(_ => async () =>
        {
            await Repeat(() => Log("repeat")).For(1.5.Seconds);
            Log("after");
        });

        world.Run(2.Seconds);

        TicksOf(world, "repeat").Length.ShouldBe(60);
        TicksOf(world, "after").ShouldBe([60]);
    }

    [Test]
    public void Repeat_at_an_interval_runs_immediately_and_then_on_schedule()
    {
        var (world, _) = Running(_ => () => Repeat(() => Log("pulse"), every: 0.25.Seconds));

        world.Run(1.Seconds);

        TicksOf(world, "pulse").ShouldBe([0, 10, 20, 30, 40]);
    }

    [Test]
    public void When_one_routine_in_Together_fails_the_others_end_and_the_failure_is_reported()
    {
        var (world, _) = Running(_ => () => Routine.Together(
            Repeat(() => Log("sibling")),
            Fail(after: 5.Ticks)));

        world.Run(1.Seconds);

        TicksOf(world, "sibling").Max().ShouldBe(5);
        world.Logs.ShouldContain(log => log.IsError && log.Tick == 5 && log.Text == "TestBehaviour stopped: InvalidOperationException: boom");

        static async Routine Fail(Ticks after)
        {
            await after;
            throw new InvalidOperationException("boom");
        }
    }

    [Test]
    public void A_behaviour_whose_anchor_leaves_play_is_abandoned_without_running_finally()
    {
        var (world, ship) = Running(_ => async () =>
        {
            try
            {
                while (true)
                {
                    var tick = await Tick.Next;
                    Log($"tick {tick.Number}");
                }
            }
            finally
            {
                Log("finally");
            }
        });

        world.Run(3.Ticks);
        world.Remove(ship);
        world.Run(3.Ticks);

        world.Logs.Select(log => log.Text).ShouldBe(["tick 1", "tick 2", "tick 3"]);
    }

    [Test]
    public void UntilNotNull_returns_the_first_value_available()
    {
        string? name = null;
        var (world, _) = Running(_ => async () => Log(await UntilNotNull(() => name)));

        world.Run(2.Ticks);
        name = "Raider";
        world.Run(2.Ticks);

        world.Logs.Select(log => (log.Tick, log.Text)).ShouldBe([(3, "Raider")]);
    }

    [Test]
    [Arguments(0.25, 4)]
    [Arguments(0.5, 2)]
    [Arguments(1.0, 1)]
    public void In_slow_motion_scripts_run_every_few_physics_steps_at_40_ticks_per_game_second(double speed, int stepsPerTick)
    {
        var (world, _) = Running(_ => () => Repeat(tick => Log(tick.DeltaTime.ToString("0.#####"))));
        world.Speed = speed;

        world.Run(1.Seconds);

        world.Tick.ShouldBe(40);
        world.Logs.Skip(1).Select(log => log.Text).Distinct().ShouldBe([(speed * stepsPerTick / 40).ToString("0.#####")]);
    }

    [Test]
    public void When_steps_do_not_divide_a_fortieth_of_a_second_ticks_come_slightly_early_rather_than_late()
    {
        var (world, _) = Running(_ => () => Repeat(tick => Log(tick.DeltaTime.ToString("0.#####"))));
        world.Speed = 0.3;

        world.Run(0.9.Seconds);

        world.Logs.Skip(1).Select(log => log.Text).Distinct().ShouldBe(["0.0225"]);
        world.Tick.ShouldBe(40);
    }

    [Test]
    public void Above_normal_speed_every_physics_step_is_a_tick_and_durations_still_count_game_time()
    {
        var (world, _) = Running(_ => async () =>
        {
            var waited = await 1.Seconds;
            Log($"waited {waited.Seconds:0.###}");
        });
        world.Speed = 2;

        world.Run(2.Seconds);

        world.Logs.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            log => log.Text.ShouldBe("waited 1"),
            log => log.Tick.ShouldBe(20));
    }

    [Test]
    public void A_wait_ends_on_the_first_tick_past_its_duration_and_reports_the_time_that_passed()
    {
        var (world, _) = Running(_ => async () =>
        {
            var waited = await 0.1.Seconds;
            Log($"waited {waited.Seconds:0.####}");
        });
        world.Speed = 0.3;

        world.Run(1.Seconds);

        world.Logs.ShouldHaveSingleItem().Text.ShouldBe("waited 0.1125");
    }

    [Test]
    public void Tick_and_real_time_waits_ignore_game_speed()
    {
        var (world, _) = Running(_ => () => Routine.Together(
            WaitThenLog(async () => await 3.Ticks, "ticks"),
            WaitThenLog(async () => await TimeSpan.FromSeconds(1), "real")));
        world.Speed = 0.5;

        world.Run(1.Seconds);

        world.Logs.Select(log => (log.Text, log.Tick)).ShouldBe([("ticks", 3), ("real", 20)]);
        world.Logs[1].Time.ShouldBe(0.5, tolerance: 1e-6);

        static async Routine WaitThenLog(Func<Routine> wait, string text)
        {
            await wait();
            Log(text);
        }
    }

    [Test]
    public void Repeat_at_an_interval_does_not_drift_when_ticks_do_not_divide_it()
    {
        var (world, _) = Running(_ => () => Repeat(() => Log("pulse"), every: 0.25.Seconds));
        world.Speed = 0.3;

        world.Run(1.1.Seconds);

        world.Logs.Select(log => log.Time).ShouldBe([0, 0.27, 0.5175, 0.765, 1.0125], tolerance: 1e-6);
    }
}
