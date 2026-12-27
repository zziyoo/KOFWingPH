"""D7 source-only review. Does not infer a hit, execute controllers or admit a route."""
from collections import Counter
import re

from real_dependencies import ACTOR, PEER, d, ledger, require, unique
from hit_source import NORMAL, boxes, parsed, tree
from mugen_importer.expressions import parse_expression
from mugen_importer.source_ir import trigger_expression

COUNTER = "Krizalid"
ALWAYS = {"ignorehitpause": "1", "persistent": "1"}


def rows(ir, n):
    return unique(ir, n)["controllers"]


def triggers(row, key):
    return [tree(parse_expression(v).document()) for k, v in row["entries"] if k == key]


def contains(node, value):
    return node == value or isinstance(node, tuple) and any(contains(n, value) for n in node[1:])


def groups(seq, expected):
    """Check each numbered group separately, including repeated AND clauses."""
    all_count = group_count = numbered_count = 0
    for c in seq:
        entries = c["entries"]
        counts = Counter(k for k, _ in entries if k.startswith("trigger"))
        all_count += counts.pop("triggerall", 0)
        require(counts and set(counts) == {f"trigger{i}" for i in range(1, len(counts)+1)}
                and trigger_expression(entries).document() == c["condition"]
                and not any(":=" in v for _, v in entries), "trigger groups")
        group_count += len(counts)
        numbered_count += sum(counts.values())
    hp = [c["semantics"] for c in seq]
    require(all(h in (NORMAL, ALWAYS, dict(NORMAL, persistent="0"), dict(ALWAYS, persistent="0"))
                for h in hp), "controller policy")
    ih = sum(h["ignorehitpause"] == "1" for h in hp)
    once = [i for i, h in enumerate(hp, 1) if h["persistent"] == "0"]
    both = [i for i in once if hp[i-1]["ignorehitpause"] == "1"]
    require((len(seq), all_count, group_count, numbered_count, ih, once, both) == expected,
            "prefix inventory")
    return dict(controllers=len(seq), triggerAll=all_count, groups=group_count,
                numberedClauses=numbered_count, ignoreHitPause=ih, persistentZero=once,
                persistentZeroIgnoringHitPause=both)


def minus_three(ir, seq):
    """Necessary gates only. Neither the variable values nor RNG consumption follow from these."""
    ai = seq[0]
    require([c["type"] for c in seq] == ["varset"]*8 + ["changestate"]*158 and
            ai["semantics"] == ALWAYS and parsed(ai, "var(59)") == 11 and
            triggers(ai, "triggerall") == [("!", ("var", 59)), ("=[]", "roundstate", 1, 2)] and
            triggers(ai, "trigger18") == [("numhelper", ("var", 27)),
                                          ("", ("helper", ("var", 27)), ("var", 59))],
            "activation gate")
    commands = set()
    for i in range(1, 18):
        group, = triggers(ai, f"trigger{i}")
        require(group[0] == group[1][0] == "||", "command disjunction")
        for term in (group[1][1], group[1][2], group[2]):
            require(term[:2] == ("=", "command") and len(term[2]) == 1, "command operand")
            commands.add(term[2][0])
    declared = Counter(dict(c["entries"])["name"].strip('"') for c in ir["commands"])
    require(len(commands) == 51 and all(declared[k] == 1 for k in commands), "command coverage")
    require(tree(seq[1]["condition"]) == ("=", "roundstate", 2) and
            parsed(seq[1], "fvar(39)") == 0 and
            [parsed(c, "fvar(5)") for c in seq[2:4]] == [1, 0] and
            [parsed(c, "fvar(6)") for c in seq[4:8]] == [1, 2, 3, 0], "early writes")
    for n in (191, 192):
        helper = rows(ir, n)[0]
        require(helper["type"] == "helper" and parsed(helper, "id") == ("var", 27)
                and parsed(helper, "stateno") == 20000, "activation helper")
    require([parsed(c, "var(59)") for c in rows(ir, 20000) if c["type"] == "varset"]
            == [("-", 1), 1], "helper activation writes")

    human = (("var", 59), ("fvar", 39))
    disabled = ("&&", human[0], ("!", ("fvar", 34)))
    # These first conjuncts all fail IF var(59) and fvar(39) are both zero.
    zero = {human[0], ("||", *human), disabled, ("||", disabled, human[1]),
            ("&&", ("||", (">=", human[0], 10), human[1]), (">", ("var", 35), 5))}
    extra = (">=", "numenemy", 2)
    team = {extra, ("&&", extra, ("=", "numpartner", 1)),
            ("&&", ("=", "numenemy", 1), ("=", "numpartner", 1))}
    for i, c in enumerate(seq[8:], 9):
        first = triggers(c, "triggerall")[0]
        require(first in (team if 119 <= i <= 137 else zero), "unproved transition guard")
    destinations = {ledger.literal(c) for c in seq[8:]}
    random = sum(contains(tree(c["condition"]), "random") for c in seq)
    require(len(destinations) == 53 and None not in destinations and random == 156,
            "earlier transition dependencies")
    return dict(activationCommands=len(commands), helperState=20000, conditionalZeroGates=139,
                teamGates=19, distinctLiteralTargets=len(destinations), randomConditions=random)


def self_state(ir, seq, roles):
    for c, index in zip(seq, (30, 31, 32, 35, 36, 37, 38)):
        require(c["type"] == "varset" and c["semantics"] == NORMAL and tree(c["condition"]) == 1
                and parsed(c, f"fvar({index})") == (1 if index < 35 else 100), "before SelfState")
    c, helper = seq[7:9]
    require(c["type"] == "selfstate" and c["line"] == 57 and c["semantics"] == ALWAYS and
            [k for k, _ in c["entries"]] ==
            ["type", "triggerall", "triggerall", "trigger1", "value", "ignorehitpause"] and
            triggers(c, "triggerall") == [("=", "palno", 12), "movereversed"] and
            triggers(c, "trigger1") == [("!", "ishelper")] and ledger.literal(c) is None and
            helper["type"] == "destroyself" and helper["semantics"] == ALWAYS and
            tree(helper["condition"]) == ("&&", "movereversed", "ishelper"), "root vs helper")
    crouch, air = [("=", "statetype", (kind,)) for kind in ("C", "A")]
    require(parsed(c, "value") == ("+", ("+", 150, ("*", crouch, 2)), ("*", air, 4)),
            "dynamic target")
    # SelfState without a redirect selects this actor's state table, not the attacker's.
    for number in (150, 152, 154, 151, 153, 50):
        state = unique(ir, number)
        require(roles[state["file"]] == "STCOMMON" and
                all(c["file"] == state["file"] for c in state["controllers"]), "owner domain")
    for number, kind, action in ((150, "S", 155), (152, "C", 151)):
        state = unique(ir, number)
        header = {k: v.replace(" ", "") for k, v in state["entries"]}
        body = state["controllers"]
        require(header == dict(type=kind, movetype="H", physics="N", velset="0,0") and
                [r["type"] for r in body] ==
                ["changeanim", "changestate", "statetypeset", "statetypeset", "statetypeset", "forcefeedback"]
                and all(r["semantics"] == NORMAL for r in body) and tree(body[0]["condition"]) == 1
                and parsed(body[0], "value") == action and tree(body[1]["condition"]) == "hitshakeover"
                and parsed(body[1], "value") == ("+", 151, ("*", 2, crouch))
                and dict(unique(ir, number+1)["entries"])["anim"] == str(action), "ground route")
        animation, = [a for a in ir["actions"] if a["action"] == action]
        require(animation["frames"], "ground action")
    jump, = rows(ir, 154)
    require(dict(unique(ir, 154)["entries"]) == dict(type="A", physics="A") and
            jump["type"] == "changestate" and jump["semantics"] == NORMAL and
            tree(jump["condition"]) == ("=", "time", 0) and ledger.literal(jump) == 50 and
            parsed(jump, "ctrl") == 1, "air route")
    return dict(ordinal=8, pal=12, rootOnly=True, requiresReversal=True, owner="self",
                dynamic=True, targets=[150, 152, 154], bodyIgnoresHitPause=False,
                groundActions=[155, 151], followups=[151, 153, 50], admitted=False)


def indirect(ir, seq):
    """Inspect dependencies across the cut. A failed #8 does not make this prefix inert."""
    require([c["type"] for c in seq[10:16]] ==
            ["nothitby", "poweradd", "defencemulset", "lifeadd", "powerset", "lifeadd"] and
            all(contains(tree(c["condition"]), ("=", "palno", 12)) for c in seq[10:16]) and
            all(contains(tree(c["condition"]), ("var", 53)) for c in seq[12:15]) and
            [parsed(c, "var(53)") for c in seq[153:155]] == [0, 1] and
            [tree(c["condition"]) for c in seq[153:155]] ==
            [(op, ("/", ("*", 100, "life"), "lifemax"), 25) for op in (">", "<=")],
            "prior-frame health gate")
    require([parsed(c, "var(27)") for c in seq[20:24]] == list(range(21250, 21254)) and
            [parsed(c, "var(9)") for c in seq[30:32]] == [1, 0], "helper id and attack gates")
    rng = seq[32]
    random = [i for i, c in enumerate(seq, 1) if contains(tree(c["condition"]), "random")]
    require(rng["type"] == "varrandom" and tree(rng["condition"]) == 1 and
            rng["semantics"] == ALWAYS and parsed(rng, "v") == 50 and
            dict(rng["entries"])["range"].replace(" ", "") == "95,105" and random == [52, 53]
            and all(seq[i-1]["type"] == "playsnd" for i in random), "RNG dependencies")
    helpers = [(i, parsed(c, "stateno")) for i, c in enumerate(seq, 1) if c["type"] == "helper"]
    child = seq[152]
    child_id = ("+", 10000, ("var", 27))
    require(helpers == [(55, 10100), (152, 10000), (153, 12000)] and
            all(rows(ir, n) for _, n in helpers) and parsed(child, "id") == child_id and
            parsed(child, "keyctrl") == 1 and tree(child["condition"]) ==
            ("&&", ("!", ("var", 59)), ("=", ("numhelper", child_id), 0)), "child route")
    writes = [c for c in rows(ir, 12000) if c["type"] == "parentvarset"]
    require(len(writes) == 22 and all("var(12)" in dict(c["entries"]) for c in writes),
            "parent effects")
    require(triggers(seq[164], "triggerall") == [("var", 52)] and
            [c["type"] for c in seq[164:167]] == ["varset", "varadd", "varset"] and
            [parsed(c, "var(51)") for c in seq[164:167]] == [1, 1, 0] and
            tree(seq[165]["condition"]) == ("var", 51) and
            tree(seq[166]["condition"]) == (">", ("var", 51), 10), "command exception gate")
    remote = seq[171]
    require(remote["type"] == "targetlifeadd" and
            all(contains(tree(remote["condition"]), t) for t in
                (("var", 45), ("=", "numtarget", 1), ("<", "stateno", 2000))) and
            contains(parsed(remote, "value"), ("", "target", ("gethitvar", "damage"))),
            "target dependency")
    # Directional HUD effects do not have identical predicates in the two seats.
    for left, right in ((56, 60), (71, 76), (72, 77), (87, 88), (96, 97)):
        for side, index in enumerate((left, right), 1):
            c = seq[index-1]
            require(c["type"] == ("explod" if index < 80 else "removeexplod") and
                    ("=", "teamside", side) in triggers(c, "triggerall"), "side-specific effect")
    require(not contains(tree(seq[70]["condition"]), "power") and
            contains(tree(seq[75]["condition"]), "power"), "power gate asymmetry")
    return dict(randomWrite=33, randomConditions=random, helpers=[[i, int(n)] for i, n in helpers],
                parentWritesFrom12000=len(writes), targetLife=172)


def command(ir, node, button):
    name, = node
    cmd, = [dict(c["entries"]) for c in ir["commands"] if dict(c["entries"])["name"].strip('"') == name]
    require(cmd["command"] == button and cmd["time"] == "1", "input binding")


def contact(ir, n, element):
    header = dict(unique(ir, n)["entries"])
    size, = [dict(sec["entries"]) for sec in ir["otherSections"] if sec["title"] == "size"]
    require([header[k] for k in ("type", "movetype", "physics", "anim", "ctrl")] ==
            ["S", "A", "S", str(n), "0"] and not ir["sourceInfo"].get("localcoord")
            and all(float(size[k]) == 1 for k in ("xscale", "yscale")), "contact axes")
    action, = [a for a in ir["actions"] if a["action"] == n]
    frames = action["frames"]
    require(frames[element-1]["time"] > 0, "inactive element")
    return boxes(action, 1)[element-1], sum(f["time"] for f in frames[:element-1])


def attack(ir):
    gate = rows(ir, -1)[36]
    keys, posture, human, distance = triggers(gate, "triggerall")
    require(ledger.literal(gate) == 200 and keys[0] == "&&" and keys[1][:2] == ("=", "command")
            and keys[2][:2] == ("!=", "command") and posture == ("!=", "statetype", ("A",))
            and human == ("!", ("var", 59)) and distance == (">=", "p2bodydist x", 23)
            and triggers(gate, "trigger1") == [("||", "ctrl", ("=[]", "stateno", 100, 101))], "attack input")
    command(ir, keys[1][2], "x")
    command(ir, keys[2][2], "/$D")
    hit = rows(ir, 200)[2]
    require(hit["type"] == "hitdef" and hit["semantics"] == NORMAL and
            tree(hit["condition"]) == ("&&", ("!", ("var", 9)), ("=", 4, 1)) and
            hit["condition"]["args"][1]["kind"] == "legacy-animelem" and
            dict(hit["entries"])["attr"].replace(" ", "") == "S,NA", "attack window")
    area, start = contact(ir, 200, 4)
    require(start == 5, "attack offset")
    return area


def counter(ir):
    gate = rows(ir, -1)[73]
    keys, = triggers(gate, "triggerall")
    require(gate["type"] == "changestate" and ledger.literal(gate) == 250 and keys[0] == "||"
            and keys[1][:2] == keys[2][:2] == ("=", "command")
            and triggers(gate, "trigger1") == [("=", "statetype", ("S",)), "ctrl"]
            and triggers(gate, "trigger2") == [("=", "stateno", 100)], "counter input")
    command(ir, keys[1][2], "b+y")
    command(ir, keys[2][2], "c")
    hit, rev = rows(ir, 250)[5:7]
    fields = {k: v.replace(" ", "") for k, v in rev["entries"]}
    require(hit["type"] == "hitdef" and tree(hit["condition"]) == ("=", 3, 0)
            and rev["type"] == "reversaldef" and rev["semantics"] == NORMAL
            and rev["condition"]["kind"] == "legacy-animelem" and tree(rev["condition"]) == ("=", 1, 0)
            and fields["reversal.attr"] == "SCA,NA,SA" and fields["pausetime"] == "12,12"
            and fields["numhits"] == "0" and not fields.keys() & {"p1stateno", "p2stateno", "redirectid"},
            "counter window")
    area, start = contact(ir, 250, 1)
    require(start == 0, "counter offset")
    return area


def root(ir, roles):
    lists = {n: rows(ir, n) for n in (-3, -2, -1)}
    orders = {n: [f"{roles[c['file']]}@{c['line']}" for c in seq] for n, seq in lists.items()}
    for n, alias, count in ((-3, "ST2", 166), (-2, "ST1", 249), (-1, "CMD", 57)):
        require(len(set(orders[n])) == len(orders[n]) == count and
                all(site.startswith(alias + "@") for site in orders[n]), "source order")
    early, prefix, cmds = lists[-3], lists[-2][:189], lists[-1]
    require(all(c["type"] == "changestate" and ledger.literal(c) is not None for c in cmds) and
            [c["type"] for c in lists[-2][189:192]] == ["varadd", "varset", "changestate"] and
            ledger.literal(lists[-2][191]) == 5050 and
            Counter(c["type"] for c in prefix if c["type"].startswith("var")) ==
            dict(varset=52, varadd=10, varrandom=1) and
            [c["type"] for c in prefix if c["type"] in ("selfstate", "changestate")] == ["selfstate"],
            "cut boundary")
    # No direct literal reference to the later counter in this prefix. This does not
    # exclude engine effects, redirected controllers or arbitrary helper execution.
    prior = early + prefix
    require(not any(re.search(r"\bvar\s*\(\s*0*8\s*\)", k+" "+v, re.I)
                    for c in prior for k, v in c["entries"]) and
            [(k, v) for c in prior for k, v in c["entries"] if k in ("v", "fv")] == [("v", "50")],
            "prefix counter reference")
    parent = [c for st in ir["states"] for c in st["controllers"]
              if c["type"] in ("parentvarset", "parentvaradd")]
    require(len(parent) == 36 and all(
        sum(bool(re.fullmatch(r"f?var\(\d+\)", k)) for k, _ in c["entries"]) == 1 and
        not {"var(8)", "v", "fv"}.intersection(dict(c["entries"])) for c in parent),
        "direct parent counter write")
    inventory = {
        "minusThree": groups(early, (166, 1639, 367, 661, 1, [], [])),
        "minusTwoPrefix": groups(prefix, (189, 236, 433, 673, 163, [47, 55, 152, 153], [55, 152, 153])),
        "minusOne": groups(cmds, (57, 227, 269, 272, 0, [], [])),
    }
    return dict(orders=orders, inventory=inventory, activation=minus_three(ir, early),
                selfState=self_state(ir, prefix, roles), indirect=indirect(ir, prefix))


def verify_rejection(sources, air, missing, ir):
    """Require the real post-archive blocker and all four phase sets in every D mode."""
    site = rows(ir, -2)[7]
    targets = {150, 152, 154, 5050}
    inherited = ("anim", "unproved inherited animation entry: ordered, source-neutral or "
                 "object-owned entry requires a separate clock proof")
    pins = d.references()
    for mode in ("standard", "ordered", "neutral"):
        policy, domain = d.policy_for(ACTOR), d.domain_for(mode)
        pin = pins[mode][ACTOR]
        require(d.config_sha(policy) == pin["policySha256"] and
                d.config_sha(domain) == pin["sourceDomainSha256"], "unexpected import mode")
        fighter, binding, report = d.batch.compile_character(
            sources, air, policy, ACTOR, ACTOR.lower(), source_domain=domain)
        d.batch.apply_archive_gaps(fighter, binding, report, missing)
        gaps = report["gaps"]
        local = [(g["field"], g["reason"]) for g in gaps
                 if g["file"] == site["file"] and g["line"] == site["line"]]
        require(local == [("global", "unconverted global controller or dynamic route: selfstate")],
                "unexpected SelfState admission")
        phases = report["phaseCoverage"]
        for phase in ("parsed", "locallyGenerated", "dependencyClosed", "finalLinked"):
            actual = targets.intersection(phases[phase]["root"])
            require(actual == (targets if phase == "parsed" else set()), "unexpected root coverage")
        for n in targets:
            first = next(g for g in gaps if g.get("state") == n)
            expected = (("ordered-route", "unsupported ChangeState attributes for ordered route")
                        if mode == "ordered" and n == 154 else inherited)
            require((first["field"], first["reason"]) == expected, "first state blocker")


def review(paths):
    """Return only ordinal aliases, aggregate counts and structural checks for the five pinned ZIPs."""
    paths = list(paths)
    require(len(paths) == 5 and all(p.is_file() and not p.is_symlink() and p.suffix.lower() == ".zip"
                                    for p in paths), "five ordinary archives required")
    pins = d.references()["standard"]
    archives = {d.batch.digest(p): p for p in paths}
    require(len(archives) == 5 and set(archives) == {pin["archiveSha256"] for pin in pins.values()},
            "archive set")
    counts, external = {}, []
    for label, pin in pins.items():
        path = archives[pin["archiveSha256"]]
        d.verify_zip(path, label, pin)
        sources, air, missing, origin = d.batch.archive_inputs(path)
        require(origin["definitionSha256"] == pin["definitionSha256"] and
                origin["zipSha256"] == pin["archiveSha256"], "origin changed")
        if missing:
            require([m["field"] for m in missing] == ["stcommon"], "archive gap")
            external.append(label)
        ir = d.build_ir(sources, air)
        types = Counter(c["type"] for st in ir["states"] for c in st["controllers"])
        counts[label] = types["reversaldef"]
        if label in (ACTOR, PEER):
            # Include unparsed text in the negative check. This covers only DEF-referenced
            # character inputs. Engine and external system scripts need separate witnesses.
            whole = "\n".join(sources.values()).lower()
            require(not missing and set(ir["sourceInfo"]["stateCompilerMembers"]) == set(sources)
                    and not re.search(r"\b(?:reversaldef|reversal\s*\.\s*attr|modifyreversaldef|"
                                      r"modifyplayer|movehitset)\b", whole)
                    and len(re.findall(r"\bmovereversed\b", whole)) == (2 if label == ACTOR else 0),
                    "possible reversal writer")
        if label == ACTOR:
            require(len(ir["parseIssues"]) == 4 and not ir["airDiagnostics"] and
                    {g["line"] for g in ir["parseIssues"]} == {11823, 11828, 11986, 11991}, "actor parse")
            roles = {member: key.upper() for key, member in origin["dependencies"].items()}
            result = root(ir, roles)
            strike = attack(ir)
            verify_rejection(sources, air, missing, ir)
        elif label == PEER:
            require(not ir["parseIssues"], "peer parse")
        elif label == COUNTER:
            require(len(ir["parseIssues"]) == 8 and len(ir["airDiagnostics"]) == 1, "counter parse")
            reversal = counter(ir)
    require(counts == {"Terry98": 2, PEER: 0, "KyoOrochiType": 8, ACTOR: 0, COUNTER: 3}
            and set(external) == {"KyoOrochiType", COUNTER}, "five-package scope")
    # Static positive-area Clsn1 overlap at opposite facing and equal baseline only.
    # The observed tick and actual reversal come from the engine, never from this test.
    require(any(max(x, 80-r) < min(z, 80-l) and max(y, t) < min(w, b)
                for x, y, z, w in strike for l, t, r, b in reversal), "standing attack geometry")
    return dict(**result, reversalDefs=counts, missingCommon=sorted(external),
                noPackageWriter=[ACTOR, PEER], standing=dict(attack=200, counter=250,
                gap=80, attackOverlap=True, counterParseIssues=8, counterAirDiagnostics=1,
                provesRuntime=False))
