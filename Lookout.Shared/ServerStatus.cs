namespace Lookout.Shared;

public sealed record ServerStatus(
    int? PendingUpdates,
    bool RebootRequired,
    DateTimeOffset? CheckedAt,
    string? Error);
