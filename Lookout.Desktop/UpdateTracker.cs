using Lookout.Shared;

namespace Lookout.Desktop;

public enum UpdateEvent { UpdatesAppeared, RebootRequired }

public sealed class UpdateTracker
{
    private int _lastPending;
    private bool _lastReboot;

    public IReadOnlyList<UpdateEvent> Record(ServerStatus status)
    {
        var events = new List<UpdateEvent>();

        // If we don't have a pending updates count, we can't determine if there are new updates or not.
        if (status.PendingUpdates is not { } pending) return events;

        if (pending > 0 && _lastPending == 0) events.Add(UpdateEvent.UpdatesAppeared);
        if (status.RebootRequired && !_lastReboot) events.Add(UpdateEvent.RebootRequired);

        _lastPending = pending;
        _lastReboot = status.RebootRequired;
        return events;
    }
}