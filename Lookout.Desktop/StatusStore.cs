using Lookout.Shared;

namespace Lookout.Desktop;

public sealed class StatusStore
{
    public OverallState Overall { get; private set; } = OverallState.Unknown;
    public ServerStatus? Details { get; private set; }

    public event Action<OverallState>? Changed;
    public event Action? Refreshed;

    public void Update(ServerState health, ServerStatus? details)
    {
        if (details is not null) Details = details;

        var next = Compute(health, Details);
        var changed = next != Overall;
        Overall = next;

        if (changed) Changed?.Invoke(Overall);
        Refreshed?.Invoke();
    }

    public static OverallState Compute(ServerState health, ServerStatus? details)
    {
        if (health == ServerState.Down) return OverallState.Down;
        if (health == ServerState.Unknown) return OverallState.Unknown;
        if (details is null) return OverallState.Ok;
        if (details.RebootRequired) return OverallState.RebootRequired;
        if (details.PendingUpdates > 0) return OverallState.UpdatesPending;
        return OverallState.Ok;
    }
}