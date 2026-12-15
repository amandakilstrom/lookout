using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
using Lookout.Shared;

namespace Lookout.Desktop;

public sealed class App(StatusStore store) : Application
{
    private readonly Dictionary<OverallState, WindowIcon> _icons = new();
    private TrayIcon? _tray;
    private NativeMenuItem? _statusItem;
    private OverallState? _renderedState;

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // No automatic shutdown when the main window closes, since we don't have one
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            foreach (var state in Enum.GetValues<OverallState>())
                _icons[state] = LoadIcon(state);

            _statusItem = new NativeMenuItem { Header = "Waiting for first check", IsEnabled = false };
            var quit = new NativeMenuItem { Header = "Quit Lookout" };
            quit.Click += (_, _) => desktop.Shutdown();

            _tray = new TrayIcon
            {
                Icon = _icons[OverallState.Unknown],
                ToolTipText = "Lookout",
                Menu = new NativeMenu { _statusItem, new NativeMenuItemSeparator(), quit },
                IsVisible = true,
            };
            TrayIcon.SetIcons(this, new TrayIcons { _tray });

            // The event comes from the Worker thread, so we move it to the UI thread
            store.Refreshed += () => Dispatcher.UIThread.Post(Render);
            Render();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void Render()
    {
        var state = store.Overall;

        if (state != _renderedState)
        {
            _tray!.Icon = _icons[state];
            _renderedState = state;
        }

        var text = Describe(state, store.Details);
        _tray!.ToolTipText = $"Lookout: {text}";
        _statusItem!.Header = text;
    }

    private static string Describe(OverallState state, ServerStatus? details) => state switch
    {
        OverallState.Down => "Server is down",
        OverallState.RebootRequired => $"Reboot required ({details?.PendingUpdates ?? 0} updates)",
        OverallState.UpdatesPending => $"{details?.PendingUpdates} updates available",
        OverallState.Ok => "Server is up to date",
        _ => "Waiting for first check",
    };

    private static WindowIcon LoadIcon(OverallState state)
    {
        var file = state switch
        {
            OverallState.Ok => "ok",
            OverallState.UpdatesPending => "updates",
            OverallState.RebootRequired => "reboot",
            OverallState.Down => "down",
            _ => "unknown",
        };

        using var stream = AssetLoader.Open(new Uri($"avares://Lookout.Desktop/Assets/{file}.png"));
        return new WindowIcon(stream);
    }
}