namespace Lookout.Desktop;

public enum ServerState { Unknown, Up, Down }

public sealed class HealthTracker(int failureThreshold)
{
    private int _failures;
    public ServerState State { get; private set; } = ServerState.Unknown;

    /// Records the result of a health check and returns the new state if it changed, otherwise null.
    public ServerState? Record(bool success)
    {
        if (success)
        {
            _failures = 0;
            var wasDown = State == ServerState.Down;
            State = ServerState.Up;
            return wasDown ? ServerState.Up : null; // First success after being down is a state change, otherwise no change.
        }

        _failures++;
        if (_failures >= failureThreshold && State != ServerState.Down)
        {
            State = ServerState.Down;
            return ServerState.Down;
        }
        return null;
    }
}