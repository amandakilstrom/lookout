# Lookout

A small, self-hosted monitoring setup for a home server: **Lookout** sits in your desktop's system tray and sends a desktop notification when the server goes down, when package updates are waiting, or when a reboot is required. **Sentinel** is the tiny agent that runs on the server and reports its status.

> **Built with AI assistance.** This project and this README were written with the help of an AI assistant (Claude, by Anthropic). See [AI assistance](#ai-assistance) at the end.

I built it for my own home server, and to learn how monitoring systems fit together: polling vs. pushing, heartbeats, state transitions instead of alert spam, running a service under systemd, and keeping secrets out of a public repo. It works for me, but it is a personal project, not a hardened product.

## What it does

- **Server down / back up.** Lookout checks the agent every few seconds. After several failed checks in a row it notifies you once, and notifies you once again when the server is back.
- **Updates waiting.** The agent counts upgradable packages (`apt list --upgradable`) and Lookout notifies you when that number goes from zero to something.
- **Reboot required.** Lookout notifies you when the server reports `/var/run/reboot-required`.
- **Tray icon.** An icon in the system tray shows the current state at a glance, with a tooltip and a menu.

Notifications fire on *changes of state*, not on every check, so you don't get the same alert every 30 seconds.

| State | Icon | Meaning |
|---|---|---|
| Unknown | <img src="Lookout.Desktop/Assets/unknown.png" width="24" alt="unknown"> | Waiting for the first check |
| OK | <img src="Lookout.Desktop/Assets/ok.png" width="24" alt="ok"> | Server is up and has nothing pending |
| Updates | <img src="Lookout.Desktop/Assets/updates.png" width="24" alt="updates"> | Upgradable packages are waiting |
| Reboot | <img src="Lookout.Desktop/Assets/reboot.png" width="24" alt="reboot"> | A reboot is required |
| Down | <img src="Lookout.Desktop/Assets/down.png" width="24" alt="down"> | The server does not respond |

The shapes differ as well as the colors, so the states can be told apart without relying on color alone.

## How it works

```
 Desktop                                     Server (Debian/Ubuntu)
 ┌────────────────────────────┐              ┌──────────────────────────┐
 │ Lookout.Desktop            │   GET /health│ Sentinel.Agent           │
 │  Worker ───────────────────┼─────────────▶│  minimal ASP.NET Core API│
 │   │  HealthTracker         │   GET /status│                          │
 │   │  UpdateTracker         │◀─────────────┼─ StatusCache ◀─ worker   │
 │   ▼                        │     JSON     │                  │       │
 │  StatusStore               │              │        apt list --upgradable
 │   ├─▶ tray icon (Avalonia) │              └──────────────────────────┘
 │   └─▶ notify-send          │
 └────────────────────────────┘
          Lookout.Shared: the ServerStatus model used by both sides
```

- **`Lookout.Desktop`** is a .NET 10 background worker hosted inside a tiny Avalonia app that only shows a tray icon (no windows). The decision logic lives in small, pure classes (`HealthTracker`, `UpdateTracker`, `StatusStore`) that are unit tested.
- **`Sentinel.Agent`** is a minimal ASP.NET Core API. A background service refreshes the update information every 15 minutes and keeps it in a cache, so `/status` answers immediately.
- **`Lookout.Shared`** holds the `ServerStatus` record that both sides use for the JSON contract.

The agent API is the only contract. Anything that serves the same two endpoints would work with Lookout, in any language:

| Endpoint | Response |
|---|---|
| `GET /health` | `200 OK` while the agent is alive |
| `GET /status` | `{ "pendingUpdates": 4, "rebootRequired": false, "checkedAt": "...", "error": null }` |

## Requirements

**Desktop**
- Linux with a desktop that supports the StatusNotifierItem tray protocol (KDE Plasma does; GNOME needs the AppIndicator extension)
- `notify-send` (the `libnotify` package)
- .NET 10 SDK to build and run

**Server**
- A Debian/Ubuntu-based system (the agent uses `apt`) with systemd
- Nothing else: the agent is published self-contained, so no .NET runtime is needed on the server

Developed and tested with a Fedora (KDE Plasma) desktop and an Ubuntu 24.04 server.

## Run it locally

You can try everything without a server. In Development the agent uses a fake update checker instead of `apt`.

```bash
# terminal 1: the agent (reports 3 pending updates)
dotnet run --project Sentinel.Agent --urls http://localhost:5099

# terminal 2: Lookout, with fast intervals for testing
dotnet run --project Lookout.Desktop -- --Lookout:IntervalSeconds=5
```

Stop the agent with Ctrl+C and the tray icon turns red after a few failed checks. Start it again and it recovers.

To point Lookout at a real server, keep the address out of the repository by using .NET user secrets:

```bash
dotnet user-secrets init --project Lookout.Desktop
dotnet user-secrets set "Lookout:ServerUrl" "http://<server-ip>:5099" --project Lookout.Desktop
```

Run the tests with:

```bash
dotnet test
```

## Configuration

**Lookout** (`Lookout.Desktop/appsettings.json`, user secrets, environment variables or command line)

| Key | Default | Description |
|---|---|---|
| `Lookout:ServerUrl` | `http://localhost:5099` | Base URL of the agent |
| `Lookout:IntervalSeconds` | `30` | Time between checks |
| `Lookout:FailureThreshold` | `3` | Failed checks in a row before the server counts as down |

**Sentinel** (`Sentinel.Agent`)

| Key | Default | Description |
|---|---|---|
| `Sentinel:CheckIntervalMinutes` | `15` | How often the agent refreshes the update information |
| `ASPNETCORE_URLS` | *(ASP.NET default)* | Address the agent listens on, e.g. `http://<server-ip>:5099` |

Environment variables use a double underscore for nesting, e.g. `Lookout__ServerUrl`.

## Deploy the agent

Replace `<user>` and `<server-ip>` with your own values.

**1. Publish (on your development machine)**

```bash
dotnet publish Sentinel.Agent -c Release -r linux-x64 --self-contained true -o publish/sentinel
rsync -av publish/sentinel/ <user>@<server-ip>:~/sentinel-deploy/
```

Use `linux-arm64` if the server is ARM.

**2. Install (on the server)**

```bash
sudo useradd --system --no-create-home --shell /usr/sbin/nologin sentinel
sudo mkdir -p /opt/sentinel
sudo rsync -a --delete ~/sentinel-deploy/ /opt/sentinel/
sudo chmod +x /opt/sentinel/Sentinel.Agent
```

**3. Configure the listen address in an environment file**

Keeping the address in a file outside the repo means the unit file contains nothing sensitive.

```bash
sudo mkdir -p /etc/sentinel
echo "ASPNETCORE_URLS=http://<server-ip>:5099" | sudo tee /etc/sentinel/sentinel.env
sudo chmod 600 /etc/sentinel/sentinel.env
```

**4. systemd unit** (`/etc/systemd/system/sentinel.service`)

```ini
[Unit]
Description=Sentinel agent (server status for Lookout)
After=network.target

[Service]
Type=simple
User=sentinel
WorkingDirectory=/opt/sentinel
ExecStart=/opt/sentinel/Sentinel.Agent
EnvironmentFile=/etc/sentinel/sentinel.env
Restart=always
RestartSec=5
NoNewPrivileges=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now sentinel
journalctl -u sentinel -n 30 --no-pager
```

**5. Firewall** (if `ufw` is enabled), allowing only your local network:

```bash
sudo ufw allow from <your-lan-subnet>/24 to any port 5099 proto tcp
```

Then check it from the desktop with `curl http://<server-ip>:5099/status`.

## Start Lookout at login (KDE Plasma)

User secrets are only read in Development, so the published Lookout gets the server address from an environment file instead. The script in `scripts/` sets this up for you. Run it from the repository root:

```bash
./scripts/install-autostart.sh                          # takes the address from your user secrets
./scripts/install-autostart.sh http://<server-ip>:5099  # or pass it explicitly
```

It does four things:

1. Publishes `Lookout.Desktop` self-contained to `~/.local/share/lookout`.
2. Writes the server address to `~/.config/lookout/lookout.env` (readable only by you):
   ```
   Lookout__ServerUrl=http://<server-ip>:5099
   ```
3. Adds a small launcher, `~/.local/share/lookout/lookout-start.sh`, that loads the env file and starts Lookout.
4. Adds an autostart entry, `~/.config/autostart/lookout.desktop`, and starts Lookout right away.

You can also see and toggle the entry in *System Settings → Autostart*. Plasma may put the new tray icon in the hidden part of the system tray the first time.

- **Update** after pulling new code: run `./scripts/install-autostart.sh` again. It stops the running copy, republishes and keeps your env file.
- **Change the server address:** edit `~/.config/lookout/lookout.env` and log out and in (or rerun the script).
- **Uninstall:** `./scripts/uninstall-autostart.sh` removes the app and the autostart entry. Add `--purge` to remove the env file too.

Check that it is running and picked up the address:

```bash
pgrep -a Lookout.Desktop
tr '\0' '\n' < /proc/$(pgrep -x Lookout.Desktop)/environ | grep -c Lookout__ServerUrl   # prints 1
```

## Security notes

- **There is no authentication yet.** `/health` and `/status` are open to anyone who can reach the port. Bind the agent to your LAN address only, keep the port behind a firewall, and do not expose it to the internet. An API token is planned.
- The agent runs as an unprivileged system user with `NoNewPrivileges`.
- The agent does not run `apt update` (that needs root). It reads the local package cache, which Ubuntu refreshes through its own `apt-daily` timer.
- Server addresses and any future tokens stay out of the repository: user secrets (development) or `~/.config/lookout/lookout.env` on the desktop, an environment file on the server.

## Ideas / not done yet

- API token between Lookout and the agent
- A "check now" menu item and the time of the last check in the tooltip
- Optionally rewriting the agent in a language with a single small static binary

## AI assistance

This project was built with the help of an AI assistant, Claude (by Anthropic). It helped with design discussions, code, tests and this README. I ran, tested and deployed the result myself on my own hardware, and I take responsibility for what is published here. If something looks odd, please open an issue.

## License

See [LICENSE](LICENSE).
