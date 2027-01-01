#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")"
godot_bin="${1:-godot}"
left="${2:-3}"
right="${3:-0}"
dotnet build ImportedRoundLab.csproj --nologo
if [ "$#" -ge 3 ]; then shift 3; else set --; fi
exec "$godot_bin" --path "$PWD" -- --left "$left" --right "$right" "$@"
