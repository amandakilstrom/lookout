using System.Diagnostics;

namespace Sentinel.Agent;

public sealed record UpdateInfo(int PendingUpdates, bool RebootRequired);

public interface IUpdateChecker
{
    Task<UpdateInfo> CheckAsync(CancellationToken ct);
}

public sealed class AptUpdateChecker : IUpdateChecker
{
    public async Task<UpdateInfo> CheckAsync(CancellationToken ct)
    {
        var psi = new ProcessStartInfo("apt")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.ArgumentList.Add("list");
        psi.ArgumentList.Add("--upgradable");

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Could not start apt");

        // Read both streams simultaneously so that no buffer fills and blocks the process
        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        var output = await stdoutTask;
        var errors = await stderrTask;

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"apt exited with {process.ExitCode}: {errors}");

        var pending = output
            .Split('\n')
            .Count(line => line.Contains("[upgradable from:"));

        return new UpdateInfo(pending, File.Exists("/var/run/reboot-required"));
    }
}

// Used in development and testing to avoid running apt commands on the host machine.
public sealed class FakeUpdateChecker : IUpdateChecker
{
    public Task<UpdateInfo> CheckAsync(CancellationToken ct) =>
        Task.FromResult(new UpdateInfo(PendingUpdates: 3, RebootRequired: false));
}