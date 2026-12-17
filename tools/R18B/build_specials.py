"""Import the four audited R18-B specials into both existing Terry player profiles.

Dry run by default. Uses only the fixed, locally authorized source archive and
verifies both modes completely before writing. Existing moves keep their data.
"""
from __future__ import annotations

import argparse
from copy import deepcopy
from fractions import Fraction
import json
from pathlib import Path
import re
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
sys.path.insert(0, str(ROOT / 'tools/R18A'))
from build_strong_waves import ZIP_SHA, read_json, sample, sha
from mugen_importer.air import parse_air
from mugen_importer.state200 import collision_boxes, fraction, normalized, require, unique, read_terry_archive
from mugen_importer.state205215 import move_scope
from mugen_importer.state_reentry import script_sections
from mugen_importer.state_power_wave import launch_reaction, source_action

STATES = (1100, 1110, 1300, 1310)
BUTTONS = {1100: 'LightPunch', 1110: 'HeavyPunch', 1300: 'LightKick', 1310: 'HeavyKick'}
NAMES = {1100: '弱突进拳', 1110: '强突进拳', 1300: '弱跃进踢', 1310: '强跃进踢'}


def move_id(state):
    return f'Terry{"BurnKnuckle" if state < 1200 else "CrackShoot"}{state}'


def inspect(archive):
    zip_sha, members, contents = read_terry_archive(archive)
    require(zip_sha == ZIP_SHA, 'Unreviewed archive')
    with zipfile.ZipFile(archive) as z:
        raw = lambda name: z.read(unique((n for n in z.namelist() if Path(n).name.lower() == name.lower()), name))
        scripts = {n: raw(n) for n in ['Terry-S.cns', 'Helper.cns', 'Terry-2-3.cns', 'Terry.snd', 'act01.act']}
    require('fvar(8)=15.625' in normalized(scripts['Terry-2-3.cns'].decode('latin-1')), 'Meter scale changed')
    actions, _ = parse_air(contents['anim'].decode('latin-1'))
    selected = {n: source_action(actions, n) for n in (*STATES, 1101, 1105, 1115, 1305, 1315,
                                                     5100, 5101, 5120, 5035, 5170)}
    cmd = script_sections(contents['cmd'])
    _, routes = move_scope(cmd, -1)
    states = script_sections(scripts['Terry-S.cns'])
    _, latch_controls = move_scope(script_sections(scripts['Helper.cns']), 99999)
    roots = {}
    for state, button, latch in [(1100, 'x', 12), (1110, 'y', 13), (1300, 'a', 18), (1310, 'b', 19)]:
        route = unique((s for s in routes if s.one('value', '') == str(state) and
                        'var(59)!=1' in map(normalized, s.values('triggerall'))), f'Human route {state}')
        require(set(map(normalized, route.values('triggerall'))) == {
            'var(59)!=1', '!ishelper', 'roundstate=2', 'statetype!=a',
            normalized(f'command={unique((s for s in cmd if s.title == "command" and normalized(s.one("command", "")) == "~d,db,b," + button), "214 command").one("name")}||helper(99999),var({latch})>0')}, f'{state} route gate')
        require([normalized(route.one(k)) for k in ('trigger1', 'trigger2', 'trigger3')] ==
                ['ctrl||stateno=40||(stateno=[100,101])||var(2)>=1', 'var(1)=1', 'var(1)=2'], 'Special entry permission')
        command = unique((s for s in cmd if s.title == 'command' and normalized(s.one('command', '')) == '~d,db,b,' + button), '214 command')
        var = f'var({latch})'
        latch_set = unique((s for s in latch_controls if s.values(var) and normalized(s.one('type')) == 'varset'), 'Input latch')
        latch_decay = unique((s for s in latch_controls if s.values(var) and normalized(s.one('type')) == 'varadd'), 'Latch decay')
        require(latch_set.one(var) == '12' and command.one('name') in latch_set.one('trigger1'), 'Input latch source')
        require(normalized(latch_decay.one(var)) == f'ifelse(command="hold{button}",-1,-4)', 'Input decay')
        definition, controls = move_scope(states, state)
        durations = selected[state][1]
        landing = sum(durations)
        require(definition.one('anim') == str(state) and definition.one('velset') == '0,0' and
                definition.one('physics') == 'N' and definition.one('facep2') == '1', 'Root motion state')
        entry_meter = re.fullmatch(r'floor\((\d+)\*fvar\(8\)\)', normalized(definition.one('poweradd')))
        require(entry_meter is not None, 'Entry power formula')
        vel = unique((s for s in controls if normalized(s.one('type')) == 'velset'), 'Flight velocity')
        gravity = unique((s for s in controls if normalized(s.one('type')) == 'veladd'), 'Flight gravity')
        expected_takeoff = 'animelem=7' if state < 1200 else 'animelem=3,=2'
        require(normalized(vel.one('trigger1')) == expected_takeoff, 'Takeoff trigger')
        require(normalized(gravity.one('trigger1')) == ('animelem=7,>0' if state < 1200 else 'animelem=3,>2'), 'Gravity trigger')
        takeoff = sum(durations[:6]) if state < 1200 else sum(durations[:2]) + 2
        transition = unique((s for s in controls if normalized(s.one('type')) == 'changestate'), 'Natural exit')
        require(transition.one('value') == str(state+5) and normalized(transition.one('trigger1')) == 'animtime=0', 'Landing transition')
        follow, follow_controls = move_scope(states, state + 5)
        require(follow.one('anim') == str(state+5) and follow.one('velset') == '0,0', 'Landing resets velocity')
        reset_y = unique((s for s in follow_controls if normalized(s.one('type')) == 'posset'), 'Landing height')
        require(reset_y.one('y') == '0' and normalized(reset_y.one('trigger1')) == 'time=0', 'Landing height reset')
        hits = [s for s in controls if normalized(s.one('type')) == 'hitdef' and s.one('attr', '')]
        require(len(hits) == (1 if state < 1200 else 3), 'HitDef count')
        expected_damage = ({1100: 'floor((ifelse(var(6),23,18)-var(21))*fvar(7)),floor(1*fvar(7))',
                            1110: 'floor((ifelse(var(6),30,22)-var(21))*fvar(7)),floor(1*fvar(7))',
                            1300: 'floor(((10-var(21))/var(23))*fvar(7)),floor(1*fvar(7))',
                            1310: 'floor(((11-var(21))/var(23))*fvar(7)),floor(1*fvar(7))'})[state]
        for h in hits:
            require(normalized(h.one('damage')) == expected_damage, f'{state} damage expression')
            for k, v in {'attr': 'a,sa', 'guardflag': 'ma', 'hitflag': 'maf', 'ground.hittime': '17',
                         'air.hittime': '12', 'yaccel': '.5', 'fall.recover': '1', 'fall.recovertime': '600',
                         'givepower': 'floor(1*fvar(8)),floor(1*fvar(8))'}.items():
                require(normalized(h.one(k)) == v, f'{state} unsupported {k}')
            require(h.one('fall' if state < 1200 else 'air.fall') == '1', 'Fall flag')
            require(normalized(h.one('getpower')) == ('floor(7*fvar(8)),floor(7*fvar(8))' if state < 1200 else 'floor(2*fvar(8)),floor(2*fvar(8))'), 'Contact power')
        react = launch_reaction(contents['stcommon'], selected, hits[0], fall_field='fall' if state < 1200 else 'air.fall')
        # The established player ground-tech contract is independent of a move's input buffer.
        react['groundTech'] = {'durationFrames': 28, 'initialSpeed': fraction(8), 'inputBufferFrames': 5,
                               'slideFrames': 16, 'velocityRetention': fraction(Fraction(17, 20))}
        roots[state] = {'stateLine': definition.line, 'routeLine': route.line, 'commandLine': command.line,
                        'latchLine': latch_set.line, 'decayLine': latch_decay.line, 'hitDefLines': [h.line for h in hits],
                        'commandFrames': int(command.one('time')), 'button': button, 'modeGate': 'all',
                        'durations': durations, 'landingDurations': selected[state+5][1],
                        'takeoffTick': takeoff, 'landingTick': landing,
                        'forwardVelocity': vel.one('x'), 'upwardVelocity': str(-Fraction(vel.one('y'))),
                        'gravity': gravity.one('y'), 'entryPower': int(int(entry_meter[1]) * Fraction('15.625')),
                        'hitDef': [{k: v for k, v in h.entries if not k.startswith('trigger')} for h in hits],
                        'launchReaction': react,
                        'controllers': [{'line': s.line, 'type': s.one('type')} for s in controls]}
    return {'zipSha256': zip_sha, 'members': members, 'sourceSha256': {n: sha(v) for n, v in scripts.items()},
            'roots': roots}, selected, scripts


def hurtboxes(action):
    durations = [f['time'] for f in action['frames']]
    return [{'frames': d, 'boxes': [{'minX': fraction(x0), 'maxX': fraction(x1),
                                    'minY': fraction(-y1), 'maxY': fraction(-y0)}
                                   for x0, y0, x1, y1 in boxes]}
            for d, boxes in zip(durations, collision_boxes(action, 2, normalize_edges=True), strict=True)]


def attacks(state, root, action):
    durations = root['durations']
    boxes = collision_boxes(action, 1, normalize_edges=True)
    first = sum(durations[:6]) if state < 1200 else sum(durations[:2])
    result, tick = [], 0
    normal, counter = {1100: (18, 23), 1110: (22, 30), 1300: (10, 10), 1310: (11, 11)}[state]
    for element, (d, frame) in enumerate(zip(durations, boxes, strict=True)):
        for x0, y0, x1, y1 in frame:
            require(tick >= first, 'AIR attack before the HitDef')
            react = root['launchReaction']
            hit_pause, guard_pause = (13, 11) if state < 1200 else (10, 8)
            row = {'offsetForward': fraction(Fraction(x0+x1, 2)), 'offsetUp': fraction(Fraction(-y0-y1, 2)),
                   'halfWidth': fraction(Fraction(x1-x0, 2)), 'halfHeight': fraction(Fraction(y1-y0, 2)),
                   'firstActiveFrame': tick-first, 'lastActiveFrame': tick+d-1-first,
                   'height': 'Mid', 'damage': 0,
                   'dynamicDamage': {'normalBase': normal, 'counterBase': counter, 'useContactDivisor': state >= 1300, 'useVariance': True},
                   'dynamicGuardDamage': {'normalBase': 1, 'counterBase': 1, 'useContactDivisor': False, 'useVariance': False},
                   'contactGroup': 1 if state < 1200 else element-1, 'contactOnEdge': True,
                   'hitstunFrames': 19, 'blockstunFrames': 18, 'groundHitReaction': 'HeavyLow' if state < 1200 else 'Heavy',
                   'groundKnockback': fraction(0 if state < 1200 else Fraction(21, 2)),
                   'groundKnockbackFriction': fraction(Fraction(63, 40)), 'blockKnockback': fraction(Fraction(21, 2)),
                   'launchVelocityX': fraction(Fraction(9, 2)), 'launchVelocityY': fraction(Fraction(13, 2)),
                   'launchGravity': fraction(Fraction(1, 2)), 'launchReaction': deepcopy(react),
                   'knockdownFrames': react['impactFrames'] + react['lieDownFrames'], 'wakeupFrames': react['wakeupFrames'],
                   'launchOnAirborneOnly': state >= 1300, 'rejectsLyingTargets': True,
                   'hitstopFrames': hit_pause,
                   'hitstopByOutcome': {'hit': {'attackerFrames': hit_pause-2, 'defenderFrames': hit_pause},
                                        'block': {'attackerFrames': guard_pause, 'defenderFrames': guard_pause}},
                   'getPowerHit': 109 if state < 1200 else 31, 'getPowerGuard': 109 if state < 1200 else 31,
                   'givePowerHit': 15, 'givePowerGuard': 15}
            result.append(row)
        tick += d
    return result, first, max(r['lastActiveFrame'] for r in result)+1


def build(fighter, binding, mode, audit, selected):
    fighter, binding = deepcopy((fighter, binding))
    added = {move_id(s) for s in STATES}
    fighter['commands'] = [c for c in fighter['commands'] if c['commandId'] not in added]
    fighter['moves'] = [m for m in fighter['moves'] if m['moveId'] not in added]
    weak_wave = unique((m for m in fighter['moves'] if m['moveId'] == ('TerryPowerWave1000' if mode == 'default' else 'TerryPowerWave1050')), 'Existing weak wave')
    template_command = unique((c for c in fighter['commands'] if c['commandId'] == weak_wave['commandId']), 'Existing special input policy')
    # These source CMD entries have the same var(1) entry permissions as the existing wave.
    for source in fighter['moves']:
        cancels = [r for r in source.get('cancels', []) if r['targetMoveId'] not in added]
        source['cancels'] = cancels + [{**deepcopy(r), 'targetMoveId': move_id(s)}
                                    for r in cancels if r['targetMoveId'] == weak_wave['moveId'] for s in STATES]
        reserved = source.get('reservedCancels')
        if reserved is not None:
            reserved = [r for r in reserved if r['commandId'] not in added]
            source['reservedCancels'] = reserved + [{**deepcopy(r), 'commandId': move_id(s)}
                                                  for r in reserved if r['commandId'] == weak_wave['commandId'] for s in STATES]
    for state in STATES:
        root, mid = audit['roots'][state], move_id(state)
        command = deepcopy(template_command)
        command.update(commandId=mid, directions=['Down', 'DownBack', 'Back'], buttons=[BUTTONS[state]],
                       maxSequenceFrames=root['commandFrames'])
        fighter['commands'].append(command)
        rows, first, active = attacks(state, root, selected[state][0])
        total = root['landingTick'] + sum(root['landingDurations'])
        move = {'moveId': mid, 'commandId': mid, 'displayName': NAMES[state], 'allowedFrom': 'GroundIdle',
                'startupFrames': first, 'activeFrames': active, 'recoveryFrames': total-first-active,
                'actionBufferFrames': 5, 'powerGainOnStart': root['entryPower'], 'faceOpponentOnStart': True,
                'attacks': rows, 'cancels': [], 'throws': [], 'projectiles': [],
                'hurtboxTimeline': hurtboxes(selected[state][0]) + hurtboxes(selected[state+5][0]),
                'guardThreatFrames': first+active,
                'airMotion': {'takeoffFrame': root['takeoffTick'], 'landingFrame': root['landingTick'],
                              'forwardVelocity': fraction(root['forwardVelocity']), 'upwardVelocity': fraction(root['upwardVelocity']),
                              'gravity': fraction(root['gravity']), 'horizontalRetention': fraction(1)}}
        if state == 1100:
            move['airMotion']['clampAtGround'] = True
        if state >= 1300:
            move['positionSteps'] = [{'frame': sum(root['durations'][:i]), 'x': fraction(8)} for i in (1, 2)]
            move['contactResetTicks'] = [sum(root['durations'][:i]) for i in (3, 4, 5)]
        fighter['moves'].append(move)
        for n in (state, state+5):
            binding['clips'][f'state{n}'] = {'action': n, 'clock': 'move', 'loop': False}
        binding['moves'][mid] = {phase: f'state{state}' for phase in ('Startup', 'Active', 'Recovery')}
        binding.setdefault('moveTimelines', {})[mid] = [{'startTick': 0, 'clip': f'state{state}'},
                                                      {'startTick': root['landingTick'], 'clip': f'state{state+5}'}]
        reaction_source = weak_wave['projectiles'][0]['projectileTypeId'] if state < 1200 else 'TerryCrouchHeavyPunch410'
        binding['hitReactions'][mid] = {**deepcopy(binding['hitReactions'][reaction_source]),
                                        'zeroBasedLaunchClock': True}
        base = f'res://data/characters/terry98-mvp-d-{mode}/sounds/'
        voice = f'r18b-voice-{1100 if state < 1200 else 1300}.wav'
        sound = f'r18b-motion-{1100 if state < 1200 else 1300}.wav'
        cues = [{'tick': 0 if state < 1200 else 1, 'sound': base+voice,
                 'original': f'10,{(21 if state < 1200 else 23) + (20 if mode == "mode2" else 0)}'},
                {'tick': sum(root['durations'][:5 if state < 1200 else 2]), 'sound': base+sound,
                 'original': '12,4' if state < 1200 else '12,6'},
                {'tick': root['landingTick'], 'sound': base+'r18b-land.wav', 'original': '4,0'}]
        if state >= 1300 and mode == 'default':
            cues.append({'tick': 20, 'sound': base+'r18b-kick-follow.wav', 'original': '10,24'})
        binding.setdefault('moveSounds', {})[mid] = sorted(cues, key=lambda c: c['tick'])
        if state < 1200:
            binding['clips']['r18bBurnFlame'] = {'action': 1101, 'clock': 'phase', 'loop': True}
            binding.setdefault('effects', {})[mid] = [{'tick': first, 'clip': 'r18bBurnFlame', 'offsetX': 0,
                                                     'offsetY': 0, 'layer': 5, 'duration': root['landingTick']-first,
                                                     'followOwner': True}]
    return fighter, binding


def migrate(root=ROOT, write=False):
    audit, selected, files = inspect(root / 'local-mugen/terry.zip')
    outputs, report = [], {**audit, 'profiles': {}, 'assets': {}}
    for mode in ['default', 'mode2']:
        directory = root / f'data/characters/terry98-mvp-d-{mode}'
        manifest = read_json(directory/'manifest.json')
        for field, expected in [('zip_sha256', ZIP_SHA), ('air_sha256', audit['members']['anim']['sha256']),
                                ('sff_sha256', audit['members']['sprite']['sha256']),
                                ('def_sha256', audit['members']['def']['sha256']), ('act_sha256', sha(files['act01.act']))]:
            require(manifest['sources'][field] == expected, f'{mode} source fingerprint {field}')
        require(manifest['options']['palette'] == 'act/act01.act', 'Palette')
        sprite_keys = {(s['group'], s['image']) for s in manifest['sprites']}
        for n in (*STATES, 1101, 1105, 1115, 1305, 1315):
            require(all((f['group'], f['image']) in sprite_keys for f in selected[n][0]['frames']), f'{mode} missing Action {n} sprites')
        for page in {s['region']['page'] for s in manifest['sprites']}:
            require((directory/f'atlas-{page:03}.png').is_file(), 'Missing atlas')
        fpath, bpath = directory/f'{mode}.fighter.json', directory/'binding.json'
        fighter, binding = build(read_json(fpath), read_json(bpath), mode, audit, selected)
        for path, doc in [(fpath, fighter), (bpath, binding)]:
            data = (json.dumps(doc, ensure_ascii=False, indent=2)+'\n').encode('utf-8-sig')
            report['profiles'][str(path.relative_to(root)).replace('\\', '/')] = sha(data)
            outputs.append((path, data))
        samples = [('r18b-voice-1100.wav', 10, 41 if mode == 'mode2' else 21),
                   ('r18b-voice-1300.wav', 10, 43 if mode == 'mode2' else 23),
                   ('r18b-motion-1100.wav', 12, 4), ('r18b-motion-1300.wav', 12, 6), ('r18b-land.wav', 4, 0)]
        if mode == 'default':
            samples.append(('r18b-kick-follow.wav', 10, 24))
        for name, group, index in samples:
            data, path = sample(files['Terry.snd'], group, index), directory/'sounds'/name
            report['assets'][str(path.relative_to(root)).replace('\\', '/')] = {'snd': f'{group},{index}', 'sha256': sha(data)}
            outputs.append((path, data))
    if write:
        for path, data in outputs:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
    return report


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--write', action='store_true')
    parser.add_argument('--report', type=Path, required=True)
    args = parser.parse_args()
    report = migrate(write=args.write)
    args.report.parent.mkdir(parents=True, exist_ok=True)
    args.report.write_text(json.dumps(report, ensure_ascii=True, indent=2)+'\n', encoding='utf-8')
    print('Verified 8 mode slots and source resources.' + (' Wrote profiles.' if args.write else ' Dry run.'))
