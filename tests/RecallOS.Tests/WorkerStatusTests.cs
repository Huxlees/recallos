using RecallOS.Api.Features;

namespace RecallOS.Tests;

public sealed class WorkerStatusTests
{
    [Fact]
    public void WorkerReportsDisabledStartingInterruptedStaleAndRecoveredStates()
    {
        var clock = new Clock { Now = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero) };
        var disabled = new WorkerStatus(clock, enabled: false);
        Assert.Equal("disabled", disabled.Status);
        Assert.Null(disabled.LastSuccessfulCycleAt);

        var active = new WorkerStatus(clock, enabled: true);
        Assert.Equal("starting", active.Status);
        active.Succeeded();
        Assert.True(active.IsHealthy);
        Assert.Equal(clock.Now.ToUnixTimeMilliseconds(), active.LastSuccessfulCycleAt);

        active.Failed();
        Assert.Equal("degraded", active.Status);
        active.Succeeded();
        Assert.Equal("healthy", active.Status);
        clock.Now = clock.Now.AddSeconds(91);
        Assert.Equal("degraded", active.Status);
        active.Succeeded();
        Assert.Equal("healthy", active.Status);
        Assert.Equal(clock.Now.ToUnixTimeMilliseconds(), active.LastSuccessfulCycleAt);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
