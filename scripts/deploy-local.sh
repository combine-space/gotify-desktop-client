#!/usr/bin/env bash
# Builds the client in WSL and replaces the installed Windows copy with it.
set -euo pipefail

cd "$(dirname "$0")/.."
out="bin/linux/deploy-local"

ps() { powershell.exe -NoProfile -NonInteractive -Command "$1" | tr -d '\r'; }

# shellcheck disable=SC2016
win_dir="$(ps 'Join-Path $env:LOCALAPPDATA "Gotify_WIN_X64_Client"')"
target="$(wslpath -u "$win_dir")"
[[ -f "$target/GotifyClient.exe" ]] || { echo "No installed client in $target" >&2; exit 1; }

# Build first, so a failed build leaves the running client alone
rm -rf "$out"
dotnet publish GotifyClient.csproj -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:DebugType=none -o "$out"

echo "Stopping client"
# Forced, because a normal close may only minimize to tray
# shellcheck disable=SC2016
ps '$ErrorActionPreference = "Stop"
  $running = @(Get-Process | Where-Object Name -eq "GotifyClient")
  if ($running) { $running | Stop-Process -Force; $running | Wait-Process -Timeout 10 }'

echo "Copying to $target"
# Windows can keep the files locked for a moment after the process has ended
for attempt in {1..15}; do
  if error="$(cp "$out"/* "$target/" 2>&1)"; then break; fi
  if ((attempt == 15)); then echo "$error" >&2; exit 1; fi
  sleep 1
done

echo "Starting client"
ps "Start-Process -FilePath '$win_dir\\GotifyClient.exe' -WorkingDirectory '$win_dir'"
