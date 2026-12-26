"""Observe D5 matches on pinned Ikemen. No writes to the combatants or importer."""
import argparse
import csv
import hashlib
import io
import json
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path
import subprocess
import sys

import observer
import real_duel
import real_trace
from native import AUDIT, ROOT, PIN, require

DOC = ROOT / "docs/r19-global-literal-hit-context"

# Additional taps, immediately before these lines in unmodified 5dac5ca.
# The contribution is bracketed at the actual damaging HitDef call,
# independently from later LifeAdd and the pending GetHitVar seen by -2.
TAPS = {
    "char.go": {
        5007: 'hitPhase(c, "anim.before")',
        5031: 'hitPhase(c, "anim.after")',
        11915: 'hitContact(c, getter, hd, attackMul[0], getterInCombo, isProjectile)',
        11916: 'hitPhase(getter, "damage")',
        12551: 'hitPhase(c, "pay.before")',
        12554: 'hitPhase(c, "pay.after")',
        13072: 'hitPhase(c, "pending.before")',
        13137: 'hitPhase(c, "pending.after")',
    },
    "bytecode.go": {
        8636: 'if auditOpen && crun.playerNo == 1-watched && crun.ss.no == 2000 { auditEvent("arm", hitArm(crun, &crun.hitdef)) }',
        16961: 'hitPhase(c, "header.after")',
        16972: 'if c.minus == 0 { hitPhase(c, "body.before") }',
        16973: 'if c.minus == 0 { hitPhase(c, "body.after") }',
    },
}

GO = """
func hitPhase(c *Char, phase string) {
    if auditOpen && auditRelative >= 493 && auditBody(c) {
        auditEvent("step", phase, auditContextNow.state, auditContextNow.site, auditDetail(c),
                   c.ss.physics.TriggerValue(), c.ghv.animtype, c.ghv.fallflag)
    }
}

func hitArm(c *Char, hd *HitDef) []any {
    return []any{c.playerNo, c.helperIndex, c.ss.no, c.ss.time, c.ss.moveType.TriggerValue(),
                 c.animNo, c.animElemNo(0).ToI(), hd.id, hd.hitdamage, hd.attr, hd.pausetime,
                 c.cnsvar[5], c.cnsvar[6], c.cnsfvar[2], hd.statePN, hd.playerno}
}

func hitContact(c, getter *Char, hd *HitDef, mul float32, combo, projectile bool) {
    if !auditOpen || !auditBody(getter) { return }
    h := &getter.ghv
    auditEvent("contact", hitArm(c, hd), auditDetail(getter), mul, c.gi().attackBase, getter.finalDefense,
               combo, projectile, hd.ground_hittime, hd.air_hittime, h.attr, h._type,
               h.animtype, h.fallflag, h.yvel, h.yaccel, h.hitid, h.playerno, h.p2getp1state)
}
"""


def capture(out, args):
    tool = observer.prepare(out)
    probe = tool / "root_probe.go"
    before = probe.read_text("utf-8")
    key = 'auditEvent("P", state, c.ss.no'
    require(before.count(key) == 1, "unexpected command observation layout")
    extra = 'if state == -1 { v, ok := c.cnsvar[51]; auditEvent("v51", v, ok) }\n'
    probe.write_text(before.replace(key, extra + key) + GO, encoding="utf-8", newline="\n")
    instrument = tool / "instrument.py"
    src = instrument.read_text("utf-8")
    for name, taps in TAPS.items():
        marker = f"        '{name}': {{\n"
        require(src.count(marker) == 1, "unknown observation layout")
        src = src.replace(marker, marker + "".join(f"            {k}: {v!r},\n" for k, v in taps.items()))
    instrument.write_text(src, encoding="utf-8", newline="\n")
    engine = out / "build/probe"
    subprocess.run([sys.executable, "-B", instrument, "--repo", args.repo.resolve(),
                    "--libs", args.libs.resolve(), "--engine", engine], check=True)
    sample, sources, proof = real_duel.stage(engine, tool, args.archives)
    require(proof["pin"] == PIN, "probe revision")
    for case in real_duel.CASES:
        for side in (1, 2):
            real_duel.run(engine, out / (case + str(side)), sample, sources, case, side)
    return sample, proof


def options():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--repo", type=Path, required=True)
    p.add_argument("--libs", type=Path, required=True)
    p.add_argument("--archives", type=Path, nargs=5, required=True)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--check", action="store_true", help="compare with tracked projections")
    return p.parse_args()


def main(args):
    out = args.out.resolve()
    require((ROOT / "build").resolve() in out.parents, "use a fresh local build directory")
    out.mkdir(parents=True)
    sample, proof = capture(out, args)
    publish(out, sample, proof, args.check)


def one(events, *prefix):
    event, = [e for e in events if tuple(e[:len(prefix)]) == prefix]
    return event


def ordered(events, *items):
    pos = [events.index(e) for e in items]
    require(pos == sorted(set(pos)), "out of order or duplicate event")


def centi(value):
    return int(Decimal(str(value)).scaleb(2).to_integral_value(rounding=ROUND_HALF_UP))


def clock(detail, seat):
    # Anim, trigger element, curtime, native element time, AnimTime.
    # Require ownership before comparing seats. Keep the raw five clock fields in the checks.
    require(detail[8:10] == [seat, seat] and detail[10] is not None, "foreign or absent AIR")
    snap = detail[0]
    return f"{snap[8]}/{snap[9]}/{detail[10][0]}/{detail[10][2]}/{snap[10]}"


def animation(detail):
    return detail[0][8:11], detail[8:11]


def stages(case, seat, row):
    t, ev = row["t"], row["events"]
    gate = one(ev, "G", -2, real_trace.SITE)
    minus = one(ev, "P", -1)
    gates = [e for e in ev if e[:2] == ["G", -1]]
    require(len(gates) == 57 and all(g[3] == "no" for g in gates), "minus one")
    v51 = one(ev, "v51")
    ordered(ev, gate, v51, minus, gates[0], gates[-1])
    require(not any(e[:2] == ["S", -1] for e in ev), "unexpected -1 override")
    reads = [e for e in ev if e[:2] == ["V", -1] and e[6:8] == ["v", 51]]
    require(all(e[5] == "read" and e[8] == v51[1] for e in reads), "changed command variable")
    armed = [e[1][7] for e in row["pre"] + ev if e[0] == "arm"]
    contacts_here = [e[1][7] for e in ev if e[0] == "contact"]
    if t == 562:
        require(armed == [2023] and contacts_here == ([2023] if case == "palette11" else []),
                "late hit control")
    inherited = gate[-1]
    require(animation(inherited) == animation(minus[-1]), "premature animation change")
    steps = [e for e in ev if e[0] == "step"]
    init = [e for e in ev if e[0] == "I"]
    heads = [e for e in steps if e[1] == "header.after"]
    starts = [e for e in steps if e[1] == "body.before"]
    # An immediate body ChangeState executes the new body before the old call returns.
    ends = [e for e in reversed(steps) if e[1] == "body.after"]
    require([e[1] for e in init] == [e[2] for e in heads] and
            [e[2] for e in starts] == [e[2] for e in ends], "initialization/body pairing")
    header_records, writes, body_records = [], [], []
    for a, b in zip(init, heads, strict=True):
        n = a[1]
        entry = one(starts, "step", "body.before", n)
        ordered(ev, gates[-1], a, b, entry)
        require(a[2] == seat and b[4][5] == seat and b[4][0][16] and not entry[4][0][16] and
                b[4][0][:3] == entry[4][0][:3] == [n, 0, False], "pending header")
        kind = "".join(b[4][0][17:19]) + b[5]
        if n in (5000, 5001, 5050, 5200):
            require(kind == {5000: "SHN", 5001: "SHS", 5050: "AHN", 5200: "AHN"}[n] and
                    animation(a[-1]) == animation(b[4]) == animation(entry[4]), "inherited header")
        header_records.append(f"{n}.{kind}={clock(b[4], seat)}")
    for a, b in zip(starts, ends, strict=True):
        ordered(ev, a, b)
        body_records.append(f"{a[2]}={clock(a[4], seat)}>{b[4][0][0]}={clock(b[4], seat)}")
    swaps = [e for e in steps if e[1] in ("anim.before", "anim.after")]
    for a, b in zip(swaps[::2], swaps[1::2], strict=True):
        require(a[1] == "anim.before" and b[1] == "anim.after" and a[2:4] == b[2:4], "AIR pair")
        site = a[3].split("@")[-1]
        require(not site or site.isdecimal(), "unexpected site")
        writes.append(f"{a[2]}@{site}={clock(a[4], seat)}>{clock(b[4], seat)}")
    first = starts[0][2]
    if first == 5000:
        entering = inherited[0][1] == 0
        before, after = swaps
        require(before[2:4] == [5000, "STCOMMON@1419" if entering else "STCOMMON@1437"] and
                after[4][0][8] == 5002 and after[4][10][:4] == [0, 0, 0, 5], "5000 restart")
        ordered(ev, starts[0], before, after, ends[0])
        if entering:
            require(inherited[0][21] == 1 and [e[1] for e in init] == [5000], "fresh hit")
        else:
            change = one(ev, "S", 5000, "STCOMMON@1449")
            require(inherited[0][21] == 0 and change[6] == 5001 and [e[1] for e in init] == [5001]
                    and animation(after[4]) == animation(heads[0][4]), "handoff to 5001")
            ordered(ev, after, change, init[0])
    if first == 5001 and swaps:
        before, after = swaps
        require(before[3] == "STCOMMON@1499" and before[4][0][10] == 0 and
                after[4][0][8] == 5007 and after[4][10][0] == 0, "5001 end-of-AIR")
    if t in real_trace.EXPECTED[case]:
        change = one(ev, "S", -2, real_trace.SITE)
        before, after = swaps
        ordered(ev, gate, change, minus, gates[-1], init[0], heads[0], starts[0], before, after, ends[0])
        require(first == 5050 and animation(inherited) == animation(change[-1]) ==
                animation(init[0][-1]) == animation(before[4]) and before[2:4] == [5050, "STCOMMON@1836"] and
                after[4][0][8] == 5050 and after[4][10] == [0, 0, 0, -1, 0], "body restart")
        require(inherited[0][8] == (5002 if t == 551 else 5050) and inherited[10][0] > 0,
                "expected inherited clock")
    queries = [e for e in ev if e[:3] == ["Q", 5050, "STCOMMON@1859"]]
    for q in queries:
        require(q[3:] == ["r" if seat == 0 else "p2", "recovery", case == "recover" and t == 551],
                "recovery query")
    return dict(case=case, t=t, gateState=inherited[0][0], gateClock=clock(inherited, seat),
                gateY100=centi(inherited[0][14]), gateVelY100=centi(inherited[7]),
                endY100=centi(row["detail"][0][14]), endVelY100=centi(row["detail"][7]),
                minusState=minus[2], minusTime=minus[3], minusCtrl=int(minus[4]), minusPending=int(minus[6]),
                v51=v51[1], v51Present=int(v51[2]), v51Reads=len(reads), minusRejected=len(gates),
                minusClock=clock(minus[-1], seat), headers="|".join(header_records),
                body="|".join(body_records), writes="|".join(writes), recovery="".join(str(int(q[-1])) for q in queries),
                endState=row["p1"][0], endClock=clock(row["detail"], seat),
                armed="|".join(map(str, armed)), contact="|".join(map(str, contacts_here)))


def contacts(case, seat, rows):
    impacts = [(t, event) for t, row in rows.items() for event in row["events"] if event[0] == "contact"]
    # The 11th palette stays grounded and takes one additional hit after the shared 23.
    require(len(impacts) == (24 if case == "palette11" else 23), "impact count")
    for index, (t, event) in enumerate(impacts, start=1):
        row = rows[t]
        ev, next_ev = row["events"], rows[t+1]["events"]
        complete = row["pre"] + ev
        arm = one(complete, "arm")
        _, weapon, target, mul, base, defense, combo, projectile, ground, air, attr, hit_type, \
            reaction, fall, yvel, yaccel, hit_id, attacker, custom = event
        pn, helper, state, time, move, anim, elem, identifier, raw, flags, pause, v5, v6, f2, owner, issuer = weapon
        require(pn == owner == issuer == attacker == 1-seat and helper == 0 and state == anim == 2000 and
                move == "A" and not (projectile or custom or target[18]), "root ownership")
        require(arm[1][:3] == weapon[:3] and arm[1][3]+1 == time and arm[1][4:] == weapon[4:] and
                hit_id == identifier == 1999+index and attr == flags == 4097 and
                combo == (index > 1), "active HitDef")
        applied = one(ev, "step", "damage")
        incoming = one(ev, "step", "pending.before")
        pending = one(ev, "step", "pending.after")
        switch = one(ev, "S", 0, "", "-")
        ordered(complete, arm, event, applied, incoming, switch, pending)
        require((v5, v6, f2) == (0, index-1, max(1, 22 >> (index-1))) and raw == (f2*1000+144)//145 and
                (base, mul, defense, ground, air, hit_type, pause) == (100, 1, 2, 19, 600, 1, [0, 1]),
                "attack parameters")
        damage = applied[4][3]
        expected = (76, 38, 18, 7)[index-1] if index < 5 else 4
        require(target[3] == 0 and damage == expected and
                int(raw * (base/100) * mul / defense + 0.5) == expected, "damage contribution")
        require(target[4] == index and target[5] == seat and target[0][21] == 1 and
                target[0][11] > damage, "collision snapshot")
        standing = case == "palette11" or index <= 21
        require((reaction, fall, yvel, target[16]) == ((2, False, 0, 20) if standing else (3, True, -6, 601))
                and centi(yaccel) == 55 and target[0][4] == incoming[4][0][4] == 0, "hit reaction")
        to = 5000 if standing else 5020
        require(target[0][17] == ("S" if standing else "A") and switch[6:8] == [to, seat] and
                pending[4][0][:3] == [to, 0, False] and pending[4][0][16] and pending[4][0][4] == 0,
                "engine-owned pending state")
        before = one(next_ev, "G", -2, "ST1@2379")
        gate = one(next_ev, "G", -2, real_trace.SITE)
        pay = one(next_ev, "step", "pay.before")
        paid = one(next_ev, "step", "pay.after")
        ordered(next_ev, before, gate, one(next_ev, "P", -1), pay, paid)
        z = gate[-1]
        require(z[0][16] and z[0][:3] == [to, 0, False] and z[0][21] == 1 and z[0][4] == 0 and
                z[3:5] == [damage, index] and animation(z) == animation(row["detail"]), "next tick")
        require(z[0][11] == pay[4][0][11] == target[0][11] and pay[4][3] == damage and
                paid[4][3] == 0 and paid[4][0][11] == z[0][11]-damage, "life timing")
        require(target[8:10] == [seat, seat] and target[10] is not None, "contact AIR owner")
        yield dict(case=case, hit=index, contact=t, gate=t+1, source="root", attackState=state,
                   armTime=arm[1][3], attackTime=time,
                   attackElem=elem, id=identifier, attr=attr, v5=v5, v6=v6, f2=f2, raw=raw, base=base,
                   multiplier=mul, defense=defense, damage=damage, target=target[0][0], posture=target[0][17],
                   contactAnim=target[0][8], contactElem=target[0][9], contactClock=target[10][0],
                   contactDrawIndex=target[10][4], type=hit_type, reaction=reaction, fall=int(fall),
                   yvel=yvel, yaccel=yaccel,
                   hitTime=target[16], shake=target[0][21], pause1=pause[0], pause2=pause[1],
                   hpContact=target[0][4], hpBeforePending=incoming[4][0][4], hpPending=pending[4][0][4],
                   hpGate=z[0][4], pending=to,
                   gateClock=clock(z, seat), v8=before[-1][1], after=z[1], lifeBefore=z[0][11], lifeAfter=paid[4][0][11])


def table(rows):
    buf = io.StringIO()
    writer = csv.DictWriter(buf, list(rows[0]), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
    return buf.getvalue()


def digest(text):
    return hashlib.sha256(text.encode("ascii")).hexdigest()


def publish(out, sample, proof, compare):
    d5 = json.loads((real_trace.DOC / "receipt.json").read_bytes())
    require(d5["engine"] == PIN and d5["audit"] == AUDIT and proof["fallback"] == d5["common"] and
            sorted(proof["dll"].values()) == d5["dllSha256"], "D5 provenance")
    legacy, hits, clocks = [], [], []
    for case in real_duel.CASES:
        for side in (1, 2):
            trace = out / (case + str(side)) / "trace.gz"
            subset = {}

            def load():
                for meta, row in sample.frames(trace):
                    if row["t"] in real_trace.WINDOW:
                        subset[row["t"]] = row
                    yield meta, row

            original = real_trace.project(load(), case, side, real_duel.buttons(case, side))
            impact = list(contacts(case, side-1, subset))
            clock_rows = [stages(case, side-1, row) for row in subset.values()]
            if side == 1:
                legacy.extend(original)
                hits.extend(impact)
                clocks.extend(clock_rows)
            else:
                require(original == legacy[-len(original):] and impact == hits[-len(impact):] and
                        clock_rows == clocks[-len(clock_rows):], "mirrored observation mismatch")
    require(table(legacy) == (real_trace.DOC / "frames.csv").read_text("ascii") and
            digest(table(legacy)) == d5["projectionSha256"], "changed D5 observations")
    outputs = {"native.csv": table(hits), "native.clocks.csv": table(clocks)}
    receipt = dict(audit=AUDIT, pin=PIN, binary=proof["binary"], go=proof["go"],
                   dllSha256=sorted(proof["dll"].values()), observer=proof["observedSources"],
                   d5ProjectionSha256=d5["projectionSha256"], framesPerSeat=len(clocks),
                   hitsPerSeat=len(hits), physicalSeats=[1, 2], selectionTicksPerSeat=real_trace.EXPECTED,
                   tables={name: digest(data) for name, data in outputs.items()})
    outputs["native.json"] = json.dumps(receipt, sort_keys=True, indent=2) + "\n"
    for name, data in outputs.items():
        (out / name).write_text(data, encoding="ascii", newline="\n")
        if compare:
            require((DOC / name).read_text("ascii") == data, "receipt changed")
    print("Six native matches. D5 unchanged. 138 matched impacts, 2 later palette-11 hits, 486 frame observations.")


if __name__ == "__main__":
    try:
        main(options())
    except Exception as exc:
        sys.exit(f"Local D6 verification failed ({type(exc).__name__}). Inspect local build logs.")
