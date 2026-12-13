using Area.Core.Connectors;
using Area.Server.Connectors.Timer;

namespace Area.Tests.Connectors;

public class TimerTriggerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Every_day_at_waits_until_the_time_is_reached()
    {
        var result = await new EveryDayAtTrigger(new FixedTime(Now)).PollAsync(Context("time", "10:00"), default);

        Assert.Empty(result.Events);
        Assert.Null(result.NextCursor);
    }

    [Fact]
    public async Task Every_day_at_fires_once_per_day()
    {
        var trigger = new EveryDayAtTrigger(new FixedTime(Now));

        var first = await trigger.PollAsync(Context("time", "09:00"), default);
        var second = await trigger.PollAsync(Context("time", "09:00", first.NextCursor), default);

        var e = Assert.Single(first.Events);
        Assert.Equal("2026-12-12", e.ExternalId);
        Assert.Equal("2026-12-12", e.Outputs["date"]);
        Assert.Equal("09:00", e.Outputs["time"]);
        Assert.Empty(second.Events);
    }

    [Fact]
    public async Task Every_day_at_fires_again_the_next_day()
    {
        var trigger = new EveryDayAtTrigger(new FixedTime(Now.AddDays(1)));

        var result = await trigger.PollAsync(Context("time", "09:00", "2026-12-12"), default);

        Assert.Equal("2026-12-13", Assert.Single(result.Events).ExternalId);
    }

    [Fact]
    public async Task Date_reached_waits_until_the_date()
    {
        var result = await new DateReachedTrigger(new FixedTime(Now)).PollAsync(Context("at", "2026-12-12T10:00:00Z"), default);

        Assert.Empty(result.Events);
    }

    [Fact]
    public async Task Date_reached_fires_only_once()
    {
        var trigger = new DateReachedTrigger(new FixedTime(Now));

        var first = await trigger.PollAsync(Context("at", "2026-12-12T09:15:00Z"), default);
        var second = await trigger.PollAsync(Context("at", "2026-12-12T09:15:00Z", first.NextCursor), default);

        var e = Assert.Single(first.Events);
        Assert.Equal("2026-12-12", e.Outputs["date"]);
        Assert.Equal("09:15", e.Outputs["time"]);
        Assert.Empty(second.Events);
    }

    private static TriggerContext Context(string name, string value, string? cursor = null) =>
        new(new Dictionary<string, string> { [name] = value }, cursor, null);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
