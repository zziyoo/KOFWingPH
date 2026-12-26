"""Native Ikemen-GO comparison runner for Clone Zero normals / throw / movement.

Uses the existing R19T instrumented scratch runtime; writes temporary stage
copies under that runtime and traces under build/clone-zero-native/.  The cache
is only reused when the scenario payload, stage, engine binary, probe source and
raw character source hashes all match, the trace digest matches the manifest,
the trace has contiguous unique frames with complete roots, and every case
satisfies its per-event evidence contract (damage events, guard events, throw
ticks, movement trajectory and recovery).  Produces
docs/clone-zero-import/native-probe.json plus a gate manifest.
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
HIT_STATES = set(range(5000, 5200)) | {231, 232}
GUARD_HIT = {150, 151, 152, 153}
GUARD_ENTRY = {150, 152}

BUTTONS = {
    200: ['x'], 205: ['x'], 210: ['y'], 215: ['y'], 220: ['a'], 225: ['a'], 230: ['b'], 235: ['b'],
    400: ['down', 'x'], 410: ['down', 'y'], 420: ['down', 'a'], 430: ['down', 'b'],
    600: ['x'], 610: ['y'], 620: ['a'], 630: ['b'], 640: ['y', 'b'], 250: ['y', 'b'],
}
FAR_X = {200: -12, 210: -20, 220: -14, 230: -10}
NEAR = {205, 215, 225, 235}
LOW = {400, 420, 430}
AIR = {600, 610, 620, 630, 640}
HIT_DELAY = {200: 3, 205: 3, 210: 13, 215: 6, 220: 3, 225: 3, 230: 7, 235: 5,
             400: 3, 410: 13, 420: 3, 430: 9,
             600: 3, 610: 3, 620: 3, 630: 3, 640: 3, 250: 9}
RUNTIME_SCRIPTS = ('Zero2k0Boss.def', 'Zero2k0.cmd', 'Zero2k0.cns', 'Zero2k0_-2.cns',
                   'Zero2k0_common.cns', 'Zero2k0_Helper.cns', 'Zero2k0.air')

# Per-event source/timing contracts for State 265 chains (observed native ticks).
CHAIN265 = {
    'special265_from_2a_hit': {
        'sources': [400, 265], 'damages': [56, 90],
        'hitDelays': [3, 13], 'entryGap': 11,
        'times': [4, 14], 'hitDef': [56, 90],
        'durations': [14, 44],
        'p2Sequence': [5000, 5001, 0, 5000, 5001, 0],
    },
    'special265_from_5c_hit': {
        'sources': [215, 265], 'damages': [125, 90],
        'hitDelays': [6, 13], 'entryGap': 44,
        'times': [7, 14], 'hitDef': [125, 90],
        'durations': [50, 44],
        'p2Sequence': [5000, 5001, 5000, 5001, 0],
    },
}

CHAIN265_BLOCK = {
    'special265_from_5c_block': {
        'sources': [215, 265], 'hitDelays': [6, 13], 'entryGap': 32,
        'times': [7, 14], 'hitDef': [125, 90],
        'durations': [38, 44],
        'guardState': 150,
        'p2GuardSequence': [150, 151, 150, 151],
    },
}

MOVEMENT_EXPECT = {
    'walk_forward': {
        'states': [20], 'durations': {20: 30},
        'minDx': 90, 'maxAbsY': 0.01,
        'runMonotonic': {20: 'up'}, 'runMinDx': {20: 85},
    },
    'short_hop': {
        'states': [40, 50, 52], 'durations': {40: 5, 50: 24, 52: 5},
        'maxAbsDx': 0.01, 'minY': -42.0, 'maxY': 0.01,
        'runMonotonic': {40: 'flat', 50: 'flat', 52: 'flat'},
        'runMinY': {50: -42.0},
    },
    'high_jump': {
        'states': [40, 50, 52], 'durations': {40: 5, 50: 32, 52: 5},
        'maxAbsDx': 0.01, 'minY': -74.0, 'maxY': 0.01,
        'runMonotonic': {40: 'flat', 50: 'flat', 52: 'flat'},
        'runMinY': {50: -74.0},
    },
    'run': {
        'states': [20, 100, 101], 'durations': {20: 2, 100: 20, 101: 3},
        'minDx': 105, 'maxAbsY': 0.01,
        'runMonotonic': {100: 'up'}, 'runMinDx': {100: 100},
    },
    'back_dash': {
        'states': [20, 105, 106], 'durations': {20: 2, 105: 16, 106: 5},
        'maxDx': -80, 'minY': -12.0, 'maxY': 0.01,
        'runMonotonic': {105: 'down'}, 'runMaxDx': {105: -80},
    },
}

THROW_EXPECT = {
    'damage': 187, 'damageTick': 49, 'releaseTick': 53, 'recoveryTick': 162,
    'p1Sequence': [810, 0], 'p2Sequence': [820, 822, 5100, 5101, 5110, 5120, 0],
}


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open('rb') as handle:
        for chunk in iter(lambda: handle.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


def trace_digest(path: Path) -> str:
    return sha256_file(path)


def evidence_fingerprint(meta: dict) -> str:
    return sha256_bytes(json.dumps(meta, sort_keys=True, separators=(',', ':'),
                                  ensure_ascii=False).encode('utf-8'))


def summary_matches_meta(summary: dict, meta: dict) -> bool:
    return (summary.get('traceSha256') == meta.get('traceSha256') and
            summary.get('evidenceFingerprint') == evidence_fingerprint(meta))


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
                 camera_x: int = 0, wide: bool = False, p1_y: int = 0,
                 no_screen_wall: bool = False) -> tuple[str, str]:
    """Create a scratch kfm-derived stage with explicit start/camera geometry."""
    tag = f'cz_s_p1_{p1_x}_p2_{p2_x}_y_{p2_y}_cam_{camera_x}_w{int(wide)}'.replace('-', 'm')
    if no_screen_wall:
        tag += '_nsw1'
    if p1_y != 0:
        tag += f'_p1y_{p1_y}'.replace('-', 'm')
    text = (RUNTIME / 'stages/kfm.def').read_text(encoding='latin1')
    text = re.sub(r'(?m)^startx\s*=\s*-?\d+', f'startx = {camera_x}', text, count=1)
    if wide or no_screen_wall:
        text = re.sub(r'(?m)^boundleft\s*=\s*-?\d+', 'boundleft = -1000', text)
        text = re.sub(r'(?m)^boundright\s*=\s*-?\d+', 'boundright = 1000', text)
    if no_screen_wall:
        # Keep physical stage walls at +-1000 while moving the screen-edge push boundary
        # outside the 231/232 slide range so knockback positions are unclamped.
        text = re.sub(r'(?m)^screenleft\s*=\s*-?\d+', 'screenleft = -400', text)
        text = re.sub(r'(?m)^screenright\s*=\s*-?\d+', 'screenright = -400', text)
    text = re.sub(r'p1startx\s*=\s*-?\d+', f'p1startx = {p1_x}', text)
    text = re.sub(r'p1starty\s*=\s*-?\d+', f'p1starty = {p1_y}', text)
    text = re.sub(r'p2startx\s*=\s*-?\d+', f'p2startx = {p2_x}', text)
    text = re.sub(r'p2starty\s*=\s*-?\d+', f'p2starty = {p2_y}', text)
    path = RUNTIME / 'stages' / f'{tag}.def'
    path.write_text(text, encoding='latin1')
    return f'stages/{tag}.def', sha256_file(path)


def press(buttons, start=5, length=2, seat=0):
    return {'seat': seat, 'startRS2': start, 'lenRS2': length, 'buttons': buttons}



# Source-derived probe specs for stage 8 AirCombo (230/250/255/640) and 255 GuardCancel.
AIR_COMBO_REPLAY_SPECS = {
    'ac_230_far_hit': dict(p1_x=-70, p2_x=-10, state=230, damage=118,
                           inputs=[press(['b'], 5, 2)]),
    'ac_230_air_target_hit': dict(p1_x=-70, p2_x=-10, state=230, damage=118,
                                  inputs=[press(['up'], 5, 8, seat=1), press(['b'], 16, 2)]),
    'ac_250_far_hit': dict(p1_x=-70, p2_x=-30, state=250, damage=145,
                           inputs=[press(['y', 'b'], 5, 2)]),
    'ac_250_close_hit': dict(p1_x=-55, p2_x=-25, state=250, damage=145,
                             inputs=[press(['y', 'b'], 5, 2)]),
    'ac_250_crouch_hit': dict(p1_x=-70, p2_x=-30, state=250, damage=145,
                              inputs=[press(['down'], 0, 20), press(['y', 'b'], 5, 2)]),
    'ac_250_mirror_hit': dict(p1_x=30, p2_x=-30, state=250, damage=145,
                              inputs=[press(['y', 'b'], 5, 2)]),
    'ac_250_air_target_hit': dict(p1_x=-70, p2_x=-30, state=250, damage=145,
                                  inputs=[press(['up'], 5, 4, seat=1), press(['y', 'b'], 20, 2)]),
    'ac_640_air_target_hit': dict(p1_x=-70, p2_x=-30, state=640, damage=132,
                                  inputs=[press(['up'], 5, 8, seat=1), press(['up'], 5, 8), press(['y', 'b'], 13, 2)]),
}

AIR_COMBO_KO_SPECS = {
    'ac_230_ko': dict(p1_x=-70, p2_x=-10, state=230, inputs=[press(['b'], 5, 2)]),
    'ac_250_ko': dict(p1_x=-70, p2_x=-30, state=250, inputs=[press(['y', 'b'], 5, 2)]),
    'ac_640_ko': dict(p1_x=-70, p2_x=-30, state=640,
                      inputs=[press(['up'], 5, 8), press(['y', 'b'], 13, 2)]),
}

GC_255_SPECS = {
    'gc255_150_k13': dict(p1_x=-70, p2_x=-10, power=2000, trigger=True, entry=14, guard=150, crouch=False,
                          inputs=[press(['left'], 10, 60), press(['b'], 5, 2, seat=1), press(['y', 'b'], 13, 1)]),
    'gc255_150_k22': dict(p1_x=-70, p2_x=-10, power=2000, trigger=True, entry=23, guard=150, crouch=False,
                          inputs=[press(['left'], 10, 60), press(['b'], 5, 2, seat=1), press(['y', 'b'], 22, 1)]),
    'gc255_150_k12_reject': dict(p1_x=-70, p2_x=-10, power=2000, trigger=False, entry=None, guard=None, crouch=False,
                                 inputs=[press(['left'], 10, 60), press(['b'], 5, 2, seat=1), press(['y', 'b'], 12, 1)]),
    'gc255_150_k23_reject': dict(p1_x=-70, p2_x=-10, power=2000, trigger=False, entry=None, guard=None, crouch=False,
                                 inputs=[press(['left'], 10, 60), press(['b'], 5, 2, seat=1), press(['y', 'b'], 23, 1)]),
    'gc255_150_low_power': dict(p1_x=-70, p2_x=-10, power=900, trigger=False, entry=None, guard=None, crouch=False,
                                inputs=[press(['left'], 10, 60), press(['b'], 5, 2, seat=1), press(['y', 'b'], 15, 1)]),
    'gc255_150_mirror_k13': dict(p1_x=70, p2_x=10, power=2000, trigger=True, entry=14, guard=150, crouch=False,
                                 inputs=[press(['right'], 10, 60), press(['b'], 5, 2, seat=1), press(['y', 'b'], 13, 1)]),
    'gc255_152_crouch_k13': dict(p1_x=-70, p2_x=-10, power=2000, trigger=True, entry=14, guard=152, crouch=True,
                                 inputs=[press(['down', 'left'], 0, 120), press(['b'], 5, 2, seat=1), press(['y', 'b'], 13, 1)]),
    'gc255_152_crouch_k22': dict(p1_x=-70, p2_x=-10, power=2000, trigger=True, entry=23, guard=152, crouch=True,
                                 inputs=[press(['down', 'left'], 0, 120), press(['b'], 5, 2, seat=1), press(['y', 'b'], 22, 1)]),
    'gc255_152_crouch_k12_reject': dict(p1_x=-70, p2_x=-10, power=2000, trigger=False, entry=None, guard=None, crouch=True,
                                        inputs=[press(['down', 'left'], 0, 120), press(['b'], 5, 2, seat=1), press(['y', 'b'], 12, 1)]),
    'gc255_152_crouch_k23_reject': dict(p1_x=-70, p2_x=-10, power=2000, trigger=False, entry=None, guard=None, crouch=True,
                                        inputs=[press(['down', 'left'], 0, 120), press(['b'], 5, 2, seat=1), press(['y', 'b'], 23, 1)]),
}


def case(name, kind, *, p2_x=-30, p1_x=-70, p2_y=0, camera_x=0, wide=False, p1_y=0,
         inputs, frames=300, expected_state=None, expected_damage=None,
         p2_life=None, side=None, p1_power=None, no_screen_wall=False):
    return {
        'name': name, 'kind': kind, 'p1_x': p1_x, 'p2_x': p2_x, 'p2_y': p2_y,
        'p1_y': p1_y, 'camera_x': camera_x, 'wide': wide, 'inputs': inputs, 'frames': frames,
        'expectedState': expected_state, 'expectedDamage': expected_damage,
        'p2Life': p2_life, 'side': side,
        'p1Power': p1_power, 'noScreenWall': no_screen_wall,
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
    # Cancel/re-entry and simultaneous entry/exit counter latch evidence.
    cases.append(case('counter_cancel_5a_5b', 'counter_cancel', p2_x=55, frames=300,
                      expected_state=220, expected_damage=69, inputs=[
                          press(['y'], 4, 2, seat=1), press(['x'], 5, 2), press(['a'], 13, 2)]))
    cases.append(case('counter_exit_5a_5b', 'counter_cancel', p2_x=60, frames=300,
                      expected_state=220, expected_damage=69, inputs=[
                          press(['x'], 0, 2, seat=1), press(['x'], 5, 2), press(['a'], 13, 2)]))
    cases.append(case('counter_same_frame_5c', 'counter_same_frame', p1_x=-20, p2_x=20, frames=300,
                      expected_state=215, expected_damage=125, inputs=[
                          press(['y'], 5, 2), press(['y'], 5, 2, seat=1)]))
    cases.append(case('counter_5c_cancel265', 'chain265_counter', p2_x=-30, frames=340,
                      expected_state=265, expected_damage=215, inputs=[
                          press(['down', 'y'], 4, 2, seat=1), press(['y'], 5, 2),
                          press(['right', 'x'], 13, 2)]))
    cases.append(case('reentry_265', 'reentry265', p1_x=-20, p2_x=10, frames=360,
                      expected_state=265, expected_damage=236, inputs=[
                          press(['down', 'x'], 5, 2), press(['right', 'x'], 10, 2),
                          press(['right', 'x'], 35, 2)]))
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
    cases.append(case('special260_hit', 'special260_hit', p2_x=-30, frames=300,
                      expected_state=260, expected_damage=125,
                      inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_air_hit', 'special260_air_hit', p2_x=-30, frames=340,
                      expected_state=260, expected_damage=125,
                      inputs=[press(['up'], 19, 8, seat=1), press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_block', 'special260_block', p2_x=-30, frames=320,
                      expected_state=260,
                      inputs=[press(['right'], 20, 140, seat=1), press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_corner_right_hit', 'special260_corner_hit', p1_x=900, p2_x=960,
                      camera_x=900, wide=True, frames=300, expected_state=260, expected_damage=125,
                      side='right', inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_corner_left_hit', 'special260_corner_hit', p1_x=-900, p2_x=-960,
                      camera_x=-900, wide=True, frames=300, expected_state=260, expected_damage=125,
                      side='left', inputs=[press(['left', 'x'], 5, 2)]))
    cases.append(case('special260_mirror_hit', 'special260_mirror_hit', p1_x=30, p2_x=-30, frames=300,
                      expected_state=260, expected_damage=125, inputs=[press(['left', 'x'], 5, 2)]))
    cases.append(case('special260_mirror_block', 'special260_mirror_block', p1_x=30, p2_x=-30, frames=320,
                      expected_state=260,
                      inputs=[press(['left'], 20, 140, seat=1), press(['left', 'x'], 5, 2)]))
    cases.append(case('special260_whiff', 'special260_whiff', p2_x=-30, p2_y=-200, frames=300,
                      expected_state=260, inputs=[press(['right', 'x'], 5, 2)]))
    # Raised-start high-altitude GroundSlam reactions (native 5030/5035/5050/5100 evidence).
    cases.append(case('special260_high_hit', 'special260_high_hit', p2_x=-30, p1_y=-175, p2_y=-160,
                      frames=360, expected_state=260, expected_damage=125,
                      inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_very_high_hit', 'special260_very_high_hit', p2_x=-30, p1_y=-515, p2_y=-500,
                      frames=380, expected_state=260, expected_damage=125,
                      inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_corner_contact_hit', 'special260_corner_contact_hit',
                      p1_x=930, p2_x=985, camera_x=900, wide=True, frames=320,
                      expected_state=260, expected_damage=125, side='right',
                      inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_ko', 'special260_ko', p2_x=-30, frames=260, p2_life=100,
                      expected_state=260, expected_damage=100, inputs=[press(['right', 'x'], 5, 2)]))
    cases.append(case('special260_no_tech', 'special260_no_tech', p2_x=-30, frames=260,
                      expected_state=260, expected_damage=125,
                      inputs=[press(['right', 'x'], 5, 2), press(['a', 'b'], 30, 20, seat=1)]))
    cases.append(case('air_normal_cancel_gate', 'air_cancel_gate', p2_x=-30, frames=230,
                      expected_state=200, expected_damage=56,
                      inputs=[press(['up'], 5, 1, seat=1), press(['x'], 8, 2), press(['x'], 16, 2)]))
    cases.append(case('special265_from_2a_hit', 'chain265', p2_x=-30, frames=320,
                      expected_state=265, expected_damage=146,
                      inputs=[press(['down', 'x'], 5, 2), press(['right', 'x'], 10, 2)]))
    cases.append(case('special265_from_5c_hit', 'chain265', p2_x=-30, frames=320,
                      expected_state=265, expected_damage=215,
                      inputs=[press(['y'], 5, 2), press(['right', 'x'], 13, 2)]))
    cases.append(case('special265_from_5c_block', 'chain265_block', p2_x=-30, frames=320,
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

    # ---- Stage 8: ground CD 250, guard-cancel CD 255 and p2stateno 231/232/5120 reactions ----
    for name, kw in AIR_COMBO_REPLAY_SPECS.items():
        cases.append(case(name, 'air_combo_replay', p1_x=kw['p1_x'], p2_x=kw['p2_x'],
                          inputs=kw['inputs'], frames=300, expected_state=kw['state'],
                          expected_damage=kw['damage'], wide=True, no_screen_wall=True,
                          p1_power=kw.get('p1_power', 0)))
    for name, kw in AIR_COMBO_KO_SPECS.items():
        cases.append(case(name, 'air_combo_ko', p1_x=kw['p1_x'], p2_x=kw['p2_x'],
                          inputs=kw['inputs'], frames=300, expected_state=kw['state'],
                          p2_life=80, wide=True, no_screen_wall=True))
    for name, kw in GC_255_SPECS.items():
        cases.append(case(name, 'guard_cancel_255', p1_x=kw['p1_x'], p2_x=kw['p2_x'],
                          inputs=kw['inputs'], frames=300, expected_state=255 if kw['trigger'] else None,
                          wide=True, no_screen_wall=True, p1_power=kw['power']))
    return cases


def scenario_payload(c: dict) -> dict:
    payload = {'name': c['name'], 'maxFrames': c['frames'], 'seed': SEED,
               'inputs': c['inputs'], 'assertInputs': [], 'suppressAi': True}
    if c.get('p2Life') is not None:
        payload['p2Life'] = c['p2Life']
    if c.get('p1Power') is not None:
        payload['p1Power'] = c['p1Power']
    return payload


def parse_trace(path: Path):
    return [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines() if line.strip()]


def validate_trace_rows(rows: list[dict], payload: dict, name: str) -> list[str]:
    errors: list[str] = []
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

    trace_rows = [r for r in rows if r.get('rec') == 'trace' and r.get('phase') == 'before-command']
    if not trace_rows:
        errors.append('no before-command trace rows')
        return errors
    frames = [r.get('frame') for r in trace_rows]
    if any(not isinstance(f, int) for f in frames):
        errors.append('non-integer trace frame')
        return errors
    if len(set(frames)) != len(frames):
        errors.append('duplicate trace frames')
    expected_frames = list(range(payload['maxFrames']))
    if frames != expected_frames:
        errors.append(f'trace frames not contiguous 0..{payload["maxFrames"] - 1}: '
                      f'count={len(frames)} first={frames[0]} last={frames[-1]}')
    root_ok = True
    for row in trace_rows:
        actors = row.get('actors')
        if not isinstance(actors, list):
            errors.append(f'frame {row.get("frame")} missing actors')
            root_ok = False
            break
        roots = [a for a in actors if isinstance(a, dict) and a.get('role') == 'root']
        ps = sorted(a.get('p') for a in roots)
        if ps != [1, 2]:
            errors.append(f'frame {row.get("frame")} root actors {ps} != [1, 2]')
            root_ok = False
            break
        for actor in roots:
            missing = [k for k in ('st', 'tm', 'x', 'y', 'lf', 'mt', 'v9') if k not in actor]
            if missing:
                errors.append(f'frame {row.get("frame")} root p{actor.get("p")} missing {missing}')
                root_ok = False
                break
            if 'v9' in actor and (type(actor['v9']) is not int or actor['v9'] not in (0, 1)):
                errors.append(f'frame {row.get("frame")} root p{actor.get("p")} invalid v9 {actor["v9"]}')
                root_ok = False
                break
        if not root_ok:
            break
    if len(dones) == 1 and root_ok:
        rs2 = [r['frame'] for r in trace_rows if r.get('roundState') == 2]
        if not rs2:
            errors.append('no round state 2 trace rows')
        elif dones[0].get('rs2FirstFrame') != rs2[0]:
            errors.append(f"rs2 mismatch {rs2[0]} != {dones[0].get('rs2FirstFrame')}")
    return errors


def gate_trace(name: str, trace_path: Path, stderr_path: Path, scenario_path: Path,
               payload: dict, expected_digest: str | None = None) -> tuple[list[dict], dict]:
    errors = []
    digest = None
    if not scenario_path.exists() or json.loads(scenario_path.read_text(encoding='utf-8')) != payload:
        errors.append('scenario payload mismatch')
    if not trace_path.exists() or trace_path.stat().st_size == 0:
        errors.append('trace missing/empty')
        return [], {'errors': errors, 'traceSha256': None}
    digest = trace_digest(trace_path)
    if expected_digest is not None and digest != expected_digest:
        errors.append(f'trace digest mismatch {digest} != {expected_digest}')
    rows = parse_trace(trace_path)
    errors.extend(validate_trace_rows(rows, payload, name))
    if not stderr_path.exists():
        errors.append('stderr log missing')
    else:
        err = stderr_path.read_text(encoding='utf-8', errors='replace')
        if f'R19T_PROBE_DONE {name}' not in err:
            errors.append('stderr missing R19T_PROBE_DONE')
        if 'R19T_PROBE_ERROR' in err:
            errors.append('stderr has R19T_PROBE_ERROR')
    dones = [r for r in rows if r.get('rec') == 'done']
    return rows, {'errors': errors, 'done': dones[0] if len(dones) == 1 else None,
                  'traceSha256': digest}


def _state_runs(frame_rows: list[dict], key: str) -> list[dict]:
    runs: list[dict] = []
    for row in frame_rows:
        actor = row[key]
        rel = row['rel']
        if runs and runs[-1]['st'] == actor['st']:
            run = runs[-1]
            run['last'] = rel
            run['frames'] += 1
            run['tmLast'] = actor['tm']
            run['xLast'] = actor['x']
            run['yMin'] = min(run['yMin'], actor['y'])
            run['yMax'] = max(run['yMax'], actor['y'])
            run['hdMax'] = max(run['hdMax'], actor.get('hd') or 0)
            dx = actor['x'] - run['_lastX']
            if dx > 1e-9:
                run['_signs'].add(1)
            elif dx < -1e-9:
                run['_signs'].add(-1)
            run['_lastX'] = actor['x']
        else:
            runs.append({
                'st': actor['st'], 'first': rel, 'last': rel, 'frames': 1,
                'tmFirst': actor['tm'], 'tmLast': actor['tm'],
                'xFirst': actor['x'], 'xLast': actor['x'],
                'yMin': actor['y'], 'yMax': actor['y'],
                'hdMax': actor.get('hd') or 0,
                '_lastX': actor['x'], '_signs': set(),
            })
    for run in runs:
        signs = run.pop('_signs')
        run.pop('_lastX', None)
        run['xDelta'] = run['xLast'] - run['xFirst']
        if not signs:
            run['xMonotonic'] = 'flat'
        elif signs == {1}:
            run['xMonotonic'] = 'up'
        elif signs == {-1}:
            run['xMonotonic'] = 'down'
        else:
            run['xMonotonic'] = 'mixed'
    return runs


def _var9_changes(trace: list[dict], start: int, seat: int) -> list[dict]:
    """Full-trace var(9) transitions for one root seat (before-command samples)."""
    out: list[dict] = []
    prev = None
    for row in trace:
        rel = row['frame'] - start
        if rel < 0:
            continue
        roots = {a['p']: a for a in row['actors'] if a.get('role') == 'root'}
        own, other = roots.get(seat), roots.get(3 - seat)
        if own is None or other is None:
            continue
        value = own.get('v9')
        if value != prev:
            out.append({
                'f': rel, 'v9': value, 'ownState': own.get('st'),
                'targetState': other.get('st'), 'targetStateType': other.get('stt'),
                'targetMoveType': other.get('mt'),
            })
            prev = value
    return out


def summarize(c: dict, rows: list[dict], done: dict, meta: dict | None = None) -> dict:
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
        'stage': ({'p1_x': c['p1_x'], 'p2_x': c['p2_x'], 'p2_y': c['p2_y'],
                   'p1_y': c['p1_y'], 'camera_x': c['camera_x'], 'wide': c['wide'],
                   'noScreenWall': True} if c.get('noScreenWall') else
                  {'p1_x': c['p1_x'], 'p2_x': c['p2_x'], 'p2_y': c['p2_y'],
                   'p1_y': c['p1_y'], 'camera_x': c['camera_x'], 'wide': c['wide']}),
        'traceSha256': meta.get('traceSha256') if meta else None,
        'evidenceFingerprint': evidence_fingerprint(meta) if meta else None,
        'traceFrames': 0,
        'samples': [], 'p1States': [], 'p2States': [],
        'p1Runs': [], 'p2Runs': [],
        'p1StateSet': [], 'p2StateSet': [],
        'p2InitialLife': None, 'minP2Life': 1500, 'damage': 0,
        'p1InitialLife': None, 'minP1Life': 1500, 'p1Damage': 0, 'p1LifeChanges': [],
        'p2HitFrame': None, 'p2GuardHitFrame': None, 'p1MoveEntryFrame': None,
        'p1Recovered': False, 'p2Recovered': False,
        'p1RecoveredFrame': None, 'p2RecoveredFrame': None,
        'p2MaxX': -1e9, 'p2MinX': 1e9, 'p1MaxY': 0, 'p1MaxX': -1e9, 'p1MinX': 1e9,
        'p1FacingAtMove': None, 'p1Var5AtEntry': None, 'p1Var5AtHit': None,
        'p1Fvar1AtHit': None, 'p1HitDefDamageMax': 0, 'p2DefenseBefore': None,
        'p2DefenseAfter': None, 'lifeChanges': [], 'guardEvents': [],
        'p1HitStates': [], 'p2HitStates': [],
        'p1GuardStates': [], 'p2GuardStates': [],
    }
    frame_rows: list[dict] = []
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
        frame_rows.append({'rel': rel, 'p1': p1, 'p2': p2})
        if result['p2InitialLife'] is None:
            result['p2InitialLife'] = p2['lf']
            result['minP2Life'] = p2['lf']
            result['p1InitialLife'] = p1['lf']
            result['minP1Life'] = p1['lf']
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
            if result['p1RecoveredFrame'] is None:
                result['p1RecoveredFrame'] = rel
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
        result['minP2Life'] = min(result['minP2Life'], p2['lf'])
        result['minP1Life'] = min(result['minP1Life'], p1['lf'])
        result['p1MaxY'] = max(result['p1MaxY'], p1['y'])
        result['p1MaxX'] = max(result['p1MaxX'], p1['x'])
        result['p1MinX'] = min(result['p1MinX'], p1['x'])
        result['p2MaxX'] = max(result['p2MaxX'], p2['x'])
        result['p2MinX'] = min(result['p2MinX'], p2['x'])
        if p2['st'] != 0:
            p2_left_idle = True
        elif p2_left_idle:
            p2_recovered = True
            if result['p2RecoveredFrame'] is None:
                result['p2RecoveredFrame'] = rel
        if rel <= 30 or p2['st'] not in (0, 150, 151, 152, 153):
            result['samples'].append({
                'f': rel,
                'p1': {'st': p1['st'], 'tm': p1['tm'], 'x': round(p1['x'], 2), 'y': round(p1['y'], 2),
                       'hp': p1['hp'], 'ctrl': p1['ctrl'], 'v5': p1.get('v5'), 'fv1': p1.get('fv1'),
                       'hd': p1.get('hd')},
                'p2': {'st': p2['st'], 'tm': p2['tm'], 'x': round(p2['x'], 2), 'y': round(p2['y'], 2),
                       'lf': p2['lf'], 'hp': p2['hp'], 'mt': p2['mt'], 'fd': p2.get('fd')},
            })
    result['traceFrames'] = len(frame_rows)
    if not frame_rows:
        return {'case': c['name'], 'error': 'no trace frames in round state 2 window'}
    if ((c['kind'].startswith('special260') and c['kind'] != 'special260_whiff') or c['kind'] == 'air_cancel_gate'
            or c['kind'] in ('air_combo_replay', 'guard_cancel_255')
            or c['name'] in ('hit_230', 'block_230', 'hit_640', 'block_640', 'hit_250', 'block_250')):
        rows_pf = []
        for row in frame_rows:
            if not (0 <= row['rel'] <= 140):
                continue
            entry = {
                'f': row['rel'],
                'p1st': row['p1']['st'], 'p1tm': row['p1']['tm'], 'p1x': round(row['p1']['x'], 3),
                'p1f': row['p1'].get('f'),
                'p2st': row['p2']['st'], 'p2tm': row['p2']['tm'], 'p2x': round(row['p2']['x'], 3),
                'p2y': round(row['p2']['y'], 3), 'p2an': row['p2']['an'], 'p2ae': row['p2']['ae'],
                'p2at': row['p2']['at'], 'p2sh': row['p2'].get('sh'), 'p2stt': row['p2'].get('stt'),
                'p2mt': row['p2'].get('mt'), 'p2lf': row['p2']['lf'], 'p2f': row['p2'].get('f'),
                'p2ctrl': row['p2']['ctrl'],
            }
            if (c['kind'] in ('air_combo_replay', 'guard_cancel_255') or c['name'] in (
                    'hit_230', 'block_230', 'hit_640', 'block_640', 'hit_250', 'block_250', 'whiff_250')):
                entry.update({
                    'p1y': round(row['p1']['y'], 3), 'p1hp': row['p1']['hp'],
                    'p1spt': row['p1'].get('spt') or 0, 'p1pw': row['p1'].get('pw') or 0,
                    'p1v9': row['p1'].get('v9') or 0, 'p1an': row['p1']['an'], 'p1ae': row['p1']['ae'],
                    'p2v9': row['p2'].get('v9') or 0,
                })
            rows_pf.append(entry)
        result['perFrame'] = rows_pf

    result['p1Runs'] = _state_runs(frame_rows, 'p1')
    result['p2Runs'] = _state_runs(frame_rows, 'p2')
    result['p1Var9'] = _var9_changes(trace, start, 1)
    result['p2Var9'] = _var9_changes(trace, start, 2)
    result['p1StateSet'] = sorted(p1_states)
    result['p2StateSet'] = sorted(p2_states)
    result['p1Recovered'] = p1_recovered
    result['p2Recovered'] = p2_recovered
    result['damage'] = (result['p2InitialLife'] or 0) - result['minP2Life']
    result['p1Damage'] = (result['p1InitialLife'] or 0) - result['minP1Life']

    # Per-event life changes: sourceFrame is the frame whose actors caused the drop
    # (native trace writes the life delta on the following before-command row).
    prev_lf = None
    prev_p1_lf = None
    for i, row in enumerate(frame_rows):
        p2 = row['p2']
        p1 = row['p1']
        if prev_lf is not None and p2['lf'] < prev_lf:
            prev = frame_rows[i - 1]
            p1_before, p2_before = prev['p1'], prev['p2']
            result['lifeChanges'].append({
                'f': row['rel'], 'sourceFrame': prev['rel'],
                'before': prev_lf, 'after': p2['lf'], 'damage': prev_lf - p2['lf'],
                'p1State': p1_before['st'], 'p1Time': p1_before['tm'],
                'p2State': p2_before['st'], 'p2Time': p2_before['tm'],
                'p1HitDefDamage': p1_before.get('hd') or 0,
                'p1Var5': p1_before.get('v5'), 'p2Defense': p2_before.get('fd'),
                'p2MoveType': p2_before.get('mt'),
                'fdBefore': p2_before.get('fd'), 'fdAfter': p2.get('fd'),
                'v5': p1_before.get('v5'), 'cd': p2_before.get('cd'),
            })
        if prev_p1_lf is not None and p1['lf'] < prev_p1_lf:
            prev = frame_rows[i - 1]
            p1_before, p2_before = prev['p1'], prev['p2']
            result['p1LifeChanges'].append({
                'f': row['rel'], 'sourceFrame': prev['rel'],
                'before': prev_p1_lf, 'after': p1['lf'], 'damage': prev_p1_lf - p1['lf'],
                'p1State': p1_before['st'], 'p1Time': p1_before['tm'],
                'p2State': p2_before['st'], 'p2Time': p2_before['tm'],
                'p2HitDefDamage': p2_before.get('hd') or 0,
                'p1Var5': p1_before.get('v5'), 'p2Var5': p2_before.get('v5'),
            })
        prev_lf = p2['lf']
        prev_p1_lf = p1['lf']

    for i, row in enumerate(frame_rows):
        p2, p1 = row['p2'], row['p1']
        prev_p2 = frame_rows[i - 1]['p2'] if i > 0 else None
        if p2['st'] in GUARD_ENTRY and (prev_p2 is None or prev_p2['st'] not in GUARD_ENTRY):
            result['guardEvents'].append({
                'f': row['rel'], 'state': p2['st'], 'tm': p2['tm'],
                'p1State': p1['st'], 'p1Time': p1['tm'],
                'p1HitDefDamage': p1.get('hd') or 0,
                'p2Life': p2['lf'], 'p2MoveType': p2.get('mt'),
            })

    contact = result['p2HitFrame'] if result['p2HitFrame'] is not None else result['p2GuardHitFrame']
    if contact is not None:
        for row in trace:
            rel = row['frame'] - start
            if rel == contact + 3:
                p2 = next((a for a in row['actors'] if a.get('role') == 'root' and a['p'] == 2), None)
                if p2 is not None:
                    result['p2DefenseAfter'] = p2.get('fd')
                break

    if c['kind'] == 'movement':
        runs = result['p1Runs']
        non_idle = [r for r in runs if r['st'] != 0]
        result['movement'] = {
            'frames': len(frame_rows),
            'runs': runs,
            'stateSequence': [r['st'] for r in runs],
            'xFirst': frame_rows[0]['p1']['x'], 'xLast': frame_rows[-1]['p1']['x'],
            'xDelta': frame_rows[-1]['p1']['x'] - frame_rows[0]['p1']['x'],
            'xMin': min(r['p1']['x'] for r in frame_rows), 'xMax': max(r['p1']['x'] for r in frame_rows),
            'yMin': min(r['p1']['y'] for r in frame_rows), 'yMax': max(r['p1']['y'] for r in frame_rows),
            'recovered': frame_rows[-1]['p1']['st'] == 0 and bool(non_idle),
        }

    if c['kind'] == 'throw':
        grab = next((r for r in frame_rows if r['p1']['st'] == 810 and r['p2']['st'] == 820), None)
        grab_frame = grab['rel'] if grab else None
        damage_event = next((lc for lc in result['lifeChanges'] if lc['damage'] > 0), None)
        release = next((r for r in frame_rows if grab_frame is not None and
                        r['rel'] > grab_frame and r['p2']['st'] == 822), None)
        p1_rec = next((r for r in frame_rows if grab_frame is not None and
                       r['rel'] > grab_frame and r['p1']['st'] == 0), None)
        p2_rec = next((r for r in frame_rows if grab_frame is not None and
                       r['rel'] > grab_frame and r['p2']['st'] == 0), None)
        throw = {
            'grabFrame': grab_frame,
            'grab': None if grab is None else {
                'p1State': grab['p1']['st'], 'p1Time': grab['p1']['tm'],
                'p2State': grab['p2']['st'], 'p2Time': grab['p2']['tm'],
            },
            'damage': None if damage_event is None else {
                **damage_event,
                'sinceGrab': None if grab_frame is None else damage_event['sourceFrame'] - grab_frame,
            },
            'release': None if release is None else {
                'f': release['rel'],
                'sinceGrab': None if grab_frame is None else release['rel'] - grab_frame,
                'p1State': release['p1']['st'], 'p1Time': release['p1']['tm'],
                'p2State': release['p2']['st'], 'p2Time': release['p2']['tm'],
            },
            'p1RecoveredFrame': p1_rec['rel'] if p1_rec else None,
            'p2RecoveredFrame': p2_rec['rel'] if p2_rec else None,
            'p1Sequence': [r['st'] for r in result['p1Runs']
                           if grab_frame is not None and r['first'] >= grab_frame],
            'p2Sequence': [r['st'] for r in result['p2Runs']
                           if grab_frame is not None and r['first'] >= grab_frame],
        }
        result['throw'] = throw
    return result


def _find_run(runs: list[dict], state: int, frame: int) -> dict | None:
    return next((r for r in runs if r['st'] == state and r['first'] <= frame <= r['last']), None)


def _has_run_after(runs: list[dict], state: int, frame: int) -> bool:
    return any(r['st'] == state and r['first'] > frame for r in runs)


def _validate_chain265(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    spec = CHAIN265[c['name']]
    events = s.get('lifeChanges') or []
    if len(events) != 2:
        errors.append(f"expected two damage events, saw {len(events)}")
        return errors
    p1runs = s.get('p1Runs') or []
    p2runs = s.get('p2Runs') or []
    for i, ev in enumerate(events):
        if ev['damage'] != spec['damages'][i]:
            errors.append(f"damage[{i}] {ev['damage']} != {spec['damages'][i]}")
        if ev['p1State'] != spec['sources'][i]:
            errors.append(f"damage[{i}] source state {ev['p1State']} != {spec['sources'][i]}")
        if ev['p2State'] not in HIT_STATES:
            errors.append(f"damage[{i}] target state {ev['p2State']} is not a hit state")
        if ev['p1Time'] != spec['times'][i]:
            errors.append(f"damage[{i}] source time {ev['p1Time']} != {spec['times'][i]}")
        if ev['p1HitDefDamage'] != spec['hitDef'][i]:
            errors.append(f"damage[{i}] HitDef damage {ev['p1HitDefDamage']} != {spec['hitDef'][i]}")
        if ev['f'] != ev['sourceFrame'] + 1:
            errors.append(f"damage[{i}] life drop frame {ev['f']} != source+1 {ev['sourceFrame'] + 1}")
    r0 = _find_run(p1runs, spec['sources'][0], events[0]['sourceFrame'])
    r1 = _find_run(p1runs, 265, events[1]['sourceFrame'])
    if r0 is None:
        errors.append(f"missing P1 source run {spec['sources'][0]} around frame {events[0]['sourceFrame']}")
    else:
        if events[0]['sourceFrame'] - r0['first'] != spec['hitDelays'][0]:
            errors.append(f"first hit delay {events[0]['sourceFrame'] - r0['first']} != {spec['hitDelays'][0]}")
        if r0['frames'] != spec['durations'][0]:
            errors.append(f"source run {spec['sources'][0]} duration {r0['frames']} != {spec['durations'][0]}")
    if r1 is None:
        errors.append(f"missing P1 state 265 run around frame {events[1]['sourceFrame']}")
    else:
        if events[1]['sourceFrame'] - r1['first'] != spec['hitDelays'][1]:
            errors.append(f"265 hit delay {events[1]['sourceFrame'] - r1['first']} != {spec['hitDelays'][1]}")
        if r1['frames'] != spec['durations'][1]:
            errors.append(f"265 run duration {r1['frames']} != {spec['durations'][1]}")
        if r0 is not None and r1['first'] - events[0]['sourceFrame'] != spec['entryGap']:
            errors.append(f"265 entry gap {r1['first'] - events[0]['sourceFrame']} != {spec['entryGap']}")
        if not _has_run_after(p1runs, 0, r1['last']):
            errors.append('P1 did not recover to state 0 after 265')
    if not s.get('p1Recovered'):
        errors.append('P1 did not recover to state 0')
    if not s.get('p2Recovered'):
        errors.append('P2 did not recover to state 0')
    p2_seq = [r['st'] for r in p2runs
              if r['first'] >= events[0]['sourceFrame'] and (r['st'] in HIT_STATES or r['st'] == 0)]
    if p2_seq != spec['p2Sequence']:
        errors.append(f"P2 state sequence {p2_seq} != {spec['p2Sequence']}")
    total = sum(spec['damages'])
    if s['damage'] != total or (s['p2InitialLife'] or 0) - s['minP2Life'] != total:
        errors.append(f"total damage {s['damage']} != {total}")
    return errors


def _validate_chain265_block(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    spec = CHAIN265_BLOCK[c['name']]
    events = s.get('guardEvents') or []
    if len(events) != 2:
        errors.append(f"expected two guard events, saw {len(events)}")
        return errors
    if s.get('lifeChanges'):
        errors.append(f"block chain took damage: {s['lifeChanges']}")
    if s['damage'] != 0 or s['minP2Life'] != s['p2InitialLife']:
        errors.append(f"block chain life changed: {s['p2InitialLife']} -> {s['minP2Life']}")
    p1runs = s.get('p1Runs') or []
    p2runs = s.get('p2Runs') or []
    for i, ev in enumerate(events):
        if ev['state'] != spec['guardState'] or ev['tm'] != 0:
            errors.append(f"guard[{i}] state/time {ev['state']}/{ev['tm']} != 150/0")
        if ev['p1State'] != spec['sources'][i]:
            errors.append(f"guard[{i}] source state {ev['p1State']} != {spec['sources'][i]}")
        if ev['p1Time'] != spec['times'][i]:
            errors.append(f"guard[{i}] source time {ev['p1Time']} != {spec['times'][i]}")
        if ev['p1HitDefDamage'] != spec['hitDef'][i]:
            errors.append(f"guard[{i}] HitDef damage {ev['p1HitDefDamage']} != {spec['hitDef'][i]}")
    r0 = next((r for r in p1runs if r['st'] == spec['sources'][0] and r['first'] <= events[0]['f'] <= r['last']), None)
    r1 = next((r for r in p1runs if r['st'] == 265 and r['first'] <= events[1]['f'] <= r['last']), None)
    if r0 is None:
        errors.append(f"missing P1 source run {spec['sources'][0]}")
    else:
        if events[0]['f'] - r0['first'] != spec['hitDelays'][0]:
            errors.append(f"first guard delay {events[0]['f'] - r0['first']} != {spec['hitDelays'][0]}")
        if r0['frames'] != spec['durations'][0]:
            errors.append(f"source run duration {r0['frames']} != {spec['durations'][0]}")
    if r1 is None:
        errors.append('missing P1 state 265 run')
    else:
        if events[1]['f'] - r1['first'] != spec['hitDelays'][1]:
            errors.append(f"265 guard delay {events[1]['f'] - r1['first']} != {spec['hitDelays'][1]}")
        if r1['frames'] != spec['durations'][1]:
            errors.append(f"265 run duration {r1['frames']} != {spec['durations'][1]}")
        if r0 is not None and r1['first'] - events[0]['f'] != spec['entryGap']:
            errors.append(f"265 entry gap {r1['first'] - events[0]['f']} != {spec['entryGap']}")
        if not _has_run_after(p1runs, 0, r1['last']):
            errors.append('P1 did not recover to state 0 after 265')
    p2_guard_seq = [r['st'] for r in p2runs
                    if r['first'] >= events[0]['f'] and r['st'] in GUARD_HIT]
    if p2_guard_seq != spec['p2GuardSequence']:
        errors.append(f"P2 guard sequence {p2_guard_seq} != {spec['p2GuardSequence']}")
    if not _has_run_after(p2runs, 0, events[1]['f']):
        errors.append('P2 did not recover to state 0 after blocked 265')
    if not s.get('p1Recovered'):
        errors.append('P1 did not recover to state 0')
    if not s.get('p2Recovered'):
        errors.append('P2 did not recover to state 0')
    return errors


SPECIAL260_SLAM_Y = [20, 16.3, 13, 10.1, 7.6, 5.5, 3.8, 2.5, 1.6, 1.1, 1.0, 1.3, 2.0, 3.1, 4.6, 6.5, 8.8, 11.5, 14.6]
SPECIAL260_GROUND_SLAM_X = 20 / 17


def _close(a: float, b: float, tol: float = 0.06) -> bool:
    return abs(a - b) <= tol


def _validate_special260_reaction(c: dict, s: dict, hit_state: int, air: bool) -> list[str]:
    errors: list[str] = []
    events = s.get('lifeChanges') or []
    if len(events) != 1:
        return [f"expected one damage event, saw {len(events)}"]
    ev = events[0]
    if ev['damage'] != 125 or s['damage'] != 125:
        errors.append(f"260 damage {ev['damage']}/{s['damage']} != 125")
    if ev['p1State'] != 260 or ev['p2State'] not in HIT_STATES:
        errors.append(f"260 hit source states {ev['p1State']}->{ev['p2State']}")
    if ev['p1Time'] != 20 or ev['p1HitDefDamage'] != 125:
        errors.append(f"260 hit time/HitDef {ev['p1Time']}/{ev['p1HitDefDamage']} != 20/125")
    if ev['sourceFrame'] != 25 or ev['f'] != 26:
        errors.append(f"260 hit source/life frame {ev['sourceFrame']}/{ev['f']} != 25/26")
    p1runs = s.get('p1Runs') or []
    r = _find_run(p1runs, 260, ev['sourceFrame'])
    if r is None:
        errors.append('missing P1 state 260 run at hit')
    else:
        if r['first'] != 6:
            errors.append(f"260 entry frame {r['first']} != 6")
        if ev['sourceFrame'] - r['first'] != 19:
            errors.append(f"260 hit delay {ev['sourceFrame'] - r['first']} != 19")
        if r['frames'] != 50:
            errors.append(f"260 run duration {r['frames']} != 50")
        if not _has_run_after(p1runs, 0, r['last']):
            errors.append('P1 did not recover to state 0 after 260')
    p2runs = s.get('p2Runs') or []
    p2_seq = [r['st'] for r in p2runs
              if r['first'] >= ev['sourceFrame'] and (r['st'] in HIT_STATES or r['st'] == 0)]
    expected = [hit_state, 5030, 5050, 5100, 5101, 5110, 5120, 0]
    if p2_seq != expected:
        errors.append(f"P2 state sequence {p2_seq} != {expected}")
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append('P1/P2 did not recover to state 0')

    frames = {row['f']: row for row in s.get('perFrame') or []}
    def at(off: int) -> dict:
        return frames.get(25 + off, {})
    if any((25 + off) not in frames for off in range(95)):
        errors.append('260 per-frame trace missing contiguous hit..recovery frames 25..119')
        return errors
    start_y = at(0).get('p2y')
    if start_y is None:
        return errors
    if air:
        if not (start_y < -5):
            errors.append(f"air hit start height {start_y} is not airborne")
    elif not _close(start_y, 0):
        errors.append(f"ground hit start height {start_y} != 0")
    for off in range(0, 12):
        row = at(off)
        if row.get('p2st') != hit_state:
            errors.append(f"offset {off} state {row.get('p2st')} != {hit_state}")
            break
        if not _close(row.get('p2y', 1e9), start_y):
            errors.append(f"offset {off} y {row.get('p2y')} != {start_y}")
        if row.get('p2sh') != 11 - off:
            errors.append(f"offset {off} shake {row.get('p2sh')} != {11 - off}")
        if off > 0 and row.get('p2an') != 5030:
            errors.append(f"offset {off} anim {row.get('p2an')} != 5030")
        if off > 0 and row.get('p2stt') != 'A':
            errors.append(f"offset {off} stateType {row.get('p2stt')} != A")
        if off <= 10 and row.get('p1tm') != 20:
            errors.append(f"offset {off} P1 time {row.get('p1tm')} != 20")
    if at(11).get('p1tm') != 21:
        errors.append(f"offset 11 P1 time {at(11).get('p1tm')} != 21")
    if at(12).get('p2st') != 5030 or at(12).get('p2an') != 5030 or not _close(at(12).get('p2y', 1e9), start_y + 20):
        errors.append(f"5030 frame {at(12)}")
    if at(13).get('p2st') != 5050 or at(13).get('p2an') != 5050 or not _close(at(13).get('p2y', 1e9), start_y + 41.1):
        errors.append(f"5050 frame {at(13)}")
    for off in range(14, 18):
        if at(off).get('p2st') != 5100 or at(off).get('p2an') != 5100 or not _close(at(off).get('p2y', 1e9), 0):
            errors.append(f"5100 offset {off} {at(off)}")
    for i, off in enumerate(range(18, 37)):
        if at(off).get('p2st') != 5101 or at(off).get('p2an') != 5160 or not _close(at(off).get('p2y', 1e9), SPECIAL260_SLAM_Y[i]):
            errors.append(f"5101 offset {off} y/an/state {at(off).get('p2y')}/{at(off).get('p2an')}/{at(off).get('p2st')} != {SPECIAL260_SLAM_Y[i]}/5160/5101")
    for off in range(37, 40):
        if at(off).get('p2st') != 5110 or at(off).get('p2an') != 5170 or not _close(at(off).get('p2y', 1e9), 0):
            errors.append(f"5110 impact offset {off} {at(off)}")
    for off in range(40, 67):
        if at(off).get('p2st') != 5110 or at(off).get('p2an') != 5110 or not _close(at(off).get('p2y', 1e9), 0):
            errors.append(f"5110 lying offset {off} {at(off)}")
    for off in range(67, 94):
        if at(off).get('p2st') != 5120 or at(off).get('p2an') != 5120 or not _close(at(off).get('p2y', 1e9), 0):
            errors.append(f"5120 offset {off} {at(off)}")
    if at(94).get('p2st') != 0 or not at(94).get('p2ctrl'):
        errors.append(f"recovery offset 94 {at(94)}")
    for off in range(14, 94):
        if at(off).get('p2stt') != 'L':
            errors.append(f"offset {off} stateType {at(off).get('p2stt')} != L")
            break
    if at(94).get('p2stt') != 'S':
        errors.append(f"recovery stateType {at(94).get('p2stt')} != S")

    hit_row = at(0)
    if air:
        # Air branch uses source air.velocity=2 (toward attacker), then push separates
        # the overlap; 5101 slides toward the attacker by 0.75/frame after push split.
        x0 = hit_row.get('p2x', 0)
        if not _close(at(12).get('p2x', 0) - x0, -2.0):
            errors.append(f"air 5030 dx {at(12).get('p2x', 0) - x0} != -2")
        if not _close(at(13).get('p2x', 0) - at(12).get('p2x', 0), -2.0):
            errors.append(f"air 5050 dx {at(13).get('p2x', 0) - at(12).get('p2x', 0)} != -2")
        if not _close(at(14).get('p2x', 0) - at(13).get('p2x', 0), 2.0):
            errors.append(f"air 5100 push dx {at(14).get('p2x', 0) - at(13).get('p2x', 0)} != 2")
        for off in range(19, 37):
            if not _close(at(off).get('p2x', 0) - at(off - 1).get('p2x', 0), -0.75):
                errors.append(f"air 5101 dx offset {off} != -0.75")
                break
        for off in range(37, 67):
            if at(off).get('p2x', 0) >= at(off - 1).get('p2x', 0):
                errors.append(f"air 5110 x not sliding toward attacker at offset {off}")
                break
        for off in range(67, 94):
            if not _close(at(off).get('p2x', 0), at(66).get('p2x', 0)):
                errors.append(f"air 5120 x moved at offset {off}")
                break
    else:
        wide_stage = bool(c.get('wide'))
        def clamp_x(value):
            return max(-1000.0, min(1000.0, value)) if wide_stage else value
        sign = 1 if hit_row.get('p2x', 0) > hit_row.get('p1x', 0) else -1
        expected_x = hit_row.get('p2x', 0)
        for off in range(0, 12):
            if not _close(at(off).get('p2x', 0), expected_x):
                errors.append(f"ground x offset {off} {at(off).get('p2x')} != {expected_x:.3f}")
                break
        expected_x = clamp_x(expected_x + sign * SPECIAL260_GROUND_SLAM_X)
        if not _close(at(12).get('p2x', 0), expected_x):
            errors.append(f"ground 5030 x {at(12).get('p2x')} != {expected_x:.3f}")
        expected_x = clamp_x(expected_x + sign * SPECIAL260_GROUND_SLAM_X)
        if not _close(at(13).get('p2x', 0), expected_x):
            errors.append(f"ground 5050 x {at(13).get('p2x')} != {expected_x:.3f}")
        for off in range(14, 19):
            if not _close(at(off).get('p2x', 0), expected_x):
                errors.append(f"ground impact x offset {off} {at(off).get('p2x')} != {expected_x:.3f}")
                break
        vx = SPECIAL260_GROUND_SLAM_X * 0.75
        for off in range(19, 37):
            expected_x = clamp_x(expected_x + sign * vx)
            if not _close(at(off).get('p2x', 0), expected_x):
                errors.append(f"ground 5101 x offset {off} {at(off).get('p2x')} != {expected_x:.3f}")
                break
        for off in range(37, 67):
            vx *= 0.85
            expected_x = clamp_x(expected_x + sign * vx)
            if not _close(at(off).get('p2x', 0), expected_x):
                errors.append(f"ground 5110 x offset {off} {at(off).get('p2x')} != {expected_x:.3f}")
                break
        for off in range(67, 95):
            if not _close(at(off).get('p2x', 0), expected_x):
                errors.append(f"ground 5120 x offset {off} {at(off).get('p2x')} != {expected_x:.3f}")
                break
    return errors


def _validate_special260_hit(c: dict, s: dict) -> list[str]:
    return _validate_special260_reaction(c, s, hit_state=5000, air=False)


def _validate_special260_air_hit(c: dict, s: dict) -> list[str]:
    return _validate_special260_reaction(c, s, hit_state=5020, air=True)


def _validate_counter_cancel(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    expected = c['expectedDamage']
    events = s.get('lifeChanges') or []
    if len(events) != 1:
        errors.append(f"expected one cancel counter event, saw {len(events)}")
    else:
        ev = events[0]
        if ev['damage'] != expected or ev['p1HitDefDamage'] != expected:
            errors.append(f"cancel counter damage/HitDef {ev['damage']}/{ev['p1HitDefDamage']} != {expected}")
        if ev['p1State'] != c['expectedState'] or ev['p1Time'] != 4:
            errors.append(f"cancel counter source {ev['p1State']}/{ev['p1Time']} != {c['expectedState']}/4")
        if ev['p2State'] not in HIT_STATES or ev['f'] != ev['sourceFrame'] + 1:
            errors.append(f"cancel counter target/frame {ev}")
        if ev.get('p1Var5') != 2:
            errors.append(f"cancel counter var(5) at hit {ev.get('p1Var5')} != 2")
    if s.get('p1Var5AtEntry') != 2:
        errors.append(f"cancel entry var(5) {s.get('p1Var5AtEntry')} != 2")
    if s.get('p1HitDefDamageMax') != expected:
        errors.append(f"cancel entry latched HitDef {s.get('p1HitDefDamageMax')} != {expected}")
    p1runs = s.get('p1Runs') or []
    r0 = next((r for r in p1runs if r['st'] == 200 and r['first'] == 6), None)
    r1 = next((r for r in p1runs if r['st'] == c['expectedState'] and r['first'] == 14), None)
    if r0 is None or r0['frames'] != 8:
        errors.append(f"source 200 run {r0} != first6 frames8")
    if r1 is None or r1['frames'] != 21:
        errors.append(f"cancel target run {r1} != first14 frames21")
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append('cancel counter did not recover both sides')
    return errors


def _validate_counter_same_frame(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    if s.get('p1Var5AtEntry') != 0:
        errors.append(f"same-frame entry var(5) {s.get('p1Var5AtEntry')} != 0")
    if s.get('p1HitDefDamageMax') != 125:
        errors.append(f"same-frame latched HitDef {s.get('p1HitDefDamageMax')} != 125")
    p2_events = s.get('lifeChanges') or []
    if len(p2_events) != 1:
        errors.append(f"same-frame expected one P2 damage event, saw {len(p2_events)}")
    else:
        ev = p2_events[0]
        if ev['damage'] != 125 or ev['p1HitDefDamage'] != 125 or ev['p1State'] != 5000:
            errors.append(f"same-frame P2 event {ev}")
        if ev['sourceFrame'] != 12 or ev['f'] != 13 or ev['p2State'] not in HIT_STATES:
            errors.append(f"same-frame P2 timing/target {ev}")
    p1_events = s.get('p1LifeChanges') or []
    if len(p1_events) != 1:
        errors.append(f"same-frame expected one P1 damage event, saw {len(p1_events)}")
    else:
        ev = p1_events[0]
        if ev['damage'] != 125 or ev['p2HitDefDamage'] != 125 or ev['p2State'] != 5000:
            errors.append(f"same-frame P1 event {ev}")
        if ev['sourceFrame'] != 12 or ev['f'] != 13:
            errors.append(f"same-frame P1 timing {ev}")
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append('same-frame counter did not recover both sides')
    return errors


def _validate_chain265_counter(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    events = s.get('lifeChanges') or []
    if len(events) != 2:
        errors.append(f"expected two counter chain events, saw {len(events)}")
        return errors
    sources, times, damages, delays, hits = [215, 265], [7, 14], [125, 90], [6, 13], [12, 69]
    for i, ev in enumerate(events):
        if ev['damage'] != damages[i] or ev['p1HitDefDamage'] != damages[i]:
            errors.append(f"counter chain[{i}] damage/HitDef {ev['damage']}/{ev['p1HitDefDamage']} != {damages[i]}")
        if ev['p1State'] != sources[i] or ev['p1Time'] != times[i]:
            errors.append(f"counter chain[{i}] source {ev['p1State']}/{ev['p1Time']} != {sources[i]}/{times[i]}")
        if ev['sourceFrame'] != hits[i] or ev['f'] != hits[i] + 1 or ev['p2State'] not in HIT_STATES:
            errors.append(f"counter chain[{i}] timing/target {ev}")
        if ev.get('p1Var5') != [3, 0][i]:
            errors.append(f"counter chain[{i}] var(5) {ev.get('p1Var5')} != {[3, 0][i]}")
    if s.get('p1Var5AtEntry') != 0:
        errors.append(f"counter chain 265 entry var(5) {s.get('p1Var5AtEntry')} != 0")
    if s.get('p1HitDefDamageMax') != 90:
        errors.append(f"counter chain 265 latched HitDef {s.get('p1HitDefDamageMax')} != 90")
    p1runs = s.get('p1Runs') or []
    r0 = _find_run(p1runs, 215, 12)
    r1 = _find_run(p1runs, 265, 69)
    if r0 is None or r0['first'] != 6 or r0['frames'] != 50:
        errors.append(f"counter chain 215 run {r0} != first6 frames50")
    if r1 is None or r1['first'] != 56 or r1['frames'] != 44:
        errors.append(f"counter chain 265 run {r1} != first56 frames44")
    if r0 is not None and r1 is not None and (r1['first'] - 12 != 44 or 69 - r1['first'] != 13):
        errors.append('counter chain 265 gap/delay mismatch')
    p2_seq = [r['st'] for r in (s.get('p2Runs') or [])
              if r['first'] >= 12 and (r['st'] in HIT_STATES or r['st'] == 0)]
    expected = [5010, 5011, 5010, 5011, 0]
    if p2_seq != expected:
        errors.append(f"counter chain P2 sequence {p2_seq} != {expected}")
    if s['damage'] != 215 or not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append(f"counter chain total/recovery {s['damage']}")
    return errors


def _validate_reentry265(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    events = s.get('lifeChanges') or []
    if len(events) != 3:
        errors.append(f"expected three reentry events, saw {len(events)}")
        return errors
    expected_damages, expected_sources, expected_times = [56, 90, 90], [400, 265, 265], [4, 14, 14]
    expected_frames = [9, 33, 57]
    for i, ev in enumerate(events):
        if ev['damage'] != expected_damages[i] or ev['p1HitDefDamage'] != expected_damages[i]:
            errors.append(f"reentry[{i}] damage/HitDef {ev['damage']}/{ev['p1HitDefDamage']} != {expected_damages[i]}")
        if ev['p1State'] != expected_sources[i] or ev['p1Time'] != expected_times[i]:
            errors.append(f"reentry[{i}] source {ev['p1State']}/{ev['p1Time']} != {expected_sources[i]}/{expected_times[i]}")
        if ev['sourceFrame'] != expected_frames[i] or ev['f'] != expected_frames[i] + 1:
            errors.append(f"reentry[{i}] timing {ev}")
        if ev.get('p1Var5') != 0:
            errors.append(f"reentry[{i}] var(5) {ev.get('p1Var5')} != 0")
        if ev['p2State'] not in HIT_STATES:
            errors.append(f"reentry[{i}] target {ev['p2State']}")
    if s.get('p1HitDefDamageMax') != 90:
        errors.append(f"reentry latched HitDef {s.get('p1HitDefDamageMax')} != 90")
    p1runs = s.get('p1Runs') or []
    r0 = next((r for r in p1runs if r['st'] == 400 and r['first'] == 6), None)
    r1 = next((r for r in p1runs if r['st'] == 265 and r['first'] == 20), None)
    if r0 is None or r0['frames'] != 14:
        errors.append(f"reentry 400 run {r0} != first6 frames14")
    if r1 is None or r1['frames'] != 68:
        errors.append(f"reentry 265 merged run {r1} != first20 frames68")
    p2_seq = [r['st'] for r in (s.get('p2Runs') or [])
              if r['first'] >= 9 and (r['st'] in HIT_STATES or r['st'] == 0)]
    expected_seq = [5000, 5001, 0, 5000, 5001, 5000, 5001, 0]
    if p2_seq != expected_seq:
        errors.append(f"reentry P2 sequence {p2_seq} != {expected_seq}")
    if s['damage'] != 236 or not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append(f"reentry total/recovery {s['damage']}")
    return errors


def _validate_special260_block(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    if s.get('lifeChanges'):
        errors.append(f"260 block took damage: {s['lifeChanges']}")
    if s['damage'] != 0 or s['minP2Life'] != s['p2InitialLife']:
        errors.append(f"260 block life changed: {s['p2InitialLife']} -> {s['minP2Life']}")
    events = s.get('guardEvents') or []
    if len(events) != 1:
        errors.append(f"expected one guard entry event, saw {len(events)}")
    else:
        ev = events[0]
        if ev['state'] != 150 or ev['p1State'] != 260 or ev['p1Time'] != 20 or ev['p1HitDefDamage'] != 125:
            errors.append(f"260 guard event {ev}")
    p1runs = s.get('p1Runs') or []
    r = _find_run(p1runs, 260, 25)
    if r is None:
        errors.append('missing P1 state 260 run at block')
    else:
        if r['first'] != 6 or r['frames'] != 50:
            errors.append(f"260 block run {r['first']}/{r['frames']} != 6/50")
        if not _has_run_after(p1runs, 0, r['last']):
            errors.append('P1 did not recover to state 0 after blocked 260')
    frames = {row['f']: row for row in s.get('perFrame') or []}
    if any((25 + off) not in frames for off in range(28)):
        errors.append('260 block per-frame trace missing 25..52')
        return errors
    def at(off: int) -> dict:
        return frames[25 + off]
    for off in range(0, 10):
        row = at(off)
        if row.get('p2st') != 150 or row.get('p2sh') != 9 - off:
            errors.append(f"block 150 offset {off} st/sh {row.get('p2st')}/{row.get('p2sh')}")
            break
        if off > 0 and row.get('p2an') != 150:
            errors.append(f"block 150 offset {off} anim {row.get('p2an')} != 150")
            break
    for off in range(10, 27):
        row = at(off)
        if row.get('p2st') != 151 or row.get('p2an') != 150:
            errors.append(f"block 151 offset {off} {row.get('p2st')}/{row.get('p2an')}")
            break
    if at(27).get('p2st') != 140 or at(27).get('p2an') != 140:
        errors.append(f"block guard exit offset 27 {at(27).get('p2st')}/{at(27).get('p2an')}")
    for off in range(0, 28):
        if not _close(at(off).get('p2y', 1e9), 0):
            errors.append(f"block y offset {off} {at(off).get('p2y')} != 0")
            break
    for off in range(0, 11):
        if at(off).get('p1tm') != 20:
            errors.append(f"block P1 time offset {off} {at(off).get('p1tm')} != 20")
            break
    if at(11).get('p1tm') != 21:
        errors.append(f"block P1 time offset 11 {at(11).get('p1tm')} != 21")
    sign = 1 if at(0).get('p2x', 0) > at(0).get('p1x', 0) else -1
    if (at(27).get('p2x', 0) - at(0).get('p2x', 0)) * sign < 30:
        errors.append('260 block did not push defender away')
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append('P1/P2 did not recover to state 0 after block')
    return errors


def _validate_special260_whiff(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    if s['p2StateSet'] != [0]:
        errors.append(f"P2 left idle during whiff: {s['p2StateSet']}")
    if s['damage'] != 0 or s.get('lifeChanges'):
        errors.append(f"whiff touched target: dmg={s['damage']} changes={len(s.get('lifeChanges') or [])}")
    p1runs = s.get('p1Runs') or []
    r = next((r for r in p1runs if r['st'] == 260), None)
    if r is None:
        errors.append('missing P1 state 260 run')
    elif r['frames'] != 40:
        errors.append(f"260 whiff duration {r['frames']} != 40")
    if not s.get('p1Recovered'):
        errors.append('P1 did not recover to state 0')
    return errors


def _validate_throw(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    spec = THROW_EXPECT
    t = s.get('throw') or {}
    grab_frame = t.get('grabFrame')
    grab = t.get('grab')
    if grab_frame is None or not grab:
        errors.append('throw grab missing')
    elif (grab['p1State'], grab['p1Time'], grab['p2State'], grab['p2Time']) != (810, 0, 820, 0):
        errors.append(f"throw grab states {grab}")
    events = s.get('lifeChanges') or []
    if len(events) != 1:
        errors.append(f"expected one throw damage event, saw {len(events)}")
    else:
        ev = events[0]
        if ev['damage'] != spec['damage']:
            errors.append(f"throw damage {ev['damage']} != {spec['damage']}")
        if grab_frame is not None:
            if ev['sourceFrame'] - grab_frame != spec['damageTick']:
                errors.append(f"throw damage tick {ev['sourceFrame'] - grab_frame} != {spec['damageTick']}")
            if (ev['p1State'], ev['p1Time']) != (810, spec['damageTick']):
                errors.append(f"throw damage source {ev['p1State']}/{ev['p1Time']} != 810/49")
            if (ev['p2State'], ev['p2Time']) != (820, spec['damageTick']):
                errors.append(f"throw damage target {ev['p2State']}/{ev['p2Time']} != 820/49")
            if ev['f'] != ev['sourceFrame'] + 1:
                errors.append(f"throw life drop frame {ev['f']} != source+1")
    release = t.get('release')
    if not release:
        errors.append('throw release missing')
    elif grab_frame is not None:
        if release['sinceGrab'] != spec['releaseTick']:
            errors.append(f"throw release tick {release['sinceGrab']} != {spec['releaseTick']}")
        if (release['p1State'], release['p1Time']) != (810, spec['releaseTick']):
            errors.append(f"throw release source {release['p1State']}/{release['p1Time']} != 810/53")
        if (release['p2State'], release['p2Time']) != (822, 1):
            errors.append(f"throw release target {release['p2State']}/{release['p2Time']} != 822/1")
    p1_rec = t.get('p1RecoveredFrame')
    p2_rec = t.get('p2RecoveredFrame')
    if p1_rec is None:
        errors.append('P1 did not recover after throw')
    if p2_rec is None:
        errors.append('P2 did not recover after throw')
    elif grab_frame is not None and p2_rec - grab_frame != spec['recoveryTick']:
        errors.append(f"P2 recovery tick {p2_rec - grab_frame} != {spec['recoveryTick']}")
    if t.get('p1Sequence') != spec['p1Sequence']:
        errors.append(f"P1 throw state sequence {t.get('p1Sequence')} != {spec['p1Sequence']}")
    if t.get('p2Sequence') != spec['p2Sequence']:
        errors.append(f"P2 throw state sequence {t.get('p2Sequence')} != {spec['p2Sequence']}")
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append('throw did not leave both sides recovered')
    return errors


def _validate_movement(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    m = s.get('movement')
    if not m or not m.get('frames') or not m.get('runs'):
        return ['no movement trace']
    spec = MOVEMENT_EXPECT[c['name']]
    runs = m['runs']
    last_index = -1
    for state in spec['states']:
        expected_frames = spec['durations'][state]
        run = next((r for r in runs if r['st'] == state and r['frames'] == expected_frames), None)
        if run is None:
            errors.append(f"missing movement state {state} with {expected_frames} frames")
            continue
        index = runs.index(run)
        if index <= last_index:
            errors.append(f"movement state {state} out of order")
        last_index = max(last_index, index)
        if state in spec.get('runMonotonic', {}) and run['xMonotonic'] != spec['runMonotonic'][state]:
            errors.append(f"state {state} x trajectory {run['xMonotonic']} != {spec['runMonotonic'][state]}")
        if state in spec.get('runMinDx', {}) and run['xDelta'] < spec['runMinDx'][state]:
            errors.append(f"state {state} xDelta {run['xDelta']} < {spec['runMinDx'][state]}")
        if state in spec.get('runMaxDx', {}) and run['xDelta'] > spec['runMaxDx'][state]:
            errors.append(f"state {state} xDelta {run['xDelta']} > {spec['runMaxDx'][state]}")
        if state in spec.get('runMinY', {}) and run['yMin'] > spec['runMinY'][state]:
            errors.append(f"state {state} yMin {run['yMin']} > {spec['runMinY'][state]}")
    if 'minDx' in spec and m['xDelta'] < spec['minDx']:
        errors.append(f"movement xDelta {m['xDelta']} < {spec['minDx']}")
    if 'maxDx' in spec and m['xDelta'] > spec['maxDx']:
        errors.append(f"movement xDelta {m['xDelta']} > {spec['maxDx']}")
    if 'maxAbsDx' in spec and abs(m['xDelta']) > spec['maxAbsDx']:
        errors.append(f"movement |xDelta| {abs(m['xDelta'])} > {spec['maxAbsDx']}")
    if 'minY' in spec and m['yMin'] > spec['minY']:
        errors.append(f"movement yMin {m['yMin']} > {spec['minY']}")
    if 'maxY' in spec and m['yMax'] > spec['maxY']:
        errors.append(f"movement yMax {m['yMax']} > {spec['maxY']}")
    if 'maxAbsY' in spec and max(abs(m['yMin']), abs(m['yMax'])) > spec['maxAbsY']:
        errors.append(f"movement |y| exceeded {spec['maxAbsY']}")
    if not m.get('recovered') or runs[-1]['st'] != 0:
        errors.append('movement did not recover to state 0')
    return errors



AIR_COMBO_REPLAY_CONTRACT = {'ac_230_far_hit': {'p1Run': (230, 6, 63),
                    'p2Starts': [(231, 13), (232, 48), (5120, 77), (0, 104)],
                    'damage': 118,
                    'facing': 1},
 'ac_230_air_target_hit': {'p1Run': (230, 17, 74),
                           'p2Starts': [(231, 24), (232, 70), (5120, 99), (0, 126)],
                           'damage': 118,
                           'facing': 1},
 'ac_250_far_hit': {'p1Run': (250, 6, 67),
                    'p2Starts': [(231, 15), (232, 50), (5120, 79), (0, 106)],
                    'damage': 145,
                    'facing': 1},
 'ac_250_close_hit': {'p1Run': (250, 6, 67),
                      'p2Starts': [(231, 15), (232, 50), (5120, 79), (0, 106)],
                      'damage': 145,
                      'facing': 1},
 'ac_250_crouch_hit': {'p1Run': (250, 6, 67),
                       'p2Starts': [(231, 15), (232, 50), (5120, 79), (0, 106)],
                       'damage': 145,
                       'facing': 1},
 'ac_250_mirror_hit': {'p1Run': (250, 6, 67),
                       'p2Starts': [(231, 15), (232, 50), (5120, 79), (0, 106)],
                       'damage': 145,
                       'facing': -1},
 'ac_250_air_target_hit': {'p1Run': (250, 21, 82),
                           'p2Starts': [(231, 30), (232, 70), (5120, 99), (0, 126)],
                           'damage': 145,
                           'facing': 1},
 'ac_640_air_target_hit': {'p1Run': (640, 14, 52),
                           'p2Starts': [(231, 17), (232, 60), (5120, 89), (0, 116)],
                           'damage': 132,
                           'facing': 1}}

AIR_COMBO_KO_CONTRACT = {'ac_230_ko': {'p2Starts': [(231, 13), (232, 48), (5150, 77)], 'p2Life': 80},
 'ac_250_ko': {'p2Starts': [(231, 15), (232, 50), (5150, 79)], 'p2Life': 80},
 'ac_640_ko': {'p2Starts': [(231, 17), (232, 52), (5150, 81)], 'p2Life': 80}}

GC_255_CONTRACT = {'gc255_150_k13': {'trigger': True,
                   'p1Run': (255, 14, 67),
                   'p2Starts': [(231, 22), (232, 57), (5120, 86), (0, 113)]},
 'gc255_150_k22': {'trigger': True,
                   'p1Run': (255, 23, 76),
                   'p2Starts': [(231, 31), (232, 66), (5120, 95), (0, 122)]},
 'gc255_150_k12_reject': {'trigger': False, 'p1Run': None, 'p2Starts': []},
 'gc255_150_k23_reject': {'trigger': False, 'p1Run': None, 'p2Starts': []},
 'gc255_150_low_power': {'trigger': False, 'p1Run': None, 'p2Starts': []},
 'gc255_150_mirror_k13': {'trigger': True,
                          'p1Run': (255, 14, 67),
                          'p2Starts': [(231, 22), (232, 57), (5120, 86), (0, 113)]},
 'gc255_152_crouch_k13': {'trigger': True,
                          'p1Run': (255, 14, 67),
                          'p2Starts': [(231, 22), (232, 57), (5120, 86), (0, 113)]},
 'gc255_152_crouch_k22': {'trigger': True,
                          'p1Run': (255, 23, 76),
                          'p2Starts': [(231, 31), (232, 66), (5120, 95), (0, 122)]},
 'gc255_152_crouch_k12_reject': {'trigger': False, 'p1Run': None, 'p2Starts': []},
 'gc255_152_crouch_k23_reject': {'trigger': False, 'p1Run': None, 'p2Starts': []}}

VAR9_ZERO = [(0, 0, 0, 0, 'S', 'I')]
VAR9_OBSERVED_LATCHES = {
    'hit_230': [(0, 0, 0, 0, 'S', 'I'), (15, 1, 230, 231, 'A', 'H'), (49, 0, 230, 232, 'L', 'H')],
    'hit_430': [(0, 0, 0, 0, 'S', 'I'), (16, 1, 430, 5070, 'A', 'H'), (60, 0, 0, 5110, 'L', 'H')],
    'hit_640': [(0, 0, 0, 0, 'S', 'I'), (18, 1, 640, 231, 'A', 'H'), (53, 0, 52, 232, 'L', 'H')],
    'special260_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'special260_air_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5020, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'special260_mirror_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'special260_corner_right_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'special260_corner_left_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'special260_high_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (47, 0, 260, 5100, 'L', 'H')],
    'special260_very_high_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (59, 0, 0, 5100, 'L', 'H')],
    'special260_corner_contact_hit': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'special260_ko': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'special260_no_tech': [(0, 0, 0, 0, 'S', 'I'), (26, 1, 260, 5000, 'A', 'H'), (40, 0, 260, 5100, 'L', 'H')],
    'air_normal_cancel_gate': [(0, 0, 0, 0, 'S', 'I'), (13, 1, 205, 5020, 'A', 'H'), (41, 0, 0, 52, 'S', 'I')],
    'ac_230_far_hit': [[0, 0, 0, 0, 'S', 'I'], [15, 1, 230, 231, 'A', 'H'], [49, 0, 230, 232, 'L', 'H']],
    'ac_230_air_target_hit': [[0, 0, 0, 0, 'S', 'I'], [25, 1, 230, 231, 'A', 'H'], [71, 0, 230, 232, 'L', 'H']],
    'ac_250_far_hit': [[0, 0, 0, 0, 'S', 'I'], [16, 1, 250, 231, 'A', 'H'], [51, 0, 250, 232, 'L', 'H']],
    'ac_250_close_hit': [[0, 0, 0, 0, 'S', 'I'], [16, 1, 250, 231, 'A', 'H'], [51, 0, 250, 232, 'L', 'H']],
    'ac_250_crouch_hit': [[0, 0, 0, 0, 'S', 'I'], [16, 1, 250, 231, 'A', 'H'], [51, 0, 250, 232, 'L', 'H']],
    'ac_250_mirror_hit': [[0, 0, 0, 0, 'S', 'I'], [16, 1, 250, 231, 'A', 'H'], [51, 0, 250, 232, 'L', 'H']],
    'ac_250_air_target_hit': [[0, 0, 0, 0, 'S', 'I'], [31, 1, 250, 231, 'A', 'H'], [71, 0, 250, 232, 'L', 'H']],
    'ac_640_air_target_hit': [[0, 0, 0, 0, 'S', 'I'], [18, 1, 640, 231, 'A', 'H'], [61, 0, 0, 232, 'L', 'H']],
    'ac_230_ko': [[0, 0, 0, 0, 'S', 'I'], [15, 1, 230, 231, 'A', 'H'], [49, 0, 230, 232, 'L', 'H']],
    'ac_250_ko': [[0, 0, 0, 0, 'S', 'I'], [16, 1, 250, 231, 'A', 'H'], [51, 0, 250, 232, 'L', 'H']],
    'ac_640_ko': [[0, 0, 0, 0, 'S', 'I'], [18, 1, 640, 231, 'A', 'H'], [53, 0, 52, 232, 'L', 'H']],
    'gc255_150_k13': [[0, 0, 0, 0, 'S', 'I'], [23, 1, 255, 231, 'A', 'H'], [58, 0, 255, 232, 'L', 'H']],
    'gc255_150_k22': [[0, 0, 0, 0, 'S', 'I'], [32, 1, 255, 231, 'A', 'H'], [67, 0, 255, 232, 'L', 'H']],
    'gc255_150_k12_reject': [[0, 0, 0, 0, 'S', 'I']],
    'gc255_150_k23_reject': [[0, 0, 0, 0, 'S', 'I']],
    'gc255_150_low_power': [[0, 0, 0, 0, 'S', 'I']],
    'gc255_150_mirror_k13': [[0, 0, 0, 0, 'S', 'I'], [23, 1, 255, 231, 'A', 'H'], [58, 0, 255, 232, 'L', 'H']],
    'gc255_152_crouch_k13': [[0, 0, 0, 0, 'S', 'I'], [23, 1, 255, 231, 'A', 'H'], [58, 0, 255, 232, 'L', 'H']],
    'gc255_152_crouch_k22': [[0, 0, 0, 0, 'S', 'I'], [32, 1, 255, 231, 'A', 'H'], [67, 0, 255, 232, 'L', 'H']],
    'gc255_152_crouch_k12_reject': [[0, 0, 0, 0, 'S', 'I']],
    'gc255_152_crouch_k23_reject': [[0, 0, 0, 0, 'S', 'I']],
    'hit_250': [(0, 0, 0, 0, 'S', 'I'), (16, 1, 250, 231, 'A', 'H'), (51, 0, 250, 232, 'L', 'H')],
}




def _validate_air_combo_replay(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    contract = AIR_COMBO_REPLAY_CONTRACT[c['name']]
    p1runs = s.get('p1Runs') or []
    p2runs = s.get('p2Runs') or []
    want_st, want_first, want_last = contract['p1Run']
    r = _find_run(p1runs, want_st, want_first)
    if r is None or r['first'] != want_first or r['last'] != want_last:
        errors.append(f"P1 {want_st} run {r} != {want_first}..{want_last}")
    if s['damage'] != contract['damage'] or c.get('expectedDamage') != contract['damage']:
        errors.append(f"damage {s['damage']} != contract {contract['damage']}")
    if len(s.get('lifeChanges') or []) != 1:
        errors.append(f"expected one damage event: {s.get('lifeChanges')}")
    actual_p2 = [(run['st'], run['first']) for run in p2runs
                 if run['st'] in (231, 232, 5120) or (run['st'] == 0 and run['first'] > want_first)]
    if actual_p2 != contract['p2Starts']:
        errors.append(f"P2 state starts {actual_p2} != {contract['p2Starts']}")
    if s.get('p1FacingAtMove') != contract['facing']:
        errors.append(f"P1 facing {s.get('p1FacingAtMove')} != {contract['facing']}")
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append('P1/P2 did not recover')
    frames = {row['f']: row for row in s.get('perFrame') or []}
    p2_231 = next(((st, first) for st, first in contract['p2Starts'] if st == 231), None)
    if p2_231 is not None and frames:
        f0 = p2_231[1]
        missing = [f for f in range(f0, min(f0 + 35, max(frames) + 1)) if f not in frames]
        if missing:
            errors.append(f"perFrame gap around 231: {missing[:5]}")
    return errors


def _validate_air_combo_ko(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    contract = AIR_COMBO_KO_CONTRACT[c['name']]
    actual = [(run['st'], run['first']) for run in (s.get('p2Runs') or [])
              if run['st'] in (231, 232, 5150)]
    if actual != contract['p2Starts']:
        errors.append(f"native KO P2 sequence {actual} != {contract['p2Starts']} (231->232->5150)")
    if 5120 in s.get('p2StateSet', []):
        errors.append('native KO target woke up in 5120 instead of 5150')
    if s.get('minP2Life') != 0 or s.get('p2InitialLife') != contract['p2Life']:
        errors.append(f"KO life range {s.get('p2InitialLife')}..{s.get('minP2Life')} != 80..0")
    return errors


def _validate_guard_cancel_255(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    spec = GC_255_SPECS[c['name']]
    contract = GC_255_CONTRACT[c['name']]
    p1_states = set(s.get('p1StateSet') or [])
    frames = {row['f']: row for row in s.get('perFrame') or []}
    guard = 152 if spec['crouch'] else 150
    power = spec['power']
    # At rel 13 the guard reaction is visible, but the block reward is still pending.
    pre_guard = 131 if spec['crouch'] else 120
    expected = {12: (pre_guard, power), 13: (guard, power)}
    expected.update({f: (guard, power + 20) for f in range(14, min(spec['entry'] or 23, 23))})
    if not spec['trigger']:
        expected[23] = (guard + 1, power + 20)
    for f, (state, meter) in expected.items():
        row = frames.get(f, {})
        if (row.get('p1st'), row.get('p1pw')) != (state, meter):
            errors.append(f'guard state/power at {f}: expected {state}/{meter}')
    if 250 in p1_states or any(row.get('p1st') == 250 for row in frames.values()):
        errors.append('ground CD 250 entered on the guard-cancel input')
    if spec['trigger']:
        r = _find_run(s.get('p1Runs') or [], 255, spec['entry'])
        want = contract['p1Run']
        if r is None or r['first'] != spec['entry'] or r['last'] != want[2]:
            errors.append(f"255 run {r} != entry {spec['entry']} last {want[2]}")
        actual_p2 = [(run['st'], run['first']) for run in (s.get('p2Runs') or [])
                     if run['st'] in (231, 232, 5120) or (run['st'] == 0 and run['first'] > spec['entry'])]
        if actual_p2 != contract['p2Starts']:
            errors.append(f"255 hit P2 starts {actual_p2} != {contract['p2Starts']}")
        if s.get('damage') != 0 or s.get('lifeChanges'):
            errors.append(f"255 damage {s.get('damage')} lifeChanges {s.get('lifeChanges')} != 0")
        e = spec['entry']
        for off in range(0, 11):
            row = frames.get(e + off)
            if row is None:
                errors.append(f"255 perFrame missing {e + off}")
                continue
            want_spt = max(0, 10 - off)
            if row.get('p1spt') != want_spt:
                errors.append(f"255 spt at {e + off} {row.get('p1spt')} != {want_spt}")
        pw_at_e = frames.get(e, {}).get('p1pw')
        if pw_at_e != spec['power'] - 1000 + 20:
            errors.append(f"255 entry pw {pw_at_e} != {spec['power'] - 1000 + 20} (initial -1000 + block givepower 20)")
    else:
        if 255 in p1_states:
            errors.append(f"unexpected 255 trigger on rejection case: {sorted(p1_states)}")
        if s.get('damage') != 0 or s.get('p2HitStates'):
            errors.append(f"rejection case hit P2: dmg={s.get('damage')} hitStates={s.get('p2HitStates')}")
        frames = s.get('perFrame') or []
        pw_vals = [row['p1pw'] for row in frames if row['f'] >= 5]
        if spec['power'] < 1000 and pw_vals and max(pw_vals) >= 1000:
            errors.append(f"low power reached {max(pw_vals)} >= 1000")
        if spec['power'] >= 1000 and pw_vals and min(pw_vals) <= spec['power'] - 1000:
            errors.append(f"power deducted 1000 on rejected 255: min {min(pw_vals)}")
    return errors


def _validate_var9_audit(c: dict, s: dict) -> list[str]:
    """Strictly pin both seats' observed var(9) timelines for every existing case.

    This is an evidence contract for the reported scenario set only: it does not
    claim other game histories are unreachable. Extra writes, missing writes,
    frames outside the recorded trace, duplicate/reordered frames, wrong states
    or state types/move types, and bool/float type impostors are rejected.
    """
    errors: list[str] = []
    name = c.get('name')
    expected = {
        'P1': VAR9_OBSERVED_LATCHES.get(name, VAR9_ZERO),
        'P2': VAR9_ZERO,
    }
    trace_frames = s.get('traceFrames')
    if type(trace_frames) is not int or trace_frames < 1:
        errors.append('traceFrames missing or invalid for var(9) audit')
    for label, key in (('P1', 'p1Var9'), ('P2', 'p2Var9')):
        timeline = s.get(key)
        if type(timeline) is not list or not timeline:
            errors.append(f'{label} var(9) frame timeline missing')
            continue
        normalized = []
        malformed = False
        prev_f = -1
        for entry in timeline:
            if type(entry) is not dict:
                errors.append(f'{label} var(9) timeline entry malformed: {entry}')
                malformed = True
                break
            frame = entry.get('f')
            value = entry.get('v9')
            own_state = entry.get('ownState')
            target_state = entry.get('targetState')
            state_type = entry.get('targetStateType')
            move_type = entry.get('targetMoveType')
            if type(frame) is not int:
                errors.append(f'{label} var(9) timeline frame type must be int at {entry}')
                malformed = True
                break
            if frame < 0 or (type(trace_frames) is int and frame >= trace_frames):
                errors.append(f'{label} var(9) frame {frame} outside trace range 0..{trace_frames - 1}')
            if frame <= prev_f:
                errors.append(f'{label} var(9) timeline order/duplicate error at {entry}')
                malformed = True
                break
            if type(value) is not int or value not in (0, 1):
                errors.append(f'{label} var(9) value invalid (strict int 0/1) at {entry}')
            if type(own_state) is not int or type(target_state) is not int:
                errors.append(f'{label} var(9) state number must be strict int at {entry}')
            if type(state_type) is not str or type(move_type) is not str:
                errors.append(f'{label} var(9) posture fields must be strings at {entry}')
            if type(value) is int and value == 1 and (state_type != 'A' or move_type != 'H'):
                errors.append(f'{label} var(9)=1 requires target StateType A / MoveType H: {entry}')
            normalized.append((frame, value, own_state, target_state, state_type, move_type))
            prev_f = frame
        expected_rows = [tuple(e) for e in expected[label]]
        if not malformed and normalized != expected_rows:
            errors.append(f'{label} var(9) timeline {normalized} != expected {expected[label]} for {name}')
    return errors


SPECIAL260_HIGH_RISE_Y = {
    'special260_high_hit': [-118.9, -97.25, -75.05, -52.3, -29.0, -5.15, 19.25],
    'special260_very_high_hit': [-458.9, -437.25, -415.05, -392.3, -369.0, -345.15, -320.75,
                                 -295.8, -270.3, -244.25, -217.65, -190.5, -162.8, -134.55, -105.75],
}
SPECIAL260_HIGH_FALL_Y = {
    'special260_high_hit': [44.75],
    'special260_very_high_hit': [-75.85, -45.4, -14.4, 17.15, 49.25],
}


def _validate_special260_high(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    name = c['name']
    rise_y = SPECIAL260_HIGH_RISE_Y[name]
    fall_y = SPECIAL260_HIGH_FALL_Y[name]
    start_y = -160.0 if name == 'special260_high_hit' else -500.0
    events = s.get('lifeChanges') or []
    if len(events) != 1:
        return [f"expected one damage event, saw {len(events)}"]
    ev = events[0]
    if ev['damage'] != 125 or s['damage'] != 125:
        errors.append(f"{name} damage {ev['damage']}/{s['damage']} != 125")
    if ev['sourceFrame'] != 25 or ev['f'] != 26 or ev['p1State'] != 260 or ev['p1Time'] != 20:
        errors.append(f"{name} hit event {ev}")
    if ev['p2State'] != 5000 or ev['p1HitDefDamage'] != 125:
        errors.append(f"{name} target/HitDef {ev['p2State']}/{ev['p1HitDefDamage']}")
    p1runs = s.get('p1Runs') or []
    r = _find_run(p1runs, 260, 25)
    if r is None or r['first'] != 6 or r['frames'] != 50:
        errors.append(f"{name} P1 260 run {r} != first6 frames50")
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append(f'{name} P1/P2 did not recover')
    frames = {row['f']: row for row in s.get('perFrame') or []}
    rlen, flen = len(rise_y), len(fall_y)
    total_offset = 93 + rlen + flen
    if any((25 + off) not in frames for off in range(total_offset + 1)):
        errors.append(f'{name} per-frame trace missing offsets 0..{total_offset}')
        return errors
    runs = [(run['st'], run['first'] - 25, run['frames']) for run in (s.get('p2Runs') or [])
            if run['first'] >= 25]
    expected_runs = [(5000, 0, 12), (5030, 12, 1), (5035, 13, rlen),
                     (5050, 13 + rlen, flen)]
    off = 13 + rlen + flen
    expected_runs += [(5100, off, 4), (5101, off + 4, 19), (5110, off + 23, 30),
                      (5120, off + 53, 27), (0, off + 80, None)]
    if len(runs) != len(expected_runs):
        errors.append(f'{name} P2 state runs {runs} != {expected_runs}')
    else:
        for (st, first, count), (est, efirst, ecount) in zip(runs, expected_runs):
            if (st, first) != (est, efirst) or (ecount is not None and count != ecount):
                errors.append(f'{name} P2 state run {(st, first, count)} != {(est, efirst, ecount)}')
                break

    def at(offset: int) -> dict:
        return frames.get(25 + offset, {})

    if not _close(at(0).get('p2y', 1e9), start_y):
        errors.append(f"{name} hit height {at(0).get('p2y')} != {start_y}")
    for off in range(0, 12):
        row = at(off)
        if row.get('p2st') != 5000:
            errors.append(f"{name} offset {off} state {row.get('p2st')} != 5000")
            break
        if not _close(row.get('p2y', 1e9), start_y):
            errors.append(f"{name} offset {off} y {row.get('p2y')} != {start_y}")
        if row.get('p2sh') != 11 - off:
            errors.append(f"{name} offset {off} shake {row.get('p2sh')} != {11 - off}")
        if off > 0 and (row.get('p2an') != 5030 or row.get('p2stt') != 'A'):
            errors.append(f"{name} offset {off} anim/stateType {row.get('p2an')}/{row.get('p2stt')}")
        if off <= 10 and row.get('p1tm') != 20:
            errors.append(f"{name} offset {off} P1 time {row.get('p1tm')} != 20")
    if at(11).get('p1tm') != 21:
        errors.append(f"{name} offset 11 P1 time {at(11).get('p1tm')} != 21")
    lift = at(12)
    if (lift.get('p2st') != 5030 or lift.get('p2an') != 5030 or
            not _close(lift.get('p2y', 1e9), start_y + 20) or lift.get('p2stt') != 'A'):
        errors.append(f"{name} 5030 frame {lift}")
    for i, expected_y in enumerate(rise_y):
        row = at(13 + i)
        if (row.get('p2st') != 5035 or row.get('p2an') != 5035 or row.get('p2stt') != 'A' or
                row.get('p2tm') != i + 1 or not _close(row.get('p2y', 1e9), expected_y)):
            errors.append(f"{name} 5035 tick {i + 1} {row} != y {expected_y}")
            break
    fall_anim = 5050 if rlen >= 15 else 5035
    for i, expected_y in enumerate(fall_y):
        row = at(13 + rlen + i)
        if (row.get('p2st') != 5050 or row.get('p2an') != fall_anim or row.get('p2stt') != 'A' or
                row.get('p2tm') != i + 1 or not _close(row.get('p2y', 1e9), expected_y)):
            errors.append(f"{name} 5050 tick {i + 1} {row} != y {expected_y}/an {fall_anim}")
            break
    impact_start = 13 + rlen + flen
    for off in range(impact_start, impact_start + 4):
        row = at(off)
        if (row.get('p2st') != 5100 or row.get('p2an') != 5100 or row.get('p2stt') != 'L' or
                not _close(row.get('p2y', 1e9), 0)):
            errors.append(f"{name} 5100 offset {off} {row}")
            break
    bounce_start = impact_start + 4
    for i, off in enumerate(range(bounce_start, bounce_start + 19)):
        row = at(off)
        if (row.get('p2st') != 5101 or row.get('p2an') != 5160 or
                not _close(row.get('p2y', 1e9), SPECIAL260_SLAM_Y[i])):
            errors.append(f"{name} 5101 offset {off} {row} != y {SPECIAL260_SLAM_Y[i]}")
            break
    lying_start = bounce_start + 19
    for i in range(3):
        row = at(lying_start + i)
        if (row.get('p2st') != 5110 or row.get('p2an') != 5170 or not _close(row.get('p2y', 1e9), 0)):
            errors.append(f"{name} 5110 impact offset {lying_start + i} {row}")
            break
    for i in range(3, 30):
        row = at(lying_start + i)
        if (row.get('p2st') != 5110 or row.get('p2an') != 5110 or not _close(row.get('p2y', 1e9), 0)):
            errors.append(f"{name} 5110 lying offset {lying_start + i} {row}")
            break
    wakeup_start = lying_start + 30
    for i in range(27):
        row = at(wakeup_start + i)
        if row.get('p2st') != 5120 or row.get('p2an') != 5120 or not _close(row.get('p2y', 1e9), 0):
            errors.append(f"{name} 5120 offset {wakeup_start + i} {row}")
            break
    recovery = at(total_offset)
    if recovery.get('p2st') != 0 or recovery.get('p2stt') != 'S' or not recovery.get('p2ctrl'):
        errors.append(f'{name} recovery offset {total_offset} {recovery}')
    return errors


def _validate_special260_corner_contact(c: dict, s: dict) -> list[str]:
    errors = _validate_special260_reaction(c, s, hit_state=5000, air=False)
    if not _close(s.get('p2MaxX', 0), 1000.0, 0.01):
        errors.append(f"corner contact max X {s.get('p2MaxX')} != 1000")
    if s.get('p2MaxX', 0) > 1000.01:
        errors.append(f"corner contact left stage: {s.get('p2MaxX')} > 1000")
    return errors


def _validate_special260_no_tech(c: dict, s: dict) -> list[str]:
    errors = _validate_special260_reaction(c, s, hit_state=5000, air=False)
    forbidden = sorted(set(s.get('p2StateSet') or []) & {5200, 5210})
    if forbidden:
        errors.append(f"no-tech target entered recovery states {forbidden}")
    return errors


def _validate_special260_ko(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    events = s.get('lifeChanges') or []
    if len(events) != 1:
        return [f"expected one KO damage event, saw {len(events)}"]
    ev = events[0]
    if ev['damage'] != 100 or s['damage'] != 100 or s['minP2Life'] != 0:
        errors.append(f"KO damage/life {ev['damage']}/{s['damage']}/{s['minP2Life']} != 100/100/0")
    if (ev['sourceFrame'] != 25 or ev['f'] != 26 or ev['p1State'] != 260 or
            ev['p1Time'] != 20 or ev['p2State'] != 5000 or ev['p1HitDefDamage'] != 125):
        errors.append(f'KO hit event {ev}')
    if s.get('p2InitialLife') != 100:
        errors.append(f"KO initial life {s.get('p2InitialLife')} != 100")
    p1runs = s.get('p1Runs') or []
    r = _find_run(p1runs, 260, 25)
    if r is None or r['first'] != 6 or r['frames'] != 50:
        errors.append(f'KO P1 260 run {r} != first6 frames50')
    if not s.get('p1Recovered'):
        errors.append('KO P1 did not recover to state 0')
    p2runs = s.get('p2Runs') or []
    expected_runs = [(5000, 25, 36), (5030, 37, 37), (5050, 38, 38), (5100, 39, 42),
                     (5101, 43, 61), (5110, 62, 64), (5150, 65, None)]
    actual = [(run['st'], run['first'], run['last']) for run in p2runs if run['first'] >= 25]
    if len(actual) != len(expected_runs):
        errors.append(f'KO P2 runs {actual} != {expected_runs}')
    else:
        for (st, first, last), (est, efirst, elst) in zip(actual, expected_runs):
            if (st, first) != (est, efirst) or (elst is not None and last != elst):
                errors.append(f'KO P2 run {(st, first, last)} != {(est, efirst, elst)}')
                break
    if 5120 in (s.get('p2StateSet') or []):
        errors.append('KO target entered non-dead 5120 wakeup state')
    if s.get('p2Recovered'):
        errors.append('KO target unexpectedly recovered')
    return errors


def _validate_air_cancel_gate(c: dict, s: dict) -> list[str]:
    """Native air-hit 5A cancel into 5A: first air hit lands, var(9) latches next tick, and the
    gated second 5A HitDef stays inactive while it geometrically overlaps the airborne target."""
    errors: list[str] = []
    events = s.get('lifeChanges') or []
    if len(events) != 1:
        return [f"expected one air-hit damage event, saw {len(events)}"]
    ev = events[0]
    if ev['damage'] != 56 or s['damage'] != 56 or ev['p1HitDefDamage'] != 56:
        errors.append(f"air cancel gate damage/HitDef {ev['damage']}/{s['damage']}/{ev['p1HitDefDamage']} != 56")
    if (ev['sourceFrame'] != 12 or ev['f'] != 13 or ev['p1State'] != 205 or ev['p1Time'] != 4 or
            ev['p2State'] != 5020 or ev['p2MoveType'] != 'H'):
        errors.append(f'air cancel gate hit event {ev}')
    if s.get('p2InitialLife') != 1500 or s.get('minP2Life') != 1444:
        errors.append(f"air cancel gate life {s.get('p2InitialLife')}/{s.get('minP2Life')} != 1500/1444")
    runs1 = [(run['st'], run['first'], run['frames']) for run in (s.get('p1Runs') or [])]
    if len(runs1) != 4 or runs1[1][:2] != (205, 9) or runs1[1][2] != 8 or runs1[2][:2] != (200, 17) \
            or runs1[2][2] != 14 or runs1[3][0] != 0 or runs1[3][1] != 31:
        errors.append(f'air cancel gate P1 runs {runs1}')
    if not s.get('p1Recovered') or not s.get('p2Recovered'):
        errors.append('air cancel gate P1/P2 did not recover')
    p2runs = [(run['st'], run['first'], run['last']) for run in (s.get('p2Runs') or [])]
    expected_p2 = [(0, 0, 5), (40, 6, 10), (50, 11, 11), (5020, 12, 13), (5030, 14, 14),
                   (5035, 15, 29), (5040, 30, 39), (52, 40, 44), (0, 45, None)]
    if len(p2runs) != len(expected_p2):
        errors.append(f'air cancel gate P2 runs {p2runs} != {expected_p2}')
    else:
        for (st, first, last), (est, efirst, elast) in zip(p2runs, expected_p2):
            if (st, first) != (est, efirst) or (elast is not None and last != elast):
                errors.append(f'air cancel gate P2 run {(st, first, last)} != {(est, efirst, elast)}')
                break
    frames = {row['f']: row for row in s.get('perFrame') or []}
    if any(rel not in frames for rel in range(0, 41)):
        errors.append('air cancel gate per-frame trace missing frames 0..40')
        return errors
    # Second 200 active window (tm=4..7 at rel 20..23) while var(9)=1 and target StateType=A/MoveType=H.
    for rel, tm in zip(range(20, 24), range(4, 8)):
        row = frames[rel]
        if row.get('p1st') != 200 or row.get('p1tm') != tm:
            errors.append(f'air cancel gate second 200 active frame rel {rel}: {row}')
        if row.get('p2st') != 5035 or row.get('p2stt') != 'A' or row.get('p2mt') != 'H':
            errors.append(f'air cancel gate target not airborne hit state at rel {rel}: {row}')
        # Source AIR boxes: 200 Clsn1 x[24,96], y[-108,-67] native; 5035 Clsn2 x[-32,31], y[-97,-33].
        p1x, p2x, p2y = -70.0, row.get('p2x'), row.get('p2y')
        if not (p1x + 24 <= p2x + 31 and p1x + 96 >= p2x - 32):
            errors.append(f'air cancel gate second hitbox x does not overlap at rel {rel}: p1={p1x} p2={p2x}')
        if not (p2y - 33 > -108 and p2y - 97 < -67):
            errors.append(f'air cancel gate second hitbox y does not overlap at rel {rel}: p2y={p2y}')
        if row.get('p2lf') != 1444:
            errors.append(f'air cancel gate second hit landed at rel {rel}: life {row.get("p2lf")}')
    return errors


def validate(c: dict, s: dict) -> list[str]:
    errors: list[str] = []
    if s.get('error'):
        return [s['error']]
    kind = c['kind']
    errors.extend(_validate_var9_audit(c, s))
    expected = c.get('expectedState')
    p1_states = set(s['p1StateSet'])
    p2_states = set(s['p2StateSet'])
    p2_hit = bool(p2_states & HIT_STATES)
    p2_guard = bool(p2_states & GUARD_HIT)
    p1_hit = bool(p1_states & HIT_STATES)
    if expected is not None and expected not in p1_states:
        errors.append(f'P1 never entered expected state {expected}: {sorted(p1_states)[:12]}')

    if kind == 'air_combo_replay':
        errors.extend(_validate_air_combo_replay(c, s))
    elif kind == 'air_combo_ko':
        errors.extend(_validate_air_combo_ko(c, s))
    elif kind == 'guard_cancel_255':
        errors.extend(_validate_guard_cancel_255(c, s))
    elif kind in ('hit', 'mirror_hit', 'corner_hit'):
        if not p2_hit:
            errors.append('P2 never entered a hit state')
        if s['damage'] <= 0:
            errors.append('no damage observed')
        if c.get('expectedDamage') is not None and s['damage'] != c['expectedDamage']:
            errors.append(f"damage {s['damage']} != {c['expectedDamage']}")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
        events = s.get('lifeChanges') or []
        if len(events) != 1:
            errors.append(f"expected one damage event, saw {len(events)}")
        else:
            ev = events[0]
            if ev['damage'] != s['damage']:
                errors.append(f"event damage {ev['damage']} != total {s['damage']}")
            if expected is not None and ev['p1State'] != expected:
                errors.append(f"damage source state {ev['p1State']} != {expected}")
            if ev['p2State'] not in HIT_STATES:
                errors.append(f"damage target state {ev['p2State']} is not a hit state")
            if s.get('p2HitFrame') is not None and ev['sourceFrame'] != s['p2HitFrame']:
                errors.append(f"damage source frame {ev['sourceFrame']} != hit frame {s['p2HitFrame']}")
            if ev['f'] != ev['sourceFrame'] + 1:
                errors.append(f"life drop frame {ev['f']} != source+1")
        if not s['p2Recovered']:
            errors.append('P2 did not recover to state 0')
    elif kind == 'special260_hit':
        errors.extend(_validate_special260_hit(c, s))
    elif kind == 'special260_air_hit':
        errors.extend(_validate_special260_air_hit(c, s))
    elif kind == 'special260_block':
        errors.extend(_validate_special260_block(c, s))
    elif kind == 'special260_mirror_hit':
        errors.extend(_validate_special260_hit(c, s))
        if s['p1FacingAtMove'] != -1:
            errors.append(f"mirror 260 P1 facing {s['p1FacingAtMove']} != -1")
        if s['p2MinX'] >= s['stage']['p2_x']:
            errors.append('mirror 260 did not push P2 left')
    elif kind == 'special260_mirror_block':
        errors.extend(_validate_special260_block(c, s))
        if s['p1FacingAtMove'] != -1:
            errors.append(f"mirror 260 block P1 facing {s['p1FacingAtMove']} != -1")
        if s['p2MinX'] >= s['stage']['p2_x']:
            errors.append('mirror 260 block did not push P2 left')
    elif kind == 'special260_corner_hit':
        errors.extend(_validate_special260_hit(c, s))
        side = c.get('side')
        if side == 'right' and s['p1FacingAtMove'] != 1:
            errors.append(f"right corner 260 P1 facing {s['p1FacingAtMove']} != 1")
        if side == 'left' and s['p1FacingAtMove'] != -1:
            errors.append(f"left corner 260 P1 facing {s['p1FacingAtMove']} != -1")
        if s['p2MaxX'] > 1000.01 or s['p2MinX'] < -1000.01:
            errors.append(f"corner 260 left stage bounds: {s['p2MinX']}..{s['p2MaxX']}")
    elif kind == 'special260_whiff':
        errors.extend(_validate_special260_whiff(c, s))
    elif kind == 'special260_high_hit' or kind == 'special260_very_high_hit':
        errors.extend(_validate_special260_high(c, s))
    elif kind == 'special260_corner_contact_hit':
        errors.extend(_validate_special260_corner_contact(c, s))
    elif kind == 'special260_no_tech':
        errors.extend(_validate_special260_no_tech(c, s))
    elif kind == 'special260_ko':
        errors.extend(_validate_special260_ko(c, s))
    elif kind == 'air_cancel_gate':
        errors.extend(_validate_air_cancel_gate(c, s))
    elif kind == 'chain265':
        errors.extend(_validate_chain265(c, s))
    elif kind == 'chain265_block':
        errors.extend(_validate_chain265_block(c, s))
    elif kind == 'whiff':
        if p2_hit or p2_guard or s['damage'] != 0 or s['p2InitialLife'] != s['minP2Life']:
            errors.append(f"whiff touched target: hit={p2_hit} guard={p2_guard} dmg={s['damage']}")
        if s['p2StateSet'] != [0]:
            errors.append(f"P2 left idle during whiff: {s['p2StateSet']}")
        if s.get('lifeChanges'):
            errors.append(f"whiff produced life changes: {s['lifeChanges']}")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
    elif kind in ('block', 'mirror_block', 'corner_block'):
        if not p2_guard:
            errors.append('P2 never entered a guard-hit state')
        if p2_hit:
            errors.append('P2 entered hit state during block')
        if s['damage'] != 0:
            errors.append(f"block damage {s['damage']}")
        if s.get('lifeChanges'):
            errors.append(f"block produced life changes: {s['lifeChanges']}")
        events = s.get('guardEvents') or []
        if not events:
            errors.append('no guard event recorded')
        elif expected is not None and events[0]['p1State'] != expected:
            errors.append(f"guard source state {events[0]['p1State']} != {expected}")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
    elif kind == 'guard_mismatch':
        if not p2_hit or s['damage'] <= 0:
            errors.append('guard mismatch did not hit')
        events = s.get('lifeChanges') or []
        if len(events) != 1 or events[0]['damage'] != s['damage']:
            errors.append(f"guard mismatch expected one damage event: {events}")
        elif expected is not None and events[0]['p1State'] != expected:
            errors.append(f"guard mismatch source state {events[0]['p1State']} != {expected}")
    elif kind == 'throw':
        errors.extend(_validate_throw(c, s))
    elif kind == 'counter_cancel':
        errors.extend(_validate_counter_cancel(c, s))
    elif kind == 'counter_same_frame':
        errors.extend(_validate_counter_same_frame(c, s))
    elif kind == 'chain265_counter':
        errors.extend(_validate_chain265_counter(c, s))
    elif kind == 'reentry265':
        errors.extend(_validate_reentry265(c, s))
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
        events = s.get('lifeChanges') or []
        if len(events) != 1:
            errors.append(f"expected one counter damage event, saw {len(events)}")
        else:
            ev = events[0]
            if ev['damage'] != s['damage'] or ev['p1HitDefDamage'] != s['damage']:
                errors.append(f"counter event {ev['damage']}/{ev['p1HitDefDamage']} != {s['damage']}")
            if expected is not None and ev['p1State'] != expected:
                errors.append(f"counter source state {ev['p1State']} != {expected}")
            if ev['p2State'] not in HIT_STATES:
                errors.append(f"counter target state {ev['p2State']} is not a hit state")
    elif kind == 'defense':
        if 205 not in p1_states or 200 not in p1_states:
            errors.append(f"5A chain states missing: {sorted(p1_states)[:12]}")
        if len(s['lifeChanges']) != 2:
            errors.append(f"expected two hits, saw {s['lifeChanges']}")
        else:
            events = s['lifeChanges']
            if [x['damage'] for x in events] != [56, 54]:
                errors.append(f"unexpected defense damages: {[x['damage'] for x in events]}")
            if [x['p1State'] for x in events] != [205, 200]:
                errors.append(f"unexpected defense source states: {[x['p1State'] for x in events]}")
            for ev in events:
                if ev['p2State'] not in HIT_STATES or ev['f'] != ev['sourceFrame'] + 1:
                    errors.append(f"bad defense event: {ev}")
        if s['minP2Life'] != 940:
            errors.append(f"final life {s['minP2Life']} != 940")
        if not s['p1Recovered']:
            errors.append('P1 did not recover to state 0')
    elif kind == 'movement':
        errors.extend(_validate_movement(c, s))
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


def _base_meta(c: dict, stage: str, stage_hash: str, engine_hash: str,
               probe_hash: str, source_hash: str) -> dict:
    return {'engineHash': engine_hash, 'probeSourceHash': probe_hash,
            'rawSourceHash': source_hash, 'stageHash': stage_hash,
            'stage': stage, 'scenario': scenario_payload(c), 'kind': c['kind']}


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
                        'runtime': 'Ikemen-GO R19T instrumented scratch runtime',
                        'traceIntegrity': 'sha256 trace digest + contiguous unique frames + root actors'}
    cases = build_cases()
    by_name = {c['name']: c for c in cases}
    only = set(sys.argv[1:])
    summaries = []
    for c in cases:
        name = c['name']
        if only and name not in only:
            continue
        stage, stage_hash = ensure_stage(c['p1_x'], c['p2_x'], c['p2_y'], c['camera_x'], c['wide'], c['p1_y'], c.get('noScreenWall', False))
        payload = scenario_payload(c)
        base_meta = _base_meta(c, stage, stage_hash, engine_hash, probe_hash, source_hash)
        trace = OUT / name / f'{name}.ndjson'
        stderr = OUT / name / f'{name}.stderr.log'
        scenario_path = OUT / name / f'{name}.scenario.json'
        result = None
        if trace.exists() and trace.stat().st_size > 0:
            trace_hash = trace_digest(trace)
            meta = {**base_meta, 'traceSha256': trace_hash}
            if manifest['cases'].get(name) == meta:
                rows, gate = gate_trace(name, trace, stderr, scenario_path, payload,
                                        expected_digest=trace_hash)
                if not gate['errors']:
                    candidate = summarize(c, rows, gate.get('done'), meta)
                    if not candidate.get('error') and not validate(c, candidate):
                        result = candidate
        if result is None:
            extra = {'suppressAi': True}
            if c.get('p2Life') is not None:
                extra['p2Life'] = c['p2Life']
            if c.get('p1Power') is not None:
                extra['p1Power'] = c['p1Power']
            code, trace = run(name, c['frames'], c['inputs'], P1, P2, OUT / name,
                              stage=stage, extra=extra)
            if code != 0:
                raise SystemExit(f'{name}: engine rc={code}')
            rows, gate = gate_trace(name, trace, stderr, scenario_path, payload)
            if gate['errors']:
                raise SystemExit(f'{name}: gate failed: {gate["errors"]}')
            meta = {**base_meta, 'traceSha256': gate['traceSha256']}
            result = summarize(c, rows, gate.get('done'), meta)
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
        rerun_names = {s['case'] for s in summaries}
        for name, summary in existing.items():
            if name in rerun_names or name not in by_name:
                continue
            c = by_name[name]
            stage, stage_hash = ensure_stage(c['p1_x'], c['p2_x'], c['p2_y'], c['camera_x'], c['wide'], c['p1_y'], c.get('noScreenWall', False))
            payload = scenario_payload(c)
            trace = OUT / name / f'{name}.ndjson'
            stderr = OUT / name / f'{name}.stderr.log'
            scenario_path = OUT / name / f'{name}.scenario.json'
            if not trace.exists() or trace.stat().st_size == 0:
                continue
            trace_hash = trace_digest(trace)
            meta = {**_base_meta(c, stage, stage_hash, engine_hash, probe_hash, source_hash),
                    'traceSha256': trace_hash}
            if manifest['cases'].get(name) != meta or not summary_matches_meta(summary, meta):
                continue
            rows, gate = gate_trace(name, trace, stderr, scenario_path, payload,
                                    expected_digest=trace_hash)
            if gate['errors']:
                continue
            refreshed = summarize(c, rows, gate.get('done'), meta)
            if refreshed.get('error') or validate(c, refreshed):
                continue
            summaries.append(refreshed)
    summaries.sort(key=lambda s: s['case'])
    out.write_text(json.dumps({
        'runtime': 'Ikemen-GO R19T instrumented scratch runtime',
        'gate': manifest['gate'],
        'p1': 'raw V1.3 Clone Zero (Zero2k0Boss.def), start x -70',
        'p2': 'same raw Clone Zero at stage p2startx/p2starty, life 1500 unless p2Life overrides',
        'cases': summaries,
    }, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
    save_manifest(manifest)
    _write_air_combo_replay_bundle(summaries)


def _write_air_combo_replay_bundle(summaries: list[dict]) -> None:
    replay_names = (
        list(AIR_COMBO_REPLAY_SPECS)
        + list(GC_255_SPECS)
        + ['hit_250', 'block_250', 'whiff_250', 'hit_640', 'block_230']
    )
    by_case = {s['case']: s for s in summaries}
    items = []
    for name in replay_names:
        s = by_case.get(name)
        if not s or 'perFrame' not in s:
            continue
        items.append({
            'case': name, 'kind': s['kind'], 'stage': s['stage'], 'scenario': s['scenario'],
            'traceSha256': s.get('traceSha256'),
            'p1Life0': s['p1InitialLife'], 'p2Life0': s['p2InitialLife'],
            'damage': s['damage'], 'p1Var9': s['p1Var9'],
            'p1Run255': next((r for r in s['p1Runs'] if r['st'] == 255), None),
            'p2Runs': s['p2Runs'],
            'frames': [r for r in s['perFrame'] if r['f'] <= 135],
        })
    out = ROOT / 'docs/clone-zero-import/air-combo-native.json'
    out.write_text(json.dumps({
        'runtime': 'Ikemen-GO R19T instrumented scratch runtime',
        'note': 'Stage 8 AirCombo 231/232/5120 and GC 255 native per-frame evidence for local replay tests',
        'cases': items,
    }, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
