"""Audit the Q4 offline traces and the Q5 trajectory without storing private inputs."""
import argparse
import hashlib
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/Q6"))
import compat as gates


def legacy(folder):
    scenes = {}
    with (folder / "legacy-on.jsonl").open("rb") as trace:
        for raw in trace:
            row = json.loads(raw)
            if "scene" in row:
                scene = row["scene"]
                gates.require(scene not in scenes and row["state"]["Frame"] == 0, scene)
                scenes[scene] = dict(frames=0, events=0)
                continue
            f = scenes[scene]["frames"]
            gates.require(row["Input"]["Frame"] == f and row["state"]["Frame"] == f + 1, f"{scene} F{f}")
            scenes[scene]["frames"] += 1
            scenes[scene]["events"] += len(row["Events"])
    gates.require(len(scenes) == 9 and sum(s["frames"] for s in scenes.values()) == 1466 and
                  sum(s["events"] for s in scenes.values()) == 40, "N coverage")
    return scenes


def matches(folder):
    """Compare every step and pose at equal round/frame. Strip only the stage identifier."""
    roster = [("stage3d-alley", "default", "default"), ("stage3d-forest", "default", "default"),
              ("stage3d-forest", "mode1", "mode2")]
    hashes = (folder / "n2-off.checkpoints").read_text().splitlines()
    poses = (folder / "n2-on.jsonl.poses").read_text().splitlines()
    gates.require(len(hashes) == len(poses) == 7202, "truncated N2 trace")
    index, rounds, stale, alley = 0, [], [], {}
    with (folder / "n2-on.jsonl").open("rb") as data:
        for stage, first, second in roster:
            for number in (1, 2):
                label = f"{stage} {first}/{second} R{number}"
                head = json.loads(next(data))
                gates.require(head.pop("stage") == stage and head["first"] == first and
                              head["second"] == second and head["round"] == number, label)
                logic = hashlib.sha256(json.dumps(head, sort_keys=True).encode() + b"\n")
                projection, visible = hashlib.sha256(), hashlib.sha256()
                frames = 1150 if first == "default" else 1301
                events = hitstop = supers = 0
                lag, tinted = [], []
                for f in range(frames):
                    raw = next(data)
                    row = json.loads(raw)
                    step = row["step"]
                    state = step["State"]
                    name = f"{label} F{f}"
                    gates.require(row["round"] == number and row["hash"] == hashes[index] and
                                  row["input"]["Frame"] == step["FrameBefore"] == f and
                                  step["FrameAfter"] == state["Frame"] == f + 1 and
                                  step["AdvancedExactlyOneFrame"], name + " step")
                    logic.update(raw)
                    events += len(step["Events"])
                    hitstop += any(a["HitstopRemainingFrames"] > 0 for a in state["Fighters"])
                    supers += state["SuperPause"]["IsActive"]
                    actual_stage, pose = poses[index].split(" ", 1)
                    fields = pose.split()
                    form, scope, submitted, projected, seat, ticks, move, age = fields
                    gates.require(actual_stage == stage and form == first and int(scope) == number and
                                  int(projected) == f <= int(submitted) < frames, name + " pose")
                    projection.update(pose.encode() + b"\n")
                    # DrawCombatVisuals consumes focus as a per-seat tick count. Preserve the
                    # raw seat mismatch separately even when both projected counts are zero.
                    effective = fields.copy()
                    if ticks == "0":
                        effective[4] = "-"
                    visible.update((" ".join(effective) + "\n").encode())
                    if stage == "stage3d-alley":
                        alley[number, f] = fields
                    elif first == "default":
                        other = alley[number, f]
                        if fields != other:
                            gates.require(ticks == other[5] == "0" and seat == "1" and other[4] == "0" and
                                          fields[:4] + fields[5:] == other[:4] + other[5:], name)
                            stale.append([number, f])
                    lag.append(int(submitted) - f)
                    if move != "-":
                        gates.require(first == "default" and move == "TerryPowerWave1020", name + " preview")
                        tinted.append((f, int(age)))
                    index += 1
                expected = list(range(867, 897)) if first == "default" else []
                gates.require([f for f, _ in tinted] == expected and max(lag) == 6 and lag[-1] == 0 and
                              row["match"]["P1Wins"] == number and state["Round"]["IsFinished"], label)
                rounds.append(dict(match=label, frames=frames, events=events, hitstop=hitstop, superPause=supers,
                                   tinted=len(tinted), ageHolds=sum(a == b for (_, a), (_, b) in zip(tinted, tinted[1:])),
                                   maxPoseLag=max(lag), lastPoseLag=lag[-1],
                                   logicSHA256=logic.hexdigest(), rawPoseSHA256=projection.hexdigest(),
                                   effectivePoseSHA256=visible.hexdigest()))
        gates.require(not data.read(1) and index == 7202, "N2 trailing data")
    for a, b in zip(rounds[:2], rounds[2:4]):
        gates.require(a["logicSHA256"] == b["logicSHA256"] and a["effectivePoseSHA256"] == b["effectivePoseSHA256"],
                      "alley and forest diverged at " + a["match"])
    gates.require(stale == [[1, f] for f in range(326)], "unexpected raw focus differences")
    return dict(rounds=rounds, inactiveFocusSeatDifferences=dict(count=len(stale), first=stale[0], last=stale[-1]))


def recovery(folder):
    lines = (folder / "n2-on.log").read_text(encoding="utf-8-sig").splitlines()
    cases = [row for row in lines if row.startswith(("P1 ", "P2 "))]
    result = {}
    for controller, age, reset in [(5120, 67, 84), (5201, 38, 55)]:
        for form in ("", "Mode1", "Mode2"):
            for seat in (1, 2):
                expected = (f"P{seat} TerryStrongRisingTackle{form} hit=15 ageBefore={age} "
                            f"controller={controller} reset={reset} hp=862")
                gates.require(cases.count(expected) == 1, expected)
        result[controller] = dict(cases=6, hit=15, ageBefore=age, reset=reset, hp=862)
    gates.require(len(cases) == 12, "recovery inventory")
    return result


def archived_checkpoints(archive, revision):
    """Revalidate archived bytes and counts. This does not launch historical writers."""
    old = (archive / "o2/revision.txt").read_text().strip()
    gates.require(old == "db39f7cc22cb1c6ba6af258148612dc9b8ce3c22", "unexpected Q7 archive")
    tree = gates.q5.git("rev-parse", old + ":core/BattleCore")
    gates.require(tree == gates.q5.git("rev-parse", revision + ":core/BattleCore"), "changed Core")
    report = gates.checkpoint(archive / "checked", archive / "logs")
    log = (archive / "logs/old.log").read_text(encoding="utf-8-sig").splitlines()
    gates.require(log.count("matched 32") == log.count("matched 20") == 2 and
                  log.count("matched 240 paired restores and steps") == 1, "D10/F7 archive")
    return dict(revision=old, coreTree=tree, legacyFiles=report["legacyFiles"], pairedRestores=240,
                branches=report["branches"], d13={k: report["d13"][k] for k in
                ("transitions", "differentWirePairs", "nextStepRejections")})


def audit(work):
    folder = work / "o2"
    f9 = gates.throws(work)
    gates.require(f9 == gates.FROZEN["f9"], "F9 payments or throw immunity")
    return dict(o2=gates.replay(folder), n=legacy(folder), n2=matches(folder), recovery=recovery(folder),
                trajectory=gates.trajectory(work / "trajectory.json"), rollback=gates.rollback(work / "rollback.log"),
                f9=f9)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--archive", type=Path, help="optional Q7 archive containing the Q6 outputs")
    args = parser.parse_args()
    result = audit(args.work)
    if args.archive:
        result["archiveOnly"] = archived_checkpoints(args.archive, result["o2"]["revision"])
    args.output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
