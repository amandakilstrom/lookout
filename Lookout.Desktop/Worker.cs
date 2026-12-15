using System.Net.Http.Json;
using System.Text.Json;
using Lookout.Shared;
using Microsoft.Extensions.Options;

namespace Lookout.Desktop;

public sealed class Worker(
    IHttpClientFactory httpFactory,
    INotifier notifier,
    StatusStore store,
    IOptions<LookoutOptions> options,
    ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var o = options.Value;
        var baseUrl = o.ServerUrl.TrimEnd('/');
        var healthUrl = $"{baseUrl}/health";
        var statusUrl = $"{baseUrl}/status";
        var tracker = new HealthTracker(o.FailureThreshold);
        var updates = new UpdateTracker();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(o.IntervalSeconds));

        do
        {
            var ok = await CheckAsync(healthUrl, ct);
            logger.LogInformation("Check {Url}: {Result}", healthUrl, ok ? "OK" : "FAIL");

            switch (tracker.Record(ok))
            {
                case ServerState.Down:
                    await notifier.NotifyAsync("Server is down",
                        $"No response from {healthUrl}", urgent: true, ct);
                    break;
                case ServerState.Up:
                    await notifier.NotifyAsync("Server is up",
                        $"{healthUrl} is responding again", urgent: false, ct);
                    break;
            }

            ServerStatus? status = null;
            if (ok)
            {
                status = await GetStatusAsync(statusUrl, ct);
                if (status is not null)
                {
                    foreach (var e in updates.Record(status))
                        await NotifyUpdateAsync(e, status, ct);
                }
            }

            store.Update(tracker.State, status);
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    private Task NotifyUpdateAsync(UpdateEvent e, ServerStatus s, CancellationToken ct) => e switch
    {
        UpdateEvent.UpdatesAppeared => notifier.NotifyAsync("Updates available",
            $"{s.PendingUpdates} packages can be upgraded", urgent: false, ct),
        UpdateEvent.RebootRequired => notifier.NotifyAsync("Reboot required",
            "An update requires the server to be rebooted", urgent: false, ct),
        _ => Task.CompletedTask,
    };

    private async Task<bool> CheckAsync(string url, CancellationToken ct)
    {
        try
        {
            using var http = httpFactory.CreateClient("health");
            using var response = await http.GetAsync(url, ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return false; } // timeout
    }

    private async Task<ServerStatus?> GetStatusAsync(string url, CancellationToken ct)
    {
        try
        {
            using var http = httpFactory.CreateClient("health");
            return await http.GetFromJsonAsync<ServerStatus>(url, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            logger.LogWarning("Could not read status: {Message}", ex.Message);
            return null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return null; } // timeout
    }
}