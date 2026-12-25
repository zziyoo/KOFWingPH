"""Native Ikemen-GO comparison runner for Clone Zero normals / throw / movement.

Uses the existing R19T instrumented scratch runtime; writes temporary stage
copies under that runtime and traces under build/clone-zero-native/.  The cache
is only reused when the scenario payload, stage, engine binary, probe source and
raw character source hashes all match, the trace contains both start/done
markers and the observed move/hit/block states satisfy the case contract.
Produces docs/clone-zero-import/native-probe.json plus a gate manifest.
"""
from __future__ import annotations

import hashlib
import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from native_probe import RUNTIME, run  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build/clone-zero-native'
MANIFEST = OUT / 'manifest.json'
RAW = ROOT / 'local-mugen/r17/raw/clone-zero-2000'
RUNTIME_CHAR = RUNTIME / 'chars/clonezero'
ENGINE = RUNTIME / 'Ikemen_GO.exe'
PROBE_SRC = RUNTIME / 'src/r19t_probe.go'
SEED = 1337
P1 = 'clonezero/Zero2k0Boss.def'
P2 = 'clonezero/Zero2k0Boss.def'
MAX_REL = 200
HIT_STATES = set(range(5000, 5200))
GUARD_HIT = {150, 151, 152, 153}

BUTTONS = {
    200: ['x'], 205: ['x'], 210: ['y'], 215: ['y'], 220: ['a'], 225: ['a'], 230: ['b'], 235: ['b'],
    400: ['down', 'x'], 410: ['down', 'y'], 420: ['down', 'a'], 430: ['down', 'b'],
    600: ['x'], 610: ['y'], 620: ['a'], 630: ['b'], 640: ['y', 'b'],
}
FAR_X = {200: -12, 210: -20, 220: -14, 230: -10}
NEAR = {205, 215, 225, 235}
LOW = {400, 420, 430}
AIR = {600, 610, 620, 630, 640}
HIT_DELAY = {200: 3, 205: 3, 210: 13, 215: 6, 220: 3, 225: 3, 230: 7, 235: 5,
             400: 3, 410: 13, 420: 3, 430: 9,
             600: 3, 610: 3, 620: 3, 630: 3, 640: 3}
RUNTIME_SCRIPTS = ('Zero2k0Boss.def', 'Zero2k0.cmd', 'Zero2k0.cns', 'Zero2k0_-2.cns',
                   'Zero2k0_common.cns', 'Zero2k0_Helper.cns', 'Zero2k0.air')


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open('rb') as handle:
        for chunk in iter(lambda: handle.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


def raw_source_hash() -> str:
    parts = []
    for path in sorted(p for p in RAW.rglob('*') if p.is_file()):
        rel = path.relative_to(RAW).as_posix()
        parts.append(f'{rel}:{path.stat().st_size}:{sha256_file(path)}')
    return sha256_bytes('\n'.join(parts).encode('utf-8'))


def verify_runtime_source() -> None:
    raw_dir = next(RAW.iterdir())
    for name in RUNTIME_SCRIPTS:
        raw_file = raw_dir / name
        runtime_file = RUNTIME_CHAR / name
        if not raw_file.exists() or not runtime_file.exists():
            raise SystemExit(f'runtime/raw source missing: {name}')
        if sha256_file(raw_file) != sha256_file(runtime_file):
            raise SystemExit(f'runtime source differs from raw: {name}')


def ensure_stage(p1_x: int = -70, p2_x: int = 70, p2_y: int = 0,
                 camera_x: int = 0, wide: bool = False) -> tuple[str, str]:
    """Create a scratch kfm-derived stage with explicit start/camera geometry."""
    tag = f'cz_s_p1_{p1_x}_p2_{p2_x}_y_{p2_y}_cam_{camera_x}_w{int(wide)}'.replace('-', 'm')
    text = (RUNTIME / 'stages/kfm.def').read_text(encoding='latin1')
    text = re.sub(r'(?m)^startx\s*=\s*-?\d+', f'startx = {camera_x}', text, count=1)
    if wide:
        text = re.sub(r'(?m)^boundleft\s*=\s*-?\d+', 'boundleft = -1000', text)
        text = re.sub(r'(?m)^boundright\s*=\s*-?\d+', 'boundright = 1000', text)
    text = re.sub(r'p1startx\s*=\s*-?\d+', f'p1startx = {p1_x}', text)
    text = re.sub(r'p2startx\s*=\s*-?\d+', f'p2startx = {p2_x}', text)
    text = re.sub(r'p2starty\s*=\s*-?\d+', f'p2starty = {p2_y}', text)
    path = RUNTIME / 'stages' / f'{tag}.def'
    path.write_text(text, encoding='latin1')
    return f'stages/{tag}.def', sha256_file(path)


def press(buttons, start=5, length=2, seat=0):
    return {'seat': seat, 'startRS2': start, 'lenRS2': length, 'buttons': buttons}


def case(name, kind, *, p2_x=-30, p1_x=-70, p2_y=0, camera_x=0, wide=False,
         inputs, frames=300, expected_state=None, expected_damage=None,
         p2_life=None, side=None):
    return {
        'name': name, 'kind': kind, 'p1_x': p1_x, 'p2_x': p2_x, 'p2_y': p2_y,
        'camera_x': camera_x, 'wide': wide, 'inputs': inputs, 'frames': frames,
        'expectedState': expected_state, 'expectedDamage': expected_damage,
        'p2Life': p2_life, 'side': side,
    }


def build_cases():
    cases = []
    for state, buttons in BUTTONS.items():
        far = state in FAR_X
        x = FAR_X[state] if far else -30
        air = state in AIR
        low = state in LOW
        attack = ([press(['up'], 5, 8), press(buttons, 13, 2)] if air
                  else [press(buttons, 5, 2)])
        frames = 360 if air else 300
        cases.append(case(f'hit_{state}', 'hit', p2_x=x, inputs=attack, frames=frames,
                          expected_state=state))
        if state in NEAR:
            # Near distance (so the near variant is selected) but vertically disjoint:
            # P2 stands on a raised start position 200 units above P1's hitbox.
            cases.append(case(f'whiff_{state}', 'whiff', p2_x=-30, p2_y=-200,
                              inputs=attack, frames=300, expected_state=state))
        else:
            cases.append(case(f'whiff_{state}', 'whiff', p2_x=200, inputs=attack,
                              frames=frames, expected_state=state))
        guard_buttons = ['right'] + (['down'] if low else [])
        guard_start = 15 if air else 4 + HIT_DELAY[state]
        block_inputs = [press(guard_buttons, guard_start, 120, seat=1)] + attack
        cases.append(case(f'block_{state}', 'block', p2_x=x, inputs=block_inputs,
                          frames=frames, expected_state=state))

    cases.append(case('guard_mismatch_low_400_standing', 'guard_mismatch', p2_x=-30,
                      frames=300, expected_state=400, inputs=[
                          press(['right'], 7, 120, seat=1), press(['down', 'x'], 5, 2)]))
    cases.append(case('guard_mismatch_high_600_crouch', 'guard_mismatch', p2_x=-30,
                      frames=360, expected_state=600, inputs=[
                          press(['right', 'down'], 15, 160, seat=1),
                          press(['up'], 5, 8), press(['x'], 13, 2)]))

    # Throws: hold forward then C or D.
    cases.append(case('throw_C_hit', 'throw', p2_x=-30, frames=420, expected_state=810, inputs=[
        press(['right'], 5, 4), press(['right', 'y'], 9, 2)]))
    cases.append(case('throw_D_hit', 'throw', p2_x=-30, frames=420, expected_state=810, inputs=[
        press(['right'], 5, 4), press(['right', 'b'], 9, 2)]))

    # Counter-hit probes.  P2 is already in a whiffing attack before P1's
    # Time=0 HitDef latches, so var(5) becomes active on P1's second tick while
    # the latched HitDef damage keeps the entry-frame value.
    cases.append(case('counter_5a_far', 'counter', p2_x=14, frames=300,
                      expected_state=200, expected_damage=56, inputs=[
                          press(['y'], 0, 2, seat=1), press(['x'], 5, 2)]))
    cases.append(case('counter_5c_near', 'counter', p2_x=-30, frames=300,
                      expected_state=215, expected_damage=125, p2_life=1050, inputs=[
                          press(['down', 'y'], 4, 2, seat=1), press(['y'], 5, 2)]))
    cases.append(case('counter_2c', 'counter', p2_x=14, frames=300,
                      expected_state=410, expected_damage=125, p2_life=1050, inputs=[
                          press(['y'], 4, 2, seat=1), press(['down', 'y'], 5, 2)]))
    # Target DefenceMulSet before/after: 1050 -> 994 enters the [888,999] 0.96 bracket.
    cases.append(case('defense_5a_chain', 'defense', p2_x=-30, frames=300,
                      expected_state=205, p2_life=1050, inputs=[
                          press(['x'], 5, 2), press(['x'], 14, 2)]))

    # Left/right seat mirror and stage boundaries.
    cases.append(case('mirror_hit_200', 'mirror_hit', p1_x=30, p2_x=-30, frames=300,
                      expected_state=200, expected_damage=56, inputs=[press(['x'], 5, 2)]))
    cases.append(case('mirror_block_200', 'mirror_block', p1_x=30, p2_x=-30, frames=300,
                      expected_state=200, inputs=[
                          press(['left'], 7, 3, seat=1), press(['x'], 5, 2)]))
    cases.append(case('corner_right_hit_210', 'corner_hit', p1_x=900, p2_x=960,
                      camera_x=900, wide=True, frames=300, expected_state=210,
                      expected_damage=125, side='right', inputs=[press(['y'], 5, 2)]))
    cases.append(case('corner_right_block_210', 'corner_block', p1_x=900, p2_x=960,
                      camera_x=900, wide=True, frames=300, expected_state=210,
                      side='right', inputs=[
                          press(['right'], 17, 3, seat=1), press(['y'], 5, 2)]))
    cases.append(case('corner_left_hit_210', 'corner_hit', p1_x=-900, p2_x=-960,
                      camera_x=-900, wide=True, frames=300, expected_state=210,
                      expected_damage=125, side='left', inputs=[press(['y'], 5, 2)]))
    cases.append(case('corner_left_block_210', 'corner_block', p1_x=-900, p2_x=-960,
                      camera_x=-900, wide=True, frames=300, expected_state=210,
                      side='left', inputs=[
                          press(['left'], 17, 3, seat=1), press(['y'], 5, 2)]))

    # State 260/265 幻魔刻翔 probes: neutral 6A (260), contact-cancel 6A (265).
    cases.append(case('special260_hit', 'hit', p2_x=-30, frames=300,
                      expected_state=260, expected_damage=125,
                      inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_whiff', 'whiff', p2_x=-30, p2_y=-200, frames=300,
                      expected_state=260, inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special265_from_2a_hit', 'hit', p2_x=-30, frames=320,
                      expected_state=265, expected_damage=146,
                      inputs=[press(['down', 'x'], 5, 2), press(['right', 'x'], 10, 2)]))
    cases.append(case('special265_from_5c_hit', 'hit', p2_x=-30, frames=320,
                      expected_state=265, expected_damage=215,
                      inputs=[press(['y'], 5, 2), press(['right', 'x'], 13, 2)]))
    cases.append(case('special265_from_5c_block', 'block', p2_x=-30, frames=320,
                      expected_state=265,
                      inputs=[press(['right'], 10, 120, seat=1), press(['y'], 5, 2),
                              press(['right', 'x'], 13, 2)]))

    cases.append(case('walk_forward', 'movement', p2_x=70, frames=260,
                      inputs=[press(['right'], 5, 30)]))
    cases.append(case('short_hop', 'movement', p2_x=70, frames=260,
                      inputs=[press(['up'], 5, 1)]))
    cases.append(case('high_jump', 'movement', p2_x=70, frames=300,
                      inputs=[press(['up'], 5, 8)]))
    cases.append(case('run', 'movement', p2_x=70, frames=300,
                      inputs=[press(['right'], 5, 2), press(['right'], 9, 20)]))
    cases.append(case('back_dash', 'movement', p2_x=70, frames=300,
                      inputs=[press(['left'], 5, 2), press(['left'], 9, 20)]))
    return cases


def scenario_payload(c: dict) -> dict:
    payload = {'name': c['name'], 'maxFrames': c['frames'], 'seed': SEED,
               'inputs': c['inputs'], 'assertInputs': [], 'suppressAi': True}
    if c.get('p2Life') is not None:
        payload['p2Life'] = c['p2Life']
    return payload


def parse_trace(path: Path):
    return [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines() if line.strip()]


def gate_trace(name: str, trace_path: Path, stderr_path: Path, scenario_path: Path,
               payload: dict) -> tuple[list[dict], dict]:
    errors = []
    if not scenario_path.exists() or json.loads(scenario_path.read_text(encoding='utf-8')) != payload:
        errors.append('scenario payload mismatch')
    if not trace_path.exists() or trace_path.stat().st_size == 0:
        errors.append('trace missing/empty')
        return [], {'errors': errors}
    rows = parse_trace(trace_path)
    starts = [r for r in rows if r.get('rec') == 'start']
    dones = [r for r in rows if r.get('rec') == 'done']
    if len(starts) != 1:
        errors.append(f'start record count {len(starts)}')
    else:
        s = starts[0]
        if s.get('scenario') != name or s.get('maxFrames') != payload['maxFrames'] or s.get('seed') != payload['seed']:
            errors.append(f'start record mismatch {s}')
    if len(dones) != 1:
        errors.append(f'done record count {len(dones)}')
    else:
        d = dones[0]
        if (d.get('scenario') != name or d.get('maxFrames') != payload['maxFrames'] or
                d.get('frame') != payload['maxFrames'] - 1 or d.get('rs2FirstFrame', -1) < 0):
            errors.append(f'done record mismatch {d}')
    if not stderr_path.exists():
        errors.append('stderr log missing')
    else:
        err = stderr_path.read_text(encoding='utf-8', errors='replace')
        if f'R19T_PROBE_DONE {name}' not in err:
            errors.append('stderr missing R19T_PROBE_DONE')
        if 'R19T_PROBE_ERROR' in err:
            errors.append('stderr has R19T_PROBE_ERROR')
    return rows, {'errors': errors, 'done': dones[0] if len(dones) == 1 else None}


def summarize(c: dict, rows: list[dict], done: dict) -> dict:
    trace = [r for r in rows if r.get('rec') == 'trace' and r.get('phase') == 'before-command']
    rs2 = [r['frame'] for r in trace if r.get('roundState') == 2]
    if not rs2:
        return {'case': c['name'], 'error': 'no round state 2'}
    start = rs2[0]
    if done is not None and done.get('rs2FirstFrame') != start:
        return {'case': c['name'], 'error': f"rs2 mismatch {start} != {done.get('rs2FirstFrame')}"}
    result = {
        'case': c['name'], 'kind': c['kind'], 'rs2Frame': start,
        'scenario': scenario_payload(c),
        'stage': {'p1_x': c['p1_x'], 'p2_x': c['p2_x'], 'p2_y': c['p2_y'],
                  'camera_x': c['camera_x'], 'wide': c['wide']},
        'samples': [], 'p1States': [], 'p2States': [],
        'p1StateSet': [], 'p2StateSet': [],
        'p2InitialLife': None, 'minP2Life': 1500, 'damage': 0,
        'p2HitFrame': None, 'p2GuardHitFrame': None, 'p1MoveEntryFrame': None,
        'p1Recovered': False, 'p2Recovered': False,
        'p2MaxX': -1e9, 'p2MinX': 1e9, 'p1MaxY': 0, 'p1MaxX': -1e9, 'p1MinX': 1e9,
        'p1FacingAtMove': None, 'p1Var5AtEntry': None, 'p1Var5AtHit': None,
        'p1Fvar1AtHit': None, 'p1HitDefDamageMax': 0, 'p2DefenseBefore': None,
        'p2DefenseAfter': None, 'lifeChanges': [], 'p1HitStates': [], 'p2HitStates': [],
        'p1GuardStates': [], 'p2GuardStates': [],
    }
    last_p1 = last_p2 = None
    p1_states = set()
    p2_states = set()
    p1_recovered = False
    p2_recovered = False
    p2_left_idle = False
    entry_frame = None
    expected_state = c.get('expectedState')
    for row in trace:
        rel = row['frame'] - start
        if rel < 0 or rel > MAX_REL:
            continue
        actors = {a['p']: a for a in row['actors'] if a.get('role') == 'root'}
        p1, p2 = actors.get(1), actors.get(2)
        if not p1 or not p2:
            continue
        if result['p2InitialLife'] is None:
            result['p2InitialLife'] = p2['lf']
            result['minP2Life'] = p2['lf']
        if p1['st'] != last_p1:
            result['p1States'].append({
                'f': rel, 'st': p1['st'], 'tm': p1['tm'], 'x': round(p1['x'], 2),
                'y': round(p1['y'], 2), 'face': p1.get('f'), 'v5': p1.get('v5'),
                'fv1': p1.get('fv1'), 'hd': p1.get('hd')})
            last_p1 = p1['st']
        if p2['st'] != last_p2:
            result['p2States'].append({
                'f': rel, 'st': p2['st'], 'tm': p2['tm'], 'x': round(p2['x'], 2),
                'y': round(p2['y'], 2), 'face': p2.get('f'), 'lf': p2['lf'],
                'fd': p2.get('fd'), 'cd': p2.get('cd'), 'v5': p2.get('v5')})
            last_p2 = p2['st']
        p1_states.add(p1['st'])
        p2_states.add(p2['st'])
        if p1['st'] in HIT_STATES and p1['st'] not in result['p1HitStates']:
            result['p1HitStates'].append(p1['st'])
        if p2['st'] in HIT_STATES and p2['st'] not in result['p2HitStates']:
            result['p2HitStates'].append(p2['st'])
        if p1['st'] in GUARD_HIT and p1['st'] not in result['p1GuardStates']:
            result['p1GuardStates'].append(p1['st'])
        if p2['st'] in GUARD_HIT and p2['st'] not in result['p2GuardStates']:
            result['p2GuardStates'].append(p2['st'])
        if expected_state is not None and entry_frame is None and p1['st'] == expected_state:
            entry_frame = rel
            result['p1MoveEntryFrame'] = rel
            result['p1FacingAtMove'] = p1.get('f')
            result['p1Var5AtEntry'] = p1.get('v5')
        if entry_frame is not None and p1['st'] == 0 and rel > entry_frame:
            p1_recovered = True
        if p2['st'] in HIT_STATES and result['p2HitFrame'] is None:
            result['p2HitFrame'] = rel
            result['p1Var5AtHit'] = p1.get('v5')
            result['p1Fvar1AtHit'] = p1.get('fv1')
            result['p2DefenseBefore'] = p2.get('fd')
        if p2['st'] in GUARD_HIT and result['p2GuardHitFrame'] is None:
            result['p2GuardHitFrame'] = rel
            result['p1Var5AtHit'] = p1.get('v5')
            result['p1Fvar1AtHit'] = p1.get('fv1')
            result['p2DefenseBefore'] = p2.get('fd')
        if entry_frame is not None:
            result['p1HitDefDamageMax'] = max(result['p1HitDefDamageMax'], int(p1.get('hd') or 0))
        if result['p2HitFrame'] is not None or result['p2GuardHitFrame'] is not None:
            if p2['st'] in HIT_STATES or p2['st'] in GUARD_HIT:
                fd = p2.get('fd')
                if fd is not None and (result['p2DefenseAfter'] is None or fd > result['p2DefenseAfter']):
                    result['p2DefenseAfter'] = fd
        # Life changes (hit damage / throw damage).
        if result['minP2Life'] is not None and p2['lf'] < result['minP2Life']:
            before = result['minP2Life']
            result['lifeChanges'].append({
                'f': rel, 'before': before, 'after': p2['lf'], 'damage': before - p2['lf'],
                'fdBefore': result.get('_prev_fd', p2.get('fd')), 'fdAfter': p2.get('fd'),
                'v5': p2.get('v5'), 'cd': p2.get('cd')})
        result['_prev_fd'] = p2.get('fd')
        result['minP2Life'] = min(result['minP2Life'], p2['lf'])
        result['p1MaxY'] = max(result['p1MaxY'], p1['y'])
        result['p1MaxX'] = max(result['p1MaxX'], p1['x'])
        result['p1MinX'] = min(result['p1MinX'], p1['x'])
        result['p2MaxX'] = max(result['p2MaxX'], p2['x'])
        result['p2MinX'] = min(result['p2MinX'], p2['x'])
        if p2['st'] != 0:
            p2_left_idle = True
        elif p2_left_idle:
            p2_recovered = True
        if rel <= 30 or p2['st'] not in (0, 150, 151, 152, 153):
            result['samples'].append({
                'f': rel,
                'p1': {'st': p1['st'], 'tm': p1['tm'], 'x': round(p1['x'], 2), 'y': round(p1['y'], 2),
                       'hp': p1['hp'], 'ctrl': p1['ctrl'], 'v5': p1.get('v5'), 'fv1': p1.get('fv1'),
                       'hd': p1.get('hd')},
                'p2': {'st': p2['st'], 'tm': p2['tm'], 'x': round(p2['x'], 2), 'y': round(p2['y'], 2),
                       'lf': p2['lf'], 'hp': p2['hp'], 'mt': p2['mt'], 'fd': p2.get('fd')},
            })
    result.pop('_prev_fd', None)
    result['p1StateSet'] = sorted(p1_states)
    result['p2StateSet'] = sorted(p2_states)
    result['p1Recovered'] = p1_recovered
    result['p2Recovered'] = p2_recovered
    result['damage'] = (result['p2InitialLife'] or 0) - result['minP2Life']
    # Secondary defense sample: 3 frames after the first hit/guard contact.
    contact = result['p2HitFrame'] if result['p2HitFrame'] is not None else result['p2GuardHitFrame']
    result['p2DefenseAfter'] = result.get('p2DefenseAfter')
    if contact is not None:
        for row in trace:
            rel = row['frame'] - start
            if rel == contact + 3:
                p2 = next((a for a in row['actors'] if a.get('role') == 'root' and a['p'] == 2), None)
                if p2 is not None:
                    result['p2DefenseAfter'] = p2.get('fd')
                break
    return result


def validate(c: dict, s: dict) -> list[str]:
    errors = []
    if s.get('error'):
        return [s['error']]
    kind = c['kind']
    expected = c.get('expectedState')
    p1_states = set(s['p1StateSet'])
    p2_states = set(s['p2StateSet'])
    p2_hit = bool(p2_states & HIT_STATES)
    p2_guard = bool(p2_states & GUARD_HIT)
    p1_hit = bool(p1_states & HIT_STATES)
    if expected is not None and expected not in p1_states:
        errors.append(f'P1 never entered expected state {expected}: {sorted(p1_states)[:12]}')
    if kind in ('hit', 'mirror_hit', 'corner_hit'):
        if not p2_hit:
            errors.append('P2 never entered a hit state')
        if s['damage'] <= 0:
            errors.append('no damage observed')
        if c.get('expectedDamage') is not None and s['damage'] != c['expectedDamage']:
            errors.append(f"damage {s['damage']} != {c['expectedDamage']}")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
    elif kind == 'whiff':
        if p2_hit or p2_guard or s['damage'] != 0 or s['p2InitialLife'] != s['minP2Life']:
            errors.append(f"whiff touched target: hit={p2_hit} guard={p2_guard} dmg={s['damage']}")
        if s['p2StateSet'] != [0]:
            errors.append(f"P2 left idle during whiff: {s['p2StateSet']}")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
    elif kind in ('block', 'mirror_block', 'corner_block'):
        if not p2_guard:
            errors.append('P2 never entered a guard-hit state')
        if p2_hit:
            errors.append('P2 entered hit state during block')
        if s['damage'] != 0:
            errors.append(f"block damage {s['damage']}")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
    elif kind == 'guard_mismatch':
        if not p2_hit or s['damage'] <= 0:
            errors.append('guard mismatch did not hit')
    elif kind == 'throw':
        if 810 not in p1_states:
            errors.append('P1 did not enter state 810')
        if 820 not in p2_states or 822 not in p2_states:
            errors.append(f"P2 did not enter 820/822: {sorted(p2_states)[:12]}")
        if s['damage'] != 187:
            errors.append(f"throw damage {s['damage']} != 187")
        if not s['p2Recovered']:
            errors.append('P2 did not recover after throw')
    elif kind == 'counter':
        if not p2_hit:
            errors.append('counter did not hit')
        if c.get('expectedDamage') is not None and s['damage'] != c['expectedDamage']:
            errors.append(f"counter damage {s['damage']} != {c['expectedDamage']}")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
        if s['p1Var5AtHit'] is None or s['p1Var5AtHit'] <= 0:
            errors.append(f"var(5) not active at hit: {s['p1Var5AtHit']}")
        if s['p1Fvar1AtHit'] != 1:
            errors.append(f"fvar(1) unexpected: {s['p1Fvar1AtHit']}")
        if s['p1HitDefDamageMax'] != s['damage']:
            errors.append(f"latched HitDef damage {s['p1HitDefDamageMax']} != real {s['damage']}")
    elif kind == 'defense':
        if 205 not in p1_states or 200 not in p1_states:
            errors.append(f"5A chain states missing: {sorted(p1_states)[:12]}")
        if len(s['lifeChanges']) < 2:
            errors.append(f"expected two hits, saw {s['lifeChanges']}")
        elif [x['damage'] for x in s['lifeChanges'][:2]] != [56, 54]:
            errors.append(f"unexpected defense damages: {[x['damage'] for x in s['lifeChanges'][:2]]}")
        if s['minP2Life'] != 940:
            errors.append(f"final life {s['minP2Life']} != 940")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
    elif kind == 'movement':
        if not s['p1States']:
            errors.append('no movement trace')
    if kind == 'mirror_hit':
        if s['p1FacingAtMove'] != -1:
            errors.append(f"P1 facing {s['p1FacingAtMove']} != -1")
        if s['p2MinX'] >= s['stage']['p2_x']:
            errors.append('P2 was not pushed left in mirror hit')
    if kind == 'mirror_block':
        if s['p2MinX'] >= s['stage']['p2_x']:
            errors.append('P2 was not pushed left in mirror block')
    if kind == 'corner_hit' or kind == 'corner_block':
        side = c.get('side')
        if side == 'right':
            if s['p2MaxX'] > 1000 or abs(s['p2MaxX'] - 1000) > 0.01:
                errors.append(f"right corner clamp {s['p2MaxX']} != 1000")
        elif side == 'left':
            if s['p2MinX'] < -1000 or abs(s['p2MinX'] + 1000) > 0.01:
                errors.append(f"left corner clamp {s['p2MinX']} != -1000")
    return errors


def load_manifest() -> dict:
    if MANIFEST.exists():
        try:
            return json.loads(MANIFEST.read_text(encoding='utf-8'))
        except json.JSONDecodeError:
            pass
    return {'cases': {}}


def save_manifest(manifest: dict) -> None:
    MANIFEST.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')


def main():
    verify_runtime_source()
    OUT.mkdir(parents=True, exist_ok=True)
    source_hash = raw_source_hash()
    engine_hash = sha256_file(ENGINE)
    probe_hash = sha256_file(PROBE_SRC)
    manifest = load_manifest()
    manifest.setdefault('cases', {})
    manifest['gate'] = {'engineHash': engine_hash, 'probeSourceHash': probe_hash,
                        'rawSourceHash': source_hash,
                        'runtime': 'Ikemen-GO R19T instrumented scratch runtime'}
    cases = build_cases()
    only = set(sys.argv[1:])
    summaries = []
    for c in cases:
        name = c['name']
        if only and name not in only:
            continue
        stage, stage_hash = ensure_stage(c['p1_x'], c['p2_x'], c['p2_y'], c['camera_x'], c['wide'])
        payload = scenario_payload(c)
        meta = {'engineHash': engine_hash, 'probeSourceHash': probe_hash,
                'rawSourceHash': source_hash, 'stageHash': stage_hash,
                'stage': stage, 'scenario': payload, 'kind': c['kind']}
        trace = OUT / name / f'{name}.ndjson'
        stderr = OUT / name / f'{name}.stderr.log'
        scenario_path = OUT / name / f'{name}.scenario.json'
        cached = manifest['cases'].get(name) == meta and trace.exists()
        result = None
        if cached:
            rows, gate = gate_trace(name, trace, stderr, scenario_path, payload)
            if not gate['errors']:
                result = summarize(c, rows, gate.get('done'))
                if result.get('error') or validate(c, result):
                    result = None
        if result is None:
            extra = {'suppressAi': True}
            if c.get('p2Life') is not None:
                extra['p2Life'] = c['p2Life']
            code, trace = run(name, c['frames'], c['inputs'], P1, P2, OUT / name,
                              stage=stage, extra=extra)
            if code != 0:
                raise SystemExit(f'{name}: engine rc={code}')
            rows, gate = gate_trace(name, trace, stderr, scenario_path, payload)
            if gate['errors']:
                raise SystemExit(f'{name}: gate failed: {gate["errors"]}')
            result = summarize(c, rows, gate.get('done'))
            errors = validate(c, result)
            if errors:
                raise SystemExit(f'{name}: validation failed: {errors}')
            manifest['cases'][name] = meta
            save_manifest(manifest)
        summaries.append(result)
        print('done', name, 'damage', result.get('damage'), 'states',
              result.get('p1StateSet', [])[:6])
    out = ROOT / 'docs/clone-zero-import/native-probe.json'
    out.parent.mkdir(parents=True, exist_ok=True)
    if only and out.exists():
        existing = {s['case']: s for s in json.loads(out.read_text(encoding='utf-8'))['cases']}
        for s in summaries:
            existing[s['case']] = s
        summaries = list(existing.values())
    summaries.sort(key=lambda s: s['case'])
    out.write_text(json.dumps({
        'runtime': 'Ikemen-GO R19T instrumented scratch runtime',
        'gate': manifest['gate'],
        'p1': 'raw V1.3 Clone Zero (Zero2k0Boss.def), start x -70',
        'p2': 'same raw Clone Zero at stage p2startx/p2starty, life 1500 unless p2Life overrides',
        'cases': summaries,
    }, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
