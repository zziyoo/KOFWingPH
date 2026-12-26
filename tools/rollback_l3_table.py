"""Write a portable CSV of comparable successful two-seat runs to stdout. Windows CPython 3.11."""
import csv
import json
from pathlib import Path
import sys
from rollback_l3_summary import summarize


def record(path):
    r = summarize(path)
    peers = [json.loads((path / f"p{i}/report.json").read_text(encoding="utf-8-sig")) for i in (1, 2)]
    shaper = path / "shaper.json"
    link = json.loads(shaper.read_text()) if shaper.is_file() else {"profile": "clean"}
    out = dict(run=path.name, link=link["profile"], delay=r["delay"], matches=r["matches"],
               framesPerSeat=r["verifiedPerSeat"], eventsPerSeat=r["eventsPerSeat"],
               witness=peers[0]["witness"], idle=r["idle"], backgroundPre=r["pre"]["background"]["mean"],
               backgroundDuring=r["pair"]["background"]["mean"], competingSamples=r["pair"]["competingSamples"])
    for key in ("received", "dropped", "reordered", "duplicates"):
        out["udp_"+key] = sum(link.get(side, {}).get(key, 0) for side in ("toHost", "toGuest")) if shaper.is_file() else None
    for i, p in enumerate(peers, 1):
        for key in ("elapsed", "rttMeanMs", "rttP95Ms", "rttMaxMs", "peakWorkingMiB", "cpuCorePercent",
                    "txBytesSec", "rxBytesSec"):
            out[f"p{i}_{key}"] = round(p[key], 3)
        out[f"p{i}_waitMs"] = round(p["profile"]["totalWaitMs"], 3)
        out[f"p{i}_maxWaitMs"] = round(p["profile"]["waitMs"]["max"], 3)
        out[f"p{i}_warmJitMs"] = p["warmup"].get("jitMs")
        out[f"p{i}_gcPauseMs"] = round(p["profile"]["gcPauseMs"], 3)
    out["replayed"] = sum(x["ReplayedFrames"] for p in peers for x in p["rounds"])
    out["repairsSent"] = sum(p["channels"]["RepairsSent"] for p in peers)
    for key in ("RepairFirst", "DuplicateRepairs", "CopyFirst", "LateInputs", "OutOfOrderBundles"):
        out[key] = sum(p["channels"]["Delivery"][key] for p in peers) if r["delivery"][0] else None
    out["actionChanges"] = r["actionChanges"]
    out["movementChanges"] = sum(p["corrections"]["position"] for p in peers)
    out["differentFrames"] = sum(p["corrections"]["differentFrames"] for p in peers)
    for key in ("batchMs", "repairMs", "correctionDistance", "periodMs", "updateMs", "confirmMs",
                "pollApplyMs", "flushMs", "hashMs", "sceneMs", "renderMs", "postMs", "gcMs", "jitMs",
                "mainBytes", "confirmedViewMs", "threadCpuMs"):
        for field in ("n", "mean", "p95", "p99", "max", "over"):
            out[f"{key}_{field}"] = r.get(key, {}).get(field)
    for key in ("inputs", "hashes", "predictionEnd", "terminalHash"):
        out[f"blocked_{key}"] = r.get("blockedIntervalsMs", {}).get(key)
    f = r.get("feedback", {})
    for key in ("edges", "unmatched", "corrected", "predictedKo", "revokedKo"):
        out[key] = f.get(key)
    for key in ("all", "punch", "jump", "cancel", "start"):
        for metric in ("sampleToPostDrawMs", "sampleToConfirmMs"):
            for field in ("n", "p50", "p95", "p99", "max"):
                out[f"{key}_{metric}_{field}"] = f.get(key, {}).get(metric, {}).get(field)
    return out


if __name__ == "__main__":
    for index, arg in enumerate(sys.argv[1:]):
        data = record(Path(arg))
        if index == 0:
            writer = csv.DictWriter(sys.stdout, data.keys(), lineterminator="\n")
            writer.writeheader()
        writer.writerow(data)
