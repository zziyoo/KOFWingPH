"""Collect the committed D5 throw audit evidence from the independent trace engine runs."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNS = [
    ("local-mugen/stage27-d5-audit-r1", "tools/MvpDValidation/d5_audit_cases.json"),
    ("local-mugen/stage27-d5-audit-r2", "tools/MvpDValidation/d5_audit_cases2.json"),
    ("local-mugen/stage27-d5-audit-r3", "tools/MvpDValidation/d5_audit_cases3.json"),
]
OUT = ROOT / "docs/mvp-d/d5_native_audit.json"


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_rows(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines()]


def collect(case: str, run: Path) -> dict:
    metadata = json.loads((run / "results" / f"{case}-metadata.json").read_text(encoding="utf-8"))
    rows = load_rows(run / "results" / f"{case}.jsonl")
    changes = []
    life = []
    last_life = [1000, 1000]
    peak = {}
    for row in rows:
        phase = row.get("phase")
        if phase == "state-change":
            changes.append({
                "frame": row["frame"],
                "seat": row["seat"],
                "from": row["from"],
                "to": row["to"],
                "bodyDistX": row.get("bodyDistX"),
                "holdfwd": row.get("holdfwd"),
                "holdback": row.get("holdback"),
                "var17": row.get("var17"),
                "var18": row.get("var18"),
                "var53": row.get("var53"),
                "var21": row.get("var21"),
                "p2State": row.get("p2State"),
                "p2StateType": row.get("p2StateType"),
                "p2MoveType": row.get("p2MoveType"),
                "p2BodyDistX": row.get("p2BodyDistX"),
            })
        if phase != "after-collision" or "chars" not in row:
            continue
        chars = row["chars"]
        for seat in (0, 1):
            if chars[seat]["life"] != last_life[seat]:
                attacker = chars[0]
                victim = chars[1]
                peak.setdefault("damage", {
                    "frame": row["frame"],
                    "sourceLife": attacker["life"],
                    "targetLife": victim["life"],
                    "attackerState": attacker["state"],
                    "attackerTime": attacker["time"],
                    "attackerAnim": attacker["anim"],
                    "attackerElem": attacker["elem"],
                    "attackerElemTime": attacker["elemTime"],
                    "var21": attacker["vars"].get("var21"),
                    "fvar7": attacker["vars"].get("fvar7"),
                    "fvar0": attacker["vars"].get("fvar0"),
                    "attackBase": attacker.get("attackBase"),
                    "targetFinalDefense": victim["finalDefense"],
                })
                life.append({"frame": row["frame"], "seat": seat + 1,
                             "from": last_life[seat], "to": chars[seat]["life"]})
                last_life[seat] = chars[seat]["life"]
        if "bind" not in peak and (chars[1]["state"] in (815, 825) or chars[0]["state"] in (810, 820)):
            peak["bind"] = {
                "frame": row["frame"],
                "attackerX": chars[0]["pos"][0],
                "targetX": chars[1]["pos"][0],
                "targetY": chars[1]["pos"][1],
                "relativeX": round(chars[1]["pos"][0] - chars[0]["pos"][0], 4),
                "attackerFacing": chars[0]["facing"],
                "targetFacing": chars[1]["facing"],
                "attackerState": chars[0]["state"],
                "targetState": chars[1]["state"],
            }
    return {
        "mode": "mode2" if case.startswith("mode2-") else "default",
        "mirror": "-mirror-" in case,
        "distance": metadata.get("initial_distance"),
        "physicalInputs": metadata.get("physical_inputs"),
        "trace": f"{run.name}/results/{case}.jsonl",
        "traceSha256": metadata.get("trace_sha256"),
        "stateChanges": changes,
        "lifeChanges": life,
        **peak,
    }


def main() -> None:
    cases = {}
    for run_name, case_file in RUNS:
        run = ROOT / run_name
        declared = json.loads((ROOT / case_file).read_text(encoding="utf-8"))
        for case in declared:
            path = run / "results" / f"{case}.jsonl"
            if not path.exists():
                continue
            cases[case] = collect(case, run)

    audit_engine = ROOT / "local-mugen/stage27-d5-audit-engine"
    evidence = {
        "schema": 1,
        "kind": "D5-A State 800/805 native dynamic audit",
        "fixedSourceCommit": "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",
        "auditEngine": {
            "copy": "local-mugen/stage27-d5-audit-engine",
            "originalEngineExeSha256": sha(ROOT / "local-mugen/stage27-native-engine/engine/Ikemen_GO.exe"),
            "auditEngineExeSha256": sha(audit_engine / "Ikemen_GO.exe"),
            "auditSourceSha256": sha(audit_engine / "src/combat_research.go"),
            "patchScript": "tools/MvpDValidation/apply_d5_audit_trace.py",
            "buildLog": "local-mugen/stage27-d5-audit-build.log",
            "buildCommand": (
                "MSYSTEM=MINGW64 GOFLAGS=-buildvcs=false GOMODCACHE=C:/Users/32360/go/pkg/mod "
                "GOPROXY=off GOTOOLCHAIN=local GOCACHE=C:/Users/32360/AppData/Local/go-build "
                "BUILD_FFMPEG=no DEBUG_BUILD=1 bash build/build.sh Win64"
            ),
            "go": "go1.27.1 windows/amd64 (Desktop/Ikemen-GO/test-runtime/tools/go)",
            "gcc": "gcc 16.2.0 (Desktop/Ikemen-GO/test-runtime/tools/msys64/mingw64)",
        },
        "observations": {
            "punch800": {
                "entry": "F/B + HeavyPunch; ctrl; p2bodydist X <= 11; target grounded non-hitstun",
                "stateChain": "800 -> 810 (victim 5000 -> 815) -> 816 -> 5100 -> 5101 -> 5110 -> 5120",
                "grabFrameRelativeToInput": 0,
                "damageTick": 22,
                "damageBase": 20,
                "observedDamage": 142,
                "observedVar21": 1,
                "releaseTick": 28,
                "victimTech": "815 time < 9 with hold direction + y/b",
                "entryGate": "CMD has no var(17)/var(18)/var(53) gate; only the 800 HitDef rejects var(18)=2",
                "probeBugResolved": (
                    "The earlier 800 probes never loaded F+y because the case prefix did not match the "
                    "physical-input switch; the engine injected a lone y and state 215. The audit engine "
                    "adds the throw prefix and now shows 800/810."
                ),
            },
            "kick805": {
                "entry": "F/B + HeavyKick; ctrl; p2bodydist X <= 11; target grounded non-hitstun",
                "stateChain": "805 -> 820 (victim 825) -> 826 -> 5690 -> 5691 -> 5692 -> 5693",
                "damageTick": 33,
                "damageBase": 18,
                "observedDamage": 119,
                "releaseTick": 48,
                "victimTech": "825 time < 9 with hold direction + y/b",
            },
        },
        "cases": cases,
    }
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(evidence, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(OUT, len(cases))


if __name__ == "__main__":
    main()
