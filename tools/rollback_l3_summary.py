"""Validate one default Terry pair against L2 and summarize actual pooled samples."""
import csv
import hashlib
import json
import math
from pathlib import Path
import sys

# L2: two rounds in one match, default forms/arena, per-frame inputs, hashes and event IDs.
L2 = "c8406b04cdf7e3ef6d2efd5ff81b4726dc34728164ca7be5a01844b6f9bbd5f3"
TICK = 1000 / 60


def require(check, message):
    if not check:
        raise ValueError(message)


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        yield from csv.DictReader(f)


def stats(values, budget=False):
    series = sorted(float(x) for x in values if x not in (None, ""))
    if not series:
        return {"n": 0}
    require(all(math.isfinite(x) for x in series), "Non-finite sample")
    result = {"n": len(series), "mean": round(sum(series) / len(series), 4)}
    for p in (50, 95, 99, 100):
        result["max" if p == 100 else f"p{p}"] = series[math.ceil(len(series) * p / 100) - 1]
    if budget:
        result["over"] = sum(x > TICK for x in series)
    return result


def check_frames(raw, matches, reference=L2):
    header, *body = raw.decode("utf-8-sig").splitlines()
    require(len(body) == 2300 * matches, "Incomplete reference run")
    for i in range(matches):
        normalized = [header]
        for j, line in enumerate(body[2300*i:2300*(i+1)]):
            num, suffix = line.split(",", 1)
            require(int(num) == 2*i + 1 + j//1150, "Unexpected round")
            normalized.append(f"{int(num)-2*i},{suffix}")
        data = ("\r\n".join(normalized) + "\r\n").encode("utf-8")
        require(hashlib.sha256(data).hexdigest() == reference, f"Reference {reference} differs at match {i+1}")


def summarize(folder):
    raw = (folder / "p1/frames.csv").read_bytes()
    require(raw == (folder / "p2/frames.csv").read_bytes(), "Seat CSVs differ")
    reports, updates, feedback, batches = [], [], [], []
    for seat in (1, 2):
        base = folder / f"p{seat}"
        r = json.loads((base / "report.json").read_text(encoding="utf-8-sig"))
        reports.append(r)
        check_frames(raw, r["matches"])
        n = r["matches"] * 2300
        require(r["Seat"] == seat-1 and r["confirmed"] == n == r["profile"]["hashMs"]["count"]
                and r["events"] == 114 * r["matches"] and r["transport"] == "Redundant"
                and sum(x["verified"] for x in r["rounds"]) == n, "Incomplete confirmation")
        require(r["profile"]["witnessMs"]["count"] == n * int(r["witness"]), "Witness count")
        samples = list(rows(base / "batches.csv"))
        require(len(samples) == sum(x["RollbackCount"] for x in r["rounds"]), "Batch count")
        batches.extend(samples)
        if not r.get("trace"):
            continue
        require(not r["debugBuild"], "Expected an exported release")
        ticks = list(rows(base / "ticks.csv"))
        edges = list(rows(base / "feedback.csv"))
        require(sum(int(t["commits"]) for t in ticks) == n, "Missing timed confirmations")
        require(len(edges) == r["feedback"]["edges"] == (66 if seat == 1 else 20) * r["matches"],
                "Unexpected sample edge count")
        require(all(int(e["target"]) == int(e["sample"]) + r["Delay"] for e in edges), "Wrong target")
        require(all(e["sampleToConfirmMs"] for e in edges), "Missing target confirmation")
        require(all(e["corrected"] != "" for e in edges if e["drawFrame"]), "Unresolved projection")
        require(sum(int(t["repairFirst"]) for t in ticks) <= r["channels"]["Delivery"]["RepairFirst"],
                "Inconsistent repair count")
        updates.extend(dict(t, seat=seat) for t in ticks)
        feedback.extend(dict(e, seat=seat) for e in edges)

    result = dict(name=folder.name, matches=reports[0]["matches"], delay=reports[0]["Delay"],
                  verifiedPerSeat=reports[0]["confirmed"], eventsPerSeat=reports[0]["events"],
                  reference=L2, batchMs=stats((b["ms"] for b in batches), True),
                  repairMs=stats((b["repairMs"] for b in batches), True),
                  correctionDistance=stats(b["maxUnits"] for b in batches if b["oldFrame"] == b["newFrame"]),
                  actionChanges=sum(b["actionChanged"] == "True" for b in batches),
                  waitMs=[r["profile"]["totalWaitMs"] for r in reports],
                  rttMs=[r["rttMeanMs"] for r in reports],
                  peakMiB=[r["peakWorkingMiB"] for r in reports],
                  delivery=[r["channels"].get("Delivery") for r in reports])
    if (folder / "load.csv").exists():
        load = list(rows(folder / "load.csv"))
        for phase in ("pre", "pair"):
            part = [s for s in load if s["phase"] == phase]
            result[phase] = dict(background=stats(s["otherPercent"] for s in part),
                                 competingSamples=sum(int(s["otherGodot"]) > 0 or int(s["otherDotnet"]) > 0
                                                      for s in part))
        result["idle"] = all(
            p["background"]["n"] >= 8 and not p["competingSamples"]
            and p["background"]["mean"] <= 15 and p["background"]["p95"] <= 20
            for p in (result["pre"], result["pair"]))
    if updates:
        for key in ("periodMs", "updateMs", "pollApplyMs", "flushMs", "confirmMs", "hashMs", "sceneMs",
                    "renderMs", "postMs", "jitMs", "gcMs", "betweenJitMs", "betweenGcMs", "mainBytes",
                    "threadCpuMs", "confirmedViewMs", "witnessMs"):
            result[key] = stats((t.get(key) for t in updates if key != "periodMs" or float(t[key]) > 0),
                                key not in ("mainBytes", "periodMs"))
        result["postMissing"] = sum(not t["postMs"] for t in updates)
        result["worst"] = {key: max(updates, key=lambda t: float(t[key] or 0))
                           for key in ("periodMs", "updateMs", "renderMs", "postMs", "confirmMs", "jitMs", "gcMs")}
        result["tail"] = {key: sum(float(t["updateMs"]) > TICK and float(t[key]) >= 1 for t in updates)
                          for key in ("jitMs", "gcMs", "confirmMs", "batchMs", "flushMs")}
        result["blockedIntervalsMs"] = {
            k: round(sum(float(t["periodMs"]) for t in updates if t["blocked"] == k), 3)
            for k in ("inputs", "hashes", "predictionEnd", "terminalHash")}
        result["feedback"] = dict(
            edges=len(feedback), unmatched=sum(not e["drawFrame"] for e in feedback),
            corrected=sum(e["corrected"] == "1" for e in feedback),
            predictedKo=sum(r["feedback"]["predictedKo"] for r in reports),
            revokedKo=sum(r["feedback"]["revokedKo"] for r in reports))
        groups = {"all": feedback, "punch": [e for e in feedback if e["seat"] == 1 and
                  int(e["target"]) in (106, 490, 562, 634, 706, 778)]}
        for key, frame in (("jump", 400), ("cancel", 15), ("start", 11)):
            groups[key] = [e for e in feedback if e["seat"] == 1 and int(e["target"]) == frame]
        for key, group in groups.items():
            result["feedback"][key] = {
                f: stats(e[f] for e in group) for f in ("sampleToDrawMs", "sampleToPostDrawMs", "sampleToConfirmMs")}
    return result


if __name__ == "__main__":
    for path in sys.argv[1:]:
        folder = Path(path)
        summary = summarize(folder)
        (folder / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
        print(folder.name, "verified", summary["verifiedPerSeat"], "frames per seat against L2")
