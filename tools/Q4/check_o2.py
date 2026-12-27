"""Compare the seven default replay products with the frozen O2 files and Q3 hashes."""
from pathlib import Path
import hashlib
import json
import sys

ROOT = Path(__file__).resolve().parents[2]


def read(path):
    return json.loads(path.read_bytes())


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def compare(out, ref):
    q3 = read(ROOT / "docs/integration-q3/o2-last.json")
    o2 = read(ROOT / "docs/feature-o-stage-lighting/results/replay.json")
    base = o2["defaultMultiplierComparison"]
    fixtures = {p.name: digest(p) for p in (ref / "ref").rglob("*.cs")}
    if fixtures != q3["fixtures"]:
        raise ValueError("Original replay fixtures changed")
    files = {}
    for group in (base["N"], base["N2"], base["N2"]["checkpoints"], base["N2"]["poses"], base["roster"]):
        for name in group["matchedFiles"]:
            archive = ref / "history" / (name if name == "n2-on.jsonl" else group["historicalFile"])
            actual = out / name
            with actual.open("rb") as left, archive.open("rb") as right:
                while True:
                    data = left.read(1024**2)
                    if data != right.read(1024**2):
                        raise ValueError(f"Historical replay differs in {name}")
                    if not data:
                        break
            sha = digest(actual)
            if sha != group["sha256"] or sha != q3["files"][name]["sha256"] or actual.stat().st_size != group["bytes"]:
                raise ValueError(f"Reference digest or length changed in {name}")
            files[name] = dict(bytes=group["bytes"], sha256=sha)
    log = (out / "roster.log").read_text(encoding="utf-8-sig").splitlines()
    probe = read(out / "probe.json")
    if len(files) != 7 or len(log) != 164 or log[-2] != "9 fighters, 162 rounds, 316087 frames":
        raise ValueError("Incomplete roster or output set")
    events = json.loads(log[-1])
    if events != base["roster"]["eventsByType"] or probe != o2["inMemoryProbe"]:
        raise ValueError("Events or multiplier behavior changed")
    frames = {k: base[k]["frames"] for k in ("N", "N2", "roster")}
    if sum(frames.values()) != 324755:
        raise ValueError("Incomplete reference")
    result = dict(revision=(out / "revision.txt").read_text().strip(), files=files, fixtures=fixtures,
                  frames=frames, total=sum(frames.values()), rounds=len(log)-2, events=sum(events.values()),
                  outcomes=len(probe["outcomes"]), rejected=len(probe["rejected"]))
    (out / "summary.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
    print("7 exact files, 324755 frames, 162 roster rounds and matching multiplier checks")


if __name__ == "__main__":
    compare(Path(sys.argv[1]), Path(sys.argv[2]))
