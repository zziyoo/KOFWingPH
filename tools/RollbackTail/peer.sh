#!/bin/bash
# Run via rollback_l8_load.py so the Godot processes remain direct children.
set -euo pipefail
umask 077
[[ " $* " = *" --net-ip=127.0.0.1 "* && " $* " = *" --net-auto "* && " $* " = *" --headless "* ]] || exit 60
case " $* " in
  *" --net-role=host "*) role=host ;;
  *" --net-role=join "*) role=join ;;
  *) exit 61 ;;
esac
export HOME="$TAIL_PROFILE/$role"
mkdir "$HOME"
export XDG_DATA_HOME="$HOME" DOTNET_CLI_HOME="$HOME"
export XDG_CACHE_HOME="$HOME/cache" XDG_CONFIG_HOME="$HOME/config" XDG_RUNTIME_DIR="$HOME/runtime"
export TMPDIR="$HOME/tmp" TEMP="$HOME/tmp" TMP="$HOME/tmp"
folder="$HOME/godot/app_userdata/NewKOF"
mkdir -p "$folder" "$XDG_RUNTIME_DIR" "$XDG_CACHE_HOME" "$XDG_CONFIG_HOME" "$TMPDIR"
if [[ "$TAIL_BLUR" = "$role" ]]; then
    echo '{"schemaVersion":1,"runBlurPercent":100,"hyperJumpBlurPercent":100}' > "$folder/settings.json"
fi
exec "$GD" "$@"
