"""Build hidden R17 integration profiles from source AIR/CNS and existing JSON formats.

These are provisional interface fixtures, not complete MUGEN state-machine translations.
Source expressions are preserved in the audit and never evaluated with Python eval.
"""
from __future__ import annotations
import argparse
import ast
import copy
from fractions import Fraction
import json
from pathlib import Path
import re
from PIL import Image
from import_characters import ROOT, CHARACTERS, save_json, digest
from mugen_importer.reaction_bindings import from_archive


# R17 preview approvals are separate from the character-independent importer.
APPROVED = {
    'clone-zero-2000': '1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4',
    'krizalid': 'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2',
    'kyo-orochi': 'f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb',
    'rugal-2002': '1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390',
}


def number(text):
    node = ast.parse(text.strip(), mode='eval').body
    def value(n):
        if isinstance(n, ast.Constant) and isinstance(n.value, (int, float)):
            return Fraction(str(n.value))
        if isinstance(n, ast.UnaryOp) and isinstance(n.op, (ast.UAdd, ast.USub)):
            return value(n.operand) * (-1 if isinstance(n.op, ast.USub) else 1)
        if isinstance(n, ast.BinOp) and isinstance(n.op, (ast.Add, ast.Sub, ast.Mult, ast.Div)):
            a, b = value(n.left), value(n.right)
            if isinstance(n.op, ast.Add): return a + b
            if isinstance(n.op, ast.Sub): return a - b
            if isinstance(n.op, ast.Mult): return a * b
            return a / b
        raise ValueError(f'nonconstant source expression {text}')
    return value(node)


def frac(value):
    n = value if isinstance(value, Fraction) else Fraction(str(value))
    return {'numerator': n.numerator, 'denominator': n.denominator}


def fields(section):
    return {f['key']: f['value'] for f in section['fields']}


def states(parsed):
    result = {}
    for file in parsed:
        owner = None
        for section in file['sections']:
            match = re.fullmatch(r'statedef\s+(-?\d+)', section['section'], re.I)
            if match:
                owner = int(match[1])
                if owner >= 0:
                    result.setdefault(owner, {'source': file['path'], 'line': section['line'],
                                              'header': fields(section), 'controllers': []})
            elif owner is not None and owner >= 0:
                result[owner]['controllers'].append(section)
    return result


def boxes_by_frame(action):
    defaults = {1: [], 2: []}
    result = []
    events = {}
    for item in action['collisions']:
        events.setdefault(item['before_frame'], []).append(item['source'])
    for index, frame in enumerate(action['frames']):
        overrides = {}
        targets = {}
        for line in events.get(index, []):
            count = re.fullmatch(r'clsn([12])(default)?\s*:\s*(\d+)', line, re.I)
            if count:
                kind = int(count[1])
                target = defaults if count[2] else overrides
                target[kind] = []
                targets[kind] = target[kind]
                continue
            box = re.fullmatch(r'clsn([12])\s*\[\s*\d+\s*\]\s*=\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)', line, re.I)
            if box:
                kind, left, top, right, bottom = map(int, box.groups())
                if kind not in targets:
                    raise ValueError(f'orphan AIR collision declaration {line}')
                if right > left and bottom > top:
                    targets[kind].append((left, right, -bottom, -top))
        result.append({kind: copy.deepcopy(overrides.get(kind, defaults[kind])) for kind in (1, 2)})
    return result


def json_box(box):
    return {name: frac(value) for name, value in zip(('minX', 'maxX', 'minY', 'maxY'), box)}


def extract_sprite(directory, manifest, key, output):
    sprite = next((s for s in manifest['sprites'] if (s['group'], s['image']) == key), None)
    if sprite is None:
        raise ValueError(f'missing identity sprite {key}')
    r = sprite['region']
    image = Image.open(directory / f'atlas-{r["page"]:03}.png').convert('RGBA')
    image.crop((r['x'], r['y'], r['x'] + r['w'], r['y'] + r['h'])).save(output)


def build(visual_id, fighter_id, name, downloads=None):
    directory = ROOT / 'data/characters' / visual_id
    manifest = json.loads((directory / 'manifest.json').read_text(encoding='utf-8'))
    parsed = json.loads((ROOT / 'local-mugen/r17/parsed' / f'{visual_id}.json').read_text(encoding='utf-8'))
    if manifest['character'] != visual_id or manifest['sources']['zip_sha256'] != APPROVED[visual_id]:
        raise ValueError(f'{visual_id}: unreviewed preview source')
    archive = next(a for v, _, _, a, _ in CHARACTERS if v == visual_id)
    reactions = from_archive((downloads or Path.home() / 'Downloads') / archive, manifest)
    save_json(ROOT / 'local-mugen/r17/reactions' / f'{visual_id}.json', reactions)
    source_states = states(parsed)
    actions = {}
    for action in manifest['actions']:
        actions.setdefault(action['action'], action)
    constants = {}
    for file in parsed:
        for section in file['sections']:
            if section['section'].lower() in ('velocity', 'movement', 'size'):
                for key, v in fields(section).items():
                    constants.setdefault(key, v)
    first = lambda key: number(constants[key].split(',')[0])
    jump = abs(number(constants['jump.neu'].split(',')[1]))
    gravity = first('yaccel')
    # Small-hop and asymmetric air movement need source-controller translation. Keep the
    # explicit integration choice visible in the acceptance, never label it final tuning.
    fighter = {'schemaVersion': 2, 'fighterId': fighter_id, 'displayName': name,
        'useCommandPriority': True, 'movement': {
            'walkForwardSpeed': frac(first('walk.fwd')), 'walkBackwardSpeed': frac(abs(first('walk.back'))),
            'preJumpFrames': frac(max(1, sum(max(0, f['time']) for f in actions[40]['frames']))),
            'shortHopInitialVelocity': frac(jump / 2), 'highJumpInitialVelocity': frac(jump),
            'jumpGravity': frac(gravity), 'horizontalJumpSpeed': frac(abs(first('jump.fwd'))),
            'velocityBeforeGravity': True},
        'groundBodyWidths': {'front': frac(first('ground.front')), 'back': frac(first('ground.back'))},
        'airBodyWidths': {'front': frac(first('air.front')), 'back': frac(first('air.back'))},
        'commands': [], 'moves': []}
    binding = {'schemaVersion': 2, 'visualId': visual_id, 'scale': 1.0, 'fallback': 'idle',
               'clips': {}, 'states': {}, 'moves': {}, 'moveSounds': {}}
    clip_actions = {'idle': 0, 'walk': 20, 'walk_back': 21, 'crouch': 11, 'pre_jump': 40,
        'jump': 41, 'jump_forward': 42, 'jump_back': 43, 'run': 100, 'back_dash': 105,
        'guard': 150, **{key: clip['action'] for key, clip in reactions['clips'].items()},
        'hurt': 5000, 'air_hurt': 5050,
        'knockdown': 5110, 'wakeup': 5120, 'launch_AirTech': 5210}
    for clip, action_id in clip_actions.items():
        if action_id in actions and any(f['sprite_index'] is not None for f in actions[action_id]['frames']):
            binding['clips'][clip] = {'action': action_id, 'loop': clip in ('idle', 'walk', 'walk_back', 'crouch', 'run')}
    missing = []
    if visual_id == 'clone-zero-2000':
        binding['clips']['crouch'] = {'action': 0, 'silhouetteColor': '#ff00ff'}
        missing.append('正确下蹲美术缺失。AIR 11 使用站立帧，外部下蹲 GIF 属于古力查力度。以本角色紫色剪影明确占位。')
    basic = [200, 210, 220, 230] if visual_id in ('rugal-2002', 'clone-zero-2000') else [200, 210, 230, 240]
    crouch = [400, 410, 420, 430] if visual_id in ('rugal-2002', 'clone-zero-2000') else [400, 410, 430, 440]
    air = [600, 610, 620, 630] if visual_id in ('rugal-2002', 'clone-zero-2000') else [600, 610, 630, 640]
    audit = []
    for stance, numbers, allowed in [('5', basic, 'Standing'), ('2', crouch, 'Crouching'), ('j', air, 'Airborne')]:
        # MUGEN x/y/a/b are A/C/B/D in NewKOF's A/B/C/D terminology.
        for state_no, button, label in zip(numbers, ['LightPunch', 'HeavyPunch', 'LightKick', 'HeavyKick'], ['A', 'C', 'B', 'D']):
            state = source_states.get(state_no)
            if state is None: missing.append(f'State {state_no} 缺失'); continue
            anim_text = state['header'].get('anim', '')
            if not anim_text.isdigit() or int(anim_text) not in actions:
                missing.append(f'State {state_no} 动态或缺失 anim={anim_text}'); continue
            action_id = int(anim_text)
            action = actions[action_id]
            if not action['frames']: continue
            frame_boxes = boxes_by_frame(action)
            ticks, schedule, hurt_spans = [], [], []
            for i, f in enumerate(action['frames']):
                duration = f['time'] if f['time'] > 0 else (1 if f['time'] == -1 else 0)
                for _ in range(duration):
                    ticks.append(frame_boxes[i]); schedule.append(i)
                if duration and frame_boxes[i][2]:
                    hurt_spans.append({'frames': duration, 'boxes': [json_box(b) for b in frame_boxes[i][2]]})
            active = [i for i, b in enumerate(ticks) if b[1]]
            start, end = (max(1, active[0]), active[-1]) if active else (1, 1)
            end = max(start, end)
            total = max(len(ticks), end + 2)
            move_id, command_id = f'{fighter_id}Normal{state_no}', stance + label
            command = {'commandId': command_id, 'directions': ['Down'] if stance == '2' else [],
                       'buttons': [button], 'maxSequenceFrames': 20, 'buttonToleranceFrames': 3,
                       'priority': 5, 'bufferLifetimeFrames': 8, 'chargeHoldFrames': 0, 'chargeReleaseToleranceFrames': 3}
            if stance == '2': command['matchHeldDirection'] = True
            move = {'moveId': move_id, 'displayName': f'{command_id}（接入验证）', 'commandId': command_id,
                    'actionBufferFrames': 11, 'allowedFrom': allowed, 'startupFrames': start, 'activeFrames': end-start+1,
                    'recoveryFrames': total-end-1, 'attacks': [], 'cancels': [], 'throws': [], 'projectiles': []}
            if stance == '2': move['returnsToCrouch'] = True
            # Damage/condition expressions are left unresolved. Visual actions can still
            # validate their own input, clock, atlas and state mappings without fake damage.
            hitdefs = [s for s in state['controllers'] if fields(s).get('type', '').lower() == 'hitdef']
            audit.append({'moveId': move_id, 'state': state_no, 'source': state['source'], 'line': state['line'],
                'action': action_id, 'duration': len(ticks), 'hitdefs': hitdefs,
                'status': 'visual-only-no-hitbox',
                'pending': '翻译 HitDef 条件、动态伤害、受击速度/摩擦及取消关系，并以原版动态记录验收。'})
            fighter['commands'].append(command); fighter['moves'].append(move)
            clip = f'move_{state_no}'
            binding['clips'][clip] = {'action': action_id, 'clock': 'move', 'loop': False,
                                      'frameSchedule': schedule or [0]}
            binding['moves'][move_id] = {phase: clip for phase in ('Startup', 'Active', 'Recovery')}
            sounds = []
            for controller in state['controllers']:
                values = fields(controller)
                triggers = [f['value'].lower() for f in controller['fields'] if f['key'].startswith('trigger')]
                if values.get('type', '').lower() != 'playsnd' or len(triggers) != 1: continue
                sample = re.fullmatch(r'[sS](\d+)\s*,\s*(\d+)', values.get('value', ''))
                trigger = re.fullmatch(r'animelem\s*=\s*(\d+)', triggers[0])
                at_time = re.fullmatch(r'time\s*=\s*(\d+)', triggers[0])
                if not sample or not (trigger or at_time): continue
                if trigger:
                    frame = int(trigger[1]) - 1
                    if frame >= len(action['frames']): continue
                    tick = sum(max(0, f['time']) for f in action['frames'][:frame])
                else:
                    tick = int(at_time[1])
                path = directory / f'audio/{sample[1]}-{sample[2]}.wav'
                if path.exists(): sounds.append({'tick': tick, 'sound': f'res://data/characters/{visual_id}/audio/{path.name}',
                                                 'original': f'{sample[1]},{sample[2]}'})
            if sounds: binding['moveSounds'][move_id] = sounds
    for pose, action_id in [('standing', 0), ('crouching', 11)]:
        boxes = boxes_by_frame(actions[action_id])[0][2]
        if not boxes: raise ValueError(f'{visual_id} missing {pose} source Clsn2')
        fighter.setdefault('groundHurtboxes', {})[pose] = [json_box(b) for b in boxes]
    for key, name_out in [((9000, 0), 'portrait.png'), ((9000, 1), 'full-body.png')]:
        extract_sprite(directory, manifest, key, directory / name_out)
    save_json(directory / 'binding.json', binding)
    save_json(directory / 'fighter.json', fighter)
    save_json(ROOT / 'data/fighters/r17' / f'{fighter_id}.json', fighter)
    save_json(ROOT / 'tools/R17/profiles' / f'{visual_id}.binding.json', binding)
    state_clips = {'Standing': 'idle', 'Walking': 'walk', 'Crouching': 'crouch',
        'PreJump': 'pre_jump', 'Airborne': 'jump', 'Running': 'run', 'BackDash': 'back_dash',
        'Hitstun': 'hurt', 'AirHitstun': 'air_hurt', 'Blockstun': 'guard',
        'Knockdown': 'knockdown', 'Wakeup': 'wakeup', 'Startup': 'idle',
        'Active': 'idle', 'Recovery': 'idle'}
    state_clips.update(reactions['states'])
    presentation = {'schemaVersion': 1, 'fighterId': fighter_id, 'visualId': visual_id,
        'animations': [{'name': clip, 'loop': settings.get('loop', False), 'framesPerStep': 1,
            'frames': [{'width': 40, 'height': 110, 'offsetX': 0, 'offsetY': 0, 'rotation': 0, 'color': '#ff00ff'}]}
            for clip, settings in binding['clips'].items()],
        'states': {state: clip if clip in binding['clips'] else 'idle' for state, clip in state_clips.items()},
        'moves': {move_id: {phase.lower(): stages[phase] for phase in ('Startup', 'Active', 'Recovery')}
                  for move_id, stages in binding['moves'].items()}}
    save_json(ROOT / 'data/presentation' / f'{fighter_id}.json', presentation)
    resources = {'fighterId': fighter_id, 'visualId': visual_id,
        'files': [{'path': p.relative_to(directory).as_posix(), 'bytes': p.stat().st_size,
                   'sha256': digest(p.read_bytes())} for p in sorted(directory.rglob('*'))
                  if p.is_file() and p.suffix != '.import' and p.name != 'resource-list.json'],
        'referencedSounds': sorted({s['sound'] for sounds in binding['moveSounds'].values() for s in sounds}),
        'archiveSha256': manifest['sources']['zip_sha256']}
    save_json(directory / 'resource-list.json', resources)
    save_json(ROOT / 'docs/r17/resources' / f'{visual_id}.json', resources)
    save_json(ROOT / 'docs/r17/characters' / f'{visual_id}.json', {
        'fighterId': fighter_id, 'visualId': visual_id, 'status': 'hidden-integration-preview',
        'completeCombatAccepted': False, 'originalDataMissing': False, 'normalActions': audit,
        'missingResources': missing, 'diagnostics': manifest['diagnostics'],
        'provisionalChoices': ['普通技仅动作/输入验证，无攻击判定、伤害、取消或投技。',
            '小跳初速临时使用本角色高跳初速的一半，水平跳跃暂复用前跳速度。',
            '尚未翻译无限动画的结束条件，预览用 1 tick 保持帧。',
            '尚未接入跑动、急退、AB/CD、必杀、投技、MAX及超必杀配置。'],
        'totalSourceStates': len(source_states), 'totalActions': len(actions),
        'atlasPages': len(list(directory.glob('atlas-*.png'))),
        'filesBytes': sum(p.stat().st_size for p in directory.rglob('*') if p.is_file() and p.suffix != '.import')})
    return {'fighterId': fighter_id, 'displayName': name, 'displayNameZh': name,
        'subtitle': 'R17 INTEGRATION PREVIEW', 'subtitleZh': 'R17 接入验证 · 招式未验收',
        'mode': 'R17 preview', 'fighterPath': f'res://data/fighters/r17/{fighter_id}.json',
        'visualId': visual_id, 'portrait': f'res://data/characters/{visual_id}/portrait.png',
        'fullBody': f'res://data/characters/{visual_id}/full-body.png', 'hidden': True}


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--preview-roster', type=Path)
    ap.add_argument('--downloads', type=Path, default=Path.home() / 'Downloads')
    args = ap.parse_args()
    entries = [build(v, f, n, args.downloads) for v, f, n, _, _ in CHARACTERS]
    roster_path = ROOT / 'data/roster.json'
    roster = json.loads(roster_path.read_text(encoding='utf-8'))
    ids = {e['fighterId'] for e in entries}
    roster['characters'] = [e for e in roster['characters'] if e['fighterId'] not in ids] + entries
    save_json(roster_path, roster)
    if args.preview_roster:
        preview = copy.deepcopy(roster)
        for e in preview['characters']: e['hidden'] = False
        save_json(args.preview_roster, preview)
    print('built four hidden integration profiles; no final combat/balance acceptance claimed')


if __name__ == '__main__':
    main()
