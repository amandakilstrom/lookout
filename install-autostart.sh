#!/usr/bin/env bash
# Publishes Lookout.Desktop self-contained to ~/.local/share/lookout and
# registers it in KDE autostart. Run from the repository root.
#
#   ./scripts/install-autostart.sh                # server URL taken from user-secrets
#   ./scripts/install-autostart.sh http://<server-ip>:5099
#
# The server address is written to ~/.config/lookout/lookout.env (outside the repo).
set -euo pipefail

APP_DIR="$HOME/.local/share/lookout"
CONF_DIR="${XDG_CONFIG_HOME:-$HOME/.config}/lookout"
ENV_FILE="$CONF_DIR/lookout.env"
AUTOSTART_DIR="${XDG_CONFIG_HOME:-$HOME/.config}/autostart"
DESKTOP_FILE="$AUTOSTART_DIR/lookout.desktop"
PROJECT="Lookout.Desktop"

case "$(uname -m)" in
  x86_64)  RID=linux-x64 ;;
  aarch64) RID=linux-arm64 ;;
  *) echo "Unsupported architecture: $(uname -m)" >&2; exit 1 ;;
esac

[ -d "$PROJECT" ] || { echo "Run this from the repository root ($PROJECT not found)." >&2; exit 1; }

# 1. Server URL: argument, existing env file, or user-secrets.
URL="${1:-}"
if [ -z "$URL" ] && [ -f "$ENV_FILE" ]; then
  URL="$(sed -n 's/^Lookout__ServerUrl=//p' "$ENV_FILE" | tail -n1)"
fi
if [ -z "$URL" ]; then
  URL="$(dotnet user-secrets list --project "$PROJECT" 2>/dev/null \
        | sed -n 's/^Lookout:ServerUrl = //p' | tail -n1 || true)"
fi
if [ -z "$URL" ]; then
  echo "No server URL found. Pass it as an argument: $0 http://<server-ip>:5099" >&2
  exit 1
fi

# 2. Stop a running copy so its files can be replaced.
pkill -x Lookout.Desktop 2>/dev/null && sleep 1 || true

# 3. Publish self-contained.
echo "Publishing $PROJECT ($RID) to $APP_DIR ..."
rm -rf "$APP_DIR"
dotnet publish "$PROJECT" -c Release -r "$RID" --self-contained true -o "$APP_DIR"
chmod +x "$APP_DIR/Lookout.Desktop"

# 4. Env file with the server address (private to the user).
mkdir -p "$CONF_DIR"
umask 077
printf 'Lookout__ServerUrl=%s\n' "$URL" > "$ENV_FILE"
chmod 600 "$ENV_FILE"
umask 022

# 5. Launcher that loads the env file, then starts Lookout.
cat > "$APP_DIR/lookout-start.sh" <<'LAUNCH'
#!/usr/bin/env bash
ENV_FILE="${XDG_CONFIG_HOME:-$HOME/.config}/lookout/lookout.env"
if [ -f "$ENV_FILE" ]; then set -a; . "$ENV_FILE"; set +a; fi
cd "$(dirname "$0")"
exec ./Lookout.Desktop "$@"
LAUNCH
chmod +x "$APP_DIR/lookout-start.sh"

# 6. KDE (XDG) autostart entry.
mkdir -p "$AUTOSTART_DIR"
cat > "$DESKTOP_FILE" <<DESK
[Desktop Entry]
Type=Application
Name=Lookout
Comment=Home server status in the system tray
Exec=$APP_DIR/lookout-start.sh
Icon=$APP_DIR/Assets/ok.png
Terminal=false
X-KDE-autostart-phase=2
X-GNOME-Autostart-enabled=true
DESK

echo
echo "Installed:"
echo "  app        $APP_DIR"
echo "  env file   $ENV_FILE"
echo "  autostart  $DESKTOP_FILE"
echo
echo "Starting Lookout now ..."
setsid "$APP_DIR/lookout-start.sh" >/dev/null 2>&1 < /dev/null &
echo "Done. Lookout will also start at every login."
