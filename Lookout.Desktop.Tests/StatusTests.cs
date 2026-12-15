using Lookout.Desktop;
using Lookout.Shared;

namespace Lookout.Desktop.Tests;

public class UpdateTrackerTests
{
    private static ServerStatus Status(int? pending, bool reboot = false) =>
        new(pending, reboot, DateTimeOffset.UtcNow, null);

    [Fact]
    public void FirstStatusWithUpdates_Notifies()
    {
        var tracker = new UpdateTracker();
        Assert.Equal(new[] { UpdateEvent.UpdatesAppeared }, tracker.Record(Status(5)));
    }

    [Fact]
    public void CountChangingAboveZero_IsSilent()
    {
        var tracker = new UpdateTracker();
        tracker.Record(Status(5));
        Assert.Empty(tracker.Record(Status(7)));
    }

    [Fact]
    public void UpdatesAfterBeingCleared_NotifyAgain()
    {
        var tracker = new UpdateTracker();
        tracker.Record(Status(5));
        tracker.Record(Status(0));
        Assert.Equal(new[] { UpdateEvent.UpdatesAppeared }, tracker.Record(Status(3)));
    }

    [Fact]
    public void RebootRequired_NotifiesOnce()
    {
        var tracker = new UpdateTracker();
        Assert.Equal(new[] { UpdateEvent.RebootRequired }, tracker.Record(Status(0, reboot: true)));
        Assert.Empty(tracker.Record(Status(0, reboot: true)));
    }

    [Fact]
    public void NotCheckedYet_IsIgnored()
    {
        var tracker = new UpdateTracker();
        Assert.Empty(tracker.Record(Status(null)));
        Assert.Equal(new[] { UpdateEvent.UpdatesAppeared }, tracker.Record(Status(2)));
    }
}

public class StatusStoreTests
{
    private static ServerStatus Status(int? pending, bool reboot = false) =>
        new(pending, reboot, DateTimeOffset.UtcNow, null);

    [Fact]
    public void Down_WinsOverEverything() =>
        Assert.Equal(OverallState.Down, StatusStore.Compute(ServerState.Down, Status(5, true)));

    [Fact]
    public void RebootRequired_BeatsPendingUpdates() =>
        Assert.Equal(OverallState.RebootRequired, StatusStore.Compute(ServerState.Up, Status(5, true)));

    [Fact]
    public void NothingPending_IsOk() =>
        Assert.Equal(OverallState.Ok, StatusStore.Compute(ServerState.Up, Status(0)));

    [Fact]
    public void Changed_IsRaisedOnlyWhenStateChanges()
    {
        var store = new StatusStore();
        var raised = 0;
        store.Changed += _ => raised++;
        store.Update(ServerState.Up, Status(0));   // Unknown -> Ok
        store.Update(ServerState.Up, Status(0));   // Ok -> Ok (no change)
        store.Update(ServerState.Up, Status(3));   // Ok -> UpdatesPending

        Assert.Equal(2, raised);
    }

    [Fact]
    public void Refreshed_IsRaisedOnEveryUpdate()
    {
        var store = new StatusStore();
        var raised = 0;
        store.Refreshed += () => raised++;

        store.Update(ServerState.Up, Status(0));
        store.Update(ServerState.Up, Status(0));

        Assert.Equal(2, raised);
    }
}