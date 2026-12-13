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
        var tracker = new HealthTracker(o.FailureThreshold);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(o.IntervalSeconds));

        do
        {
            var ok = await CheckAsync(o.HealthUrl, ct);
            logger.LogInformation("Check {Url}: {Result}", o.HealthUrl, ok ? "OK" : "FAIL");

            switch (tracker.Record(ok))
            {
                case ServerState.Down:
                    await notifier.NotifyAsync("Servern ligger nere",
                        $"Inget svar från {o.HealthUrl}", urgent: true, ct);
                    break;
                case ServerState.Up:
                    await notifier.NotifyAsync("Servern är tillbaka",
                        $"{o.HealthUrl} svarar igen", urgent: false, ct);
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