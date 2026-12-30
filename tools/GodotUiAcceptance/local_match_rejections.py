"""Use only the generated two-round fixture from local_match_replay.py."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import struct
import subprocess
import sys

from local_match_replay import ROOT, keys


def cases(data):
    assert sha256(data[:-32]).digest() == data[-32:]
    body = data[:-32]
    offset = 20
    for _ in range(3):
        offset += body[offset] + 1
    config = offset
    seed = config + 64
    start = seed + 9
    assert body[start - 1] == 2
    first_input = start + 5 + 8 * body[start]
    second = first_input + 40 * struct.unpack_from("<i", body, start + 1)[0]
    count = struct.unpack_from("<i", body, second + 1)[0]
    assert second + 5 + 8 * body[second] + count * 40 == len(body)

    def edit(pos, val):
        return body[:pos] + bytes([val]) + body[pos + 1:]

    def seal(content):
        return content + sha256(content).digest()

    # Recompute the transport checksum for structural and semantic test cases
    # so they exercise the inner validation independently of checksum errors.
    yield "checksum", data[:-1] + bytes([data[-1] ^ 1])
    yield "schema", seal(edit(4, 0))
    yield "stateVersion", seal(edit(16, 29))
    yield "unavailableFighter", seal(edit(21, ord("X")))
    yield "fighterConfig", seal(edit(config, ord("A") if body[config] != ord("A") else ord("B")))
    yield "seed", seal(edit(seed, body[seed] ^ 1))
    yield "time", seal(edit(seed + 6, 3))
    yield "inputMask", seal(edit(first_input + 5, 128))
    yield "opening", seal(edit(start + 5 + 6, body[start + 5 + 6] ^ 1))
    yield "liveInput", seal(edit(first_input + 4, body[first_input + 4] ^ 1))
    yield "lastWitness", seal(edit(len(body) - 1, body[-1] ^ 1))
    yield "missingRound", seal(edit(start - 1, 1)[:second])
    yield "earlyStop", seal(body[:second + 1] + struct.pack("<i", count - 1) + body[second + 5:-40])
    yield "afterFinal", seal(body[:second + 1] + struct.pack("<i", count + 1) + body[second + 5:]
                             + struct.pack("<iHH32s", body[second] + count, 0, 0, bytes(32)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--fixture", type=Path, required=True, help="local_match_replay.py output directory")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if sys.platform not in ("linux", "win32"):
        parser.error("Requires an isolated Linux or Windows user profile.")
    folder = args.out.resolve()
    folder.mkdir(parents=True)
    sample, = (args.fixture / "duel").rglob("match_replays/*.nkmr")
    data = sample.read_bytes()
    app = "APPDATA/Godot" if sys.platform == "win32" else "XDG_DATA_HOME/godot"
    archive = folder / app / "app_userdata/NewKOF/match_replays"
    archive.mkdir(parents=True)
    probes = list(cases(data))
    entries = {}
    strokes = [(12, "Enter"), (40, "F11")]
    for i, (name, content) in enumerate([*probes, ("cancel", data)]):
        path = archive / f"{name}.nkmr"
        entries[path] = content
        path.write_bytes(content)
        stamp = 1700000000 - i * 10
        os.utime(path, (stamp, stamp))
        t = 90 + 60 * i
        if i > 0:
            strokes.append((t - 22, "Down"))
        strokes.append((t - 1, "Enter"))
    strokes.append((t + 2, "Escape"))
    env = dict(os.environ, **{key: str(folder / key) for key in
               ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA")})
    cmd = [str(args.godot.resolve()), "--path", str(ROOT), "--headless", "--fixed-fps", "60",
           "--log-file", str(folder / "engine.log"), "--", "--no-preload", "--ui-flow-audit",
           "--local-match-audit", f"--ui-quit-frame={t + 40}", *keys(strokes)]
    with (folder / "console.log").open("wb") as output:
        subprocess.run(cmd, cwd=ROOT, env=env, stdout=output, stderr=subprocess.STDOUT, timeout=360, check=True)
    log = (folder / "engine.log").read_text(encoding="utf-8-sig")
    assert not any(k in log for k in ("[LocalMatchStep]", "ERROR:", "Exception:"))
    flow = {s["render"]: s for s in (json.loads(line[12:]) for line in log.splitlines()
                                      if line.startswith("[FlowAudit] "))}
    assert flow[60]["matchFiles"] == len(entries)
    for i, (name, _) in enumerate(probes):
        state = flow[120 + 60 * i]
        assert state["screen"] == "MatchReplays" and state["matchError"] and not state["battle"], (name, state)
        assert state["matchIndex"] == i
    assert flow[t]["matchChecking"] and not flow[t + 30]["matchError"]
    assert flow[t + 30]["screen"] == "MatchReplays" and not flow[t + 30]["battle"]
    assert {f: f.read_bytes() for f in archive.iterdir()} == entries
    print(f"Rejected {len(probes)} incompatible matches. Cancelled one preflight. No files changed.")


if __name__ == "__main__":
    main()
