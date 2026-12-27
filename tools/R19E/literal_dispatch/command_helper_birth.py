"""Generate the isolated command-helper operator from the pinned human 1v1 pair.

This is an opt-in consumer of the actual archive importer. It neither edits the
standard compiler's reports nor installs a character. Only numeric operands,
fingerprints and negative linkage flags cross the boundary into Core.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re

from reversal_source import (ACTOR, PEER, NORMAL, d, parsed, require, root, rows,
                             tree, triggers, unique)

# Full ordered states including rejected branches, command declarations and the
# target AIR action. This is a drift guard, never a replacement for evaluating
# guards or for running the rest of the character's unlinked global program.
GRAPH = "fb6fba7ad0d228961bb179fb3ab89e613887530ff57be65058b01d52905234ac"
IDENTITIES = "a5ae30455ca23283d5b032d8e3e5738626ef9a6b145dd72b874e5e91babf4db6"
OPENING = "625f501d9c2121ca36ed6ec3e5a47618e9752bbf717010b35839038ce6cdbd30"
COMMON = "0953dfa2983cae9d2a2a220413c6cfc85241b3a63c450d9a54677466b663bea1"
V27 = ("var", 27)


def verify_common(capture):
    """Check the scripts actually selected by the two native probe configs."""
    config = (capture / "parent1/probe.ini").read_bytes()
    require(config == (capture / "parent2/probe.ini").read_bytes() and
            d.sha(config) == "5fad8a4ef5aed3c328f414257dbe11dfbb9eb7f5e67826abed3f1c2d8e0d392c",
            "native common config drift")
    line, = re.findall(r"(?im)^States[ \t]*=(.+)$", config.decode("utf-8-sig"))
    names = [name.strip() for name in line.split(",")]
    digest = hashlib.sha256()
    for name in names:
        data = (capture / "build/probe" / name).read_bytes()
        digest.update(name.encode("ascii") + b"\0" + hashlib.sha256(data).digest())
        code = "\n".join(s.partition("#")[0] for s in data.decode("utf-8-sig").splitlines())
        require(not re.search(r"\b(?:super)?pause\s*\{", code, re.I), "common pause writer")
    require(len(names) == 9 and digest.hexdigest() == COMMON, "unreviewed common scripts")


def load(paths):
    pins = d.references()
    require(len(paths) == 5 and all(p.is_file() and not p.is_symlink() and
                                   p.suffix.lower() == ".zip" for p in paths), "five ZIPs required")
    by_hash = {d.batch.digest(p): p for p in paths}
    require(set(by_hash) == {p["archiveSha256"] for p in pins["standard"].values()}, "archive set")
    pair = {}
    for case in (ACTOR, PEER):
        pin = pins["standard"][case]
        path = by_hash[pin["archiveSha256"]]
        d.verify_zip(path, case, pin)
        sources, air, missing, origin = d.batch.archive_inputs(path)
        require(not missing and origin["zipSha256"] == pin["archiveSha256"] and
                origin["definitionSha256"] == pin["definitionSha256"] and
                set(sources.source_info["stateCompilerMembers"]) == set(sources), "source scope")
        pair[case] = sources.root_identity
        if case == ACTOR:
            ir = d.build_ir(sources, air)
            roles = {member: key.upper() for key, member in origin["dependencies"].items()}
            require(all(roles[unique(ir, n)["file"]] == "STCOMMON" for n in (5900, 190, 191, 192)),
                    "opening must belong to the actor's archive, not the engine fallback")
            root(ir, roles)  # D7 full -3, first 189 -2, -1 and indirect dependency review
            verify_report(sources, air, ir, pins)
        else:
            other = d.build_ir(sources, air)
            pauses = [int(parsed(c, "time")) for s in other["states"] for c in s["controllers"]
                      if c["type"] in ("pause", "superpause")]
            require(not other["parseIssues"] and sorted(pauses) == [2, 2, 10, 10, 10, 18, 18, 25, 28],
                    "peer pause writer drift")
    return ir, pair[ACTOR], pair[PEER], pins


def check_phases(phases):
    for phase in d.PHASES:
        for kind, n in (("root", 1100), ("object", 12000)):
            expected = {n} if phase == "parsed" else set()
            require({1100, 12000}.intersection(phases[phase][kind]) == expected,
                    "unexpected state coverage or role")


def verify_report(sources, air, ir, pins):
    for mode in d.MODES:
        pin = pins[mode][ACTOR]
        policy, domain = d.policy_for(ACTOR), d.domain_for(mode)
        require(d.config_sha(policy) == pin["policySha256"] and
                d.config_sha(domain) == pin["sourceDomainSha256"], "import policy drift")
        fighter, binding, report = d.batch.compile_character(
            sources, air, policy, ACTOR, ACTOR.lower(), source_domain=domain)
        d.batch.apply_archive_gaps(fighter, binding, report, [])
        require(all(pin[k] == v for k, v in d.batch.measure(report).items()), "E20 baseline drift")
        check_phases(report["phaseCoverage"])
        for n, i, field, reason in [
                (-2, 21, "trigger", "unsupported global runtime expression interval/=[]"),
                (-2, 153, "helper", "duplicate or unmapped global Helper fields: ['sprpriority']"),
                (-1, 19, "trigger", "unsupported global runtime expression symbol/command")]:
            c = rows(ir, n)[i-1]
            require(sum(g["file"] == c["file"] and g["line"] == c["line"] and
                        g["field"] == field and g["reason"] == reason for g in report["gaps"]) == 1,
                    "expected importer rejection missing")


def id_domain(expr):
    """Bound every creator ID over the two witnessed values, including missing-as-zero."""
    if expr == V27:
        return {0, 21250}
    if type(expr) in (int, float) and 0 <= expr <= 2147483647 and int(expr) == expr:
        return {int(expr)}
    if isinstance(expr, tuple) and len(expr) == 3 and expr[0] == "+" and V27 in expr[1:]:
        base = expr[2] if expr[1] == V27 else expr[1]
        require(type(base) in (int, float) and base <= 2147483647-21250, "unbounded offset")
        return {n + v for n in id_domain(base) for v in id_domain(V27)}
    raise ValueError("unproved Helper ID")


def opening_pause(ir):
    """First round, palette 12 only. No claim on the rest of the intro body."""
    require(d.config_sha([unique(ir, n) for n in (5900, 190, 191, 192)]) == OPENING,
            "opening prefix drift")
    first, branch = rows(ir, 5900)[3], rows(ir, 190)[1]
    require(first["type"] == branch["type"] == "changestate" and
            tree(first["condition"]) == ("=", "roundno", 1) and parsed(first, "value") == 190 and
            triggers(branch, "triggerall") == [
                ("||", ("||", ("=[]", "palno", 1, 2), ("=[]", "palno", 7, 8)), ("=", "palno", 12))]
            and triggers(branch, "trigger1") == [("=", "time", 0)] and parsed(branch, "value") == 192,
            "first-round palette branch")
    body = rows(ir, 192)
    pause = body[3]
    require([c["type"] for c in body] ==
            ["helper", "explod", "playsnd", "pause", "assertspecial", "playsnd", "changestate"]
            and parsed(body[0], "id") == V27 and parsed(body[0], "stateno") == 20000 and
            pause["semantics"] == NORMAL and tree(pause["condition"]) == ("=", "time", 0) and
            parsed(pause, "time") == parsed(pause, "movetime") == 120, "intro pause and mover grant")
    writers = [(s["number"], i) for s in ir["states"] for i, c in enumerate(s["controllers"], 1)
               if c["type"] in ("pause", "superpause") and parsed(c, "time") == 120]
    require(writers == [(192, 4)], "ambiguous opening pause")
    return int(parsed(pause, "time"))


def birth(ir, actor, peer):
    seq = rows(ir, -2)
    init, creator = seq[20], seq[152]
    require(actor and peer and all(
        isinstance(identity.get(k), str) and identity[k] for identity in (actor, peer)
        for k in ("authorName", "name")), "missing DEF identity")
    require(any(actor[k].casefold() != peer[k].casefold() for k in ("authorName", "name")),
            "same-character ID ordering is outside the human pair")
    require(d.config_sha([actor, peer]) == IDENTITIES, "unverified opponent or actor")
    single = ("&&", ("=", "numpartner", 0), ("=", "numenemy", 1))
    same = ("&&", ("=", ("", "enemy", "authorname"), (actor["authorName"],)),
            ("=", ("", "enemy", "name"), (actor["name"],)))
    require(triggers(init, "trigger1") == [single, ("!", same)], "unsupported identity branch")
    for i, c in enumerate(seq[20:24]):
        require(c["type"] == "varset" and c["semantics"] == NORMAL and
                triggers(c, "triggerall") == [("=[]", "roundstate", 1, 2), ("!", V27)] and
                parsed(c, "var(27)") == 21250+i, "v27 writer order")
    assignments, owners, resets = [], [], []
    expr = parsed(creator, "id")
    ids = id_domain(expr)
    for state in ir["states"]:
        for i, c in enumerate(state["controllers"], 1):
            site = (state["number"], i)
            if c["type"] == "helper" and ids.intersection(id_domain(parsed(c, "id"))):
                owners.append(site)
            if any(k == "var(27)" or (k == "v" and v == "27") for k, v in c["entries"]):
                assignments.append(site)
            if c["type"] == "varrangeset":
                resets.append(site)
    require(owners == [(-2, 153)] and assignments == [(-2, i) for i in range(21, 25)] and
            resets == [(5900, 2), (5900, 3)], "unaccounted ID alias or slot write")
    require(tree(rows(ir, 5900)[1]["condition"]) == ("=", "roundsexisted", 0) and
            parsed(rows(ir, 5900)[1], "value") == 0, "opening integer reset")
    fields = dict(creator["entries"])
    require(expr == ("+", 10000, V27) and tree(creator["condition"]) ==
            ("&&", ("!", ("var", 59)), ("=", ("numhelper", expr), 0)) and
            creator["stateDependencies"] == [12000] and fields["helpertype"] == "normal" and
            parsed(creator, "keyctrl") == 1 and creator["semantics"] ==
            {"persistent": "0", "ignorehitpause": "1"} and
            parsed(creator, "pausemovetime") == parsed(creator, "supermovetime") == 2147483647,
            "unproved creator")
    # compiler.go ignores persistent on negatives. Do not lower the raw 0 to a once flag.
    return dict(setOrdinal=21, idSlot=int(expr[2][1]), idValue=int(parsed(init, "var(27)")),
                helperOrdinal=153, idBase=int(expr[1]), helperState=int(parsed(creator, "stateno")),
                ignoreHitPause=fields["ignorehitpause"] == "1",
                pauseMoveTime=int(fields["pausemovetime"]), superMoveTime=int(fields["supermovetime"]))


def latch(ir):
    child = rows(ir, 12000)
    require(dict(unique(ir, 12000)["entries"]) == dict(type="S", anim="9999", ctrl="0"),
            "unexpected command helper header")
    parent = ("", "root", ("var", 12))
    require(len(child) == 27 and all(c["semantics"] == NORMAL for c in child) and
            child[0]["type"] == "destroyself" and tree(child[0]["condition"]) == ("", "root", ("var", 59))
            and all(c["type"] == "parentvarset" for c in child[1:22]), "competing child controls")
    key, = tree(child[19]["condition"])[2][2]
    require(tree(child[19]["condition"]) ==
            ("&&", ("&&", ("!", ("", "root", "ctrl")), ("!", parent)),
             ("=", ("", "root", "command"), (key,))) and
            parsed(child[19], "var(12)") == 30, "unproved command latch")
    require([c["type"] for c in child[22:]] ==
            ["varset", "varadd", "varset", "parentvarset", "varset"] and
            tree(child[22]["condition"]) == ("!=", ("var", 1), parent) and
            parsed(child[22], "var(1)") == parent and tree(child[23]["condition"]) == ("var", 1) and
            parsed(child[23], "var(2)") == 1 and all(
                tree(c["condition"]) == (">", ("var", 2), 10) and parsed(c, f"var({slot})") == 0
                for c, slot in zip(child[24:], (1, 12, 2))), "local and parent clear order")
    gate = rows(ir, -1)[18]
    require(gate["type"] == "changestate" and gate["semantics"] == NORMAL and
            triggers(gate, "triggerall") == [
                ("||", ("=", "command", (key,)), ("=", ("var", 12), 30)),
                ("!=", "statetype", ("A",)), ("!", ("var", 59)), ("=", "numproj", 0)] and
            triggers(gate, "trigger1")[0][1][1] == "ctrl" and parsed(gate, "value") == 1100,
            "unproved grounded Ctrl route")
    command, = [dict(c["entries"]) for c in ir["commands"] if dict(c["entries"])["name"] == f'"{key}"']
    options = [s for s in ir["otherSections"] if s["file"] == ir["sourceInfo"]["commandMember"]]
    require(set(command) == {"name", "command", "buffer.time"} and
            command["command"].replace(" ", "") == "~D,DF,F,x" and command["buffer.time"] == "10" and
            [c["title"] for c in options] == ["remap"] and dict(options[0]["entries"])["x"] == "x",
            "command defaults, binding or motion changed")
    # NewCommandList in the pinned engine sets 15 unless Defaults or this declaration overrides it.
    return dict(parentSlot=parent[2][1], parentValue=int(parsed(child[19], "var(12)")),
                timeout=int(tree(child[24]["condition"])[2]), bufferFrames=int(command["buffer.time"]),
                commandTime=15, commandOrdinal=19, targetState=int(parsed(gate, "value")))


def body_boundary(times, element, offset):
    require(all(type(t) is int and t > 0 for t in times) and
            1 <= element <= len(times) and 0 <= offset < times[element-1], "unproved AIR clock")
    return min(sum(times), sum(times[:element-1]) + offset)


def first_sound(ir, action):
    state = unique(ir, 1100)
    seq = state["controllers"]
    require(dict(state["entries"]) == dict(type="S", physics="S", movetype="A", ctrl="0",
            velset="0,0", anim="1100", sprpriority="2") and
            [c["type"] for c in seq] == ["playsnd", "playsnd", "projectile", "explod", "changestate"]
            and all(c["semantics"] == NORMAL for c in seq), "unsupported target body")
    sound = seq[0]
    require([k for k, _ in sound["entries"]] == ["type", "trigger1", "value"] and
            tree(sound["condition"]) == ("=", "time", 0), "unproved initial sound gate")
    match = re.fullmatch(r"S([0-9]+),([0-9]+)", dict(sound["entries"])["value"])
    require(match is not None and all(c["condition"]["kind"] == "legacy-animelem" and
            tree(c["condition"]) == ("=", 7, 1) for c in seq[1:4]) and
            tree(seq[4]["condition"]) == ("=", "animtime", 0) and action["loop_start"] is None,
            "first unproved action boundary")
    _, element, offset = tree(seq[1]["condition"])
    stop = body_boundary([f["time"] for f in action["frames"]], int(element), int(offset))
    # newPlaySndParams uses channel -1. This models the request only, with no sound asset.
    return dict(soundGroup=int(match[1]), soundNumber=int(match[2]), soundChannel=-1, bodyStopTime=stop)


def generate(ir, actor, peer, pins):
    action, = [a for a in ir["actions"] if a["action"] == 1100]
    graph = d.config_sha([unique(ir, n) for n in (-3, -2, -1, 12000, 1100)] + [ir["commands"], action])
    require(graph == GRAPH and not ir["airDiagnostics"], "source graph mismatch")
    return dict(schemaVersion=1, actorSha256=pins["standard"][ACTOR]["archiveSha256"],
                peerSha256=pins["standard"][PEER]["archiveSha256"], prefixSha256=graph,
                openingPauseTicks=opening_pause(ir),
                **birth(ir, actor, peer), **latch(ir), **first_sound(ir, action),
                dependencyClosed=False, finalLinked=False)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", nargs=5, type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    result = generate(*load(args.archives))
    with args.out.open("x", encoding="ascii", newline="\n") as out:
        out.write(json.dumps(result, indent=2, sort_keys=True) + "\n")
    print("Generated isolated command-helper slice. Both source states remain unlinked.")
