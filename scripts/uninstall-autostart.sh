#!/usr/bin/env bash
# Removes Lookout's autostart entry and published copy. Keeps the env file unless --purge.
set -euo pipefail
CFG="${XDG_CONFIG_HOME:-$HOME/.config}"
pkill -x Lookout.Desktop 2>/dev/null || true
rm -f "$CFG/autostart/lookout.desktop"
rm -rf "$HOME/.local/share/lookout"
[ "${1:-}" = "--purge" ] && rm -rf "$CFG/lookout"
echo "Lookout autostart removed."
