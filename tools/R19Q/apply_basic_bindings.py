"""Apply source-derived basic-state clip bindings to the four R17 preview characters.

Run after tools/R17/build_profiles.py.  Every added clip maps to an AIR action that
exists in the authorized source archive and resolves to a real sprite; decisions that
depend on source state text (air guard, run stop, back-dash landing) are read from the
parsed CNS instead of being hard-coded by character name.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/R17'))
from import_characters import CHARACTERS  # noqa: E402

BINDING_KEY_ORDER = ['schemaVersion', 'visualId', 'scale', 'fallback',
                     'clips', 'states', 'moves', 'moveSounds']


def format_binding(document: dict) -> bytes:
    keys = [k for k in BINDING_KEY_ORDER if k in document] + [k for k in document if k not in BINDING_KEY_ORDER]
    lines = ['{']
    for index, key in enumerate(keys):
        value = document[key]
        if key in ('clips', 'states', 'moves', 'moveSounds') and isinstance(value, dict):
            encoded = json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':'))
        else:
            encoded = json.dumps(value, ensure_ascii=False, separators=(',', ':'))
        lines.append('  ' + json.dumps(key) + ': ' + encoded + (',' if index < len(keys) - 1 else ''))
    lines.append('}')
    return ('\n'.join(lines) + '\n').encode('utf-8')


def format_presentation(document: dict) -> bytes:
    return (json.dumps(document, ensure_ascii=False, indent=2) + '\n').encode('utf-8')


def source_states(parsed: list[dict]) -> dict[int, dict]:
    states: dict[int, dict] = {}
    for file in parsed:
        owner = None
        for section in file['sections']:
            match = re.fullmatch(r'statedef\s+(-?\d+)', section['section'], re.I)
            if match:
                owner = int(match[1])
                if owner >= 0:
                    header = {}
                    for field in section['fields']:
                        header.setdefault(field['key'], field['value'])
                    states.setdefault(owner, {'path': file['path'], 'line': section['line'],
                                              'header': header, 'controllers': []})
            elif owner is not None and owner >= 0 and section['section'].lower().startswith('state'):
                states[owner]['controllers'].append(section)
    return states


def header_values(state: dict) -> dict[str, str]:
    return dict(state['header'])


def change_anim_values(state: dict) -> list[str]:
    values = []
    for controller in state['controllers']:
        fields = {f['key']: f['value'] for f in controller['fields']}
        if fields.get('type', '').lower() == 'changeanim' and fields.get('value', '').strip().isdigit():
            values.append(fields['value'].strip())
    return values


def apply_character(visual: str, fighter: str, root: Path) -> list[str]:
    directory = root / 'data/characters' / visual
    binding_path = directory / 'binding.json'
    presentation_path = root / 'data/presentation' / f'{fighter}.json'
    raw_binding = binding_path.read_bytes()
    binding = json.loads(raw_binding.decode('utf-8'))
    binding_eol = b'\r\n' if b'\r\n' in raw_binding else b'\n'
    if format_binding(binding).replace(b'\n', binding_eol) != raw_binding:
        raise SystemExit(f'{binding_path}: input layout differs; refusing to rewrite')
    raw_presentation = presentation_path.read_bytes()
    presentation = json.loads(raw_presentation.decode('utf-8'))
    presentation_eol = b'\r\n' if b'\r\n' in raw_presentation else b'\n'
    if format_presentation(presentation).replace(b'\n', presentation_eol) != raw_presentation:
        raise SystemExit(f'{presentation_path}: input layout differs; refusing to rewrite')

    manifest = json.loads((directory / 'manifest.json').read_text(encoding='utf-8'))
    actions = {a['action']: a for a in manifest['actions']}
    parsed = json.loads((root / 'local-mugen/r17/parsed' / f'{visual}.json').read_text(encoding='utf-8'))
    states = source_states(parsed)

    def valid_action(number: int) -> bool:
        action = actions.get(number)
        return bool(action and action['frames'] and all(f['sprite_index'] is not None for f in action['frames']))

    changes: list[str] = []

    # The engine looks up the crouching block animation under the literal name
    # `guard_crouch` (FighterVisual.SpriteClip); R17 emitted `crouch_guard`, so the
    # crouching block always showed the standing guard clip.
    clips = binding['clips']
    if 'crouch_guard' in clips:
        if 'guard_crouch' in clips:
            raise SystemExit(f'{visual}: both crouch_guard and guard_crouch exist')
        clips['guard_crouch'] = clips.pop('crouch_guard')
        changes.append('rename clip crouch_guard -> guard_crouch (engine lookup name)')
        for animation in presentation['animations']:
            if animation['name'] == 'crouch_guard':
                animation['name'] = 'guard_crouch'

    extra: dict[str, dict] = {}

    def add_clip(name: str, action: int) -> None:
        if name in clips:
            return
        if not valid_action(action):
            raise SystemExit(f'{visual}: action {action} for clip {name} has missing sprites')
        extra[name] = {'action': action, 'loop': False}

    # Landing animation (common state 52 / action 47 is present and complete in all four).
    add_clip('landing', 47)

    # Air guard: when the provided CNS defines state 152 with an explicit ChangeAnim,
    # that animation is authoritative; otherwise use AIR action 152 when it exists.
    air_state = states.get(152)
    air_anim = change_anim_values(air_state) if air_state else []
    if len(air_anim) == 1 and air_anim[0].isdigit() and valid_action(int(air_anim[0])):
        add_clip('air_guard', int(air_anim[0]))
    elif valid_action(152):
        add_clip('air_guard', 152)
    else:
        raise SystemExit(f'{visual}: no source-backed air guard animation')

    # Run stop (common state 101) only when the provided source defines it.
    if 101 in states and valid_action(101):
        add_clip('run_stop', 101)

    # Back-dash landing (state 106): honour the header animation; state 106 uses
    # action 47 for Krizalid, in which case the normal landing clip already applies.
    back_landing_state = states.get(106)
    back_anim = None
    if back_landing_state:
        header_anim = header_values(back_landing_state).get('anim', '').strip()
        values = [header_anim] if header_anim.isdigit() else change_anim_values(back_landing_state)
        if len(values) == 1 and values[0].isdigit():
            back_anim = int(values[0])
    if back_anim is not None and back_anim != 47:
        add_clip('back_dash_land', back_anim)

    for name, clip in extra.items():
        clips[name] = clip
        presentation['animations'].append({
            'name': name, 'loop': clip['loop'], 'framesPerStep': 1,
            'frames': [{'width': 40, 'height': 110, 'offsetX': 0, 'offsetY': 0,
                        'rotation': 0, 'color': '#ff00ff'}]})
        changes.append(f'add clip {name} -> action {clip["action"]}')

    states_map = presentation['states']
    wanted = {'Landing': 'landing', 'AirBlockstun': 'air_guard'}
    if 'run_stop' in clips:
        wanted['RunStop'] = 'run_stop'
    if 'back_dash_land' in clips:
        wanted['BackDashLanding'] = 'back_dash_land'
    elif back_anim == 47:
        wanted['BackDashLanding'] = 'landing'
    for state, clip in wanted.items():
        if states_map.get(state) == clip:
            continue
        states_map[state] = clip
        changes.append(f'state {state} -> {clip}')
    # Keep presentation states in a stable order matching the R17 base order.
    order = ['Standing', 'Walking', 'Crouching', 'PreJump', 'Airborne', 'Running', 'RunStop',
             'BackDash', 'BackDashLanding', 'Hitstun', 'AirHitstun', 'Blockstun', 'AirBlockstun',
             'Knockdown', 'Wakeup', 'Landing', 'Startup', 'Active', 'Recovery']
    presentation['states'] = {k: states_map[k] for k in order if k in states_map} | \
        {k: v for k, v in states_map.items() if k not in order}

    if changes:
        binding_path.write_bytes(format_binding(binding).replace(b'\n', binding_eol))
        presentation_path.write_bytes(format_presentation(presentation).replace(b'\n', presentation_eol))
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='report pending changes without writing')
    parser.add_argument('--only', choices=[c[0] for c in CHARACTERS])
    args = parser.parse_args()
    root = ROOT
    # Dry-run uses an in-memory copy of the files by temporarily working in a scratch tree.
    if args.check:
        import shutil
        import tempfile
        with tempfile.TemporaryDirectory() as temp:
            scratch = Path(temp)
            for relative in ('data/characters', 'data/presentation'):
                shutil.copytree(root / relative, scratch / relative)
            (scratch / 'local-mugen/r17/parsed').mkdir(parents=True)
            for source in (root / 'local-mugen/r17/parsed').glob('*.json'):
                (scratch / 'local-mugen/r17/parsed' / source.name).write_bytes(source.read_bytes())
            pending = False
            for visual, fighter, *_ in CHARACTERS:
                if args.only and args.only != visual:
                    continue
                changes = apply_character(visual, fighter, scratch)
                if changes:
                    pending = True
                    print(visual, 'pending:', '; '.join(changes))
            if not pending:
                print('0 pending changes')
            raise SystemExit(1 if pending else 0)
    for visual, fighter, *_ in CHARACTERS:
        if args.only and args.only != visual:
            continue
        changes = apply_character(visual, fighter, root)
        print(visual, ('; '.join(changes)) if changes else 'already up to date')


if __name__ == '__main__':
    main()
