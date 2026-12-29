"""Audit first 1100 contact, deferred settlement and projectile retirement in D12.

The optional private per-step projections are assertion inputs, never simulation inputs.
No clock, damage, sound, collision or RNG query is re-executed by the observer.
"""
import argparse
import json
from pathlib import Path

import command_impact_native_probe as capture
import command_shot_prefix as prefix
import command_shot_projection as shot
from hit_observer import one, ordered
from native import ROOT, PIN, require
from reversal_trace import select, who

DOC = ROOT / "docs/r19-root-command-impact"
HIT = {"parent": 59, "near": 35, "nearGuard": 35, "guard": 61, "control": 53, "pause": 60, "super": 60}
NEAR = {"near", "nearGuard"}
GUARDED = {"guard", "nearGuard"}
GATE = "ST1@86"
NONE = [0, -1, 0]  # pcid, pctime, pctype before any projectile contact


def actor_frame(snap, instance):
    return dict(id=instance, state=snap[0], time=snap[1], ctrl=snap[2], pending=snap[16],
                anim=snap[8], elem=snap[9], animTime=snap[10], hp=snap[11], meter=snap[12],
                hitPause=snap[4], shake=snap[21], moveContact=snap[5], moveHit=snap[6],
                moveGuarded=snap[7])


def project(rows, case, side):
    """From selected move to the settlement step. Includes the no-command control."""
    root, peer = who(side-1), who(2-side)
    start = 22 if case in NEAR else 39
    end = HIT.get(case, 59) + 1
    window = []
    body, ratio, action = None, None, None
    for t in range(start, end+1):
        row = rows[t]
        ev = row["pre"] + row["events"]
        me, other = [one(ev, "settle", name, "committed") for name in (root, peer)]
        passive = shot.get_one(ev, "meter", root, -2, GATE)
        impact = shot.get_one(ev, "impact")
        projectile = shot.get_one(ev, "projectile", "end")
        born = shot.get_one(ev, "shotBorn")
        if born:
            body, action = born, born[18]
            ratio = select(ev, "V", 1100, body[2])[2][8]
        retire = shot.get_one(ev, "retire")
        if retire:
            action = retire[2]
        p = None
        if projectile:
            pos, x, y, facing = projectile[6], *row["p1"][13:16]
            p = dict(owner=projectile[3], id=projectile[4], age=projectile[5],
                     x=(pos[0]-x)*facing, y=pos[1]-y, status=projectile[11], hits=projectile[10],
                     vx=projectile[15][0], anim=projectile[8], action=action,
                     hitPause=projectile[12], active=projectile[11] == 0,
                     ratio=ratio, hit=body[23], guard=body[24])
        a, b = ((one(ev, "settle", root, "queued"), one(ev, "settle", peer, "queued"))
                if impact else (me, other))
        pcid, pctime, pctype = impact[3:6] if impact else me[12:15]
        window.append(dict(t=t, root=actor_frame(row["p1"], me[3]), peer=actor_frame(row["p2"], other[3]),
                           shot=p, damage=b[6], get=a[8], give=b[7],
                           spark=one(ev, "effectBorn", 0, "")[8] if impact else 0,
                           ratio=row["vars"][0]["50"], passive=passive[-1] if passive else 0,
                           pcid=pcid, pctime=pctime, pctype=pctype))
    return window


def paired_view(row, end):
    """D11 overlap. Keep phase, position and ownership through settlement.

    Draws advance the projectile cursor independently of physical ticks. The
    old observer sees neither the chosen retirement AIR nor actual release.
    """
    view = row.copy()
    for key in ("pre", "events"):
        events = []
        for e in row[key]:
            if e[0] in ("settle", "meter", "retire", "spent", "free"):
                continue
            if e[0] == "projectile":
                if row["t"] > end:
                    continue
                e = e[:9] + e[10:]  # Ignore only the draw clock within the window.
            events.append(e)
        view[key] = events
    return view


def inputs(sample, out, case, side, folder, tail):
    spec = capture.plan(case, side)
    plan = json.loads((folder / "plan.json").read_bytes())
    gap = spec.get("gap", 80)
    geometry = sample.fixed_text("empty.def.in").format(right=gap-60).encode("ascii")
    require((out / "build/probe/stages" / f"gap{gap}.def").read_bytes() == geometry and
            (folder / "probe.ini").read_bytes() == (out / "parent1/probe.ini").read_bytes() and
            plan["Seed"] == 191702 and plan["Round"] == 1 and plan["Keys"] == spec["moves"] and
            plan["Stop"] == spec["stop"]+tail, "native plan, stage or settings")
    return spec


def read(sample, out, base, case, side, ref):
    name = f"{case}{side}"
    folder = out / name
    spec = inputs(sample, out, case, side, folder, 0)
    old = sample.frames(base / name / "trace.gz") if ref else None
    prev, stream, rows = 191702, [], {}
    for i, (meta, row) in enumerate(sample.frames(out / name / "trace.gz")):
        t, ev = row["t"], row["events"]
        require(t == max(i-385, -1) and row["begin"] == row["end"] == i and
                row["round"] == 1 and row["pre"][0][4] == prev, "seed or timeline")
        if not i:
            require(meta["seed"] == prev and meta["pal"] == 12, "seed or palette")
            body, = [e[4] for e in meta["loads"] if e[:3] == ["def", "ST", 1100]]
        if ref and i < ref["frames"]:
            prior, historical = next(old)
            if not i:
                # Cross-file load order can change. Preserve every controller
                # site and its order within each definition.
                def metadata(m):
                    return dict(m, loads=sorted(m["loads"], key=shot.encode))
                require(metadata(prior) == metadata(meta), "loaded definitions")
            cutoff = HIT.get(case, 71) + 1
            require(paired_view(row, cutoff) == paired_view(historical, cutoff),
                    f"D11 overlap drift {name} at {i}")
        rng = [e for e in row["pre"] + ev if e[0] == "dep" and e[4] == "rng"]
        end = one(ev, "endSeed")[1]
        prefix.verify_draws(prev, [e[-1] for e in rng], end)
        stream.append([prev, end, [e[1:4] + [e[-1]] for e in rng]])
        prev = end
        if t >= 0:
            require(row["input"] == ["".join(m["Keys"] for m in spec["moves"]
                    if m["Side"] == seat and m["From"] <= t <= m["To"]) for seat in (1, 2)], "wrong keys")
            rows[t] = row
    require(i == 385 + spec["stop"], "short trace")
    if ref:
        require(next(old, None) is None and ref["frames"] == 458 and
                shot.digest(stream[:458]) == ref["stream"], "unpaired captures or consumer drift")
    return body, rows, stream


def meter(rows, case, actor, peer):
    jab = 11 if case in NEAR else 14
    hit = HIT.get(case)
    helper_peer = case in ("control", "pause", "super")
    life = 1800 if helper_peer else 1200
    pay = 74 if helper_peer else 80 if case in NEAR else 75
    power = given = 0
    for t, row in rows.items():
        ev = row["pre"] + row["events"]
        # The passive controller cannot run during the jab's hit pause or
        # during the explicitly requested seven host freeze ticks.
        frozen = case in ("pause", "super") and 52 <= t < 59
        hp = jab < t <= jab+10
        gate = "hitpause" if hp else "no" if t % 2 else "yes"
        require(select(ev, "G", -2, GATE) == ([] if frozen else [["G", -2, GATE, gate]]),
                f"passive meter gate at {t}")
        calls = []
        if not frozen and gate == "yes":
            calls.append(["meter", actor, -2, GATE, power, 2])
            power += 2
        if t == jab+1 or t-1 == hit:
            cost = 59 if t == jab+1 else 100
            calls.extend([["meter", actor, 0, "", power, cost], ["meter", peer, 0, "", given, 15]])
            power += cost
            given += 15
            life -= pay if t == jab+1 else one(rows[hit]["events"], "impact")[11]
        require(select(ev, "meter") == calls and row["p1"][11:13] == [1000, power] and
                row["p2"][11:13] == [life, given], f"life or credit drift at {t}")
        owner = one(ev, "settle", actor, "committed")
        pc = NONE if hit is None or t <= hit else [1100, t-hit, int(case in GUARDED)]
        require(owner[12:15] == pc and owner[6:9] == [0, 0, 0], "projectile history or uncleared balance")
        if t > jab:
            for fighter, phase in ((actor, "get"), (peer, "give"), (peer, "damage")):
                require(len(select(ev, "settle", fighter, phase)) == int(t == jab+1 or t-1 == hit),
                        "duplicate or missing settlement")
        require(len([e for e in ev if e[0] == "settle" and e[2] == "queued"]) ==
                (2 if t in (jab, hit) else 0), "duplicate or missing pending payment")


def settlement(rows, case, side, arm):
    """Post-collision credit and next action debits, with actual ownership."""
    t = HIT[case]
    ev, later = [rows[k]["events"] for k in (t, t+1)]
    actor, peer = who(side-1), who(2-side)
    owner, receiver = [one(ev, "action", "enter", n)[7] for n in (actor, peer)]
    guard = case in GUARDED
    index = int(guard)
    damage, get, give = [arm[k+index] for k in (23, 25, 27)]
    hit_pause, shake = arm[29+index]
    state, effect = (150, 8052) if guard else (5000, 8003)
    before, pending, after = [rows[k]["p2"] for k in (t-1, t, t+1)]
    power = rows[t]["p1"][12]
    life, prior = before[11:13]
    a, b = [one(ev, "settle", n, "queued") for n in (actor, peer)]
    require(a[3:15] == [owner, 1000, power, 0, 0, get, 0, 0, False, *NONE] and
            b[3:15] == [receiver, life, prior, damage, give, 0, shake, 0, guard, *NONE],
            "queue did not use launch terms")
    spark = one(ev, "effectBorn", 0, "")
    require(spark[3] == owner and spark[5:10] == [side-1, owner, -1, effect, 0], "wrong spark or owner")
    impact = one(ev, "impact")
    require(impact[1:] == [actor, owner, 1100, 0, index, index+1, hit_pause, True, peer, receiver,
                           damage, guard, shake, life, 0], "contact did not match latched operands")
    ordered(ev, one(ev, "overlap", peer), a, b, spark, impact, one(ev, "projectile", "preTick"))
    # At short range the opponent opens this tick in 120 and actually
    # enters 130 before boxes are tested. Check the action boundary too.
    prior_state = 120 if case == "nearGuard" else 130 if guard else 0
    committed = one(ev, "settle", peer, "committed")
    if case == "nearGuard":
        require(before[:3] == [120, 2, True] and committed[15:18] == [130, 1, False],
                "guard did not transition before the launch-tick collision")
        ordered(ev, arm, one(ev, "action", "enter", peer, 120), committed,
                one(ev, "action", "exit", peer, 130), one(ev, "eligible", peer))
    require(before[0] == prior_state and before[2] and committed[15] == (130 if guard else 0) and
            pending[8] == (130 if guard else 0) and pending[11:13] == [life, prior] and pending[16] and
            after[8] == (150 if guard else 0 if case in ("control", "pause", "super") else 5012) and
            not after[16] and after[11:13] == [life-damage, prior+give], "deferred receiver or AIR")
    for dt in range(shake+1):
        row = rows[t+dt]
        require(row["p1"][3:8] == [False, 0, 0, 0, 0] and row["p2"][:5] == [state, dt, False, False, 0]
                and row["p2"][21] == shake-dt, "projectile contact, hit pause or hit shake")
    gain = one(later, "settle", actor, "get")
    debit, jitter, grant, paid = [one(later, "settle", peer, phase)
                                  for phase in ("damage", "shake", "give", "committed")]
    passive = select(later, "meter", actor, -2, GATE)
    adjusted = power + sum(e[-1] for e in passive)
    require(gain[3:15] == [owner, 1000, adjusted, 0, 0, get, 0, 0, False, 1100, 1, index] and
            rows[t+1]["p1"][12] == adjusted+get, "owner credit before passive or missing")
    for event, terms in [(debit, [life, prior, damage, give, 0, shake]),
                         (jitter, [life-damage, prior, 0, give, 0, shake]),
                         (grant, [life-damage, prior, 0, give, 0, shake-1]),
                         (paid, [life-damage, prior+give, 0, 0, 0, shake-1])]:
        require(event[3:] == [receiver, *terms, 0, guard, *NONE, state, 1, False], "premature payment or shake")
    ordered(later, *passive, gain, one(later, "meter", actor, 0), one(later, "settle", actor, "committed"),
            one(later, "action", "enter", peer, state, 0), debit, jitter, grant,
            one(later, "meter", peer, 0), paid, one(later, "action", "exit", peer),
            one(later, "projectile", "initial"), one(later, "retire", owner, 8111, 28),
            one(later, "spent", owner, 1), one(later, "projectile", "updated"))
    return damage


def release(rows, side, launch, hit):
    """Check the allocated tail, without prescribing a physical frame for release."""
    status = 1 if hit else 3
    peer = who(2-side)
    owner = one(rows[launch]["events"], "shotBorn")[4]
    require(any(select(r["events"], "free") for r in rows.values()),
            "missing release; rerun this case and seat with a larger --tail")
    (spent,), (free,) = [[t for t, row in rows.items() if select(row["events"], event)]
                         for event in ("spent", "free")]
    require(spent == (hit+1 if hit else 105 if side == 1 else 95) and free > spent,
            "wrong hit or off-screen retirement")
    clock = -1
    preceding = one(rows[spent-1]["events"], "projectile", "end")
    for t in range(spent, free+1):
        ev = rows[t]["pre"] + rows[t]["events"]
        start, moved, *rest = select(ev, "projectile")
        require(start[:6] == ["projectile", "initial", side-1, owner, 1100, t-launch] and
                start[2:9] == preceding[2:9] and start[10:] == preceding[10:] and
                moved[:4] == ["projectile", "updated", side-1, owner] and moved[5:9] == start[5:9] and
                moved[8] == 8110 and moved[10:] == [int(not hit), status, 0, False, False, [0, 0, 0]],
                "unowned or moving tail")
        if t == spent:
            transition = one(ev, "spent", owner, status, [0, 0, 0])
            ordered(ev, start, transition, moved)
            require(start[15] == [4, 0, 0] and moved[9] == [0, 0, 0], "removal did not reset cursor")
        if hit:
            require(not select(ev, "candidate") and not select(ev, "eligible"), "spent hit retested")
        if t == free:
            ordered(ev, start, one(ev, "free", owner, status, t-launch), moved)
            require(start[9][0] == clock+1 == 28 and moved[4] == -(2**31) and moved[9] is None and not rest,
                    "premature release or invalidated slot still ticking")
        else:
            pre, post, end = rest
            require([e[1] for e in rest] == ["preTick", "postTick", "end"] and moved[4] == 1100 and
                    moved[9][0] - clock in (0, 1) and pre[2:] == moved[2:] and
                    post[2:] == end[2:] == [*pre[2:5], t-launch+1, *pre[6:]], "retirement clock or position")
            clock = moved[9][0]
            preceding = end
            if not hit:
                # Boundary retirement can still pass the eligibility gate.
                one(ev, "eligible", peer, one(ev, "action", "enter", peer)[7], t-launch, moved[6], False, 3)
                require(not select(ev, "boxes"), "unexpected attack box on the removal action")
    return spent, free


def launch_step(rows, body, case, side):
    actor, peer = who(side-1), who(2-side)
    start = 22 if case in NEAR else 39
    fire = start + 13 + (7 if case in ("pause", "super") else 0)
    hit = HIT.get(case)
    ev = rows[start]["events"]
    clear = [e for e in ev if e[0] == "V" and e[4] == actor and e[5] != "read" and e[6:8] == ["v", 12]]
    if clear:
        require(clear == [["V", 12000, "ST0@214", f"{side}h10000#58", actor, "set", "v", 12, 0, True]],
                "wrong parent writer")
        ordered(ev, one(ev, "I", 1100), one(ev, "action", "exit", actor), clear[0])
    shot.verify_route(rows[start], actor, "CMD@865", "near" if case in NEAR else case, [[10000, 26, e[8]] for e in clear])
    for t in range(start, (hit or 59)+2):
        row = rows[t]
        if not any(row["pre"][0][2:4]):
            prefix.check_rng(row, row["pre"][0][4], actor, peer)

    def times(*key):
        return [t for t, row in rows.items() for _ in select(row["events"], *key)]

    require(times("impact") == times("overlap") == ([hit] if hit else []), "missing or repeated contact")
    if case == "late":
        require(not any(times(k) for k in ("soundCall", "shotBorn", "projectile", "eligible", "boxes")),
                "shot without selection")
        return {}, {}
    require(times("shotBorn") == times("effectBorn", 1100) == [fire] and times("soundCall") == [start, fire],
            "launch or sound count")
    events = rows[fire]["events"]
    ratio = rows[fire]["vars"][0]["50"]
    prefix.shot_reads(events, actor, ratio)
    arm, _ = shot.verify_transaction(events, body, actor, side)
    spent, free = release(rows, side, fire, hit)
    require(times("retire") == ([spent] if hit else []) and
            times("projectile", "initial") == list(range(fire, free+1)) and
            times("projectile", "end") == list(range(fire, free)), "allocation lifetime")
    for t in range(fire, spent):
        row = rows[t]
        ev = row["pre"] + row["events"]
        check, outcome = shot.verify_contact(ev, actor, peer, side)
        if not hit and t < 80:
            require(row["p2"][17] == "A" and check is None and not select(ev, "eligible"),
                    "jump became eligible")
            one(ev, "candidate", side-1, 0, 1100, arm[4], actor, peer)
            end = one(ev, "projectile", "end")
            require(end[10:15] == [1, 0, 0, False, False], "airborne hit")
        else:
            require(check is (t == hit) and outcome == (1+int(case in GUARDED) if check else None),
                    "contact occurred outside the tested window")
            end = shot.verify_flight(ev, actor, peer, side, check, outcome)
        age = t-fire+1
        require(end[2:7] == [side-1, arm[4], 1100, age, [arm[15][0]+4*arm[16]*age, 1, 0]],
                "projectile age, owner or travel")
    damage = settlement(rows, case, side, arm) if hit else 0
    return (dict(launch=fire, ratio=ratio, damage=damage, contact=hit,
                 contactRatio=rows[hit]["vars"][0]["50"] if hit else None,
                 retirement=spent, retiredStatus=1 if hit else 3, releasedAtCursor=28),
            dict(retire=spent, free=free))


def check_staging(sample, out, base):
    from command_helper_birth import verify_common

    previous = json.loads((shot.DOC / "native.json").read_bytes())
    sources = json.loads((base / "sources.json").read_bytes())
    require(json.loads((out / "sources.json").read_bytes()) == sources, "different D11 inputs")
    for directory in (base, out):
        engine = directory / "build/probe"
        proof = json.loads((engine / "fingerprint.json").read_bytes())
        require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"] and
                all(sample.sha(engine / "src" / k) == v for k, v in proof["observedSources"].items()),
                "pin, engine or observer")
        if directory == base:
            require(proof["observedSources"] == previous["observer"], "D11 observer")
        verify_common(directory)
        for name in ("Rugal2002", "Krizalid"):
            info = sources[name]
            require(sample.sha(engine / "chars" / info["entry"]) == info["definition"], "staged character")
    return previous, proof


def extend_release(sample, out, case, side, rows, stream):
    """If the draw clock stalled, audit a longer independent observation.

    Keep a single uninterrupted run for the entire lifetime. The original
    fixed gameplay window and receipt must match before using its longer tail.
    """
    if case == "late" or any(select(r["events"], "free") for r in rows.values()):
        return 0
    extensions = [int(p.name.split("-")[1][4:]) for p in out.glob(f"{case}-tail*-{side}")
                  if p.is_dir() and p.name.split("-")[1][4:].isdigit()]
    require(extensions, f"rerun --case {case} --side {side} --tail 600 to observe release")
    tail = max(extensions)
    require(1 <= tail <= 1200, "unexpected release extension")
    folder = out / f"{case}-tail{tail}-{side}"
    spec = inputs(sample, out, case, side, folder, tail)
    window = project(rows, case, side)
    for i, (meta, row) in enumerate(sample.frames(folder / "trace.gz")):
        t = row["t"]
        require(meta["seed"] == 191702 and meta["pal"] == 12 and t == max(i-385, -1)
                and i == row["begin"] == row["end"] and row["round"] == 1, "release timeline")
        ev = row["pre"] + row["events"]
        if i < len(stream):
            draws = [e[1:4] + [e[-1]] for e in ev if e[0] == "dep" and e[4] == "rng"]
            require(stream[i] == [row["pre"][0][4], one(ev, "endSeed")[1], draws], "prefix RNG drift")
            if t >= 0:
                end = HIT.get(case, 71) + 1
                require(paired_view(row, end) == paired_view(rows[t], end), "longer run changed gameplay")
                rows[t] = row
        else:
            require(row["input"] == ["", ""] and not select(ev, "impact"), "nonempty release tail")
            # Retain only lifetime observations for additional frames.
            rows[t] = dict(pre=[], events=[e for e in ev if e[0] in {
                "action", "retire", "spent", "free", "projectile", "candidate", "eligible", "boxes",
                "overlap", "effectBorn", "shotBorn", "soundCall"}])
    require(i == 385+spec["stop"]+tail and project(rows, case, side) == window,
            "short extension or settlement drift")
    return tail


def publish(out, base, check):
    require((ROOT / "build").resolve() in out.parents and out != base, "private D12 build folder")
    sample, _ = capture.d11.birth.modules(out)
    old, proof = check_staging(sample, out, base)
    dest = out / "projection"
    dest.mkdir(exist_ok=True)
    results, physical = [], {}
    for case in capture.CASES:
        for side in (1, 2):
            name = case + str(side)
            refs = [r for r in old["results"] if (r["case"], r["seat"]) == (case, side)]
            require(len(refs) == int(case not in ("miss", "nearGuard")), "missing D11 reference")
            body, rows, stream = read(sample, out, base, case, side, refs[0] if refs else None)
            tail = extend_release(sample, out, case, side, rows, stream)
            fixed = {t: r for t, r in rows.items() if t < len(stream)-385}
            meter(fixed, case, who(side-1), who(2-side))
            terms, physical[name] = launch_step(rows, body, case, side)
            if tail:
                physical[name]["extra"] = tail
            window = project(rows, case, side)
            data = shot.encode(window)
            (dest / (name+".json")).write_bytes(data)
            results.append(dict(case=case, seat=side, frames=len(stream), overlap=458 if refs else 0,
                                prefix=shot.digest(stream[:446]), draws=sum(len(s[2]) for s in stream),
                                projection=shot.digest(window), rows=len(window), **terms))
        print(case, "both seats verified", flush=True)
    # Physical release can drift with rendering. Record it privately, prove
    # release at AnimTime 0 on every run and compare gameplay deterministically.
    (dest / "release.json").write_bytes(shot.encode(physical))
    report = dict(pin=PIN, go=proof["go"], observer=proof["observedSources"], seed=191702,
                  results=results, dependencyClosed=False, finalLinked=False)
    body = json.dumps(report, indent=2) + "\n"
    if check:
        require(body == (DOC / "native.json").read_text("ascii"), "D12 native receipt drift")
    (dest / "native.json").write_text(body, encoding="ascii", newline="\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--d11", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    publish(args.capture.resolve(), args.d11.resolve(), args.check)
