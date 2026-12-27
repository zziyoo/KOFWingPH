"""Offline S4 cross-check. No fetch, old-branch imports, replay input or runtime image."""
import argparse
import csv
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import subprocess

from tools.CloneZeroS2 import e5
from CloneZeroS0.source import SLOTS, Source, build_ir, decode
from . import link
from .rules import Entry, Incoming, nominal, reflect, require

S3 = "81d5a1afb12a82cddb34b1173c816ec0eb0886c8"
Q6 = "b097eb22e0be51bc719b1f0fed8f9e1215357942"
Q6_LOADER = "c065a6171a058bfa853cf530ed0d2e0e8366c3a5ec4cf5243f9177a478cce146"
Q6_PATHS = dict(e5.PATHS, fighter="tools/CloneZero/State1000Route/CloneZero2000.json")
MEMBERS = {"ST": "Zero2k0.cns", "ST0": "Zero2k0_Helper.cns", "ST1": "Zero2k0_-2.cns",
           "CMD": "Zero2k0.cmd", "STCOMMON": "Zero2k0_common.cns", "ANIM": "Zero2k0.air"}


def members(directory):
    """Optional byte-pinned individual inputs. No DEF or whole-package claim."""
    slots = {}
    for slot, name in MEMBERS.items():
        data = (directory / name).read_bytes()
        require(sha256(data).hexdigest() == SLOTS[slot][1], f"unexpected {slot} member")
        slots[slot] = decode(data)
    air = slots.pop("ANIM")
    ir = build_ir(slots, air)
    return Source(slots, ir, ir, {})


def archive(path):
    z = e5.load_source(path)
    receipt = json.loads(e5.RECEIPT.read_bytes())
    require(e5.original(path) == receipt["membersSha256"], "archive member inventory")
    return z


def _git(*args):
    return subprocess.check_output(["git", "--no-replace-objects", "--no-lazy-fetch", *args],
                                   cwd=e5.ROOT)


def q6():
    def blob(path):
        return _git("cat-file", "blob", f"{Q6}:{path}")

    native = blob("docs/integration-q6/native.json")
    result = json.loads(blob("docs/integration-q6/results.json"))
    matrix = json.loads(blob("docs/integration-q6/matrix.json"))
    blobs = {k: blob(v) for k, v in Q6_PATHS.items()}
    for tree, key in (("core/BattleCore", "coreTree"), ("tests/BattleCore.Tests", "testsTree")):
        require(_git("rev-parse", f"{Q6}:{tree}").decode().strip() == result["scope"][key],
                "Q6 tree mismatch")
    require(sha256(native).hexdigest() == result["evidence"]["nativeSHA256"], "Q6 native receipt")
    return dict(result=result, native=json.loads(native), package=matrix["packages"]["CloneZero2000"],
                loader=blobs["loader"], hashes={k: sha256(v).hexdigest() for k, v in blobs.items()})


def _blockers(package):
    require(package["archiveSha256"] == e5.ARCHIVE and package["install"]
            and not any(package["install"].values()), "Q6 has no standard installation")
    b = package["standardBlockers"]
    require(b["unloweredCreators"] == [
        dict(owner=1000, target=9000, line=3525, reason="palette-at-birth")]
        and b["incompletePrograms"] == b["incompleteSpriteReferences"] == [9000],
        "Q6 birth boundary")
    require([(x["target"], x["line"], x["receiverRequirements"])
             for x in b["targetStateFrom1000"]] == [(1005, 3496, [5100]), (1006, 3505, []), (1007, 3515, [])]
            and all(x["status"] == "unresolved" and x["pairLinked"] is False
                    for x in b["targetStateFrom1000"]), "Q6 receiver boundary")
    require([(x["state"], x["line"], x["reason"]) for x in b["routeGaps"]] == [
        (1005, 3550, "inherited-clock"), (1006, 3590, "inherited-clock"),
        (1007, 3625, "inherited-clock"), (9001, 1189, "no-literal-CMD")], "Q6 route boundary")


def check_joint(data):
    """The historical samples are observers only. Check on which side of debit each field changes."""
    e5.check_joint(data)
    joint = data["joint"]
    for case in joint["cases"]:
        frames = [dict(zip(joint["fields"], row, strict=True)) for row in case["frames"]]
        require(frames[12]["aState"] == 11, "prior state")
        for i, hit in enumerate(data["strikes"]["hitDefs"]["contact"]):
            at = hit["rel"] + 1
            before, after = frames[at:at+2]
            require((before["v6"], after["v6"]) == (i, min(5, i+1))
                    and (before["v9"], after["v9"]) == (0, int(i == 5)), "increment or final gate")
        require((frames[103]["v9"], frames[104]["v9"]) == (1, 0), "gate reset")


def compare(data, hashes, q):
    receipt = json.loads(e5.RECEIPT.read_bytes())
    native, result = q["native"], q["result"]
    require(hashes == receipt["e5BlobSha256"] and receipt["e5"] == native["source"]
            == result["scope"]["donor"] == e5.E5 and result["scope"]["unchangedRoster"] is True,
            "E5 to Q6 donor")
    other = {k: v for k, v in hashes.items() if k != "loader"}
    require(q["hashes"] == dict(other, loader=Q6_LOADER) and len(other) == 9
            and native["evidenceSHA256"] == {Q6_PATHS[k]: v for k, v in other.items()},
            "E5 to Q6 evidence")
    require(native["archiveSHA256"] == receipt["archiveSha256"] == e5.ARCHIVE
            and native["members"] == 45 and native["hiddenSHA256"] == receipt["envelopeSha256"]
            == result["evidence"]["generatedSHA256"] == e5.ENVELOPE, "historical envelope")
    for origin in (native["observer"], data["strikes"]["provenance"], data["joint"]["provenance"]):
        require(origin["upstream"] == receipt["engine"] == e5.ENGINE
                and origin["raw"] == receipt["membersSha256"]
                == data["returns"]["runtime"]["rawSourceHash"], "historical provenance")
    require(sha256(data["loader"]).hexdigest() == hashes["loader"]
            and sha256(q["loader"]).hexdigest() == Q6_LOADER, "loader source")
    for loader in (data["loader"], q["loader"]):
        e5.check_envelope(dict(data, loader=loader), [24, 78, 29, 108])
    _blockers(q["package"])
    e5.check_controls(data)
    e5.check_contacts(data)
    check_joint(data)
    e5.check_returns(data)

    strikes = data["strikes"]["cases"]
    joint = data["joint"]["cases"]
    returns = data["returns"]["cases"]
    ground = dict(cases=len(strikes), frames=sum(s["frames"] for s in strikes),
                  restores=sum(len(s.get("restoredAt", ())) for s in strikes))
    controls = [len(data["controls"]), len(data["joint"]["controls"])]
    reflected = sum(len(s["frames"]) for s in returns.values())
    require(native["ground"] == dict(ground, clashControls=len(data["strikes"]["clashes"]),
                                     csvRows=len(data["samples"].splitlines())-1)
            and native["joint"] == dict(frames=[len(c["frames"]) for c in joint],
                                        restores=[len(c["cuts"]) for c in joint], controls=controls)
            and native["reflection"]["cases"] == len(returns)
            and native["reflection"]["frames"] == reflected, "historical totals")
    return dict(hidden=True, runtimeAdmitted=False, sourceVerified=False, base=S3,
                e5=e5.E5, q6=Q6, identicalEvidenceBlobs=len(other), ground=ground,
                routeControls=sum(controls), jointFrames=sum(native["joint"]["frames"]),
                reflectionFrames=reflected, reflectionCases=len(returns))


def history():
    return compare(*e5.history(), q6())


def _ground(plan, samples):
    """Check only consequences of the plan. CSV rows never select a state, clock or owner."""
    cases = defaultdict(list)
    for row in csv.DictReader(samples.decode().splitlines()):
        cases[row["case"]].append(row)
    checked = 0
    for seat in (0, 1):
        for mode in ("hit", "stand", "crouch", "whiff"):
            payments, edges = nominal(plan, seat, mode)
            for side in ("left", "right"):
                case = cases[f"cz1000_p{seat+1}_{side}_{mode}"]
                start = 13  # E5 before-command boundary after the fixed 236A input
                require(case[start]["aState"] == "1000"
                        and int(case[start]["aPower"]) == plan.start_power, "ground entry")
                if not payments:
                    require(all(r["v6"] == r["contact"] == r["bPower"] == "0"
                                and r["bLife"] == "1500" for r in case), "whiff debit")
                for site, paid in zip(plan.activations, payments):
                    contact = case[start + site.tick]
                    after = case[start + paid.tick]
                    require(contact["hitDef"] == contact["received"] == str(site.ident)
                            and contact["hit" if mode == "hit" else "guarded"] == "1"
                            and contact["contact"] == "1", "contact identity")
                    require(tuple(int(after[k]) for k in ("v6", "bLife", "aPower", "bPower"))
                            == (paid.count, 1500-paid.debit, paid.attacker_power, paid.defender_power),
                            "ground debit")
                for delay, owner, state in edges:
                    at = start + payments[-1].tick + delay
                    require(int(case[at]["stateOwner"]) == owner+1
                            and int(case[at]["bState"]) == state and case[at]["bTime"] == "1"
                            and int(case[at-1]["bState"]) != state, "transfer clock")
                live = [i-start for i, r in enumerate(case) if r["hState"] == "9000"]
                require(live == list(range(plan.sensor.birth, plan.sensor.birth+len(plan.sensor.boxes)))
                        and all(case[start+t]["helperId"] == "0" for t in live), "helper lifetime")
                checked += 1
    return checked


def joint_probe(plan, seat, *, height=125):
    """Q6 HiddenSequenceTests.Joint + ReflectionHelperTests.WithOpponent test geometry only."""
    # The two roots start 40 apart. The fixture casts at 19, with forward offset -155.
    # One startup and one creation step. The shot does not travel on its creation step.
    facing = 1-2*seat
    for age in range(48):
        tick = 19 + 2 + age - 12  # local time zero is the command at 12
        x = (40 - (-155) - 10*age) * facing
        incoming = Incoming(1-seat, 1, 8100, -10*facing, 0, x, height)
        edge = reflect(plan.sensor, plan.projectile, seat, tick, incoming, 2)
        if edge is not None:
            return edge
    return None


def _verify_edges(predictions, joint):
    for edge, case in zip(predictions, joint["cases"], strict=True):
        require(edge is not None and edge.owner == case["seat"], "joint owner")
        change = 12 + edge.override
        # The frame observer sees the result of each step one index later.
        visible, cleared = 13 + edge.fire, 13 + edge.destroy
        projectiles = case["projectiles"]
        state = joint["fields"].index("hState")
        require(case["changes"][1:] == [[change, 9000, 5000], [change, 5000, 9001]]
                and projectiles[change][1] == 8100 and projectiles[change+1] == []
                and projectiles[visible] == [56+edge.owner, edge.kind, abs(edge.vx), 1-2*edge.owner]
                and case["frames"][cleared-1][state] == 9001 and case["frames"][cleared][state] == ""
                and projectiles[cleared] == projectiles[visible], "joint ownership or lifetime")


def crosscheck(z):
    # Link both seats from the source before opening any historical comparison data.
    plans = [link.inspect(z, Entry(seat, 1000, 653), hidden=True) for seat in (0, 1)]
    require(plans[0] == plans[1], "asymmetric source")
    plan = plans[0]
    predictions = [joint_probe(p, seat) for seat, p in enumerate(plans)]
    data, hashes = e5.history()
    receipt = compare(data, hashes, q6())
    e5.check_route(z, data["route"])
    e5.check_redirects(z, data["settlement"]["redirect"])
    e5.check_helper(z, data["reflection"])
    strike = e5.check_strikes(z, data)
    e5.check_envelope(data, strike)
    observed = data["strikes"]["hitDefs"]["contact"]
    require(tuple(strike) == plan.strike_box and [list(d) for d in plan.damage]
            == [h["damage"] for h in observed]
            and [(r.ident, r.tick) for r in plan.activations]
            == [(h["id"], h["rel"]-12) for h in observed], "source to observed contacts")
    _verify_edges(predictions, data["joint"])
    return dict(receipt, comparedJointCases=len(predictions), comparedGroundCases=_ground(plan, data["samples"]),
                states=len(link.BODIES), controllers=sum(len(s[2]) for s in link.BODIES.values()),
                contactTotals=[sum(c) for c in zip(*plan.damage)], listeningFrames=len(plan.sensor.boxes),
                nominalReturn=plan.projectile.damage)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--history", action="store_true", help="historical comparison only")
    mode.add_argument("--members", type=Path, help="directory of exact S0 members")
    mode.add_argument("--archive", type=Path, help="authorized S0 archive")
    args = parser.parse_args()
    if args.history:
        result = history()
    else:
        z = archive(args.archive) if args.archive else members(args.members)
        result = dict(crosscheck(z), sourceVerified=True, archiveVerified=bool(args.archive))
    print(json.dumps(result, sort_keys=True, indent=2))


if __name__ == "__main__":
    main()
