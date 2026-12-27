"""Offline only. Capture the S2 unmodified combat path and recheck the frozen byte digests."""
from argparse import ArgumentParser
import gzip
from hashlib import sha256
import json
from pathlib import Path
from scenarios import ROOT, buttons, cases, command, policy, require, space, trace
from duel import Duel


def capture(s2, output):
    space(output.parent)
    frozen = json.loads((ROOT / "docs/clone-zero-s2/receipt.json").read_bytes())
    info = json.loads((s2 / "private.json").read_bytes())
    for key in ("archive", "definition", "orders"):
        require(info[key] == frozen["build"][key], key)
    for key in ("overlay", "engine", "candidate", "hidden"):
        require(info["native"][key] == frozen["build"]["native"][key], key)
    output.mkdir(exist_ok=False)
    for side in range(2):
        expected = frozen["matches"][side]
        digest, inputs, end = sha256(), sha256(), None
        with Duel(s2, True) as native, gzip.open(trace(output, "match", side), "xb", compresslevel=2) as file:
            for frame in range(expected["frames"]):
                if frame % 100 == 0:
                    space(output)
                cmd = command(policy(frame, end, side))
                line = native.call(cmd) + b"\n"
                inputs.update((cmd + "\n").encode("ascii"))
                digest.update(line)
                file.write(line)
                data = json.loads(line)
                end = data["End"]
                require(data["Done"] == (frame == expected["frames"] - 1), frame)
        require(inputs.hexdigest() == expected["inputSha256"], "input drift")
        require(digest.hexdigest() == expected["sha256"], "match drift")
        print("match", side, expected["frames"], digest.hexdigest(), flush=True)
    expected = frozen["alternatives"]
    digest = sha256()
    with Duel(s2, True) as native:
        with gzip.open(trace(output, "intro", 0), "xb", compresslevel=2) as file:
            for _ in range(130):
                line = native.call("step 0 0") + b"\n"
                digest.update(line)
                file.write(line)
        native.call("save 0")
        for case in cases():
            tag = case[0]
            for side in range(2):
                space(output)
                native.call("load 0")
                arm = sha256()
                with gzip.open(trace(output, tag, side), "xb", compresslevel=2) as file:
                    for pair in buttons(case, side):
                        raw = native.call(command(pair))
                        arm.update(sha256(raw).digest())
                        digest.update(raw + b"\n")
                        file.write(raw + b"\n")
                require(arm.hexdigest() == expected["byCase"][tag]["framesHash"][side], (tag, side))
    require(digest.hexdigest() == expected["ordinarySha256"], "case drift")
    print("cases", len(expected["byCase"]), expected["steps"], digest.hexdigest())


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("s2", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    capture(args.s2.resolve(), args.output.resolve())
