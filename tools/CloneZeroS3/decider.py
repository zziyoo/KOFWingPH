"""Offline reference and independent feedback-driven S3 deciding rounds."""
from argparse import ArgumentParser
from hashlib import sha256
import gzip
import json
from pathlib import Path

from scenarios import ROOT, command, require, same, space, trace
from optics import NAMES, PACK, detach, source, unpack
from pipe import Core
from verify import save, restore, step

NAME = "decider"


def attacker(number, side):
    require(number in (1, 2, 3) and side in (0, 1), "invalid human match")
    return side if number != 2 else 1 - side


def keys(end, side):
    if end is None or end["Phase"] != 2:
        return 0, 0
    player = attacker(end["Round"], side)
    a, b = end["Roots"][player], end["Roots"][1-player]
    if not a["Ctrl"] or not b["Life"]:
        return 0, 0
    if abs(a["X"] - b["X"]) > 40:
        mask = 8 if b["X"] > a["X"] else 4
    else:
        mask = 256 if b["Ctrl"] else 0
    return (0, mask) if player else (mask, 0)


def transition(before, after):
    require(after["Round"] == before["Round"] + 1, "round sequence")
    same(after["Wins"], before["Wins"], "round score")
    power = [actor["Power"] for actor in before["Roots"]]
    same([[actor["Life"], actor["Power"], actor["State"]] for actor in after["Roots"]],
         [[1500, p, 5900] for p in power], "revival or power carry")
    return power


def capture(out):
    from duel import Duel
    base = out.parent / "s2"
    optics = out / "optics"
    frozen = json.loads((ROOT / "docs/clone-zero-s2/receipt.json").read_bytes())["build"]["native"]
    for root in (base, optics):
        meta = json.loads((root / "private.json").read_bytes())["native"]
        require(meta["candidate"] is False and meta["hidden"] is True, "not the offline observer")
        same(meta["engine"], frozen["engine"], "engine")
        if root == base:
            same(meta["overlay"], frozen["overlay"], "S2 overlay")
    space(out)
    folder = out / NAME
    folder.mkdir(exist_ok=False)
    for side in (0, 1):
        end = None
        digest = sha256()
        with Duel(base, True) as original, Duel(optics, True) as lens, \
                gzip.open(trace(folder, NAME, side), "xb", compresslevel=2) as stream, \
                source(folder, NAME, side).open("xb") as extra:
            for frame in range(10500):
                if frame % 120 == 0:
                    space(out)
                cmd = command(keys(end, side))
                raw = original.call(cmd)
                bits = detach(lens.call(cmd), raw)
                stream.write(raw + b"\n")
                extra.write(bits)
                digest.update(raw + b"\n")
                row = json.loads(raw)
                end = row["End"]
                if row["Done"]:
                    break
            require(row["Done"] and end["Round"] == 3 and end["Wins"][side] == 2 and
                    end["Wins"][1-side] == 1, "not a completed 2:1")
            print("offline", side, frame + 1, digest.hexdigest(), flush=True)


def verify(out, core, side):
    core.call("reset")
    folder = out / NAME
    digest, original, inputs, optics = sha256(), sha256(), sha256(), sha256()
    cuts, frames, resets, scores = [], [], [], []
    end = None
    with gzip.open(trace(folder, NAME, side), "rb") as stream, source(folder, NAME, side).open("rb") as lens:
        for f, raw in enumerate(stream):
            if f % 120 == 0:
                space(out)
            pair = keys(end, side)
            camera = lens.read(PACK.size)
            observed = (raw, dict(zip(NAMES, unpack(camera), strict=True)))
            row, fingerprint = step(core, pair, observed, digest, f"decider P{side+1} f{f}")
            require(row["Frame"] == f+1, "clock drift")
            frames.append(fingerprint)
            original.update(raw)
            inputs.update((command(pair) + "\n").encode())
            optics.update(camera)
            previous, end = end, row["End"]
            target = 1 - attacker(end["Round"], side)
            if previous and previous["Round"] != end["Round"]:
                resets.append([f, *transition(previous, end)])
                cuts.append((f, save(core, len(cuts), row)))
            elif previous:
                for a, b in zip(previous["Roots"], end["Roots"], strict=True):
                    same(b["Life"], max(0, a["Life"] - a["PendingDamage"]), "damage")
                    same(b["Power"], min(3000, a["Power"] + a["GivenPower"] + a["EarnedPower"]), "power")
                if previous["Wins"] != end["Wins"]:
                    scores.append([f, *end["Wins"]])
                if previous["Finish"] == 0 and end["Finish"] == 1:
                    require(end["Winner"] == 1 - target and end["Roots"][target]["Life"] == 0, "KO")
                    cuts.append((f, save(core, len(cuts), row)))
        require(not lens.read(1), "trailing camera")
    require(len(resets) == 2 and len(cuts) == 5 and row["Done"], "missing transitions")
    same([x[1:] for x in scores],
         [[1-side, side], [1, 1], [2-side, 1+side]], "deciding scores")
    terminal = save(core, 7, row)
    require("Reject" in json.loads(core.call("step 0 0")) and core.call("status") == terminal,
            "post-match mutation")
    suffix = 0
    for slot, (start, checkpoint) in enumerate(cuts):
        end = restore(core, slot, checkpoint)
        for f in range(start + 1, len(frames)):
            if f % 120 == 0:
                space(out)
            raw = core.call(command(keys(end, side)))
            require(sha256(raw).digest() == frames[f], (side, start, f))
            end = json.loads(raw)["End"]
            suffix += 1
        require(core.call("status") == terminal, "decider state drift")
    return dict(frames=len(frames), source=original.hexdigest(), projection=digest.hexdigest(),
                camera=optics.hexdigest(), inputs=inputs.hexdigest(), winner=side+1,
                completeOutput=sha256(b"".join(frames)).hexdigest(), scores=scores, resets=resets,
                cuts=[f for f, _ in cuts], suffix=suffix, terminalRejected=True)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("--capture", action="store_true")
    args = parser.parse_args()
    folder = args.out.resolve()
    if args.capture:
        capture(folder)
    else:
        with Core(folder) as game:
            result = [verify(folder, game, side) for side in (0, 1)]
        (folder / "decider.json").write_text(json.dumps(result, indent=2) + "\n", "ascii", newline="\n")
        for item in result:
            print(item["winner"], item["scores"], item["resets"], item["cuts"], item["suffix"])
