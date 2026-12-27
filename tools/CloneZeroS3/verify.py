"""Differentiate the real BattleCore Step process from previously captured offline S2 evidence."""
from argparse import ArgumentParser
from contextlib import closing
from hashlib import sha256
import json
from pathlib import Path

from scenarios import ROOT, buttons, cases, check_case, command, mirrored, policy, require, same, space, validate
from pipe import Core
from optics import recording
from projection import compare, projection

FROZEN = json.loads((ROOT / "docs/clone-zero-s2/receipt.json").read_bytes())


def canonical(row):
    return json.dumps(row, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii") + b"\n"


def step(core, pair, reference, digest, where):
    # Generate the candidate output first. The only bytes sent into it
    # here are the two independently selected world-space physical masks.
    raw = core.call(command(pair))
    row = json.loads(raw)
    require("Reject" not in row, (where, row.get("Reject")))
    same(row["Input"], list(pair), where + " input")
    line, camera = reference
    native = projection(json.loads(line), True)
    live = projection(row, False)
    native["End"]["Camera"] = camera
    live["End"]["Camera"] = row["End"]["Camera"]
    compare(native, live, where)
    digest.update(canonical(live))
    row["Events"] = live["Events"]
    return row, sha256(raw).digest()


def save(core, slot, expected):
    blob = core.call(f"save {slot}")
    cut = json.loads(blob)
    same(cut["End"], expected["End"], "cut scene")
    same(cut["Frame"], expected["Frame"], "cut frame")
    same(cut["Done"], expected["Done"], "cut terminal")
    require(len(cut["Fingerprint"]) == 64, "missing state fingerprint")
    require(core.call(f"load {slot}") == blob, "in-place restore drift")
    return blob


def restore(core, slot, blob):
    require(core.call(f"load {slot}") == blob, "non-adjacent cut drift")
    return json.loads(blob)["End"]


def match(core, out, side):
    core.call("reset")
    frozen = FROZEN["matches"][side]
    end, facts, checkpoints, hashes = None, {}, [], []
    original, inputs, digest = sha256(), sha256(), sha256()
    with closing(recording(out, "match", side)) as stream:
        for f, line in enumerate(stream):
            if f % 120 == 0:
                space(out)
            pair = policy(f, end, side)
            row, fingerprint = step(core, pair, line, digest, f"match P{side+1} f{f}")
            validate(end, row, side, f, facts)
            end = row["End"]
            hashes.append(fingerprint)
            original.update(line[0])
            inputs.update((command(pair) + "\n").encode("ascii"))
            if f in frozen["cuts"]:
                checkpoints.append((f, save(core, len(checkpoints), row)))
    same(frozen["sha256"], original.hexdigest(), "frozen match")
    same(frozen["inputSha256"], inputs.hexdigest(), "policy inputs")
    same(frozen["events"], facts, "frozen live events")
    same([f for f, _ in checkpoints], frozen["cuts"], "missing match cut")
    require(len(hashes) == frozen["frames"] and row["Done"] and end["Wins"][side] == 2, "terminal")
    require("Reject" in json.loads(core.call("step 0 0")), "accepted past terminal")
    require(core.call("status") == checkpoints[-1][1], "terminal step mutated state")
    suffix = immediate = 0
    for slot, (start, blob) in enumerate(checkpoints):
        end = restore(core, slot, blob)
        for f in range(start + 1, len(hashes)):
            if f % 120 == 0:
                space(out)
            raw = core.call(command(policy(f, end, side)))
            require(sha256(raw).digest() == hashes[f], f"match P{side+1} cut {start} f{f}")
            replay = json.loads(raw)
            end = replay["End"]
            suffix += 1
            if slot == 0:
                save(core, 7, replay)
                immediate += 1
        require(core.call("status") == checkpoints[-1][1], "terminal snapshot drift")
    same([suffix, immediate], [frozen["suffixSteps"], frozen["immediate"]], "match suffix coverage")
    return dict(winner=side + 1, frames=len(hashes), source=original.hexdigest(), inputs=inputs.hexdigest(),
                projection=digest.hexdigest(), completeOutput=sha256(b"".join(hashes)).hexdigest(),
                cuts=[f for f, _ in checkpoints], suffix=suffix, immediate=immediate, events=facts,
                terminalRejected=True)


def opening(core, out, source):
    core.call("reset")
    digest = sha256()
    with closing(recording(out, "intro", 0)) as stream:
        count = 0
        for f, line in enumerate(stream):
            source.update(line[0])
            row, _ = step(core, (0, 0), line, digest, f"intro f{f}")
            require(all(a["Ctrl"] == (f >= 123) for a in row["End"]["Roots"]), "intro control")
            count += 1
    require(count == FROZEN["alternatives"]["opening"] == 130, "opening length")
    return save(core, 0, row), digest.hexdigest()


def arm(core, out, initial, case, side, source):
    name, walk, presses, _, _, attack, expected = case
    restore(core, 0, initial)
    keys = list(buttons(case, side))
    digest, frozen_hash, hashes, seq = sha256(), sha256(), [], []
    checks, previous = [], None
    with closing(recording(out, name, side)) as stream:
        for i, (pair, line) in enumerate(zip(keys, stream, strict=True), -walk):
            source.update(line[0])
            frozen_hash.update(sha256(line[0].rstrip(b"\n")).digest())
            row, fingerprint = step(core, pair, line, digest, f"{name} P{side+1} t{i}")
            hashes.append(fingerprint)
            if i < 0:
                continue
            seq.append(row)
            status = [(r["State"], r["Life"], r["Ctrl"], r["HitPause"], r["PendingDamage"])
                      for r in row["End"]["Roots"]]
            if status != previous or i in presses:
                checks.append(sha256(save(core, 7, row)).digest())
            previous = status
            if i == max(presses):
                checkpoint = save(core, 1, row)
    frozen = FROZEN["alternatives"]["byCase"][name]
    same(frozen_hash.hexdigest(), frozen["framesHash"][side], "frozen arm")
    outcome = check_case(name, seq, attack, expected, side)
    same(outcome, frozen["hpAndPower"], "arm outcome")
    terminal = core.call("status")
    restore(core, 1, checkpoint)
    start = walk + max(presses) + 1
    for i in range(start, len(keys)):
        actual = core.call(command(keys[i]))
        require(sha256(actual).digest() == hashes[i], (name, side, "suffix", i))
    require(core.call("status") == terminal, (name, side, "cut state drift"))
    same([len(keys), len(keys) - start], [frozen["framesPerSide"], frozen["suffixPerSide"]], name)
    return dict(frames=len(keys), suffix=len(keys) - start, immediate=len(checks), hpAndPower=outcome,
                projection=digest.hexdigest(), completeOutput=sha256(b"".join(hashes)).hexdigest(),
                cuts=sha256(b"".join(checks)).hexdigest())


def refuse(core, initial):
    denied = []
    for seat in [0, 1]:
        for keys, target, line in (([2, 10, 136], 1000, 653), ([8]*28 + [0, 264], 800, 708), ([144], 700, 755)):
            restore(core, 0, initial)
            for key in keys[:-1]:
                require("Reject" not in json.loads(core.call(command(mirrored((key, 0), seat)))), "prefix")
            before = core.call("status")
            rejected = json.loads(core.call(command(mirrored((keys[-1], 0), seat))))
            same(rejected, dict(Reject="command", Seat=seat, State=target, Line=line,
                                Frame=json.loads(before)["Frame"]), "wrong denial")
            require(core.call("status") == before, "command rejection advanced the world")
            for _ in range(18):
                end = json.loads(core.call("step 0 0"))["End"]
                require(end["Roots"][seat]["State"] < 200 and
                        all(h["Helper"] in (8000, 20000) for h in end["Helpers"]), "leaked command")
            denied.append([seat, target, line])
    same(denied, FROZEN["alternatives"]["denied"], "denial coverage")
    restore(core, 0, initial)
    for cmd in ("step 64 0", "step 0 512", "step -1 0", "load 6", "save 8", "step 0", "state 205"):
        require("Reject" in json.loads(core.call(cmd)) and core.call("status") == initial, "bad packet " + cmd)
    return denied


def verify(out):
    space(out)
    with Core(out) as core:
        matches = []
        for side in range(2):
            matches.append(match(core, out, side))
            print("match", side, matches[-1]["projection"], flush=True)
        source = sha256()
        initial, intro = opening(core, out, source)
        by_case = {}
        for case in cases():
            space(out)
            by_case[case[0]] = [arm(core, out, initial, case, side, source) for side in range(2)]
            print(case[0], by_case[case[0]][0]["hpAndPower"], flush=True)
        frozen = FROZEN["alternatives"]
        same(source.hexdigest(), frozen["ordinarySha256"], "frozen arms")
        same(list(by_case), list(frozen["byCase"]), "arm selection")
        arms = [x for pair in by_case.values() for x in pair]
        counts = {k: sum(x[k] for x in arms) for k in ("frames", "suffix", "immediate")}
        same(counts, dict(frames=frozen["steps"], suffix=frozen["suffix"], immediate=frozen["cuts"]), "totals")
        denied = refuse(core, initial)
    return dict(matches=matches, opening=130, openingProjection=intro, source=source.hexdigest(),
                alternatives=counts, byCase=by_case, denied=denied, badPackets=7)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    out = parser.parse_args().out.resolve()
    result = verify(out)
    (out / "verification.json").write_text(json.dumps(result, indent=2) + "\n", "ascii", newline="\n")
    print(result["alternatives"], result["denied"])
