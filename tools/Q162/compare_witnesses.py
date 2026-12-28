"""Check independently generated O2 witnesses against frozen lengths/digests.

The old binary and trace archives are not required for a digest check. A Linux
StreamWriter emits LF checkpoints while the original Windows writer emits
CRLF; retain the raw file and hash an explicit CRLF projection as a separate
comparison. No other normalization is permitted.
"""
from pathlib import Path
import hashlib
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[2]

def digest(data):
    return hashlib.sha256(data).hexdigest()

def main(out, fixture):
    frozen = json.loads((ROOT / "docs/integration-q3/o2-last.json").read_text())
    original = json.loads((ROOT / "docs/feature-o-stage-lighting/results/replay.json").read_text())
    files = {}
    for name, expected in frozen["files"].items():
        path = out / name
        if not path.exists():
            files[name] = {"present": False, "matched": False}
            continue
        with path.open("rb") as stream:
            n = {"bytes": path.stat().st_size, "sha256": hashlib.file_digest(stream, "sha256").hexdigest()}
        match = n["bytes"] == expected["bytes"] and n["sha256"] == expected["sha256"]
        n["rawMatched"] = match
        if not match and name == "n2-off.checkpoints":
            data = path.read_bytes()
            if b"\r" not in data and data.endswith(b"\n") and all(
                len(line) == 16 and all(c in b"0123456789ABCDEFabcdef" for c in line)
                for line in data.splitlines()
            ):
                projected = data.replace(b"\n", b"\r\n")
                n["crlfProjection"] = {"bytes": len(projected), "sha256": digest(projected)}
                match = len(projected) == expected["bytes"] and digest(projected) == expected["sha256"]
        n["matched"] = match
        files[name] = n
    fixture_files = {}
    for name in frozen["fixtures"]:
        path = fixture / "core/BattleCore" / ("Netplay" if name == "TerryDemo.cs" else "State") / name
        sha = digest(path.read_bytes()) if path.is_file() else None
        fixture_files[name] = {"sha256": sha, "matched": sha == frozen["fixtures"][name]}
    logs = {}
    for name in ("legacy-off", "legacy-on", "n2-off", "n2-on", "roster"):
        path = out / (name + ".log")
        logs[name] = path.read_text().splitlines()[-1] if path.is_file() and path.stat().st_size else None
    path = out / "roster.log"
    lines = path.read_text().splitlines() if path.is_file() else []
    expected_roster = original["defaultMultiplierComparison"]["roster"]
    roster_matched = len(lines) == 164 and lines[-2] == "9 fighters, 162 rounds, 316087 frames"
    if roster_matched:
        roster_matched = json.loads(lines[-1]) == expected_roster["eventsByType"]
    probe = out / "probe.json"
    probe_matched = probe.is_file() and json.loads(probe.read_text()) == original["inMemoryProbe"]
    on_totals = original["defaultMultiplierComparison"]["N2"]["loggedTotals"]
    n2_log_matched = (logs["n2-on"] == on_totals and
                      logs["n2-off"] == on_totals.replace("samples=120", "samples=0"))
    legacy_frame_counts = {}
    for side in ("off", "on"):
        path = out / ("legacy-" + side + ".log")
        legacy_frame_counts[side] = sum(int(n) for n in re.findall(r"\bframes=(\d+)", path.read_text())) if path.is_file() else None
    legacy_totals_matched = all(n == original["defaultMultiplierComparison"]["N"]["frames"]
                                for n in legacy_frame_counts.values())
    frames = {"N": legacy_frame_counts["off"], "N2": 7202 if n2_log_matched else None,
              "K": 316087 if roster_matched else None}
    total = sum(frames.values()) if all(n is not None for n in frames.values()) else None
    result = dict(files=files, fixtureFiles=fixture_files, logs=logs, frames=frames, totalFrames=total,
                  legacyFrameCounts=legacy_frame_counts, legacyTotalsMatched=legacy_totals_matched,
                  rosterEventsMatched=roster_matched, probeMatched=probe_matched,
                  n2TotalsMatched=n2_log_matched,
                  allDigestsMatched=all(x["matched"] for x in files.values()),
                  allFixturesMatched=all(x["matched"] for x in fixture_files.values()))
    print(json.dumps(result, indent=2))
    return 0 if all((result["allDigestsMatched"], result["allFixturesMatched"],
                     roster_matched, probe_matched, n2_log_matched, legacy_totals_matched, total == 324755)) else 1

if __name__ == "__main__":
    raise SystemExit(main(Path(sys.argv[1]), Path(sys.argv[2])))
