using Avalonia;

namespace Lookout.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        builder.Services.Configure<LookoutOptions>(builder.Configuration.GetSection("Lookout"));
        builder.Services.AddHttpClient("health", c => c.Timeout = TimeSpan.FromSeconds(5));
        builder.Services.AddSingleton<INotifier, NotifySendNotifier>();
        builder.Services.AddSingleton<StatusStore>();
        builder.Services.AddHostedService<Worker>();

        using var host = builder.Build();
        host.Start();

        var store = host.Services.GetRequiredService<StatusStore>();
        try
        {
            AppBuilder.Configure(() => new App(store))
                .UsePlatformDetect()
                .StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            host.StopAsync().GetAwaiter().GetResult();
        }
    }
}