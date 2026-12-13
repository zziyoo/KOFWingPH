"""Reproducible static R11 evidence. Does not certify runtime or listening gates."""
import hashlib
import json
import math
import struct
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    result = {"status": "candidate; runtime matrix incomplete", "profiles": {}, "audio": {}, "stage_projection_math": []}
    for mode in ("default", "mode2"):
        folder = ROOT / f"data/characters/terry98-mvp-d-{mode}"
        fighter = json.loads((folder / f"{mode}.fighter.json").read_text(encoding="utf-8-sig"))
        binding = json.loads((folder / "binding.json").read_text(encoding="utf-8-sig"))
        entries = []
        for move in fighter["moves"]:
            if not move["moveId"].startswith(("TerryPowerGeyser", "TerryMaxPowerGeyser")):
                continue
            for projectile in move.get("projectiles", []):
                for span in projectile["timeline"]["hitSpans"]:
                    assert span["hit"].get("launchOnAirborneOnly") is False
                    entries.append({"move": move["moveId"], "type": projectile["projectileTypeId"],
                                    "span": [span["firstFrame"], span["lastFrame"]],
                                    "velocity": [span["hit"]["launchVelocityX"], span["hit"]["launchVelocityY"]],
                                    "gravity": span.get("launchGravity")})
        for move_id in ("TerryPowerBusterWolf3205", "TerryMaxBusterWolf3255"):
            effects = binding["effects"][move_id]
            assert not any("buster-explosion" in e.get("sound", "") for e in effects)
            sounds = [s for s in binding["moveSounds"][move_id] if "buster-explosion" in s["sound"]]
            assert len(sounds) == 1 and sounds[0]["volumeDb"] == -6
        result["profiles"][mode] = entries
    for name in ("terry-buster-hit.wav", "terry-buster-finish.wav", "terry-buster-explosion.wav"):
        path = ROOT / "data/audio/voice" / name
        with wave.open(str(path)) as source:
            sample_width = source.getsampwidth()
            data = source.readframes(source.getnframes())
            if sample_width == 1:
                samples = [x-128 for x in data]
                full_scale = 128
            else:
                assert sample_width == 2
                samples = struct.unpack(f"<{len(data)//2}h", data)
                full_scale = 32768
        peak = max(abs(x) for x in samples) / full_scale
        rms = math.sqrt(sum(x*x for x in samples) / len(samples)) / full_scale
        gain = -6 if "explosion" in name else 0
        result["audio"][name] = {"sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
            "source_peak_dbfs": 20*math.log10(peak), "source_rms_dbfs": 20*math.log10(rms),
            "playback_gain_db": gain, "predicted_output_rms_dbfs": 20*math.log10(rms)+gain,
            "measurement_scope": "PCM source and configured linear gain; human listening pending"}
    for path in sorted((ROOT / "data/stages").glob("*.json")):
        stage = json.loads(path.read_text(encoding="utf-8-sig"))
        if stage.get("category") not in ("competitive", "training"):
            continue
        scale = stage["worldScale"]
        half = stage["localCoord"][0] * scale / 2
        left = round(stage["camera"]["boundLeft"] * scale-half)
        right = round(stage["camera"]["boundRight"] * scale+half)
        # Standing outward body half-width is 16; visual envelope margin is 28.
        width = right-left+56
        result["stage_projection_math"].append({"stage": stage["stageId"], "min": left, "max": right,
            "logical_width_at_opposite_walls": width,
            "body_edge_pixels_1280": [12*1280/width, 1280-12*1280/width],
            "scope": "projection arithmetic; not a Vulkan screenshot"})
    out = ROOT / "docs/mvp-e/e5/r11/static-audit.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(result, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(f"Static audit: {len(result['stage_projection_math'])} stages; {out}")


if __name__ == "__main__":
    main()
