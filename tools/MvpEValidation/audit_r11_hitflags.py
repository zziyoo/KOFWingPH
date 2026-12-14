"""Check pinned source down-hit eligibility; this is an audit, not runtime evidence."""
import hashlib
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]


def main():
    source = ROOT/"local-mugen/stage26-native-engine/engine/chars/terry/B1.5泰利（98版）"
    rows, counts, hashes = [], {}, {}
    for path in sorted(source.glob("*.cns")):
        raw = path.read_bytes()
        hashes[path.name] = hashlib.sha256(raw).hexdigest()
        state = None
        for number, line in enumerate(raw.decode("cp932", errors="replace").splitlines(), 1):
            clean = line.split(";", 1)[0]
            if match := re.match(r"\s*\[statedef\s+(\d+)\]", clean, re.I): state = int(match[1])
            if match := re.match(r"\s*hitflag\s*=\s*(.*)", clean, re.I):
                value = match[1].strip().upper()
                counts[value] = counts.get(value, 0)+1
                if "D" in value: rows.append({"file": path.name, "line": number, "state": state, "hitflag": value})
    assert not rows, rows
    common = (source/"common_kof.cns").read_bytes().decode("cp932", errors="replace")
    assert re.search(r"\[Statedef 5101\].*?\btype\s*=\s*L", common, re.S)
    engine_path = ROOT/"local-mugen/stage31-native-audit/engine/src/char.go"
    engine = engine_path.read_bytes()
    assert "ghd.hitflag&int32(HF_D) == 0 && c.ss.stateType == ST_L" in engine.decode("utf-8")
    profiles = {}
    for mode in ("default", "mode2"):
        path = ROOT/f"data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json"
        data = json.loads(path.read_text(encoding="utf-8-sig"))
        normals = [m for m in data["moves"] if m["moveId"].startswith("TerryStandHeavyPunch")]
        assert len(normals) == 2
        assert all(a.get("rejectsLyingTargets") for m in normals for a in m["attacks"])
        fall_rejects = [m["moveId"] for m in data["moves"] for a in m.get("attacks", []) if a.get("rejectsFallingTargets")]
        assert fall_rejects == ["TerryCrouchLightKick430"], fall_rejects
        profiles[mode] = {"5C": [m["moveId"] for m in normals], "rejectsFallingTargets": fall_rejects}
    result = {"scope": "Pinned CNS literal hitflag inventory and native ST_L eligibility; not a dynamic juggle proof.",
        "flags": counts, "explicit_down": rows, "source_sha256": hashes,
        "native_char_go_sha256": hashlib.sha256(engine).hexdigest(), "profiles": profiles,
        "runtime_core_gate": "E5R11GroundContactTests:24/24 (separate log, not implied by this static audit)"}
    path = ROOT/"docs/mvp-e/e5/r11/native-hitflag-audit.json"
    path.write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print(json.dumps({"flags": counts, "explicit_down": rows, "profiles": profiles}))


if __name__ == "__main__": main()
