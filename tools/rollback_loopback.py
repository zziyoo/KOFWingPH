"""Two-peer impairment fixture for run_rollback_pair.ps1. No Internet or LAN listener."""
import csv
import heapq
import json
from pathlib import Path
import select
import socket
import sys
from time import monotonic, monotonic_ns, perf_counter

port, profile, folder = int(sys.argv[1]), sys.argv[2], Path(sys.argv[3])
if not (1024 <= port < 65535 and profile in ("loss", "jitter", "gap", "burst", "step")):
    raise ValueError("Invalid loopback fixture")
host = ("127.0.0.1", port)
peer = None
capture = None
ordered = "--record-ordered" in sys.argv[4:]
deferred = "--defer-stats" in sys.argv[4:]
checkpoints = []
stop_checks = []
if deferred and not ordered:
    raise ValueError("Use --defer-stats with --record-ordered")
if ordered and (profile != "jitter" or "--record-enet" in sys.argv[4:]):
    raise ValueError("Use --record-ordered with jitter only")
if profile == "step" or "--record-enet" in sys.argv[4:] or ordered:
    from rollback_l9_route import Capture
    capture = Capture()
flight = []
stats = [dict(received=0, dropped=0, duplicates=0, reordered=0, forwarded=0) for _ in range(2)]
high = [0, 0]
# Isolate a lost mid-round target on this loopback fixture. Each original
# four-slot bundle is lost once. Hold one ordered hash (including retries)
# so reliable recovery queues behind it. Do not delay later channel-1 copies.
lost = set()
release = 0
gap_log = []


# R1 P2 -> P1. Suppress all four-slot bundles carrying F769 through
# sample target F775 inclusive. Resume at the first observed end >= F776.
# Withhold Hash769 and reliable Input769 (including retries) until at
# least 485 ms from the first target. Other datagrams incur 40 ms per
# direction. Decisions apply to the entire datagram, including any
# coalesced commands. Drop wins over hold. No ENet bytes are rewritten.
# Python 3.11 monotonic() on Windows is coarse. Use QPC for this profile.
clock = perf_counter if profile == "burst" else monotonic
burst = dict(start=None, end=None, dropped=0, hashBlocked=0, repairBlocked=0)
datagrams = {}


def schedule_burst(side, seq, data, now):
    # Identify R1 markers of the local fixed-length NK v2/v3 fixtures only.
    # Keep all matching commands so collateral losses/holds can be audited.
    markers = []
    bundles = []
    for version in (2, 3):
        for op, label, size in ((9, "B", 17), (6, "H", 17), (5, "I", 11)):
            header = bytes((78, 75, version, op, 1))
            at = data.find(header)
            while 0 <= at <= len(data) - size:
                frame = int.from_bytes(data[at + 5:at + 9], "little")
                markers.append(label + str(frame))
                if op == 9:
                    bundles.append(frame)
                at = data.find(header, at + size)
    due = now + .040
    action = "delay"
    if side == 0:
        covering = any(769 <= frame <= 772 for frame in bundles)
        ordered = "H769" in markers or "I769" in markers
        if burst["start"] is None and (covering or ordered):
            burst["start"] = now
        if burst["start"] is not None:
            if burst["end"] is None and any(f >= 776 for f in bundles):
                burst["end"] = now
            deadline = burst["start"] + .485
            if covering and burst["end"] is None:
                action, due = "drop", None
                burst["dropped"] += 1
            elif ordered and due < deadline:
                action, due = "hold", deadline
            if action != "delay":
                burst["hashBlocked"] += int("H769" in markers)
                burst["repairBlocked"] += int("I769" in markers)
    datagrams[side, seq] = [len(data), " ".join(markers), action, now, due, None]
    return due


def save():
    summary = dict(profile=profile, toHost=stats[0], toGuest=stats[1], gap=gap_log)
    if deferred:
        summary["deferStats"] = True
    if profile == "burst":
        summary["burst"] = burst
    (folder / "shaper.json").write_text(json.dumps(summary))


with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as udp:
    udp.bind(("127.0.0.1", port + 1))
    udp.setblocking(False)
    save()
    check = clock()
    while True:
        now = clock()
        if now >= check:
            # Keep the L7 schedule by default. A slow write on this same
            # thread prevents both reads and due packets from proceeding.
            if not deferred:
                if ordered:
                    start = monotonic_ns()
                save()
                if ordered:
                    checkpoints.append((start, monotonic_ns()))
            if ordered:
                start = monotonic_ns()
            done = (folder / "finish").exists()
            if ordered:
                stop_checks.append((start, monotonic_ns()))
            if done:
                if deferred:
                    save()
                break
            check = now + 0.25
        while flight and flight[0][0] <= now:
            _, side, seq, copy, data = heapq.heappop(flight)
            udp.sendto(data, (host, peer)[side])
            if profile == "burst":
                datagrams[side, seq][-1] = clock()
            if capture and not copy:
                capture.sent[side, seq] = monotonic_ns()
            if not copy and seq < high[side]:
                stats[side]["reordered"] += 1
            high[side] = max(seq, high[side])
            stats[side]["forwarded"] += 1
        timeout = max(0, min(0.05, flight[0][0] - now)) if flight else 0.05
        if not select.select([udp], [], [], timeout)[0]:
            continue
        try:
            data, source = udp.recvfrom(65535)
        except (ConnectionResetError, BlockingIOError):
            continue
        if peer is None and source != host and source[0] == "127.0.0.1":
            peer = source
        if peer is None or source not in (host, peer):
            continue
        side = int(source == host)
        counter = stats[side]
        counter["received"] += 1
        seq = counter["received"]
        if capture:
            due_ns = capture.note(side, seq, monotonic_ns(), data)
            if profile == "step":
                heapq.heappush(flight, (due_ns / 1e9, side, seq, 0, data))
                continue
        if profile == "burst":
            due = schedule_burst(side, seq, data, clock())
            if due is None:
                counter["dropped"] += 1
            else:
                heapq.heappush(flight, (due, side, seq, 0, data))
            continue
        if profile == "gap":
            now = monotonic()
            due = now + .040
            if side == 0:
                for frame in range(553, 558):
                    if frame not in lost and any(bytes((78, 75, v, 9, 1)) + frame.to_bytes(4, "little") in data for v in (2, 3)):
                        if not release:
                            release = now + .640
                        lost.add(frame)
                        gap_log.append([seq, frame, "drop", now])
                        counter["dropped"] += 1
                        break
                else:
                    if any(bytes((78, 75, v, 6, 1)) + (553).to_bytes(4, "little") in data for v in (2, 3)):
                        due = max(due, release)
                        gap_log.append([seq, 553, "hold-hash", now, due])
                    heapq.heappush(flight, (due, side, seq, 0, data))
                continue
            heapq.heappush(flight, (due, side, seq, 0, data))
            continue
        # Datagram schedules include ENet ACKs, retries and aggregates. No packet inspection.
        key = seq + 13 * side
        if seq > 30 and (key % 47 == 0 or (profile == "jitter" and 500 <= key % 1250 < 507)):
            counter["dropped"] += 1
            continue
        delay = 14 if profile == "loss" else 9 + (key * 37 % 68)
        due = monotonic() + delay / 1000
        heapq.heappush(flight, (due, side, seq, 0, data))
        if profile == "jitter" and key % 29 == 0:
            counter["duplicates"] += 1
            heapq.heappush(flight, (due + 0.095, side, seq, 1, data))

if ordered:
    from rollback_l9_ordered import write
    write(capture, folder, checkpoints, stop_checks)
elif capture:
    capture.write(folder)

# Write only after capture. Arrival and send are local QPC seconds, not
# endpoint receive times. Empty send = dropped or still pending at finish.
if profile == "burst":
    with (folder / "datagrams.csv").open("x", newline="", encoding="utf-8") as output:
        writer = csv.writer(output)
        writer.writerow(["toSeat", "seq", "bytes", "round1Markers", "action", "arrivalS", "dueS", "sentS"])
        for (side, seq), record in datagrams.items():
            writer.writerow([1 + side, seq, *record])
