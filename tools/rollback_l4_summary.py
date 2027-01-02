r"""Pool paired L3/L4 traced Release runs. Percentiles use raw samples and nearest rank.

Usage: python -B tools/rollback_l4_summary.py --out D:\KOF-L4\proof\stats
       --require-idle --require-post --matrix D:\KOF-L4\proof\regression\release.trx
       D:\KOF-L4\proof\tag-Grid-*-none D:\KOF-L4\proof\tag-Soak-jitter-2-none
Use --manual separately for complete human matches without the Terry demo oracle.
"""
import argparse
from array import array
from collections import Counter, defaultdict
import csv
import glob
import hashlib
import json
import math
from pathlib import Path
import re
import xml.etree.ElementTree as ET

from rollback_l3_summary import check_frames, L2, require, rows, stats

# Offline SHA-256 of RollbackHistory --project-l2 with the v2 snapshot encoder.
# No automatic fallback between checkpoint protocols.
L7 = "2ede47953e9ba8cb7c5a2d2e159e5b37523cc0dc8722086f40981d1d805f1321"
BUDGETS = ("updateMs", "postMs", "renderMs", "batchMs")
WINDOW = "inputWindowEntryMs"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def gate(folder, phase="pair"):
    path = folder / "load.csv"
    samples = list(rows(path)) if path.exists() else []
    result = {}
    for name in ("pre", phase):
        part = [s for s in samples if s["phase"] == name]
        load = [float(s["otherPercent"]) for s in part]
        foreign = sum(int(s["otherGodot"]) > 0 or int(s["otherDotnet"]) > 0 for s in part)
        values = stats(load)
        passed = (len(load) >= 8 and not foreign and math.fsum(load) <= 15 * len(load)
                  and values["p95"] <= 20)
        if (folder / 'intentional-load').is_file():
            passed = False
        result[name] = dict(values, foreign=foreign, passed=passed)
    return result


class Samples:
    """Keep raw numeric columns for pooling, only retaining rows at maxima."""

    def __init__(self):
        self.columns = defaultdict(lambda: array("d"))
        self.counts = Counter()
        self.worst = {}
        self.long_windows = []

    def add(self, key, value, row=None):
        if value in (None, ""):
            return
        x = float(value)
        self.columns[key].append(x)
        if key == WINDOW and x >= 100:
            self.long_windows.append(dict(row, ms=x))
        if row is not None and (key not in self.worst or x > self.worst[key]["ms"]):
            self.worst[key] = dict(ms=x, row=row)

    def merge(self, other):
        self.counts.update(other.counts)
        for key, values in other.columns.items():
            self.columns[key].extend(values)
        for key, item in other.worst.items():
            if key not in self.worst or item["ms"] > self.worst[key]["ms"]:
                self.worst[key] = item

    def summary(self):
        result = dict(self.counts)
        for key, values in self.columns.items():
            result[key] = stats(values, key in BUDGETS)
            if key in BUDGETS:
                result[key]["ge1667"] = sum(x >= 16.67 for x in values)
        result["worst"] = self.worst
        if self.long_windows:
            result["inputWindowsGe100Ms"] = self.long_windows
        return result


def ticks(base, verified, samples):
    # blocked is evaluated BEFORE poll. L3 next/confirmed/verified are measured AFTER
    # poll + advance. Reconstruct the input window at entry from the previous exit.
    # An interval can include the relieving poll. This is NOT TrackWait's actual wait.
    last = {}
    commits = Counter()
    window = None
    for t in rows(base / "ticks.csv"):
        t.update(run=base.parent.name, seat=base.name)
        rd = int(t["round"])
        previous = last.get(rd)
        frame = int(t.get("entryNext", previous["next"] if previous else 0))
        commits[rd] += int(t["commits"])
        missing = not t["postMs"]
        samples.counts["postMissing"] += missing
        samples.counts["renderMissing"] += not t["renderMs"]
        if not missing:
            require(float(t["postMs"]) >= float(t["updateMs"]), f"PostDraw before update end in {base}")
        for key in ("updateMs", "postMs", "renderMs", "pollApplyMs", "flushMs", "confirmMs",
                    "sceneMs", "hashMs", "confirmedViewMs", "jitMs", "gcMs", "threadCpuMs"):
            samples.add(key, t[key], t if key in BUDGETS else None)
        for key in ("barrierMs", "summaryMs", "logMs", "diskMs", "transitionMs"):
            if t.get(key) and float(t[key]) > 0:
                samples.add(key, t[key])
        if window and (t["blocked"] != "inputs" or (rd, frame) != (window["round"], window["next"])):
            samples.add(WINDOW, round(window["ms"], 4), window)
            window = None
        if t["blocked"] == "inputs":
            if not window:
                window = dict(run=base.parent.name, seat=base.name, round=rd, next=frame,
                              confirmed=int(t.get("entryConfirmed", previous["confirmed"] if previous else -1)),
                              ticks=0, ms=0)
            window["ticks"] += 1
            window["ms"] += float(t["periodMs"])
            window["exitNext"] = int(t["next"])
            window["exitConfirmed"] = int(t["confirmed"])
            if "qpc" in t:
                window.setdefault("firstQpc", t["qpc"])
                window.update(lastQpc=t["qpc"], pollConfirmed=t["pollConfirmed"], unblocked=t["unblocked"])
        last[rd] = t
    if window:
        samples.add(WINDOW, round(window["ms"], 4), window)
    require(commits == verified and set(last) == set(verified), f"Missing timed confirmations in {base}")
    transitions = {}
    for rd, t in last.items():
        if "exitPhase" in t:
            # The next Open can arrive in the same poll as the peer Seal.
            transitions[rd] = t
        require(int(t["verified"]) + 1 == verified[rd], f"Missing verified terminal update {base} R{rd}")
        samples.counts["terminals"] += 1
        samples.counts["terminalPostMissing"] += not t["postMs"]
        samples.add("terminalUpdateMs", t["updateMs"])
        samples.add("terminalPostMs", t["postMs"])
    return transitions


def audit_wire(base, expected, transitions):
    # Every confirmed digest must be handed to ENet and received by both peers
    # in order. Application ordinals are local, independent of relay datagrams.
    pos = {"tx": 0, "rx": 0}
    control = {}
    previous = 0
    for i, row in enumerate(rows(base / "wire.csv"), start=1):
        qpc = int(row["qpc"])
        require(i == int(row["seq"]) and qpc >= previous, f"Wire trace order: {base}")
        previous = qpc
        if row["op"] in ("Seal", "Open"):
            key = int(row["round"]), row["op"], row["dir"]
            require(key not in control, f"Repeated barrier: {base} {key}")
            control[key] = qpc
        if row["op"] != "Hash":
            continue
        direction = row["dir"]
        n = pos[direction]
        require(row["channel"] == "0" and n < len(expected) and
                (int(row["round"]), int(row["frame"]), row["value"]) == expected[n],
                f"Unexpected reliable hash: {base} {direction} #{i}")
        pos[direction] += 1
    for rd, t in transitions.items():
        start = int(t["qpc"])
        end = start + math.ceil(float(t["updateMs"]) * int(t["qpcHz"]) / 1000)
        require(start <= control[rd, "Seal", "rx"] <= end, f"Untimed Seal: {base} R{rd}")
        phase = "Complete"
        if rd < max(transitions):
            require(start <= control[rd + 1, "Open", "tx"] <= end, f"Untimed Open: {base} R{rd}")
            phase = "Playing" if control[rd + 1, "Open", "rx"] <= end else "Opening"
        require(t["exitPhase"] == phase, f"Transition mismatch: {base} R{rd}")
    require(pos["tx"] == pos["rx"] == len(expected), f"Missing wire hashes: {base}")


def feedback(base, report, verified, samples, manual, inputs):
    ids = set()
    for edge in rows(base / "feedback.csv"):
        edge.update(run=base.parent.name, seat=base.name)
        source = edge.get("source") or "historical"
        target = int(edge["target"])
        limit = verified[int(edge["round"])]
        require(target == int(edge["sample"]) + report["Delay"], "Unexpected input delay")
        if target < limit:
            require(int(edge["bits"]) == inputs[int(edge["round"]), target][report["Seat"]],
                    f"Edge bits differ from confirmed input: {base} target {target}")
        require(edge["sampleToConfirmMs"] or (manual and target >= limit), "Missing target confirmation")
        require(not edge["drawFrame"] or edge["corrected"] or (manual and int(edge["drawFrame"]) >= limit),
                "Unresolved projection")
        if source in ("key-probe", "keyboard", "pad-button", "pad-axis"):
            event = (edge["round"], int(edge["eventId"]))
            require(event not in ids, "Duplicate input event")
            ids.add(event)
            at = float(edge["eventMs"])
            require(abs(float(edge["sampleMs"]) - at - float(edge["eventToSampleMs"])) <= 0.002,
                    "Inconsistent input sampling time")
            require(bool(edge["eventToPostDrawMs"]) == bool(edge["sampleToPostDrawMs"]), "Unpaired event PostDraw")
            if edge["eventToPostDrawMs"]:
                require(abs(float(edge["postMs"]) - at - float(edge["eventToPostDrawMs"])) <= 0.002,
                        "Inconsistent event PostDraw time")
        for prefix in ("", source + "."):
            samples.counts[prefix + "edges"] += 1
            samples.counts[prefix + "unmatched"] += not edge["drawFrame"]
            samples.counts[prefix + "corrected"] += edge["corrected"] == "1"
            samples.counts[prefix + "feedbackPostMissing"] += bool(edge["drawFrame"]) and not edge["sampleToPostDrawMs"]
            samples.counts[prefix + "noEvent"] += not edge["eventToSampleMs"]
            for key in ("sampleToConfirmMs", "sampleToDrawMs", "sampleToPostDrawMs"):
                samples.add(prefix + key, edge[key], edge if key == "sampleToPostDrawMs" else None)
        # Never pool a key probe, physical device events and scripted samples as key latency.
        for key in ("eventToSampleMs", "eventToPostDrawMs"):
            samples.add(source + "." + key, edge[key], edge)
        if not manual and base.name == "p1":
            for name, targets in (("punch", (106, 490, 562, 634, 706, 778)), ("jump", (400,)), ("cancel", (15,))):
                if target in targets:
                    samples.add(name + "Ms", edge["sampleToPostDrawMs"], edge)
                    if source == "key-probe":
                        samples.add("key-probe." + name + "Ms", edge["eventToPostDrawMs"], edge)
    require(samples.counts["edges"] == report["feedback"]["edges"], "Edge count mismatch")
    if not manual:
        require(samples.counts["edges"] == (66 if base.name == "p1" else 20) * report["matches"],
                "Missing demo inputs")
        if samples.counts["key-probe.edges"]:
            require(samples.counts["edges"] == samples.counts["key-probe.edges"], "Missing probe events")
    for key in ("predictedKo", "revokedKo"):
        samples.counts[key] = report["feedback"][key]


def pair(folder, manual):
    raw = (folder / "p1/frames.csv").read_bytes()
    require(raw == (folder / "p2/frames.csv").read_bytes(), f"Peer CSV mismatch: {folder}")
    frames, hashes, events = Counter(), {}, set()
    expected, inputs = [], {}
    for row in rows(folder / "p1/frames.csv"):
        rd = int(row["round"])
        require(int(row["frame"]) == frames[rd] and re.fullmatch("[0-9A-F]{16}", row["hash"]), "Invalid frame")
        expected.append((rd, frames[rd], row["hash"]))
        inputs[rd, frames[rd]] = (int(row["p1"]), int(row["p2"]))
        frames[rd] += 1
        hashes[rd] = row["hash"]
        for event in row["events"].split("|") if row["events"] else ():
            key = rd, int(event.split("-", 1)[0])
            require(key not in events, f"Duplicate event {key}")
            events.add(key)
    n = sum(frames.values())
    first = read(folder / "p1/report.json")
    if not manual:
        reference = {1: L2, 2: L7}[first.get("snapshotProtocol", 1)]
        check_frames(raw, first["matches"], reference)
    load = gate(folder)
    shaper = read(folder / "shaper.json") if (folder / "shaper.json").exists() else {}
    result = dict(matches=first["matches"], framesPerSeat=n, eventsPerSeat=len(events), delay=first["Delay"],
                  network=shaper.get("profile", "clean"), sha256=hashlib.sha256(raw).hexdigest(),
                  reference=None if manual else reference, idle=all(s["passed"] for s in load.values()),
                  load=load, shaper=shaper, seats={})
    combined = Samples()
    warm = True
    for seat in ("p1", "p2"):
        base = folder / seat
        r = read(base / "report.json")
        require(r.get("snapshotProtocol", 1) == first.get("snapshotProtocol", 1), "Peer snapshot versions differ")
        profile = r["profile"]
        require(r["trace"] and not r["debugBuild"] and r["transport"] == "Redundant" and r["Window"] == 8
                and r["Seat"] == int(seat[1]) - 1 and r["matches"] == first["matches"]
                and r["Delay"] == first["Delay"], f"Unexpected configuration: {base}")
        require(n > 0 and n == r["confirmed"] == profile["hashMs"]["count"] and r["events"] == len(events)
                and profile["witnessMs"]["count"] == n * int(r["witness"]), f"Missing hash/event in {base}")
        require(len(r["rounds"]) == len(frames) and {z["round"]: z["verified"] for z in r["rounds"]} == frames
                and {z["round"]: z["hash"] for z in r["rounds"]} == hashes, f"Missing verified round: {base}")
        data = Samples()
        transitions = ticks(base, frames, data)
        if "RefreshSent" in r["channels"] or (base / "wire.csv").exists():
            audit_wire(base, expected, transitions)
            data.counts["wireHashesTx"] = data.counts["wireHashesRx"] = len(expected)
        if "RefreshSent" in r["channels"]:
            require(profile["updateMs"]["count"] == len(data.columns["updateMs"]),
                    f"Update/trace count mismatch: {base}")
        feedback(base, r, frames, data, manual, inputs)
        for batch in rows(base / "batches.csv"):
            data.add("batchMs", batch["ms"])
            data.add("repairMs", batch["repairMs"])
            data.counts["replayed"] += int(batch["length"])
        require(len(data.columns["batchMs"]) == sum(z["RollbackCount"] for z in r["rounds"])
                and data.counts["replayed"] == sum(z["ReplayedFrames"] for z in r["rounds"]), "Replay mismatch")
        data.counts["waitMs"] = profile["totalWaitMs"]
        for key in ("UnreliableSent", "RefreshSent", "RepairsSent"):
            data.counts[key] = r["channels"].get(key, 0)
        for key in ("RepairFirst", "CopyFirst"):
            data.counts[key] = r["channels"]["Delivery"][key]
        result["seats"][seat] = dict(stats=data.summary(), wait=profile["waitMs"], channels=r["channels"],
                                     rttMeanMs=r["rttMeanMs"], rttP95Ms=r["rttP95Ms"], rttMaxMs=r["rttMaxMs"],
                                     txBytesSec=r["txBytesSec"], rxBytesSec=r["rxBytesSec"],
                                     peakMiB=r["peakWorkingMiB"], cpuCorePercent=r["cpuCorePercent"])
        combined.merge(data)
        warm &= (not manual and r["warmup"]["simulationMs"] > 0 and not r["witness"] and not r["screenshots"]
                 and data.counts["edges"] == data.counts["script.edges"] + data.counts["historical.edges"])
    result["stats"] = combined.summary()
    match = re.search(r"(?:^|-)(Grid|Soak)-(clean|loss|jitter)-(\d+)-none$", folder.name)
    if match:
        require((result["network"], result["delay"]) == (match[2], int(match[3])), "Grid label mismatch")
    result["suite"] = match[1] if match and warm else None
    return result, combined


def matrix(path):
    doc = ET.parse(path)
    counters = doc.find(".//{*}Counters").attrib
    require(counters["passed"] == counters["total"], "Failed or skipped Release tests")
    cases, times = {}, []
    for test in doc.findall(".//{*}UnitTestResult"):
        name = test.attrib["testName"]
        if "RollbackMatrixTests." not in name:
            continue
        out = test.findtext(".//{*}StdOut", "")
        rounds = re.findall(r"R([12]) frames=(\d+) hash=([0-9A-F]{16})", out)
        seats = re.findall(r"P([12]) rollbacks=(\d+) replayed=(\d+) max=\d+ waits=\d+ events=(\d+)", out)
        batches = re.findall(r"R[12] P[12] start=\d+ length=(\d+) batchMs=([\d.]+)", out)
        require(test.attrib["outcome"] == "Passed" and name not in cases and [x[0] for x in rounds] == ["1", "2"]
                and [x[0] for x in seats] == ["1", "2", "1", "2"], f"Incomplete matrix case {name}")
        require(sum(int(x[1]) for x in seats) == len(batches)
                and sum(int(x[2]) for x in seats) == sum(int(x[0]) for x in batches),
                "Missing replay trace. Run with NEWKOF_ROLLBACK_TRACE=1")
        cases[name] = dict(rounds=rounds, checks=2 * sum(int(x[1]) for x in rounds),
                           events=sum(int(x[3]) for x in seats[-2:]),  # final cumulative totals
                           batches=len(batches), steps=sum(int(x[0]) for x in batches))
        times.extend(float(x[1]) for x in batches)
    totals = {k: sum(c[k] for c in cases.values()) for k in ("checks", "events", "batches", "steps")}
    require(len(cases) == 22 and totals["checks"] == 104824 and totals["events"] == 5184, "Incomplete matrix")
    load = gate(path.parent, "regression")
    return dict(counters=counters, totals=totals, cases=cases, batchMs=stats(times, True),
                load=load, idle=all(s["passed"] for s in load.values()))


def csv_row(name, result):
    row = dict(name=name, idle=result["idle"], network=result.get("network"), delay=result.get("delay"))
    for key in ("matches", "framesPerSeat", "eventsPerSeat"):
        row[key] = result[key]
    data = result["stats"]
    for key in ("postMissing", "terminals", "terminalPostMissing", "edges", "unmatched",
                "feedbackPostMissing", "corrected", "predictedKo", "revokedKo", "waitMs"):
        row[key] = round(data.get(key, 0), 4)
    for key in ("wireHashesTx", "wireHashesRx", "UnreliableSent", "RefreshSent", "RepairsSent", "CopyFirst", "RepairFirst"):
        row[key] = data.get(key)
    keys = [*BUDGETS, "terminalUpdateMs", "terminalPostMs", WINDOW, "sampleToPostDrawMs", "punchMs", "sampleToConfirmMs"]
    keys.extend(sorted(k for k in data if k.endswith((".eventToSampleMs", ".eventToPostDrawMs", ".punchMs"))))
    for key in keys:
        series = data.get(key, {"n": 0})
        for stat in ("n", "p50", "p95", "p99", "max"):
            row[key + "_" + stat] = series.get(stat)
        if key in BUDGETS:
            row[key + "_ge1667"] = series.get("ge1667")
    return row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, required=True, help="Output stem for CSV and JSON")
    parser.add_argument("--matrix", type=Path, help="Release TRX beside regression load.csv")
    parser.add_argument("--require-idle", action="store_true", help="Fail if either phase of any run misses the gate")
    parser.add_argument("--require-post", action="store_true", help="Fail on unpaired draw samples")
    parser.add_argument("--manual", action="store_true", help="Human pairs only, without demo reference checks")
    parser.add_argument("folders", nargs="*", help="One or more traced pair folders or globs")
    args = parser.parse_args()
    runs, pools = {}, {}
    for pattern in args.folders:
        folders = sorted(Path(p) for p in glob.glob(pattern) if Path(p).is_dir())
        require(folders, f"No run directories for {pattern}")
        for folder in folders:
            name = folder.name
            require(name not in runs, f"Repeated run name {name}")
            result, numeric = pair(folder, args.manual)
            runs[name] = result
            if result["suite"]:
                for pool in (["grid"] if result["suite"] == "Grid" else []) + (["d2warm"] if result["delay"] == 2 else []):
                    members, samples = pools.setdefault(pool, ([], Samples()))
                    members.append(name)
                    samples.merge(numeric)
            print(name, result["framesPerSeat"], "checks per seat, idle", result["idle"],
                  "unpaired", result["stats"]["postMissing"])
    require(runs or args.matrix, "Supply at least one run or --matrix")
    report = dict(runs=runs, pools={})
    for key, (members, samples) in pools.items():
        totals = {k: sum(runs[n][k] for n in members) for k in ("matches", "framesPerSeat", "eventsPerSeat")}
        report["pools"][key] = dict(members=members, stats=samples.summary(), **totals,
                                    idle=all(runs[n]["idle"] for n in members))
    if args.matrix:
        report["matrix"] = matrix(args.matrix)
        print("matrix", report["matrix"]["totals"], "idle", report["matrix"]["idle"])
    output = [csv_row(k, v) for section in ("runs", "pools") for k, v in report[section].items()]
    args.out.parent.mkdir(parents=True, exist_ok=True)
    Path(str(args.out) + ".json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    if output:
        with Path(str(args.out) + ".csv").open("w", encoding="utf-8", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=list(dict.fromkeys(k for row in output for k in row)), lineterminator="\n")
            writer.writeheader()
            writer.writerows(output)
    if args.require_idle:
        require(all(r["idle"] for r in runs.values()) and (not args.matrix or report["matrix"]["idle"]),
                "Strict idle gate failed. Results retained with idle=false")
    if args.require_post:
        require(not any(r["stats"].get(k, 0) for r in runs.values()
                        for k in ("postMissing", "renderMissing", "feedbackPostMissing")),
                "Missing PostDraw pair. See retained results")


if __name__ == "__main__":
    main()
