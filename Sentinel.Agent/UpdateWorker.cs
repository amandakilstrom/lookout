using Lookout.Shared;
using Microsoft.Extensions.Options;

namespace Sentinel.Agent;

public sealed class SentinelOptions
{
    public int CheckIntervalMinutes { get; set; } = 15;
}

public sealed class UpdateWorker(
    IUpdateChecker checker,
    StatusCache cache,
    IOptions<SentinelOptions> options,
    ILogger<UpdateWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.CheckIntervalMinutes));
        do
        {
            await RefreshAsync(ct);
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task RefreshAsync(CancellationToken ct)
    {
        try
        {
            var info = await checker.CheckAsync(ct);
            cache.Set(new ServerStatus(info.PendingUpdates, info.RebootRequired, DateTimeOffset.UtcNow, null));
            logger.LogInformation("Update check: {Pending} pending, reboot required: {Reboot}",
                info.PendingUpdates, info.RebootRequired);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Update check failed");
            // Keep the previous status but update the error message so that the UI can show it.
            cache.Set(cache.Current with { Error = ex.Message });
        }
    }
}