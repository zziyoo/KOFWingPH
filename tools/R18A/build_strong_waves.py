"""Import only Terry 1010/1060 into the existing player profiles.

The fixed archive is mandatory. No third-party scripts or assets are published.
Run against the verified formal player profiles; dry run is the default.
"""
from __future__ import annotations

import argparse
from copy import deepcopy
from fractions import Fraction
import hashlib
import json
from pathlib import Path
import struct
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/MugenImporter"))
from mugen_importer.air import parse_air
from mugen_importer.state200 import collision_boxes, fraction, normalized, require, unique
from mugen_importer.state_reentry import script_sections
from mugen_importer.state205215 import move_scope
from mugen_importer.state_power_wave import parse_helper_damage

ZIP_SHA = "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698"


def sha(data):
    return hashlib.sha256(data).hexdigest()


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def inspect(archive):
    require(sha(archive.read_bytes()) == ZIP_SHA, "Terry archive fingerprint mismatch")
    with zipfile.ZipFile(archive) as z:
        def member(name):
            return z.read(unique((n for n in z.namelist() if Path(n).name.lower() == name.lower()), name))
        files = {name: member(name) for name in ["Terry-KOF98.def", "Terry.cmd", "Terry-S.cns",
                 "Terry-2-3.cns", "Helper.cns", "Terry.air", "Terry.sff", "Terry.snd", "act01.act"]}
    actions, _ = parse_air(files["Terry.air"].decode("latin-1"))
    actions = {n: unique((a for a in actions if a["action"] == n), f"Action {n}")
               for n in [1000, 1010, 1020, 1050, 1060, 1070, 1071, 1075]}
    # Assert the actual routes, including Helper identity (not just an animation alias).
    commands = script_sections(files["Terry.cmd"])
    _, routes = move_scope(commands, -1)
    command = unique((s for s in commands if s.title == 'command' and
                      normalized(s.one('command', '')) == '~d,df,f,y'), 'strong 236C')
    _, latches = move_scope(script_sections(files['Helper.cns']), 99999)
    latch = unique((s for s in latches if s.values('var(11)') and normalized(s.one('type')) == 'varset'), 'strong latch')
    require(latch.one('var(11)') == '12' and command.one('name') in latch.one('trigger1'), 'strong command latch')
    decay = unique((s for s in latches if s.values('var(11)') and normalized(s.one('type')) == 'varadd'), 'strong latch decay')
    require(normalized(decay.one('var(11)')) == 'ifelse(command="holdy",-1,-4)', 'strong latch clock')
    states = script_sections(files["Terry-S.cns"])
    roots = {}
    for state in [1010, 1060]:
        route = unique((s for s in routes if s.one("value", "") == str(state)
                        and "var(59)!=1" in map(normalized, s.values("triggerall"))), f"human {state}")
        require(any("var(11)>0" in normalized(x) for x in route.values("triggerall")), "strong latch")
        require(any(command.one('name') in x for x in route.values('triggerall')), 'strong command route')
        definition, controls = move_scope(states, state)
        require(definition.one("anim") == str(state) and normalized(definition.one("poweradd")) == "floor(5*fvar(8))", "root entry")
        spawn = unique((s for s in controls if normalized(s.one("type")) == "helper"), "spawn")
        require(spawn.one("id") == "1010", "strong Helper ID")
        require(spawn.one("stateno") == ("1020" if state == 1010 else "1070"), "Helper state")
        durations = [f["time"] for f in actions[state]["frames"]]
        spawn_tick = sum(durations[:6]) + (1 if state == 1010 else 0)
        _, helper_controls = move_scope(states, 1020 if state == 1010 else 1070)
        kind = 'hitdef' if state == 1010 else 'projectile'
        strong_hits = [s for s in helper_controls if normalized(s.one('type')) == kind and
                       any(normalized(x) == 'var(1)=2' for x in s.values('trigger1') + s.values('triggerall'))]
        weak_hits = [s for s in helper_controls if normalized(s.one('type')) == kind and
                     any(normalized(x) == 'var(1)=1' for x in s.values('trigger1') + s.values('triggerall'))]
        require(len(strong_hits) == len(weak_hits) == (2 if state == 1010 else 1), 'strong HitDef branches')
        for strong, weak in zip(strong_hits, weak_hits, strict=True):
            normalized_fields = lambda s: [(k, normalized(v).replace('var(1)=2', 'var(1)=1'))
                                           for k, v in s.entries if k != 'damage']
            require(normalized_fields(strong) == normalized_fields(weak), 'independent strong HitDef differs from shared contract')
        normal, counter, chip = parse_helper_damage(strong_hits[0].one('damage'))
        speed = unique((s for s in helper_controls if normalized(s.one('type')) == 'velset' and
                        any(normalized(x) == 'var(1)=2' for x in s.values('trigger1'))), 'strong projectile speed')
        roots[state] = {"durations": durations, "spawnTick": spawn_tick,
                       "total": sum(durations), "threat": sum(durations[:7]),
                       "routeLine": route.line, "stateLine": definition.line, "spawnLine": spawn.line,
                       "commandLine": command.line, "commandFrames": int(command.one('time')),
                       "normalBase": normal, "counterBase": counter, "chipBase": chip,
                       "speedX": speed.one('x'), "hitDefLines": [s.line for s in strong_hits],
                       "hitDef": {k: strong_hits[0].one(k) for k in ['damage', 'getpower', 'givepower',
                           'ground.hittime', 'pausetime', 'guard.pausetime', 'guardflag', 'hitflag', 'sparkno', 'guard.sparkno']}}
    require("fvar(8)=15.625" in normalized(files["Terry-2-3.cns"].decode("latin-1")), "meter scale")
    return files, actions, roots


def sample(data, group, index):
    require(data[:12] == b"ElecbyteSnd\x00", "SND header")
    _, _, count, offset = struct.unpack_from("<HHII", data, 12)
    for _ in range(count):
        nxt, length, g, i = struct.unpack_from("<IIii", data, offset)
        if (g, i) == (group, index):
            wav = data[offset + 16:offset + 16 + length]
            require(len(wav) == length and wav[:4] == b"RIFF" and wav[8:12] == b"WAVE", "WAV sample")
            return wav
        offset = nxt
    raise AssertionError(f"missing SND {group},{index}")


def build(fighter, binding, mode, actions, roots):
    fighter, binding = deepcopy(fighter), deepcopy(binding)
    state, weak = (1010, 1000) if mode == "default" else (1060, 1050)
    move_id, weak_id = f"TerryPowerWave{state}", f"TerryPowerWave{weak}"
    entity_id = f"TerryStrongPowerWave{1020 if mode == 'default' else 1070}"
    parent = unique((m for m in fighter["moves"] if m["moveId"] == weak_id), "weak move")
    root = roots[state]
    command = deepcopy(unique((c for c in fighter["commands"] if c["commandId"] == parent["commandId"]), "weak command"))
    command.update(commandId=move_id, buttons=["HeavyPunch"])
    command['maxSequenceFrames'] = root['commandFrames']
    # Same audited 16-tick motion and Helper(99999) var(11) 12/-1/-4 latch.
    # Existing player keyboard tolerance remains a player policy, not native CMD evidence.
    fighter["commands"] = [c for c in fighter["commands"] if c["commandId"] != move_id] + [command]
    move = deepcopy(parent)
    move.update(moveId=move_id, commandId=move_id, displayName="强能量波",
                startupFrames=root["spawnTick"], activeFrames=1,
                recoveryFrames=root["total"] - root["spawnTick"] - 1,
                guardThreatFrames=root["threat"], powerGainOnStart=int(5 * Fraction('15.625')),
                actionBufferFrames=11, faceOpponentOnStart=True)
    boxes = collision_boxes(actions[state], 2, normalize_edges=True)
    move["hurtboxTimeline"] = [{"frames": duration, "boxes": [
        {"minX": fraction(x1), "maxX": fraction(x2), "minY": fraction(-y2), "maxY": fraction(-y1)}
        for x1, y1, x2, y2 in frame]} for duration, frame in zip(root["durations"], boxes, strict=True)]
    projectile = move["projectiles"][0]
    projectile.update(projectileTypeId=entity_id, speedX=fraction(root['speedX']))
    if mode == "default":
        # State 1010: VelSet 8, then VelMul .85 on every E5..E6 tick, before movement.
        first, last = sum(root["durations"][:4]), sum(root["durations"][:6])
        velocity = Fraction(8)
        move["positionSteps"] = []
        for tick in range(first, last):
            velocity *= Fraction(85, 100)
            move["positionSteps"].append({"frame": tick, "x": fraction(velocity)})
    else:
        # Strong 1060 uses the real 1071 box; do not copy the weak player's near-reach patch.
        span = deepcopy(projectile["timeline"]["hitSpans"][-1])
        span.update(firstFrame=1, lastFrame=300)
        for field in ["clashHitbox", "requiresTargetAheadOfOwner"]:
            span.pop(field, None)
        projectile["timeline"]["hitSpans"] = [span]
    for span in projectile["timeline"]["hitSpans"]:
        span["dynamicDamage"].update(normalBase=root['normalBase'], counterBase=root['counterBase'])
    # The strong CMD has the same var(1) cancel permissions, with its own command/latch.
    # Preserve existing weak routes; add a parallel destination, never widen the window.
    for source in fighter["moves"]:
        if source["moveId"] == move_id:
            continue
        cancels = source.get("cancels", [])
        source["cancels"] = [c for c in cancels if c["targetMoveId"] != move_id]
        for rule in cancels:
            if rule["targetMoveId"] == weak_id:
                source["cancels"].append({**deepcopy(rule), "targetMoveId": move_id})
        reserved = source.get("reservedCancels", [])
        if reserved:
            source["reservedCancels"] = [c for c in reserved if c["commandId"] != move_id]
            for rule in reserved:
                if rule["commandId"] == parent["commandId"]:
                    source["reservedCancels"].append({**deepcopy(rule), "commandId": move_id})
    fighter["moves"] = [m for m in fighter["moves"] if m["moveId"] != move_id] + [move]
    clip = f"state{state}"
    binding["clips"][clip] = {"action": state, "clock": "move", "loop": False}
    binding["moves"][move_id] = {phase: clip for phase in ["Startup", "Active", "Recovery"]}
    old_entity = parent["projectiles"][0]["projectileTypeId"]
    binding["clips"][f"projectile_{entity_id}"] = deepcopy(binding["clips"][f"projectile_{old_entity}"])
    if mode == "mode2":
        binding["clips"][f"projectileEnd_{entity_id}"] = {"action": 1075, "clock": "phase", "loop": False}
    binding["hitReactions"][entity_id] = deepcopy(binding["hitReactions"][old_entity])
    base = f"res://data/characters/terry98-mvp-d-{mode}/sounds/"
    binding.setdefault("moveSounds", {})[move_id] = [
        {"tick": 0, "sound": base + "strong-wave-voice.wav", "original": f"10,{20 if mode == 'default' else 40}"},
        {"tick": sum(root["durations"][:6]), "sound": base + "strong-wave-release.wav", "original": f"12,{2 if mode == 'default' else 3}"}]
    return fighter, binding


def migrate(root=ROOT, write=False):
    files, actions, roots = inspect(root / "local-mugen/terry.zip")
    report = {"zipSha256": ZIP_SHA, "sourceSha256": {k: sha(v) for k, v in files.items()},
              "roots": roots, "profiles": {}, "assets": {}}
    outputs = []
    for mode in ["default", "mode2"]:
        directory = root / f"data/characters/terry98-mvp-d-{mode}"
        manifest = read_json(directory / "manifest.json")
        for field, name in [("zip_sha256", None), ("air_sha256", "Terry.air"),
                            ("sff_sha256", "Terry.sff"), ("def_sha256", "Terry-KOF98.def"),
                            ("act_sha256", "act01.act")]:
            require(manifest["sources"][field] == (sha(files[name]) if name else ZIP_SHA), f"{mode} {field}")
        require(manifest['options']['palette'] == 'act/act01.act', f'{mode} palette selection')
        for sprite in manifest["sprites"]:
            require((directory / f"atlas-{sprite['region']['page']:03}.png").is_file(), "missing atlas")
        fighter_path, binding_path = directory / f"{mode}.fighter.json", directory / "binding.json"
        fighter, binding = build(read_json(fighter_path), read_json(binding_path), mode, actions, roots)
        for path, doc in [(fighter_path, fighter), (binding_path, binding)]:
            data = (json.dumps(doc, ensure_ascii=False, indent=2) + "\n").encode("utf-8-sig")
            report["profiles"][str(path.relative_to(root)).replace('\\', '/')] = sha(data)
            outputs.append((path, data))
        for name, g, i in [("voice", 10, 20 if mode == "default" else 40), ("release", 12, 2 if mode == "default" else 3)]:
            path = directory / f"sounds/strong-wave-{name}.wav"
            data = sample(files["Terry.snd"], g, i)
            report["assets"][str(path.relative_to(root)).replace('\\', '/')] = {"snd": f"{g},{i}", "sha256": sha(data)}
            outputs.append((path, data))
    # Finish all evidence checks before the first mutation.
    if write:
        for path, data in outputs:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    report = migrate(write=args.write)
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"write": args.write, "roots": report["roots"], "profiles": report["profiles"]}))
