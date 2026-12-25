"""Native Ikemen-GO comparison runner for Clone Zero normals / throw / movement.

Uses the existing R19T instrumented scratch runtime; rewrites only the scratch
chars/cz_close dummy CNS (read-only fixture) and writes traces under
build/clone-zero-native/.  Produces a compact JSON summary under docs/.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from native_probe import RUNTIME, run  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build/clone-zero-native'
DUMMY = RUNTIME / 'chars/cz_close'

CNS_TEMPLATE = """[Statedef 5900]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 5900, to-intro]
type = ChangeState
trigger1 = Time = 0
value = 190

[Statedef 190]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 190, wait-for-fight]
type = ChangeState
trigger1 = RoundState = 2
value = 0

[Statedef 0]
type = S
movetype = I
physics = S
anim = 0
ctrl = 0
[State 0, place]
type = PosSet
trigger1 = Time = 0
x = {x}
y = 0
"""


def ensure_stage(p2_x: int) -> str:
    """Create a scratch kfm-derived stage whose P2 starts at p2_x (P1 stays -70)."""
    name = f'cz_p2x_{p2_x}'
    base = (RUNTIME / 'stages/kfm.def').read_text(encoding='latin1')
    import re
    base = re.sub(r'p2startx\s*=\s*-?\d+', f'p2startx = {p2_x}', base)
    (RUNTIME / 'stages' / f'{name}.def').write_text(base, encoding='latin1')
    return f'stages/{name}.def'


BUTTONS = {
    200: ['x'], 205: ['x'], 210: ['y'], 215: ['y'], 220: ['a'], 225: ['a'], 230: ['b'], 235: ['b'],
    400: ['down', 'x'], 410: ['down', 'y'], 420: ['down', 'a'], 430: ['down', 'b'],
    600: ['x'], 610: ['y'], 620: ['a'], 630: ['b'], 640: ['y', 'b'],
}
FAR_X = {200: -12, 210: -20, 220: -14, 230: -10}
NEAR = {205: 26, 215: 18, 225: 24, 235: 28}
LOW = {400, 420, 430}
HIGH = {600, 610, 620, 630}
AIR = {600, 610, 620, 630, 640}
HIT_DELAY = {200: 3, 205: 3, 210: 13, 215: 6, 220: 3, 225: 3, 230: 7, 235: 5,
             400: 3, 410: 13, 420: 3, 430: 9,
             600: 3, 610: 3, 620: 3, 630: 3, 640: 3}


def press(buttons, start=5, length=2, seat=0):
    return {'seat': seat, 'startRS2': start, 'lenRS2': length, 'buttons': buttons}


def normal_cases():
    cases = []
    for state, buttons in BUTTONS.items():
        near = state in NEAR
        far = state in FAR_X
        x = -30 if not far else FAR_X[state]
        air = state in AIR
        low = state in LOW
        # hit
        inputs = []
        if air:
            inputs.append(press(['up'], 5, 8))
            inputs.append(press(buttons, 13, 2))
        else:
            inputs.append(press(buttons, 5, 2))
        cases.append(dict(name=f'hit_{state}', x=x, inputs=inputs, frames=360 if air else 300))
        # whiff (far dummy at +70 unless the attack is air/crouch where distance still selects it)
        inputs_w = []
        if air:
            inputs_w.append(press(['up'], 5, 8))
            inputs_w.append(press(buttons, 13, 2))
        else:
            inputs_w.append(press(buttons, 5, 2))
        cases.append(dict(name=f'whiff_{state}', x=200, inputs=inputs_w, frames=300))
        # block (correct guard posture). Guard is pressed 2 frames before impact so the
        # dummy does not walk out of range during slow startups (native state 20).
        guard_buttons = ['right'] + (['down'] if low else [])
        guard_start = 15 if air else 4 + HIT_DELAY[state]
        inputs_b = [press(guard_buttons, guard_start, 120, seat=1)]
        if air:
            inputs_b.append(press(['up'], 5, 8))
            inputs_b.append(press(buttons, 13, 2))
        else:
            inputs_b.append(press(buttons, 5, 2))
        cases.append(dict(name=f'block_{state}', x=x, inputs=inputs_b, frames=360 if air else 300))
    # Guard-height mismatches: low vs standing guard, high vs crouching guard.
    cases.append(dict(name='guard_mismatch_low_400_standing', x=-30, frames=300,
                      inputs=[press(['right'], 7, 120, seat=1), press(['down', 'x'], 5, 2)]))
    cases.append(dict(name='guard_mismatch_high_600_crouch', x=-30, frames=360,
                      inputs=[press(['right', 'down'], 15, 160, seat=1),
                              press(['up'], 5, 8), press(['x'], 13, 2)]))
    # Throw: hold forward, then C.
    cases.append(dict(name='throw_C_hit', x=-30, frames=420,
                      inputs=[press(['right'], 5, 4), press(['right', 'y'], 9, 2)]))
    # Movement.
    cases.append(dict(name='walk_forward', x=70, frames=260, inputs=[press(['right'], 5, 30)]))
    cases.append(dict(name='short_hop', x=70, frames=260, inputs=[press(['up'], 5, 1)]))
    cases.append(dict(name='high_jump', x=70, frames=300, inputs=[press(['up'], 5, 8)]))
    cases.append(dict(name='run', x=70, frames=300,
                      inputs=[press(['right'], 5, 2), press(['right'], 9, 20)]))
    cases.append(dict(name='back_dash', x=70, frames=300,
                      inputs=[press(['left'], 5, 2), press(['left'], 9, 20)]))
    return cases


def trace_rows(path: Path):
    rows = [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines() if line.strip()]
    trace = [r for r in rows if r.get('rec') == 'trace' and r.get('phase') == 'before-command']
    return trace


def summarize(name: str, path: Path):
    trace = trace_rows(path)
    rs2 = [r['frame'] for r in trace if r['roundState'] == 2]
    if not rs2:
        return {'case': name, 'error': 'no round state 2'}
    start = rs2[0]
    result = {'case': name, 'rs2Frame': start, 'samples': [], 'p1States': [], 'p2States': [],
              'minP2Life': 1500, 'maxP2HitPause': 0, 'p1MaxY': 0, 'p1MaxX': -70, 'p1MinX': -70}
    last_p1 = None
    last_p2 = None
    for row in trace:
        rel = row['frame'] - start
        if rel < 0 or rel > 200:
            continue
        actors = {a['p']: a for a in row['actors'] if a['role'] == 'root'}
        p1, p2 = actors.get(1), actors.get(2)
        if not p1 or not p2:
            continue
        if p1['st'] != last_p1:
            result['p1States'].append({'f': rel, 'st': p1['st'], 'tm': p1['tm'], 'x': round(p1['x'], 2),
                                       'y': round(p1['y'], 2)})
            last_p1 = p1['st']
        if p2['st'] != last_p2:
            result['p2States'].append({'f': rel, 'st': p2['st'], 'tm': p2['tm'], 'x': round(p2['x'], 2),
                                       'y': round(p2['y'], 2), 'lf': p2['lf']})
            last_p2 = p2['st']
        result['minP2Life'] = min(result['minP2Life'], p2['lf'])
        result['maxP2HitPause'] = max(result['maxP2HitPause'], p2['hp'])
        result['p1MaxY'] = max(result['p1MaxY'], p1['y'])
        result['p1MaxX'] = max(result['p1MaxX'], p1['x'])
        result['p1MinX'] = min(result['p1MinX'], p1['x'])
        if rel <= 30 or p2['st'] not in (0, 150, 151):
            result['samples'].append({
                'f': rel,
                'p1': {'st': p1['st'], 'tm': p1['tm'], 'x': round(p1['x'], 2), 'y': round(p1['y'], 2),
                       'hp': p1['hp'], 'ctrl': p1['ctrl']},
                'p2': {'st': p2['st'], 'tm': p2['tm'], 'x': round(p2['x'], 2), 'y': round(p2['y'], 2),
                       'lf': p2['lf'], 'hp': p2['hp'], 'mt': p2['mt']},
            })
    result['damage'] = 1500 - result['minP2Life']
    return result


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    cases = normal_cases()
    only = set(sys.argv[1:])
    summaries = []
    for case in cases:
        if only and case['name'] not in only:
            continue
        stage = ensure_stage(case['x'])
        trace = OUT / case['name'] / f"{case['name']}.ndjson"
        if not trace.exists() or trace.stat().st_size == 0:
            code, _ = run(case['name'], case['frames'], case['inputs'], 'clonezero/Zero2k0Boss.def',
                          'clonezero/Zero2k0Boss.def', OUT / case['name'], stage=stage)
            if code != 0 or not trace.exists():
                summaries.append({'case': case['name'], 'error': f'engine rc={code}'})
                continue
        summaries.append(summarize(case['name'], trace))
        print('done', case['name'], 'damage', summaries[-1].get('damage'))
    out = ROOT / 'docs/clone-zero-import/native-probe.json'
    out.parent.mkdir(parents=True, exist_ok=True)
    if only and out.exists():
        existing = {s['case']: s for s in json.loads(out.read_text(encoding='utf-8'))['cases']}
        for s in summaries:
            existing[s['case']] = s
        summaries = [existing[k] for k in sorted(existing)]
    out.write_text(json.dumps({'runtime': 'Ikemen-GO R19T instrumented scratch runtime',
                               'p1': 'raw V1.3 Clone Zero (Zero2k0Boss.def), start x -70',
                               'p2': 'same raw Clone Zero at stage p2startx, life 1500, no inputs unless guarding',
                               'cases': summaries}, ensure_ascii=False, indent=1) + '\n',
                   encoding='utf-8')


if __name__ == '__main__':
    main()
