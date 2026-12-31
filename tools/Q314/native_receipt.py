"""Compare actual Q271A native post-contact receipt and isolated receiver clock."""
import gzip
import hashlib
import json
import struct
import sys
import zipfile
from pathlib import Path

proof, results = map(Path, sys.argv[1:3])
assert hashlib.sha256(proof.read_bytes()).hexdigest() == "d9601ef066c1a562ca651c04979b9bcbdc580bc103bdea93cfaa6f9c735ed536"
receipts, phases = {}, {0: [], 1: []}
for line in results.read_text().splitlines():
    if line.startswith("{"):
        receipt = json.loads(line)
        receipts[receipt["AttackerSeat"]] = receipt
    elif line.startswith("PHASE "):
        _, seat, payload = line.split(" ", 2)
        phases[int(seat)].append(json.loads(payload))
assert set(receipts) == {0, 1}
assert all(len(phase) == 82 for phase in phases.values())

def bits(value):
    return struct.unpack("<I", struct.pack("<f", float(value)))[0]

with zipfile.ZipFile(proof) as archive:
    for seat, receipt in receipts.items():
        assert receipt["ReceiverStateOwnerSeat"]==seat and receipt["ReceiverAnimationOwnerSeat"]==1-seat
        for mode in ("observer", "plain"):
            filename = f"paired/{mode}/zero-{seat}-68-none.gz"
            with gzip.GzipFile(fileobj=archive.open(filename)) as trace:
                snapshots = [dict(x.split("=", 1) for x in line.decode().split()[2:]) for line in trace if line.startswith(b"Q80 ")]
            start = next(i for i, f in enumerate(snapshots) if f["D"].startswith("231/0/"))
            first = snapshots[start]
            assert int(first["A"].split("/")[1]) == receipt["AttackerTime"] == 8
            assert int(first["shake"]) == receipt["ReceiverShake"]
            assert int(first["hit"]) == receipt["HitTime"]
            assert int(first["ghv"].split("/")[-1]) == receipt["Damage"]
            assert int(first["ghv"].split("/")[-2]) == receipt["AnimType"]
            assert bits(first["ghv"].split("/")[0]) == bits(receipt["XVelocity"])
            assert bits(first["ghv"].split("/")[1]) == bits(receipt["YVelocity"])
            assert bits(first["ghv"].split("/")[2]) == bits(receipt["YAcceleration"])
            assert (first["ghv"].split("/")[3] == "true") == receipt["Fall"]
            for i, phase in enumerate(phases[seat]):
                observed = snapshots[start+i]; receiver = observed["D"].split("/")
                c = phase["Reaction"]
                assert (c["State"], c["Time"], c["Animation"]) == tuple(map(int, receiver[:3]))
                assert c["Facing"] == int(receiver[9])
                assert (c["PositionX"],c["VelocityX"],c["PositionY"],c["VelocityY"]) == tuple(bits(receiver[j]) for j in [5,6,7,8])
                assert (c["StateOwned"],c["AnimationOwned"]) == tuple(x=="true" for x in observed["owners"].split("/")[2:])
                assert c["FallTime"] == int(observed["trip1"].split("/")[3])
                if i:
                    assert c["Element"] == int(receiver[10])
                    assert (c["Mask0"],c["MaskTime0"],c["Mask1"],c["MaskTime1"]) == tuple(map(int,observed["wake1"].split("/")[:4]))
                assert phase["ReceiverLife"] == int(observed["life"].split("/")[1])
                assert (phase["AttackerPower"],phase["ReceiverPower"]) == tuple(map(int, observed["pow"].split("/")))
                assert phase["AttackerPauseRemaining"] == int(observed["pause"].split("/")[0])
                assert phase["Paid"] == (i>0)
            print(f"{mode} seat {seat}: contact receipt, payment at next update, 81 isolated receiver steps, standing return match")
print("4 witnesses, 324 native recovery steps; attacker action/objects and new contacts are not executed by this receiver phase.")

if len(sys.argv)>3:
    guard_cases=[json.loads(line) for line in Path(sys.argv[3]).read_text().splitlines() if line.startswith("{")]
    assert sorted(c["AttackerSeat"] for c in guard_cases)==[0,1]
    with zipfile.ZipFile(proof) as archive:
        for receipt in guard_cases:
            seat=receipt["AttackerSeat"]
            assert receipt["Guarded"] and receipt["ReceiverStateOwner"]==receipt["ReceiverOwner"]
            assert receipt["ReceiverStateOwnerSeat"]==receipt["ReceiverSeat"]==receipt["ReceiverAnimationOwnerSeat"]
            for mode in ("observer","plain"):
                filename=f"paired/{mode}/zero-{seat}-68-high.gz"
                with gzip.GzipFile(fileobj=archive.open(filename)) as trace:
                    snapshots=[dict(x.split("=",1) for x in line.decode().split()[2:]) for line in trace if line.startswith(b"Q80 ")]
                start=next(i for i,f in enumerate(snapshots) if f["D"].startswith("150/0/"))
                a,b=snapshots[start],snapshots[start+1]
                assert int(a["A"].split("/")[1])==receipt["AttackerTime"]==8
                assert int(a["D"].split("/")[0])==receipt["ReceiverState"]==150
                assert a["owners"].split("/")[2:]==["true","true"]
                assert int(a["shake"])==receipt["ReceiverShake"] and int(a["hit"])==receipt["HitTime"]
                assert int(a["ghv"].split("/")[-1])==receipt["Damage"]
                assert int(a["ghv"].split("/")[-2])==receipt["AnimType"]
                assert bits(a["ghv"].split("/")[0])==bits(receipt["XVelocity"])
                assert bits(a["ghv"].split("/")[1])==bits(receipt["YVelocity"])
                assert bits(a["ghv"].split("/")[2])==bits(receipt["YAcceleration"])
                assert int(a["life"].split("/")[1])==receipt["ReceiverLifeBefore"]
                assert int(b["life"].split("/")[1])==receipt["ReceiverLifeAfter"]
                assert tuple(map(int,b["pow"].split("/")))==(receipt["AttackerPowerAfter"],receipt["ReceiverPowerAfter"])
                assert int(a["pause"].split("/")[0])==receipt["AttackerFreeze"]
                print(f"{mode} seat {seat}: original Zero HitDef guard payment, own state 150, hit/guard clock match")
    print("4 native guard receipt witnesses; managed guard-entry fixture is authored, not the native Kriz guard-entry sequence.")
