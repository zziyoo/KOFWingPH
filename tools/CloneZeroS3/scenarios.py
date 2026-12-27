"""Physical input generators shared by the offline oracle and live Core check."""
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE.parent / "CloneZeroS2"))
from cases import cases, check_case
from duel import mirrored, require, same, space
from match import policy, validate


def buttons(case, side):
    name, walk, presses, guard, ticks, _, _ = case
    for i in range(-walk, ticks):
        a = (4 if name == "whiff" else 8) if i < 0 else presses.get(i, 0)
        b = 0 if i < 0 else (128 if i == (2 if guard == -1 else 1) else 0) if guard < 0 else guard
        if i >= (10 if guard == 9 else 48) or (name in ("jumpLow", "jumpHigh") and i < 19):
            b = 0
        yield mirrored((a, b), side)


def command(pair):
    return f"step {pair[0]} {pair[1]}"


def trace(path, label, side):
    return path / f"{label}-{side}.jsonl.gz"
