"""Two-peer impairment fixture for run_rollback_pair.ps1. No Internet or LAN listener."""
import heapq
import json
from pathlib import Path
import select
import socket
import sys
from time import monotonic

port, profile, folder = int(sys.argv[1]), sys.argv[2], Path(sys.argv[3])
if not (1024 <= port < 65535 and profile in ("loss", "jitter")):
    raise ValueError("Invalid loopback fixture")
host = ("127.0.0.1", port)
peer = None
flight = []
stats = [dict(received=0, dropped=0, duplicates=0, reordered=0, forwarded=0) for _ in range(2)]
high = [0, 0]


def save():
    (folder / "shaper.json").write_text(json.dumps(dict(profile=profile, toHost=stats[0], toGuest=stats[1])))


with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as udp:
    udp.bind(("127.0.0.1", port + 1))
    udp.setblocking(False)
    save()
    check = monotonic()
    while True:
        now = monotonic()
        if now >= check:
            save()
            if (folder / "finish").exists():
                break
            check = now + 0.25
        while flight and flight[0][0] <= now:
            _, side, seq, copy, data = heapq.heappop(flight)
            udp.sendto(data, (host, peer)[side])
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
