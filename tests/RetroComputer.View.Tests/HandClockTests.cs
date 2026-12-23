namespace RetroComputer.View.Tests;

/// <summary>The hand clock moves only when told to, and fires the timers that fall due on the way.</summary>
public sealed class HandClockTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    [Fact]
    public void A_timer_fires_at_its_due_time_and_not_before()
    {
        var clock = new HandClock();
        var fired = 0;
        using var timer = clock.CreateTimer(_ => fired++, null, 3 * Second, Timeout.InfiniteTimeSpan);

        clock.Advance(3 * Second - TimeSpan.FromTicks(1));
        Assert.Equal(0, fired);
        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(1, fired);
        clock.Advance(10 * Second);
        Assert.Equal(1, fired);
    }

    [Fact]
    public void A_periodic_timer_fires_each_period()
    {
        var clock = new HandClock();
        var fired = 0;
        using var timer = clock.CreateTimer(_ => fired++, null, Second, 2 * Second);

        clock.Advance(Second);
        Assert.Equal(1, fired);
        clock.Advance(2 * Second);
        Assert.Equal(2, fired);
        clock.Advance(4 * Second);
        Assert.Equal(4, fired);
    }

    [Fact]
    public void A_disposed_timer_never_fires()
    {
        var clock = new HandClock();
        var fired = 0;
        var timer = clock.CreateTimer(_ => fired++, null, Second, Second);
        timer.Dispose();

        clock.Advance(5 * Second);

        Assert.Equal(0, fired);
    }

    [Fact]
    public void A_timer_changed_to_infinite_never_fires()
    {
        var clock = new HandClock();
        var fired = 0;
        using var timer = clock.CreateTimer(_ => fired++, null, Second, Second);
        timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        clock.Advance(5 * Second);

        Assert.Equal(0, fired);
    }

    [Fact]
    public void Timers_fire_in_due_order_with_the_clock_at_their_due_time()
    {
        var clock = new HandClock();
        var seen = new List<(string Name, TimeSpan At)>();
        var start = clock.GetTimestamp();
        TimerCallback record(string name) => _ => seen.Add((name, clock.GetElapsedTime(start)));
        using var late = clock.CreateTimer(record("late"), null, 5 * Second, Timeout.InfiniteTimeSpan);
        using var early = clock.CreateTimer(record("early"), null, 2 * Second, Timeout.InfiniteTimeSpan);
        using var middle = clock.CreateTimer(record("middle"), null, 3 * Second, Timeout.InfiniteTimeSpan);

        clock.Advance(10 * Second);

        Assert.Equal([("early", 2 * Second), ("middle", 3 * Second), ("late", 5 * Second)], seen);
        Assert.Equal(10 * Second, clock.GetElapsedTime(start));
    }

    [Fact]
    public void The_utc_time_follows_advance()
    {
        var clock = new HandClock();
        var start = clock.GetUtcNow();

        clock.Advance(90 * Second);

        Assert.Equal(90 * Second, clock.GetUtcNow() - start);
    }

    [Fact]
    public void A_timer_created_by_a_callback_during_advance_is_handled()
    {
        var clock = new HandClock();
        var start = clock.GetTimestamp();
        var firedAt = new List<TimeSpan>();
        ITimer? inner = null;
        using var outer = clock.CreateTimer(_ =>
        {
            firedAt.Add(clock.GetElapsedTime(start));
            inner = clock.CreateTimer(_ => firedAt.Add(clock.GetElapsedTime(start)), null, Second, Timeout.InfiniteTimeSpan);
        }, null, Second, Timeout.InfiniteTimeSpan);

        clock.Advance(5 * Second);

        Assert.Equal([Second, 2 * Second], firedAt);
        inner?.Dispose();
    }
}
