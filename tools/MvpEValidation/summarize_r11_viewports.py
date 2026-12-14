"""Verify actual native PNG/window sizes, immutable battle rows and visible edge pixels."""
import argparse
import hashlib
import json
import re
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    options = parser.parse_args()
    results = []
    authority = set()
    for name, size in (("960x540", (960, 540)), ("1280x720", (1280, 720)),
                       ("1600x900", (1600, 900)), ("1920x1080", (1920, 1080)), ("resize", None)):
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        text = log.read_text(encoding="utf-8-sig")
        assert "Vulkan " in text
        camera = [line for line in text.splitlines() if line.startswith("[CameraAudit]")]
        unavailable = [i for i,line in enumerate(camera) if " window=(0, 0) " in line]
        available = [i for i,line in enumerate(camera) if " window=(0, 0) " not in line]
        # DisplayServer may not yet expose a native window while the scene is initialized.
        # Admit only explicitly reported logic0 samples before committed battle ticks;
        # never discard a zero/incorrect size during the battle or any captured frame.
        assert available
        first_live = next(i for i,line in enumerate(camera) if int(re.search(r"logic=(\d+)", line)[1]) > 0)
        assert all("logic=0 " in camera[i] and i < first_live for i in unavailable), unavailable
        windows = {tuple(map(int, re.search(r" window=\((\d+), (\d+)\)", camera[i]).groups())) for i in available}
        assert windows == ({size} if size else {(960, 540), (1280, 720), (1600, 900), (1920, 1080)})
        for line in camera:
            left, right = map(float, re.search(r" visualPixels=([^, ]+),([^ ]+)", line).groups())
            assert -.01 <= left < right <= 1280.01, line
        assert any("p1=-190 p2=190 " in line for line in camera)
        rows = [line for line in text.splitlines() if line.startswith(("[MoveAudit]", "[MovementAudit]"))]
        digest = hashlib.sha256("\n".join(rows).encode()).hexdigest()
        authority.add(digest)
        shots = []
        folder = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        for path in sorted(folder.glob("*.png")):
            with Image.open(path) as image:
                assert image.size in windows, (path, image.size, windows)
                edge = None
                if path.name == "r11-both-walls.png":
                    # Independent visible Terry color mask, below HUD; cyan grid and white cat excluded.
                    rgb = image.convert("RGB")
                    xs = [x for y in range(int(image.height*.4), int(image.height*.9))
                          for x in range(image.width) if (x < image.width*.2 or x > image.width*.8)
                          for r, g, b in [rgb.getpixel((x, y))]
                          if (r > 70 and r > 1.15*g and r > 1.15*b) or
                             (b > 65 and b > 1.3*r and b > 1.05*g)]
                    assert xs
                    edge = [min(xs), max(xs)]
                    assert edge[0] < image.width*.025 and edge[1] > image.width*.975, (path, edge)
                shots.append({"file": str(path.relative_to(ROOT)), "size": image.size,
                              "terry_color_edge_pixels": edge, "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})
        assert shots
        results.append({"case": name, "windows": sorted(windows), "authority_rows": len(rows),
                        "initial_native_window_unavailable_samples": [camera[i] for i in unavailable],
                        "authority_sha256": digest, "screenshots": shots, "log_sha256": hashlib.sha256(log.read_bytes()).hexdigest(),
                        "camera_samples": len(camera), "visual_envelope_inside_logical_viewport": True})
    assert len(authority) == 1, authority
    out = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-results.json"
    out.write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print("Verified four actual native sizes and live resizing; five authority hashes identical")


if __name__ == "__main__":
    main()
