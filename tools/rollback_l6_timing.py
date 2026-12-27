"""Explain one real keyboard sample using same-host L4/L5 clocks, after the L4 audit.

Timestamps are relative to the tick that sampled the key. The replayed file
growth is an independent observation, never an in-game file I/O duration.
"""
import argparse
from pathlib import Path
import json
from statistics import median

from rollback_l3_summary import require, rows
from rollback_l5_clocks import analyse


def explain(pair, round_no, sample, growth_files):
    check = analyse(pair)
    require(all(p["passed"] for p in check["load"].values()), "Not a strict idle trial")
    hz = check["qpcHz"]

    def for_round(file):
        return [r for r in rows(file) if int(r["round"]) == round_no]

    ticks = for_round(pair / "p1/ticks.csv")
    keyboard = [e for e in for_round(pair / "p1/feedback.csv") if e["source"] == "keyboard"]
    edge, = [e for e in keyboard if int(e["sample"]) == sample]
    target = int(edge["target"])
    tick, = [r for r in ticks if int(r["entryNext"]) <= sample < int(r["next"])]
    require(int(tick["entryNext"]) == sample and int(tick["confirmed"]) == sample
            and int(tick["commits"]) == 1, "Choose a single confirmation at the sampled frame")
    origin = int(tick["qpc"])

    def ms(r):
        return (int(r["qpc"]) - origin) * 1000 / hz

    p1 = for_round(pair / "p1/wire.csv")
    p2 = for_round(pair / "p2/wire.csv")
    offset = median(int(r["localUs"]) / 1000 - ms(r) for r in p1)
    sampled_at = float(edge["sampleMs"]) - offset
    confirmed_at = sampled_at + float(edge["sampleToConfirmMs"])

    def delivery(tx, rx, frame):
        def covers(r, direction):
            return r["dir"] == direction and ((r["op"] == "Input" and int(r["frame"]) == frame)
                or (r["op"] == "InputBundle" and 0 <= int(r["frame"]) - frame < 4))

        sent = next(r for r in tx if covers(r, "tx"))
        received = next(r for r in rx if covers(r, "rx"))
        require(ms(received) >= ms(sent), "Input received before send")
        return dict(frame=frame, txSeq=int(sent["seq"]), rxSeq=int(received["seq"]),
                    queuedMs=ms(sent), decodedMs=ms(received), transitAndPollMs=ms(received)-ms(sent))

    def first_hash(wire, direction, frame):
        return ms(next(r for r in wire if r["dir"] == direction and r["op"] == "Hash"
                       and int(r["frame"]) == frame))

    outgoing = delivery(p1, p2, target)
    incoming = delivery(p2, p1, target)
    require(sampled_at <= outgoing["queuedMs"] and confirmed_at >= incoming["decodedMs"],
            "Unexpected sample / confirmation order")
    after = next(r for r in ticks if ms(r) > 0 and int(r["next"]) > sample + 1)
    next_key = next(e for e in keyboard if int(e["sample"]) > sample)
    growth = []
    for file in growth_files:
        first = next(x for x in rows(file) if int(x["visibleAfter"]) > int(x["visibleBefore"]))
        require((int(first["round"]), int(first["frame"])) == (round_no, sample),
                f"First file growth does not match: {file}")
        require((file.parent / "frames.csv").read_bytes() == (pair / "p1/frames.csv").read_bytes(),
                f"Not the same confirmed trace: {file}")
        growth.append(dict(probe=file.parent.parent.name + "/" + file.parent.name, length=int(first["visibleAfter"]),
                           isolatedWriteMs=float(first["rewriteMs"])))
    return dict(run=pair.name, round=round_no, sample=sample, target=target, qpcOrigin=origin, hz=hz,
                hostEventMs=float(edge["eventMs"])-offset, hostSampleMs=sampled_at,
                localSampleToQueueMs=outgoing["queuedMs"]-sampled_at,
                outgoing=outgoing, incoming=incoming,
                otherInputDuringPause=delivery(p2, p1, sample + 1),
                localConfirmationMs=confirmed_at, sampleToConfirmationMs=float(edge["sampleToConfirmMs"]),
                localHashQueuedMs=first_hash(p1, "tx", target),
                peerHashDecodedMs=first_hash(p1, "rx", target),
                firstUpdateAfterMs=ms(after), firstResumedNextFrame=int(after["next"]),
                firstPostDrawAfterMs=ms(after)+float(after["postMs"]),
                matchedActionPostMs=float(edge["eventToPostDrawMs"]) if edge["eventToPostDrawMs"] else None,
                nextKeyboardSample=int(next_key["sample"]), nextKeyboardToSampleMs=float(next_key["eventToSampleMs"]),
                nextSampleToConfirmMs=float(next_key["sampleToConfirmMs"]),
                commonUpdates=check["sharedUpdates"], independentFileProbes=growth)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pair", type=Path)
    parser.add_argument("--round", required=True, type=int)
    parser.add_argument("--sample", required=True, type=int)
    parser.add_argument("--growth", type=Path, action="append", default=[])
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    data = explain(args.pair, args.round, args.sample, args.growth)
    with args.out.open("x", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2, allow_nan=False)
