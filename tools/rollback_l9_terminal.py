"""Check local L9 Terry proof directories. Reads only the existing demo traces."""
import argparse
from pathlib import Path

from rollback_contact_gate import check_pair, check_terminal
from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_pair import check_sounds

END = 1149
BATCH = 1134


def held(folder, frame, targets=("1", "2"), delay=0):
    shape = read(folder / "shaper.json")
    require((shape["profile"], shape["round"], shape["frame"], shape["holdMs"], shape["delayMs"])
            == ("hash-hold", 1, frame, 950, delay) and set(shape["targets"]) == set(targets)
            and shape["ackObserved"], f"{folder} wrong terminal hold")
    return shape["targets"]


def trace(folder, seat):
    return [r for r in rows(folder / seat / "wire.csv") if r["round"] == "1"]


def matches(wire, direction, op, frame):
    return [r for r in wire if (r["dir"], r["op"], int(r["frame"])) == (direction, op, frame)]


def position(wire, direction, op, frame=END):
    events = matches(wire, direction, op, frame)
    require(events, f"missing {direction} {op} F{frame}")
    return int(events[0]["seq"])


def short_requests(wire):
    return [r for r in wire if r["dir"] == "tx" and r["op"] == "HashRequest"
            and int(r["frame"]) > BATCH]


def partial(folder, sender, receiver, repaired):
    held(folder, BATCH)
    a, b = trace(folder, sender), trace(folder, receiver)
    require(position(a, "rx", "HashRequest", BATCH) < position(a, "tx", "HashCopy", END-1)
            < position(a, "tx", "Hash"), f"{folder} did not reproduce partial reply")
    require(len(matches(b, "tx", "HashRequest", BATCH)) == 1,
            f"{folder} full retry could mask the tail case")
    for f in range(BATCH, END):
        require(position(b, "rx", "HashCopy", f) < position(b, "rx", "Hash", f),
                f"{folder} missing early copy F{f}")
    short = short_requests(b)
    if repaired:
        require(1 <= len(short) <= 3 and all(int(r["frame"]) == END for r in short),
                f"{folder} expected bounded single-frame requests")
        require(position(b, "rx", "HashCopy", END-1) < position(b, "tx", "HashRequest")
                < position(b, "rx", "HashCopy"), f"{folder} missing tail recovery")
        require(position(a, "rx", "HashRequest") < position(a, "tx", "HashCopy"),
                f"{folder} missing reply")
        check_terminal(folder, receiver)
    else:
        require(not short and not matches(b, "rx", "HashCopy", END),
                f"{folder} missing the historical gap")
    print(folder.name, sender, "to", receiver, "short requests", len(short))


def one_way(folder, sender, receiver):
    held(folder, END, (receiver[1],))
    a, b = trace(folder, sender), trace(folder, receiver)
    require(position(a, "tx", "Seal", 0) < position(a, "rx", "HashRequest")
            < position(a, "tx", "HashCopy") < position(a, "rx", "Seal", 0),
            f"{folder} no reply between seals")
    require(1 <= len(short_requests(b)) <= 3 and not short_requests(a),
            f"{folder} wrong request direction")
    check_terminal(folder, receiver)


def retry_before_generation(folder):
    # The retry fixture with P1 held until the first short request reaches it.
    a = trace(folder, "p1")
    requests = matches(a, "rx", "HashRequest", END)
    require(2 <= len(requests) <= 3 and
            int(requests[0]["seq"]) < position(a, "tx", "Hash") < int(requests[1]["seq"])
            < position(a, "tx", "HashCopy"), f"{folder} missing retry after generation")
    for seat, role in (("p1", "host"), ("p2", "join")):
        count = len(matches(trace(folder, seat), "rx", "HashCopy", END))
        log = (folder / (role + ".txt")).read_text()
        require(count > 0 and log.count("[L9] delivered the same R1 F1149 copy twice") == count,
                f"{folder} {seat} missing repeated local delivery")


def blocked(folder):
    targets = held(folder, END)
    for seat in ("p1", "p2"):
        w = trace(folder, seat)
        req = short_requests(w)
        require(len(req) == 3 and all(int(r["frame"]) == END for r in req)
                and targets[seat[1]]["copiesDropped"] == 3 and not matches(w, "rx", "HashCopy", END),
                f"{folder} expected three blocked copies per direction")
        # Send trace stamps are sampled *after* Repair's integer-ms clock read.
        # Exact cooldown boundaries are asserted with a controlled clock in Core.
        print(folder.name, seat, "retry intervals (us)",
              [int(y["localUs"]) - int(x["localUs"]) for x, y in zip(req, req[1:])])


def wrong(folder, frame, expected):
    a, b = trace(folder, "p1"), trace(folder, "p2")
    require(all((folder / (role + ".exit")).read_text().strip() == "2" for role in ("host", "join"))
            and not any(r["op"] == "Seal" for r in a+b)
            and all(not (folder / seat / "report.json").exists() for seat in ("p1", "p2")),
            f"{folder} unexpected success")
    own, = matches(a, "tx", "Hash", frame)
    other, = matches(b, "tx", "Hash", frame)
    copy, = matches(a, "rx", "HashCopy", frame)
    local, peer = own["value"], other["value"]
    shape = read(folder / "shaper.json")
    if frame == END:
        require(position(b, "tx", "HashCopy", END-1) < position(b, "tx", "Hash")
                < position(b, "rx", "HashRequest") < position(b, "tx", "HashCopy")
                and (shape["frame"], shape["holdMs"], shape["delayMs"]) == (BATCH, 950, 0),
                f"{folder} expected the partial terminal reply")
    else:
        require(shape["frame"] == frame and shape["targets"]["1"]["hash"] == peer,
                f"{folder} expected F48 control")
    require(not matches(a, "rx", "Hash", frame) and copy["channel"] == "1"
            and position(a, "tx", "HashRequest", frame) < int(copy["seq"])
            and local == expected and (int(peer, 16) ^ int(local, 16)) == 1 and copy["value"] == peer
            and shape["round"] == 1 and not shape["ackObserved"]
            and all("ackS" not in t for t in shape["targets"].values()),
            f"{folder} did not isolate the bad copy")
    reason = f"Desync at frame {frame}: local {local}, peer {peer}."
    require(reason in (folder / "host.txt").read_text(), f"{folder} wrong rejection")
    print(folder.name, reason)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    for flag, names in (("before", ("P1_LATE", "P2_LATE")), ("after", ("P1_RETRY", "P2_LATE")),
                        ("one", ("TO_P1", "TO_P2")), ("delayed", ("OLD40", "NEW40"))):
        p.add_argument("--" + flag, type=Path, nargs=2, required=True, metavar=names)
    p.add_argument("--drop", type=Path, required=True)
    p.add_argument("--duplicate", type=Path, required=True)
    p.add_argument("--bad", type=Path, nargs=3, required=True, metavar=("OLD48", "NEW48", "NEW1149"))
    args = p.parse_args()
    runs = [*args.before, *args.after, *args.one, *args.delayed, args.drop, args.duplicate]
    require(len({d.resolve() for d in runs + args.bad}) == len(runs) + 3, "Reuse of proof directory")
    reference = None
    for d in runs:
        both = d in args.after + args.delayed or d == args.duplicate
        raw = check_pair(d, both)
        if not both:
            check_sounds(d)
        if reference is None:
            reference = raw
        require(raw == reference, f"{d} changed confirmed history")
    for i, (sender, receiver) in enumerate((("p1", "p2"), ("p2", "p1"))):
        partial(args.before[i], sender, receiver, False)
        partial(args.after[i], sender, receiver, True)
        one_way(args.one[i], receiver, sender)
        held(args.delayed[i], BATCH, delay=40)
    retry_before_generation(args.after[0])
    blocked(args.drop)
    held(args.duplicate, BATCH)
    bundles = matches(trace(args.duplicate, "p1"), "rx", "InputBundle", END)
    require(len(bundles) >= 2 and len({r["value"] for r in bundles}) == 1,
            "Missing identical duplicate P2 terminal input")
    # Compare against a previously audited full match, not just the two peers.
    expected = {int(r["frame"]): r["hash"] for r in rows(args.delayed[0] / "p1/frames.csv")
                if r["round"] == "1"}
    for d, frame in zip(args.bad, (48, 48, END)):
        wrong(d, frame, expected[frame])
    print("PASS L9 terminal verification")


if __name__ == "__main__":
    main()
