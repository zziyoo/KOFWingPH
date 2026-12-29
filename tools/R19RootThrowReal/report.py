"""Summarise verified Core replays without exporting a playable image or private checkpoint."""
import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs/r19-root-throw-real"
NATIVE = ROOT / "docs/r19-root-throw-contracts/native"


def load(path):
    return json.loads(path.read_bytes())


def check(ok, message):
    if not ok:
        raise ValueError(message)


def timeline(folder, run, image_hash):
    # Project actual BattleCheckpoint and BattleEvent rows, never the native oracle.
    attempts, cycles = [], []
    prior = None
    with (folder / (run["name"] + ".jsonl")).open(encoding="utf-8") as records:
        for t, line in enumerate(records):
            row = json.loads(line)
            state = row["State"]
            live = state["RootThrow"]
            body = live["Execution"]
            check(state["Frame"] == t+1 and live["Ledger"]["Contract"]["ProgramId"].lower() == image_hash,
                  "unlinked checkpoint")
            for event in row["Events"]:
                if event["Type"] == 9:  # ThrowAttempt in the ordinary solver
                    x = [f["State"]["PositionX"] for f in state["Fighters"]]
                    attempts.append([t, event["SourceFighterId"], (x[1]-x[0])/65536])
                elif event["Type"] == 10:
                    grab = body["Grab"]
                    check(body["Pending"] and grab["Frame"] == t, "unsettled HitDef")
                    cycles.append(dict(issuer=grab["Issuer"], frame=t, pause=[], standing=None))
                elif event["Type"] == 20:
                    p = body["Payment"]
                    check("payment" not in cycles[-1] and p["Frame"] == t and
                          p["Damage"] == event["Amount"], "duplicate or wrong payment")
                    cycles[-1]["payment"] = [t, p["Before"], p["Request"], p["Defense"], p["Damage"]]
                elif event["Type"] == 21:
                    cycles[-1]["release"] = [t, body["StateNumber"]]
            if body:
                cycle = cycles[-1]
                if body["BoundTo"] is not None:
                    cycle["bind"] = [t, body["IssuerX"]/65536, body["X"]]
                if body["NextPause"] and not body["Pause"]:
                    cycle["pause"].append(t)
                if body["Time"] == 1 and not body["Pause"]:
                    if body["StateNumber"] == 1406:
                        cycle["transfer"] = [t, body["LibrarySeat"]]
                    elif body["StateNumber"] == 5100:
                        cycle["self"] = [t, body["LibrarySeat"], body["X"]]
            elif prior:
                cycles[-1]["standing"] = t
            prior = body
    check(t+1 == run["ticks"] and [c["frame"] for c in cycles] == run["hits"], "missing grabs")
    for c in cycles:
        check(c["issuer"] == c["transfer"][1] == 1-c["self"][1] and c["bind"][0] == c["frame"]+1
              and (c["standing"] is None) == (c["release"][1] == 5150), "wrong library, bind or exit")
    return dict(attempts=attempts, cycles=cycles)


def report(image, sessions):
    compiler = load(OUT / "compiler.json")
    check(sha256(image.read_bytes()).hexdigest() == compiler["imageSha256"], "wrong image")
    plan = load(image)
    archive = load(NATIVE / "receipt.json")
    check(archive["archive"] == plan["Source"]["ArchiveSha256"], "wrong reference")
    runs = load(sessions)
    check(len(runs["sessions"]) == len(archive["cases"]) == 38 and
          {s["name"] for s in runs["sessions"]} == set(archive["cases"]), "incomplete run")

    # Count sites, not whole StateDefs or per-frame executions. Keep neutral
    # animation references apart from those bound by the restricted executor.
    neutral = {0, 10, 11, 12, 20}
    operands, signals, references = [], [], []
    for state in compiler["inventory"]:
        for ordinal, _, _, category in state["controllers"]:
            site = [state["state"], ordinal]
            if category == "signal":
                signals.append(site)
            if category == "operand":
                (references if state["state"] in neutral else operands).append(site)
    check(sorted(signals) == sorted([s["State"], s["Ordinal"]] for s in plan["Events"]), "cue origins")
    check(len(operands) + len(references) == compiler["totals"]["operand"], "site counts")
    totals, bands = Counter(), Counter()
    for run in runs["sessions"]:
        key = run["name"]
        source = run["source"]
        old = archive["cases"][key]
        check(run["ticks"] + run["nativeAfterKo"] == old["inputs"]["frames"], key)
        check(run["hits"] == old["acquire"] and run["damage"] == old["paid"], key)
        check(all(source[k] == len(run["hits"]) for k in ("binds", "payments", "transfers", "returns"))
              and len(run["hits"]) == len(run["releases"]), key)
        run.update(timeline(sessions.parent, run, compiler["imageSha256"]))
        totals.update(source)
        totals.update({k: run[k] for k in ("ticks", "body", "nativeAfterKo")})
        for line in (NATIVE / (key + ".jsonl")).read_bytes().splitlines():
            row = json.loads(line)
            if row[1] == "paid":
                before = row[10] + row[28][2]
                band = next(b for b in plan["Payment"]["Defense"] if before >= b["MinLife"])
                bands[band["MinLife"]] += 1
    check(totals["ticks"] == runs["count"] == 24068 and totals["body"] == runs["compared"], "tick total")
    check(sum(bands.values()) == totals["payments"] == 58, "debit total")
    return dict(hidden=True, imageSha256=compiler["imageSha256"], runtimeComplete=False,
                wholeCharactersLinked=0, closedDuelRoutes=1, rosterEntries=0,
                generatedOperandSites=len(operands)+len(references),
                linkedOperandSites=len(operands), linkedOrigins=operands,
                neutralReferencesOnly=references, numericSignalsOnly=signals,
                observedPaymentsByMinimumLife={str(n): bands[n] for n in
                    (b["MinLife"] for b in plan["Payment"]["Defense"])},
                totals=dict(totals), sessions=runs["sessions"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("image", type=Path)
    parser.add_argument("sessions", type=Path)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    result = report(args.image, args.sessions)
    target = OUT / "replay.json"
    if args.write:
        target.write_bytes((json.dumps(result, indent=2) + "\n").encode())
    check(load(target) == result, "changed replay receipts")
    print(result["totals"])
