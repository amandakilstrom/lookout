using Lookout.Desktop;

namespace Lookout.Desktop.Tests;

public class HealthTrackerTests
{
    [Fact]
    public void FirstSuccess_IsSilent()
    {
        var tracker = new HealthTracker(2);

        Assert.Null(tracker.Record(true));
        Assert.Equal(ServerState.Up, tracker.State);
    }

    [Fact]
    public void Down_OnlyAfterThresholdFailures()
    {
        var tracker = new HealthTracker(3);
        tracker.Record(true);

        Assert.Null(tracker.Record(false));
        Assert.Null(tracker.Record(false));
        Assert.Equal(ServerState.Down, tracker.Record(false));
    }

    [Fact]
    public void Down_NotifiesOnlyOnce()
    {
        var tracker = new HealthTracker(2);
        tracker.Record(false);

        Assert.Equal(ServerState.Down, tracker.Record(false));
        Assert.Null(tracker.Record(false));
        Assert.Null(tracker.Record(false));
    }

    [Fact]
    public void Success_ResetsFailureCount()
    {
        var tracker = new HealthTracker(3);
        tracker.Record(false);
        tracker.Record(false);
        tracker.Record(true);

        Assert.Null(tracker.Record(false));
        Assert.Null(tracker.Record(false));
    }

    [Fact]
    public void Recovery_NotifiesUp_ThenStaysSilent()
    {
        var tracker = new HealthTracker(1);

        Assert.Equal(ServerState.Down, tracker.Record(false));
        Assert.Equal(ServerState.Up, tracker.Record(true));
        Assert.Null(tracker.Record(true));
    }
}