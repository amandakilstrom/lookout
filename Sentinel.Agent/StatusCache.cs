using Lookout.Shared;

namespace Sentinel.Agent;

public sealed class StatusCache
{
    private volatile ServerStatus _current = new(null, false, null, "Not checked yet");

    public ServerStatus Current => _current;
    public void Set(ServerStatus status) => _current = status;
}