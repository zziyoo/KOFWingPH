"""Paired wall controls using the unchanged D12 binary and original input edges."""
import argparse
import json
import os
from pathlib import Path
import shutil

import command_birth_probe as birth
import command_impact_native as impact
import command_shot_projection as shot
from command_branch_random import DOC
from reversal_trace import select
from native import PIN, ROOT, require


def stage(sample, side):
    # Keep the 50-unit gap. Lock the camera and put the receiving root on
    # its physical side's screen bound. Never write a position during play.
    left, right = (95, 145) if side == 1 else (-145, -95)
    return (sample.fixed_text("empty.def.in").format(right=right)
            .replace("p1startx = -60", f"p1startx = {left}")
            .replace("boundleft = -160", "boundleft = 0")
            .replace("boundright = 160", "boundright = 0"))


def capture(sample, base, dest):
    src = base / "build/probe"
    for side in (1, 2):
        out = dest / f"p{side}"
        engine = out / "build/probe"
        engine.mkdir(parents=True)
        for folder in ("chars", "data", "font", "external", "lib"):
            shutil.copytree(src / folder, engine / folder, copy_function=os.link)
        (engine / "stages").mkdir()
        (engine / "save").mkdir()
        os.link(src / sample.BINARY, engine / sample.BINARY)

        class Wall:
            def __getattr__(self, key):
                return getattr(sample, key)

            def fixed_text(self, name):
                if name == "empty.def.in":
                    return stage(sample, side)
                return sample.fixed_text(name)

        sources = json.loads((base / "sources.json").read_bytes())
        for case in ("near", "nearGuard"):
            spec = impact.capture.plan(case, side)
            spec["stop"] = 36
            birth.probe.run(out, Wall(), sources, case, side, **spec, timeout=300)


def audit(sample, base, dest, case, side):
    out = dest / f"p{side}"
    engine = out / "build/probe"
    folder = out / f"{case}{side}"
    reference = base / folder.name
    need = stage(sample, side).encode("ascii")
    require((engine / "stages/gap50.def").read_bytes() == need and
            sample.sha(engine / sample.BINARY) == sample.sha(base / "build/probe" / sample.BINARY) and
            (folder / "probe.ini").read_bytes() == (reference / "probe.ini").read_bytes() and
            json.loads((folder / "plan.json").read_bytes()) ==
            dict(json.loads((reference / "plan.json").read_bytes()), Stop=36), "changed duel or instrument")
    old = sample.frames(reference / "trace.gz")
    positions = []
    rows = {}
    x, v = 95., 5.5 / .7
    sign = 1 if side == 1 else -1
    for i, (meta, row) in enumerate(sample.frames(folder / "trace.gz")):
        before, prior = next(old)
        t = i-385
        if not i:
            body, = [e[4] for e in meta["loads"] if e[:3] == ["def","ST",1100]]
            require(meta["seed"] == 191702 and meta["pal"] == 12 and
                    sorted(meta["loads"], key=shot.encode) == sorted(before["loads"], key=shot.encode),
                    "loaded definitions")
        require(row["begin"] == row["end"] == i and row["t"] == max(-1, t) and
                row["input"] == prior["input"] and row["round"] == 1, "timeline")
        def comparable(r):
            return [e for e in r["pre"] + r["events"] if e[0] in
                    ("action", "impact", "settle", "meter", "born", "endSeed", "soundCall", "soundMuted") or
                    e[0] == "dep" and e[4] == "rng" or e[0] == "V" and e[1] == 12000]
        require(comparable(row) == comparable(prior), f"order, RNG, helper or payment at frame {i}")
        if t >= 22 and v:
            x -= v
            v *= .7
            if v < 1:
                v = 0.
        for role, pos in (("p1", sign*x), ("p2", sign*145)):
            a, b = row[role], prior[role]
            require(a[:13]+a[14:] == b[:13]+b[14:] and abs(a[13]-pos) < .00002,
                    f"unexpected wall response at {i} for {role}")
        if t < 0:
            continue
        positions.append([t,row["p1"][13],row["p2"][13]])
        rows[t] = row
    require(i == 421, "short wall sample")
    projected = impact.project(rows, case, side)
    for step in projected:
        if step["shot"]:
            require(abs(step["shot"]["x"] - 64) < .00002, "unproved world-to-facing rounding")
            step["shot"]["x"] = 64
    require(projected == json.loads((base / "projection" / f"{case}{side}.json").read_bytes()),
            "launch or receipt drift")
    launch = rows[35]["events"]
    born, = select(launch, "shotBorn")
    # D11 checks the exact x + 60 in Python. Native float32 serialization
    # of the large translated value differs by less than 2e-5 world units.
    expected = born[5][0] + 60*sign
    require(abs(born[15][0]-expected) < .00002 and len(select(launch,"overlap")) == 1,
            "projectile position or initial contact")
    for box in select(launch,"boxes"):
        shot.verify_boxes(box)
    normalized = list(born)
    normalized[15] = [expected, *born[15][1:]]
    shot.verify_transaction([normalized if e is born else e for e in launch], body, "r" if side == 1 else "p2", side)
    return dict(case=case,seat=side,frames=i+1,geometry=shot.sha256(need).hexdigest(),
                distances=shot.digest(positions),atLaunch=positions[-2][1:],projection=shot.digest(projected))


def main(args):
    base, dest = args.capture.resolve(), args.dest.resolve()
    require(ROOT / "build" in dest.parents, "use a private build subdirectory")
    sample, _ = birth.modules(base)
    engine = base / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"], "engine")
    if args.run:
        dest.mkdir(parents=True)
        capture(sample, base, dest)
    ledger = [audit(sample, base, dest, case, side)
              for case in ("near", "nearGuard") for side in (1, 2)]
    text = json.dumps(ledger, indent=2) + "\n"
    if args.check:
        require(text == (DOC / "edge.json").read_text("ascii"), "wall evidence changed")
    (dest / "edge.json").write_text(text, encoding="ascii", newline="\n")
    print("Four wall controls verified from opening through settlement.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--dest", type=Path, required=True)
    parser.add_argument("--run", action="store_true")
    parser.add_argument("--check", action="store_true")
    main(parser.parse_args())
