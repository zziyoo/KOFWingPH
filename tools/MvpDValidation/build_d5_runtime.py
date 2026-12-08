"""Add the D5 throw commands/moves/timelines to a full runtime character folder."""

from __future__ import annotations

import argparse
import json
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_d5_throws as d5  # noqa: E402


def patch_fighter(path: Path) -> None:
    data = json.loads(path.read_text(encoding="utf-8"))
    commands = [c for c in data["commands"] if c.get("commandId") != "ReservedHeavyKickThrow"]
    insert_at = len(commands)
    for index, command in enumerate(commands):
        if command.get("commandId") == "ReservedGroundRecovery":
            insert_at = index + 1
            break
    commands[insert_at:insert_at] = [
        d5.throw_command(d5.THROW_PUNCH_COMMAND, "HeavyPunch"),
        d5.throw_command(d5.THROW_KICK_COMMAND, "HeavyKick"),
    ]
    data["commands"] = commands
    data["moves"] = [m for m in data["moves"]
                     if m.get("moveId") not in (d5.THROW_PUNCH_MOVE, d5.THROW_KICK_MOVE)]
    data["moves"].append(d5.throw_move(d5.THROW_PUNCH_MOVE, d5.THROW_PUNCH_COMMAND,
                                       56, d5.timeline_800()))
    data["moves"].append(d5.throw_move(d5.THROW_KICK_MOVE, d5.THROW_KICK_COMMAND,
                                       64, d5.timeline_805()))
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def patch_binding(path: Path, visual_id: str) -> None:
    data = json.loads(path.read_text(encoding="utf-8"))
    data["visualId"] = visual_id
    for name, action in (("state800", 800), ("state810", 810),
                         ("state815", 815), ("state820", 820), ("state825", 825)):
        data["clips"][name] = {"action": action, "clock": "phase", "loop": False}
    for move in (d5.THROW_PUNCH_MOVE, d5.THROW_KICK_MOVE):
        data["moves"][move] = {"Startup": "state800", "Active": "state800", "Recovery": "state800"}
        data.get("moveTimelines", {}).pop(move, None)
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", required=True)
    parser.add_argument("--output", required=True)
    parser.add_argument("--fighter", default="default.fighter.json")
    parser.add_argument("--binding", default="binding.json")
    args = parser.parse_args()

    source = Path(args.source)
    output = Path(args.output)
    if output.exists():
        shutil.rmtree(output)
    shutil.copytree(source, output)
    patch_fighter(output / args.fighter)
    patch_binding(output / args.binding, output.name)
    print(output)


if __name__ == "__main__":
    main()
