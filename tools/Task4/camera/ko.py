"""Check the 1 HP KO lens logs emitted by ../fixed.py life."""
import argparse
import hashlib
import json
from pathlib import Path
import re

from verify import require


def check(folder):
    lines = (folder / "output.log").read_text(encoding="utf8").splitlines()
    events = [s for s in lines if s.startswith("[VisualAudit]")]
    shots = [s for s in lines if s.startswith("[CameraMotionAudit]")]
    rounds = [[]]
    for line in shots:
        frame = int(re.search(r"logic=(\d+)", line)[1])
        if rounds[-1] and frame < rounds[-1][-1][0]:
            rounds.append([])
        center = tuple(map(float, re.search(r"center=\(([^)]+)\)", line)[1].split(",")))
        require("boardWeight=0" in line and "zoom=2.8942251 push=0" in line, line)
        rounds[-1].append((frame, center))
    require(len(rounds) == 2 and len(events) == 122, folder)
    result = []
    for n, samples in enumerate(rounds, start=1):
        contact = [e for e in events if e.startswith(f"[VisualAudit] scope={n} frame=43 ")]
        end = [e for e in events if e.startswith(f"[VisualAudit] scope={n} frame=71 ")]
        require(len(contact) == len(end) == 1 and "p2=0," in contact[0] and "Type = ProjectileHit," in contact[0]
                and "Type = Knockout," in end[0] and "Type = RoundEnded," in end[0], folder)
        # Event f is committed into state f+1. R2 is sampled up to UiCapture's exit.
        tail = [(f, center) for f, center in samples if f >= 44]
        held = (163, 87)[n-1]
        require([f for f, _ in tail] == list(range(44, 72)) + [72]*held, folder)
        require(samples[0] == (0, (160, 55.4915)) and
                all(center == (161.58398, 55.4915) for _, center in tail), folder)
        result.append(dict(round=n, zeroHpState=44, endState=72, samplesAfterHit=len(tail),
                           terminalSamples=held, center=tail[0][1], spanXY=[0, 0]))
    return shots, result


def verify(root):
    summary = {"runs": {}}
    reference = {}
    for api in ("vk", "gl"):
        for stage in ("alley", "forest"):
            for speed in ("realtime", "slow"):
                name = f"{api}-{stage}-{speed}"
                shots, result = check(root / name)
                require(reference.setdefault(speed, shots) == shots and
                        summary.setdefault("rounds", result) == result, name)
                summary["runs"][name] = hashlib.sha256("\n".join(shots).encode()).hexdigest()
    # The visible envelope tracks sprite pose. Compare all other logged camera
    # fields, including both centers and both displayed fighter origins.
    changed = []
    for normal, slow in zip(reference["realtime"], reference["slow"], strict=True):
        if normal != slow:
            require(re.sub(r" screen=\S+", "", normal) == re.sub(r" screen=\S+", "", slow), normal)
            changed.append(int(re.search(r"logic=(\d+)", normal)[1]))
    require(changed and all(44 <= f < 72 for f in changed), changed)
    summary["samplesPerRun"] = len(reference["realtime"])
    summary["envelopeOnlyChanges"] = changed
    return summary


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("life", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.write_text(json.dumps(verify(args.life), indent=2)+"\n", encoding="utf8", newline="\n")
