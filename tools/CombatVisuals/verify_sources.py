"""Check the pinned, locally supplied sources. No artwork is loaded or exported."""
import argparse
import hashlib
import json
import re
from collections import Counter
from pathlib import Path
from zipfile import ZipFile

from import_palfx import compile_rule, require, unique_fields

ROOT = Path(__file__).resolve().parents[2]
TERRY = "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698"
MAIN = "TerryStrongRisingTackle"
SEATS = {MAIN, MAIN + "Mode1", MAIN + "Mode2"}
NEUTRAL = dict(time=1, add=[0] * 3, mul=[256] * 3, sinadd=[0] * 4, color=256, invertall=False)


def read_json(path):
    return json.loads(path.read_bytes(), object_pairs_hook=unique_fields)


def sources(path, digest):
    require(hashlib.sha256(path.read_bytes()).hexdigest() == digest, "archive SHA-256 mismatch")
    result = {}
    with ZipFile(path) as z:
        for name in z.namelist():
            key = name.rsplit("/", 1)[-1].lower()
            if key.endswith((".cns", ".cmd", ".air", ".def")):
                require(key not in result, "ambiguous source member")
                result[key] = z.read(name)
    return result


def lines(data):
    return [line.partition(b";")[0].strip().decode("latin1").lower() for line in data.split(b"\n")]


def check(data, pairs):
    text = lines(data)
    for i, wanted in pairs.items():
        require(re.sub(r"\s+", "", text[i - 1]) == wanted, f"source anchor mismatch on line {i}")


def air(data, action):
    active = seen = False
    durations = []
    for text in lines(data):
        if text.startswith("[begin action"):
            active = bool(re.fullmatch(rf"\[begin action\s+{action}\s*\]", text))
            if active:
                require(not seen, "duplicate AIR action")
                seen = True
        elif active and re.match(r"^-?\d+,", text):
            durations.append(int(text.split(",")[4]))
    require(durations, "missing AIR action")
    return durations


def values(rule):
    return {k: rule[k] for k in NEUTRAL}


def check_terry(path, roster, root):
    z = sources(path, TERRY)
    definition = z["terry-kof98.def"]
    members = [x.partition("=")[2].strip() for x in lines(definition)
               if re.match(r"^(?:cmd|cns|st(?:\d+|common)?)\s*=", x)]
    require(len(set(members)) == 11 and set(members) == {k for k in z if k.endswith((".cmd", ".cns"))},
            "unexpected Terry state files")
    counts = Counter()
    for member in members:
        for line in lines(z[member]):
            if line.startswith("palfx"):
                raise ValueError("unexpected hit PalFX field")
            match = re.fullmatch(r"type\s*=\s*(hitdef|projectile|palfx|modifyhitdef|modifyprojectile)", line)
            if match:
                counts[match[1]] += 1
    require(counts == {"hitdef": 131, "projectile": 2, "palfx": 9}, "controller inventory mismatch")
    check(definition, {21: "stcommon=common_kof.cns", 23: "anim=terry.air"})
    check(z["terry.cmd"], {1736: "type=changestate", 1737: "value=440"})
    check(z["terry-n.cns"], {1248: "[statedef440]", 1256: "anim=440", 1273: "type=hitdef",
                             1308: "fall.recover=1"})
    common = z["common_kof.cns"]
    check(common, {1803: "type=null", 1808: "value=5210", 1937: "type=changestate",
                   1942: "value=5201", 2069: "type=changestate", 2071: "value=5120",
                   2189: "trigger1=sysvar(2)=[1,12]", 2190: "value=5110",
                   2197: "value=5120", 2343: "anim=5200"})
    resets = []
    for state, type_line, phase in [(5120, 2222, "Wakeup"), (5201, 2358, "Tech")]:
        # Reuse the strict independent Time=0 parser. No MoveStarted rule is emitted.
        rule, proof = compile_rule(common, dict(fighter=MAIN, move=str(state), event="MoveStarted", state=state))
        require(values(rule) == NEUTRAL and proof["typeLine"] == type_line and
                proof["fields"] == {"time": type_line + 2}, "expected neutral one-tick replacement")
        resets.append(dict(state=state, typeLine=type_line, phase=phase, **values(rule)))
    times = {a: air(z["terry.air"], a) for a in (440, 5120, 5200)}
    require(times[440] == [2, 4, 4, 8, 8, 7, 7] and sum(times[5120]) == 25 and sum(times[5200]) == 28,
            "unexpected Terry timing")
    require({f for f, item in roster.items() if not item["hidden"]} == SEATS, "review new production fighters")
    for fighter in SEATS:
        data = read_json(root / roster[fighter]["fighterPath"].removeprefix("res://"))
        require(data["fighterId"] == fighter, "wrong fighter")
        move, = [x for x in data["moves"] if x["moveId"] == "TerryCrouchHeavyKick440"]
        reaction = move["attacks"][0]["launchReaction"]
        require([move[k] for k in ("startupFrames", "activeFrames", "recoveryFrames")] == [10, 8, 22]
                and reaction["wakeupFrames"] == sum(times[5120])
                and reaction["groundTech"]["durationFrames"] == sum(times[5200]), "recheck recovery bindings")
    return dict(archive=TERRY, controllers=counts, hitPaletteFields=0,
                fighters=sorted(SEATS), recovery=resets, excludedAirRecovery=5210)


def preview(path, slug, state, roster, root):
    info = read_json(root / f"docs/r17/sources/{slug}.json")
    fighter = info["fighterId"]
    require(roster[fighter]["hidden"], "review newly playable fighter")
    z = sources(path, info["archiveSha256"])
    if state == 1105:
        check(z["kyo-orochitype.def"], {29: "st2=kyo-98-s.cns"})
        check(z["kyo-98.cmd"], {687: "type=changestate", 688: "value=1100"})
        source = z["kyo-98-s.cns"]
        check(source, {203: "type=changestate", 205: "value=1105",
                       217: "anim=1105", 278: "trigger1=time=0"})
        require(air(z["kyo-98.air"], state)[:2] == [3, 5], "AIR 1105 mismatch")
        expected_line, literal = 277, 1
    else:
        check(z["krizalid.def"], {16: "st4=krizalid_n3.cns"})
        check(z["krizalid_n.cmd"], {1190: "type=changestate", 1191: "value=3500"})
        source = z["krizalid_n3.cns"]
        check(source, {1433: "triggerall=movecontact", 1439: "value=3505",
                       1575: "triggerall=movecontact", 1581: "value=3510", 1659: "anim=3510",
                       1825: "type=palfx", 1826: "trigger1=time=18", 1836: "trigger1=animelem=9"})
        require(sum(air(z["krizalid_n.air"], state)[:8]) == 54, "AIR 3510 mismatch")
        expected_line, literal = 1835, 3
    rule, proof = compile_rule(source, dict(fighter=fighter, move=str(state), event="Hit", state=state))
    require(proof["typeLine"] == expected_line and proof["invertallLiteral"] == literal, "HitDef mismatch")
    return dict(fighter=fighter, state=state, controller="HitDef", **values(rule))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("terry", "kyo", "krizalid"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    roster = {x["fighterId"]: x for x in read_json(ROOT / "data/roster.json")["characters"]}
    terry = check_terry(args.terry, roster, ROOT)
    samples = [preview(args.kyo, "kyo-orochi", 1105, roster, ROOT),
               preview(args.krizalid, "krizalid", 3510, roster, ROOT)]
    fixture = read_json(ROOT / "tests/CombatVisuals/source-previews.json")
    require(fixture == dict(version=1, previewOnly=samples), "preview fixture differs from pinned sources")
    print(json.dumps(dict(terry=terry, previewOnly=samples), indent=2))


if __name__ == "__main__":
    main()
