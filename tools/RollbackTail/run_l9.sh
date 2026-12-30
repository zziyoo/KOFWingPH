#!/bin/bash
# Run only with disposable public demo exports and a new proof root.
set -euo pipefail
umask 077
here=$(cd "$(dirname "$0")" && pwd)
case "${1:-}" in
  plain)
    plan=(plain-A-warm1 plain-B-warm1 plain-B-warm2 plain-A-warm2
          plain-B-cold plain-A-cold late-A-warm late-B-warm plain-B-blur)
    ;;
  probe)
    plan=(probe-B-warm1 probe-A-warm1 probe-A-warm2 probe-B-warm2
          probe-A-cold probe-B-cold probe-A-guard probe-B-guard)
    ;;
  *) echo 'usage: run_l9.sh plain|probe' >&2; exit 2 ;;
esac
: "${GD:?absolute Godot .NET executable}" "${OUT:?fresh absolute evidence directory}"
[[ "$GD" = /* && "$OUT" = /* && -x "$GD" && -x "$here/peer.sh" ]]
export GD DOTNET_PROCESSOR_COUNT=2 DOTNET_EnableDiagnostics=0 DOTNET_CLI_TELEMETRY_OPTOUT=1
export PYTHONDONTWRITEBYTECODE=1 LC_ALL=C.UTF-8
unset L9_BAD_END_SEAT L9_DOUBLE_RECEIPT
for name in "${plan[@]}"; do
    unset L9_LATE_SEAT
    export TAIL_BLUR=none TAIL_PROFILE="$OUT/profiles/$name"
    case "$name" in
      late-A*) project=$LATE_A; export L9_LATE_SEAT=1;;
      late-B*) project=$LATE_B; export L9_LATE_SEAT=1;;
      plain-A*) project=$A;;
      plain-B*) project=$B;;
      probe-A*) project=$PROBE_A;;
      probe-B*) project=$PROBE_B;;
    esac
    args=(--to both --frame 1134 --hold-ms 950 --sound-probe)
    case "$name" in
      *cold*) args+=(--cold);;
      *blur*) export TAIL_BLUR=host;;
      *guard*) args=(--drop-copies --sound-probe);;
    esac
    [[ "$project" = /* && -f "$project/project.godot" && ! -e "$TAIL_PROFILE" && ! -e "$OUT/$name" ]]
    test ! -e "$project/data/characters/terry98-mvp-d-default/manifest.json"
    mkdir -p "$TAIL_PROFILE"
    echo "$name" "$(date -u)"
    (cd "$project/.godot/mono/temp/bin/Debug" && sha256sum NewKOF{,.BattleCore}.dll)
    # Pick two available adjacent ephemeral loopback ports. Never bind wildcard.
    port=$(python3 -B - <<'PY'
import socket
for _ in range(12):
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as a, socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as b:
        a.bind(('127.0.0.1', 0))
        n = a.getsockname()[1]
        if n == 65535:
            continue
        try:
            b.bind(('127.0.0.1', n+1))
        except OSError:
            continue
        print(n)
        break
else:
    raise RuntimeError('No free loopback pair')
PY
)
    python3 -B "$here/../rollback_l8_load.py" "$here/peer.sh" "$project" "$OUT/$name" --port "$port" "${args[@]}"
done
