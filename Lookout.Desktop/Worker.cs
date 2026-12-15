using Microsoft.Extensions.Options;

namespace Lookout.Desktop;

public sealed class Worker(
    IHttpClientFactory httpFactory,
    INotifier notifier,
    IOptions<LookoutOptions> options,
    ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var o = options.Value;
        var baseUrl = o.ServerUrl.TrimEnd('/');
        var healthUrl = $"{baseUrl}/health";
        var tracker = new HealthTracker(o.FailureThreshold);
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
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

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
}