namespace Lookout.Desktop;

public enum ServerState { Unknown, Up, Down }

public sealed class HealthTracker(int failureThreshold)
{
    private int _failures;
    public ServerState State { get; private set; } = ServerState.Unknown;

    /// Returnerar det nya tillståndet vid en övergång som ska notifieras, annars null.
    public ServerState? Record(bool success)
    {
        if (success)
        {
            _failures = 0;
            var wasDown = State == ServerState.Down;
            State = ServerState.Up;
            return wasDown ? ServerState.Up : null; // första "Up" efter start är tyst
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