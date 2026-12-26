"""Replay original single-root probes, using the pinned scheduling audit from local Git."""
import argparse
import csv
import gzip
import hashlib
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
DOC = ROOT / "docs/r19-global-literal-dispatch"
AUDIT = "fd902324d49f0dffdced7578800fca804f4efe2c"
PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
CASES = ("first", "reverse", "fallback", "miss", "override", "hp", "hp-ignore", "pause", "super")


def require(condition, label):
    if not condition:
        raise ValueError(label)


def source(out):
    # Reuse only observation code and the original peer, AIR, stage and HUD.
    with zipfile.ZipFile(io.BytesIO(subprocess.check_output(
            ["git", "archive", "--format=zip", AUDIT, "tools/R19E/root_schedule",
             "docs/r19-root-scheduling/evidence/order.csv"], cwd=ROOT))) as z:
        z.extractall(out)
    tools = out / "tools/R19E/root_schedule"
    probe = tools / "root_probe.go"
    go = probe.read_text("utf-8")
    # Only change who is observed. Leave input side numbers and actor IDs physical.
    for old, new, n in [
            ("var auditTick =", 'var watched = map[string]int{"2": 1}[os.Getenv("ROOT_SIDE")]\nvar auditTick =', 1),
            ("pn == 0", "pn == watched", 2),
            ("c.playerNo == 0 && c.helperIndex", "c.playerNo == watched && c.helperIndex", 1),
            ("sys.chars[0][0]", "sys.chars[watched][0]", 2),
            ("sys.chars[1][0]", "sys.chars[1-watched][0]", 1)]:
        require(go.count(old) == n, old)
        go = go.replace(old, new)
    probe.write_text(go, encoding="utf-8", newline="\n")
    return tools


def fixture(case):
    st, cmd = [(HERE / name).read_text("ascii") for name in ("root.cns", "root.cmd")]
    if case == "reverse":
        st = st.replace("value = 17", "value = TEMP").replace("value = 18", "value = 17").replace("TEMP", "18")
    if case in ("fallback", "miss"):
        st = st.replace("Var(20) = 41", "Var(20) = 40", 1 if case == "fallback" else 2)
    if case == "override":
        cmd = cmd.replace("42 && 0", "42 && 1")
    if case in ("hp-ignore", "pause", "super"):
        st = st.replace("ignorehitpause = 0", "ignorehitpause = 1")
    return st, cmd


def put(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(text.encode("ascii"))


def run(engine, folder, case, side):
    fx = engine.parents[1] / "tools/R19E/root_schedule/fixture"
    def read(name):
        return (fx / name).read_text("ascii")
    folder.mkdir(parents=True)
    peer = engine / "chars/control"
    for name in ("peer.cmd", "peer.cns", "peer.def", "contact.air"):
        put(peer / name, read(name))
    for name in ("blank.def", "round.def"):
        put(engine / "data" / name, read(name))
    put(peer / "root.def", read("clock.def").replace("clock.", "root.").replace("Clock", "Dispatch"))
    st, cmd = fixture(case)
    put(peer / "root.cns", st)
    put(peer / "root.cmd", cmd)
    put(folder / "probe.ini", read("probe.ini"))
    gap = 32 if case.startswith("hp") else 110
    put(engine / "stages/probe.def", read("empty.def.in").format(right=gap - 60))
    keys = [dict(Side=side, From=8, To=8, Keys="x")]
    if case in ("pause", "super"):
        keys.append(dict(Side=3-side, From=8, To=8, Keys="b" if case == "pause" else "c"))
    plan = dict(Aliases={"root.cns": "ST", "root.cmd": "CMD"}, Seed=191702, Stop=18, Round=1, Keys=keys)
    put(folder / "plan.json", json.dumps(plan))
    pair = ["control/root.def", "control/peer.def"][::1 if side == 1 else -1]
    trace = folder / "trace.gz"
    env = dict(os.environ, ROOT_PLAN=str(folder / "plan.json"), ROOT_TRACE=str(trace),
               ROOT_SIDE=str(side), SDL_AUDIODRIVER="dummy", PATH=str(engine / "lib") + os.pathsep + os.environ["PATH"])
    command = [engine / "Ikemen_Root.exe", "-p1", pair[0], "-p1.color", "1", "-p2", pair[1],
               "-p2.color", "1", "-fight", "data/round.def", "-config", folder / "probe.ini",
               "-s", "stages/probe.def", "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"]
    with (folder / "console.log").open("wb") as log:
        subprocess.run(command, cwd=engine, env=env, stdout=log, stderr=subprocess.STDOUT,
                       timeout=300, check=True, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    print(case, side, flush=True)


def collect(folder, case, side):
    with gzip.open(folder / "trace.gz") as stream:
        meta = json.loads(next(stream))
        require(meta["controller"] >= 0 and meta["ver"] == [1, 0], "controller/version")
        for line in stream:
            pre, post = json.loads(line), json.loads(next(stream))
            require(pre["begin"] == post["end"], "unpaired")
            t = pre["t"]
            if t < 8:
                continue
            b = pre["events"][0]
            a = pre["events"][-1]
            require(b[0] == "B" and a[0] == "A" and a[6] == side-1 and a[8] and a[1][11] > 0, "root")
            before, end = a[1], post["p1"]
            ev = post["events"]
            path = []
            for e in ev:
                if e[0] == "P":
                    path.append(f"{e[1]}({e[2]}/{e[3]}/{int(e[4])}/{int(e[6])})")
                elif e[0] == "S":
                    path.append(f"S{e[6]}")
                elif e[0] == "I":
                    path.append(f"I{e[1]}")
                elif e[0] == "G" and e[2].startswith(("ST@", "CMD@")):
                    path.append(e[2] + "=" + e[3])
                elif e[0] == "V" and e[6] == "v" and e[7] >= 20 and e[5] != "read":
                    path.append(f"v{e[7]}={e[8]}")
            yield dict(case=case, seat=side, t=t, pause=b[2], super=b[3], frozen=int(before[3]),
                       hp=before[4], start=before[0], time=before[1], path="|".join(path),
                       end=end[0], endTime=end[1], pending=int(end[16]),
                       **{f"v{i}": post["vars"][0].get(str(i), "") for i in (10,11,20,21,22,23,24,25,27)})


def check(rows):
    by = {(r["case"], r["seat"], r["t"]): r for r in rows}
    require(len(rows) == len(by) == 2 * 11 * len(CASES), "incomplete suite")
    for case in CASES:
        def at(t):
            a, b = (by[case, side, t] for side in (1, 2))
            require(dict(a, seat=2) == b, f"{case}: mirror t{t}")
            return a
        for t in range(8, 19):
            at(t)
        require(at(8)["end"] == 410 and at(8)["endTime"] == 1, "launch")
        if case in ("pause", "super"):
            for t in range(9, 16):
                r = at(t)
                require(r[case] == 16-t and r["frozen"] and r["endTime"] == 1 and
                        r["v10"] == r["v11"] == 9 and not r["v20"] and
                        r["path"] == "-4(410/1/0/0)|-10(410/1/0/0)", case)
        if case.startswith("hp"):
            for t in range(9, 15):
                r = at(t)
                require(r["hp"] == 15-t and not r["frozen"] and r["v10"] == t+1 and
                        r["v11"] == 9 and r["v20"] == 41 and not r["v21"] and not r["v23"], case)
                if case == "hp":
                    require(r["endTime"] == 1 and "ST@27=hitpause|ST@34=hitpause" in r["path"], case)
                else:
                    require(r["end"] == 17 and r["pending"] and not r["endTime"] and
                            ("S17" if t == 9 else "ST@27=repeat") in r["path"] and "I17" not in r["path"], case)
        tick = 15 if case.startswith("hp") else 16 if case in ("pause", "super") else 9
        r = at(tick)
        p = r["path"]
        if case == "miss":
            require("ST@27=no|ST@34=no|ST@41=yes|v20=99" in p and r["v27"] == 1 and r["end"] == 410, case)
            continue
        win = 18 if case in ("reverse", "fallback") else 17
        final = 19 if case == "override" else win
        if case != "hp-ignore":
            prefix = "ST@27=no|ST@34=yes" if case == "fallback" else "ST@27=yes"
            require(f"v20=41|{prefix}|S{win}|-1({win}/0/1/1)|CMD@7=yes|v21=42" in p, case)
        else:
            require("ST@41=yes|v20=99|-1(17/0/1/1)|CMD@7=yes|v21=100" in p, case)
        if case == "override":
            require("CMD@13=yes|S19|I19" in p and "I17" not in p and not r["v22"], case)
        else:
            require(r["v22"] == 1, case)
        require(f"I{final}|{final}({final}/0/1/0)" in p and r["endTime"] == 1 and
                not r["pending"] and not r["v27"] and r["end"] == final, case)
        for i in range(17, 20):
            key = f"v{i+6}"
            require(r[key] == at(18)[key] == (r["v21"] if i == final else ""), case)


def sites(order):
    names = dict(Terry98="T", CloneZero2000="Z", KyoOrochiType="K", Rugal2002="R", Krizalid="D")
    with order.open(encoding="utf-8") as f:
        native = {(r["case"], r["ordinal"]): r for r in csv.DictReader(f)
                  if r["state"] == "-2" and r["case"] != "F" and r["type"] == "changestate"}
    with (DOC.parent / "r19-global-literal-changestate/sites.csv").open(encoding="utf-8") as f:
        for s in csv.DictReader(f):
            key = names[s["caseId"]], s["order"]
            r = native.pop(key)
            require(r["site"].endswith("@" + s["line"]) and r["target"] == s["target"] and
                    r["all"] == s["allCount"] and int(r["groups"]) == len(s["groupSizes"].split("|"))
                    and s["ignoreHitPause"].endswith(r["ihp"]) and r["selected"] == "0", key)
            reason = {"missing": "missing", "ambiguous": "duplicate"}.get(s["resolution"])
            if not reason:
                reason = {"T": "turns" if int(key[1]) < 20 else "opponent-animation",
                          "K": "death" if key[1] == "24" else "turns",
                          "R": "hurt-palette-hitcount"}[key[0]]
            yield dict(caseId=s["caseId"], order=key[1], site=r["site"], target=r["target"],
                       status=s["resolution"], passed=r["passed"], selected=r["selected"],
                       prerequisite=reason, before=s["dispatch"], after="blocked")
    require(not native, "native source drift")


def report(out):
    rows = [r for c in CASES for i in (1, 2) for r in collect(out / (c+str(i)), c, i)]
    check(rows)
    edges = list(sites(out / "docs/r19-root-scheduling/evidence/order.csv"))
    require(len(edges) == 13, "sites")
    for name, data in [("frames", rows), ("sites", edges)]:
        buf = io.StringIO()
        writer = csv.DictWriter(buf, list(data[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(data)
        dest = out / f"{name}.csv"
        dest.write_text(buf.getvalue(), encoding="ascii", newline="\n")
        require(dest.read_text("ascii") == (DOC / dest.name).read_text("ascii"), name + " drift")
    print("18 native trials, 198 frame rows, 13 blocked sites")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, required=True)
    parser.add_argument("--libs", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    out = args.out.resolve()
    require((ROOT / "build").resolve() in out.parents, "use a new build subdirectory")
    out.mkdir(parents=True, exist_ok=False)
    tools = source(out)
    engine = out / "build/probe"
    subprocess.run([sys.executable, "-B", tools / "instrument.py", "--repo", args.repo.resolve(),
                    "--libs", args.libs.resolve(), "--engine", engine], check=True)
    proof = json.loads((engine / "fingerprint.json").read_text("ascii"))
    require(proof["pin"] == PIN and
            proof["binary"] == hashlib.sha256((engine / "Ikemen_Root.exe").read_bytes()).hexdigest(), "pin")
    for case in CASES:
        for side in (1, 2):
            run(engine, out / (case+str(side)), case, side)
    report(out)


if __name__ == "__main__":
    main()
