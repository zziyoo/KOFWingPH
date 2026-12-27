"""Trace one remote input as seen by --seat in a same-host Windows L4 pair."""
import argparse
from itertools import groupby
import json
from pathlib import Path
from statistics import median

from rollback_l3_summary import require, rows, stats


def trace(folder, rd, receiver, frame, sample):
    sender = 3 - receiver

    def records(seat, name):
        return [r for r in rows(folder / f"p{seat}/{name}.csv") if int(r["round"]) == rd]

    ticks = {p: records(p, "ticks") for p in (1, 2)}
    wire = {p: records(p, "wire") for p in (1, 2)}
    require(all(ticks.values()) and all(wire.values()), f"No paired trace for round {rd}")
    frequencies = {int(t["qpcHz"]) for stream in ticks.values() for t in stream}
    require(len(frequencies) == 1, "Inconsistent QPC frequencies")
    hz = frequencies.pop()
    first = next((w for w in wire[sender] if w["op"] == "InputBundle" and w["dir"] == "tx"
                  and int(w["frame"]) == frame), None)
    require(first is not None, "No original bundle for this round/frame. Check delay prefix and transport")
    origin = int(first["qpc"])

    def ms(row):
        return (int(row["qpc"]) - origin) * 1000 / hz

    print(f"{folder.name} R{rd} F{frame} P{sender} -> P{receiver}  t0 QPC={origin} Hz={hz}")
    print("Same Windows host only. # = per-process application trace ordinal, not a packet ID.")
    print("tx before ENet send, rx after ENet read. Repeated bundles cannot be paired uniquely.")
    print("~ = mapped between QPC and process-local Godot time using median wire offset.")
    offsets = {}
    for seat, stream in wire.items():
        differences = [int(w["localUs"]) / 1000 - ms(w) for w in stream]
        offsets[seat] = median(differences)
        residual = stats(abs(x - offsets[seat]) for x in differences)
        print(f"P{seat} Godot @t0 ~{offsets[seat]:.3f} ms, paired clock residual "
              f"p99/max {residual['p99']:.4f}/{residual['max']:.4f} ms")

    timeline = []

    def add(at, seat, text, local=None, mapped=False):
        relative = ("~" if mapped else "") + f"{at:+.3f}"
        godot = f"{local:.3f}" if local is not None else f"~{at + offsets[seat]:.3f}"
        timeline.append((at, f"{relative:>11}  P{seat} {godot:>12}  {text}"))

    # A bundle ends at its header frame. The four 16-bit slots are newest first.
    sent, received, hashes, inputs = set(), [], set(), set()
    hash_paths = set()
    for seat, stream in wire.items():
        for w in stream:
            op, direction, end = w["op"], w["dir"], int(w["frame"])
            if op == "Hash" and end == frame:
                hashes.add(w["value"])
                hash_paths.add((seat, direction))
                label = f"hash F{frame}={w['value']}"
            elif direction == ("tx" if seat == sender else "rx"):
                age = end - frame
                if op == "InputBundle" and 0 <= age < 4:
                    label = f"bundle end F{end} slot={age}"
                    if direction == "tx":
                        label += " repeat" if end in sent else " copy" if age else " original"
                        sent.add(end)
                elif op == "Input" and age == 0:
                    label = f"reliable repair F{frame}"
                else:
                    continue
                bits = (int(w["value"], 16) >> (age * 16)) & 0xffff
                inputs.add(bits)
                label += f" bits={bits:04X}"
                if direction == "rx":
                    if not received:
                        label += " FIRST COVERING RX"
                    received.append(ms(w))
            else:
                continue
            add(ms(w), seat, f"#{w['seq']} {direction} ch{w['channel']} {label}", int(w["localUs"]) / 1000)

    stop = received[0] if received else ms(ticks[receiver][-1])
    window_seen = False
    for seat, stream in ticks.items():
        for tick in stream:
            crossed = [k for k in ("confirmed", "verified")
                       if int(tick["entry" + k.title()]) < frame <= int(tick[k])]
            if crossed:
                add(ms(tick) + float(tick["updateMs"]), seat,
                    f"update exit {','.join(crossed)} through F{frame}: next={tick['next']} "
                    f"confirmed={tick['confirmed']} verified={tick['verified']}")

        def blocked(t):
            if t["blocked"] == "inputs":
                return int(t["entryNext"]), int(t["entryConfirmed"]), "inputs"
            if t["blocked"] == "hashes":
                return int(t["entryNext"]), int(t["entryVerified"]), "hashes"

        for key, group in groupby(stream, blocked):
            if key is None:
                continue
            part = list(group)
            start, end = part[0], part[-1]
            if key[2] == "hashes":
                # A receiver may be waiting for a frame the sender could not
                # sample yet. Its 128-hash guard can lift in the very poll that
                # emits the first copy. Compare against poll exit, not entry.
                finish = ms(end) + float(end["updateMs"])
                if seat != sender or finish < 0 or ms(start) > stop:
                    continue
                missing = key[1] + 1
                add(ms(start), seat, f"hash guard: next={key[0]} verified={key[1]} waiting Hash F{missing}")
                for source in (sender, receiver):
                    for w in wire[source]:
                        if (w["op"] == "Hash" and int(w["frame"]) == missing and
                                w["dir"] == ("rx" if source == sender else "tx")):
                            add(ms(w), source, f"#{w['seq']} {w['dir']} Hash F{missing}={w['value']}",
                                int(w["localUs"]) / 1000)
                add(finish, seat, f"hash guard exit verified={end['verified']} unblocked={end['unblocked']} "
                    f"sum(period)={sum(float(t['periodMs']) for t in part):.4f} ms")
                continue
            if seat == receiver and key[1] + 1 != frame:
                continue
            if seat == sender and (ms(end) + float(end["updateMs"]) < 0 or ms(start) > stop):
                continue
            window_seen |= seat == receiver
            add(ms(start), seat, f"window at entry: next={key[0]} confirmed={key[1]} "
                f"verified={start['entryVerified']} waiting F{key[1] + 1}")
            duration = sum(float(t["periodMs"]) for t in part)
            add(ms(end) + float(end["pollApplyMs"]), seat,
                f"last blocked poll: {len(part)} entries, sum(period)={duration:.4f} ms "
                f"pollConfirmed={end['pollConfirmed']} unblocked={end['unblocked']} "
                f"repairFirst={end['repairFirst']} copyFirst={end['copyFirst']}")

    edges = records(receiver, "feedback")
    if sample is None:
        edge = next((e for e in edges if int(e["sample"]) >= frame and e["drawFrame"]), None)
    else:
        edge = next((e for e in edges if int(e["sample"]) == sample), None)
        require(edge is not None, f"No positive input edge at sample {sample}")
    if edge:
        at = float(edge["sampleMs"])

        def feedback(local, label):
            add(local - offsets[receiver], receiver, label, local, mapped=True)

        if edge.get("eventMs"):
            feedback(float(edge["eventMs"]), f"{edge['source']} input event id={edge['eventId']}")
        feedback(at, f"{edge['source']} sample F{edge['sample']} -> target F{edge['target']} ({edge['kind']})")
        for field, label in (("sampleToConfirmMs", "target confirmed"),
                             ("sampleToDrawMs", f"submitted F{edge['drawFrame']} {edge['move'] or edge['clip']}"),
                             ("sampleToPostDrawMs", f"PostDraw corrected={edge['corrected']}")):
            if edge[field]:
                text = f"{label}, sample +{edge[field]} ms"
                if field == "sampleToPostDrawMs" and edge["eventToPostDrawMs"]:
                    text += f", event +{edge['eventToPostDrawMs']} ms"
                feedback(at + float(edge[field]), text)

    print("   QPC (ms)     Godot (ms)  observation")
    for _, line in sorted(timeline, key=lambda item: item[0]):
        print(line)
    if not edge or not edge["sampleToPostDrawMs"]:
        print("No paired subsequent feedback PostDraw.")
    if not window_seen:
        print(f"No blocked input window at update entry waiting for F{frame} on P{receiver}.")
    print("Window sum uses entry intervals including a possible resolving poll, distinct from TrackWait.")
    fixture = folder / "shaper.json"
    if fixture.exists() and rd == 1 and receiver == 1:
        gap = json.loads(fixture.read_text(encoding="utf-8-sig")).get("gap", [])
        if gap:
            print("Fixture log (independent clock, relay ordinal, relative to first fixture action):")
            for seq, target, action, at, *due in gap:
                hold = f" due +{1000 * (due[0] - gap[0][3]):.1f} ms" if due else ""
                print(f"  +{1000 * (at - gap[0][3]):.1f} ms relay {seq} {action} F{target}{hold}")
    require(received and min(received) >= 0, "Missing or temporally inconsistent covering input")
    require(len(inputs) == 1 and len(hashes) == 1 and len(hash_paths) == 4,
            "Conflicting input or missing/divergent target hash")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--round", type=int, default=1)
    parser.add_argument("--seat", type=int, choices=(1, 2), default=1, help="Receiver of remote input")
    parser.add_argument("--frame", type=int, required=True, help="Remote input target (after delay)")
    parser.add_argument("--sample", type=int, help="Local edge. Default: next matched edge at or after --frame")
    args = parser.parse_args()
    trace(args.folder, args.round, args.seat, args.frame, args.sample)
