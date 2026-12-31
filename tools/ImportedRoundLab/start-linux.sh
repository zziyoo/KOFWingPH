#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")"
exec "${1:-godot}" --path "$PWD" -- --data "$PWD/private-data" --left "${2:-3}" --right "${3:-0}"
