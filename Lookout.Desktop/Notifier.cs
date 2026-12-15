using System.Diagnostics;

namespace Lookout.Desktop;

public interface INotifier
{
    Task NotifyAsync(string title, string message, bool urgent, CancellationToken ct);
}

public sealed class NotifySendNotifier(ILogger<NotifySendNotifier> logger) : INotifier
{
    public async Task NotifyAsync(string title, string message, bool urgent, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("notify-send");
        psi.ArgumentList.Add("--app-name=Lookout");
        psi.ArgumentList.Add($"--urgency={(urgent ? "critical" : "normal")}");
        psi.ArgumentList.Add(title);
        psi.ArgumentList.Add(message);

        try
        {
            using var process = Process.Start(psi);
            if (process is not null) await process.WaitForExitAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to send notification: {Title} - {Message}", title, message);
        }
    }
}