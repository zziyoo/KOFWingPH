"""Deterministic Clone Zero (CloneZero2000) stage-1 data builder.

Reads the read-only R17 source parse (local-mugen/r17/parsed/clone-zero-2000.json)
and the authorized source AIR, then emits:
  * data/fighters/r17/CloneZero2000.json
  * data/characters/clone-zero-2000/binding.json
  * tools/R17/profiles/clone-zero-2000.binding.json
  * data/presentation/CloneZero2000.json

Source expressions are never evaluated with Python eval. Values that depend on
source variables (var(5) counter bonus, fvar(1) MAX multiplier, var(12)/var(13)
mode timers, life-based DefenceMulSet) are represented with the existing
dynamicDamage/damageRules fields where the engine supports them; the remaining
gaps are recorded in docs/clone-zero-import/ACCEPTANCE.md and pinned by tests.
"""
from __future__ import annotations

import json
import re
import sys
from fractions import Fraction
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
sys.path.insert(0, str(ROOT / 'tools/R17'))
sys.path.insert(0, str(ROOT / 'tools/R19Q'))

from mugen_importer.air import parse_air  # noqa: E402
from build_profiles import boxes_by_frame, fields, states  # noqa: E402
from apply_basic_bindings import format_binding, format_presentation  # noqa: E402

FIGHTER_ID = 'CloneZero2000'
VISUAL_ID = 'clone-zero-2000'
RAW_AIR = ROOT / 'local-mugen/r17/raw/clone-zero-2000'
PARSED = ROOT / 'local-mugen/r17/parsed/clone-zero-2000.json'


def frac(value) -> dict:
    f = value if isinstance(value, Fraction) else Fraction(str(value))
    return {'numerator': f.numerator, 'denominator': f.denominator}


def strict_below(value: int) -> Fraction:
    """MUGEN `P2BodyDist X < value` on Q16.16 body distance -> `<= value - 1/65536`."""
    return Fraction(value * 65536 - 1, 65536)


def json_box(box) -> dict:
    return {name: frac(v) for name, v in zip(('minX', 'maxX', 'minY', 'maxY'), box)}


def frame_ticks(action):
    result = []
    for i, f in enumerate(action['frames']):
        duration = f['time'] if f['time'] > 0 else (1 if f['time'] == -1 else 0)
        result.extend([i] * duration)
    return result


def frame_boxes(action):
    boxes = boxes_by_frame(action)
    ticks = []
    for i, f in enumerate(action['frames']):
        duration = f['time'] if f['time'] > 0 else (1 if f['time'] == -1 else 0)
        for _ in range(duration):
            ticks.append((boxes[i][1], boxes[i][2]))
    return ticks


def elem_starts(action):
    """Start tick of every 1-based AnimElem plus a sentinel at total length."""
    starts = []
    total = 0
    for f in action['frames']:
        starts.append(total)
        total += f['time'] if f['time'] > 0 else (1 if f['time'] == -1 else 0)
    starts.append(total)
    return starts


def elem_window(action, first, until=None):
    """Source AnimElem = first, >= 0 && AnimElem = until, < 0 (or to end)."""
    starts = elem_starts(action)
    lo = starts[first - 1]
    hi = (starts[until - 1] - 1) if until is not None else (starts[-1] - 1)
    return lo, hi


def hurtbox_timeline(action):
    ticks = frame_boxes(action)
    spans = []
    for clsn1, clsn2 in ticks:
        boxes = [json_box(b) for b in clsn2]
        if not boxes:
            raise SystemExit(f'action {action["action"]}: empty Clsn2 in move hurtbox timeline')
        if spans and spans[-1]['boxes'] == boxes:
            spans[-1]['frames'] += 1
        else:
            spans.append({'frames': 1, 'boxes': boxes})
    return spans


def attack_segments(action):
    """Group consecutive active ticks by identical Clsn1 box -> active-phase frame spans."""
    ticks = frame_boxes(action)
    active = [(i, clsn1) for i, (clsn1, _) in enumerate(ticks) if clsn1]
    if not active:
        raise SystemExit(f'action {action["action"]}: no Clsn1')
    first_tick = active[0][0]
    segments = []
    for tick, clsn1 in active:
        active_frame = tick - first_tick
        boxes = [json_box(b) for b in clsn1]
        if segments and segments[-1]['boxes'] == boxes and segments[-1]['last'] + 1 == active_frame:
            segments[-1]['last'] = active_frame
        else:
            segments.append({'first': active_frame, 'last': active_frame, 'boxes': boxes})
    return first_tick, segments


# Source-derived move table. Every value is traced to Zero2k0.cns HitDef / CMD.
# key: state number -> dict
MOVES = {
    200: dict(cmd='5A', stance='Standing', near=None,
              height='Mid', hitstun=11, blockstun=9, hitstop_hit=(0, 1), hitstop_block=(0, 1),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=8, counter=10,
              get=62, give=20, threat=7, air_launch=Fraction(4), air_launch_y=Fraction(7),
              air_gravity=Fraction(11, 20)),
    205: dict(cmd='5A', stance='Standing', near=26,
              height='Mid', hitstun=11, blockstun=9, hitstop_hit=(0, 1), hitstop_block=(0, 1),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=8, counter=10,
              get=62, give=20, threat=7, air_launch=Fraction(4), air_launch_y=Fraction(7),
              air_gravity=Fraction(11, 20)),
    210: dict(cmd='5C', stance='Standing', near=None,
              height='Mid', hitstun=19, blockstun=18, hitstop_hit=(44, 44), hitstop_block=(32, 30),
              knockback=Fraction(207, 20), block=Fraction(207, 20), base=18, counter=21,
              get=125, give=20, threat=18, air_launch=Fraction(9, 2), air_launch_y=Fraction(7),
              air_gravity=Fraction(11, 20)),
    215: dict(cmd='5C', stance='Standing', near=18,
              height='Mid', hitstun=19, blockstun=18, hitstop_hit=(44, 44), hitstop_block=(32, 30),
              knockback=Fraction(207, 20), block=Fraction(207, 20), base=18, counter=21,
              get=125, give=20, threat=11, air_launch=Fraction(9, 2), air_launch_y=Fraction(7),
              air_gravity=Fraction(11, 20)),
    220: dict(cmd='5B', stance='Standing', near=None,
              height='Mid', hitstun=11, blockstun=9, hitstop_hit=(0, 1), hitstop_block=(0, 1),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=8, counter=10,
              get=62, give=20, threat=7, air_launch=Fraction(3), air_launch_y=Fraction(6),
              air_gravity=Fraction(11, 20)),
    225: dict(cmd='5B', stance='Standing', near=24,
              height='Mid', hitstun=11, blockstun=9, hitstop_hit=(0, 1), hitstop_block=(0, 1),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=8, counter=10,
              get=62, give=20, threat=7, air_launch=Fraction(3), air_launch_y=Fraction(6),
              air_gravity=Fraction(11, 20)),
    230: dict(cmd='5D', stance='Standing', near=None,
              height='Mid', hitstun=19, blockstun=18, hitstop_hit=(10, 0), hitstop_block=(10, 9),
              knockback=Fraction(207, 20), block=Fraction(207, 20), base=17, counter=19,
              get=125, give=20, threat=18,
              launch=Fraction(8), launch_y=Fraction(9, 2), launch_gravity=Fraction(2, 5),
              knockdown=29, wakeup=27, force_knockdown=True, air_combo=True),
    235: dict(cmd='5D', stance='Standing', near=28,
              height='Mid', hitstun=19, blockstun=18, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(207, 20), block=Fraction(207, 20), base=17, counter=19,
              get=125, give=20, threat=15, air_launch=Fraction(4), air_launch_y=Fraction(7),
              air_gravity=Fraction(11, 20)),
    400: dict(cmd='2A', stance='Crouching', near=None,
              height='Low', hitstun=11, blockstun=10, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=8, counter=10,
              get=62, give=20, threat=7, air_launch=Fraction(4), air_launch_y=Fraction(6),
              air_gravity=Fraction(11, 20)),
    410: dict(cmd='2C', stance='Crouching', near=None,
              height='Mid', hitstun=19, blockstun=18, hitstop_hit=(44, 44), hitstop_block=(32, 30),
              knockback=Fraction(207, 20), block=Fraction(207, 20), base=18, counter=21,
              get=125, give=20, threat=18, air_launch=Fraction(4), air_launch_y=Fraction(7),
              air_gravity=Fraction(11, 20)),
    420: dict(cmd='2B', stance='Crouching', near=None,
              height='Low', hitstun=11, blockstun=10, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=7, counter=9,
              get=62, give=20, threat=7, air_launch=Fraction(4), air_launch_y=Fraction(7),
              air_gravity=Fraction(13, 20)),
    430: dict(cmd='2D', stance='Crouching', near=None,
              height='Low', hitstun=19, blockstun=18, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(0), block=Fraction(207, 20), base=17, counter=19,
              get=125, give=20, threat=14,
              launch=Fraction(2), launch_y=Fraction(17, 2), launch_gravity=Fraction(11, 20),
              knockdown=31, wakeup=27, force_knockdown=True),
    600: dict(cmd='jA', stance='Airborne', near=None,
              height='High', hitstun=11, blockstun=10, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=10, counter=12,
              get=62, give=20, threat=15, air=True,
              air_launch=Fraction(4), air_launch_y=Fraction(7), air_gravity=Fraction(11, 20)),
    610: dict(cmd='jC', stance='Airborne', near=None,
              height='High', hitstun=19, blockstun=10, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=17, counter=19,
              get=125, give=20, threat=15, air=True,
              air_launch=Fraction(4), air_launch_y=Fraction(7), air_gravity=Fraction(11, 20)),
    620: dict(cmd='jB', stance='Airborne', near=None,
              height='High', hitstun=11, blockstun=10, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=10, counter=12,
              get=62, give=20, threat=15, air=True,
              air_launch=Fraction(4), air_launch_y=Fraction(7), air_gravity=Fraction(13, 20)),
    630: dict(cmd='jD', stance='Airborne', near=None,
              height='High', hitstun=19, blockstun=10, hitstop_hit=(11, 11), hitstop_block=(11, 9),
              knockback=Fraction(23, 4), block=Fraction(23, 4), base=18, counter=18,
              get=125, give=20, threat=15, air=True,
              air_launch=Fraction(4), air_launch_y=Fraction(7), air_gravity=Fraction(13, 20)),
    640: dict(cmd='jCD', stance='Airborne', near=None,
              height='Mid', hitstun=23, blockstun=22, hitstop_hit=(10, 0), hitstop_block=(10, 9),
              knockback=Fraction(0), block=Fraction(4), base=19, counter=19,
              get=166, give=20, threat=15, air=True,
              launch=Fraction(8), launch_y=Fraction(9, 2), launch_gravity=Fraction(2, 5),
              knockdown=29, wakeup=27, force_knockdown=True, air_combo=True),
    # Ground CD (State 250, CMD "c+d"): shared p2stateno 231/232/5120 air-combo reaction.
    250: dict(cmd='jCD', stance='Standing,Crouching', near=None,
              height='Mid', hitstun=21, blockstun=22, hitstop_hit=(10, 0), hitstop_block=(10, 9),
              knockback=Fraction(4), block=Fraction(55, 4), base=21, counter=24,
              get=166, give=20, threat=15,
              launch=Fraction(4), launch_y=Fraction(15, 2), launch_gravity=Fraction(2, 5),
              knockdown=29, wakeup=27, force_knockdown=True, air_combo=True),
    # Guard-cancel CD (State 255): PowerAdd -1000 + Pause(10,10) + NotHitBy SCA AnimElem 8..<8.
    255: dict(cmd='gcCD', stance='Standing,Crouching', near=None,
              height='Mid', hitstun=21, blockstun=22, hitstop_hit=(10, 0), hitstop_block=(10, 9),
              knockback=Fraction(4), block=Fraction(55, 4), base=0, counter=0,
              get=166, give=20, threat=None,
              launch=Fraction(4), launch_y=Fraction(15, 2), launch_gravity=Fraction(11, 20),
              knockdown=29, wakeup=27, force_knockdown=True, air_combo=True, guard_cancel=True),
}

NEAR = {205: 26, 215: 18, 225: 24, 235: 28}
AIR_STATE_FOR_ACTION = {600: 600, 610: 600, 620: 600, 630: 600, 640: 640}

COMMANDS = {
    '5A': dict(directions=[], buttons=['LightPunch'], priority=5),
    '5C': dict(directions=[], buttons=['HeavyPunch'], priority=5),
    '5B': dict(directions=[], buttons=['LightKick'], priority=5),
    '5D': dict(directions=[], buttons=['HeavyKick'], priority=5),
    '2A': dict(directions=['Down'], buttons=['LightPunch'], priority=5, matchHeldDirection=True),
    '2C': dict(directions=['Down'], buttons=['HeavyPunch'], priority=5, matchHeldDirection=True),
    '2B': dict(directions=['Down'], buttons=['LightKick'], priority=5, matchHeldDirection=True),
    '2D': dict(directions=['Down'], buttons=['HeavyKick'], priority=5, matchHeldDirection=True),
    'jA': dict(directions=[], buttons=['LightPunch'], priority=5),
    'jC': dict(directions=[], buttons=['HeavyPunch'], priority=5),
    'jB': dict(directions=[], buttons=['LightKick'], priority=5),
    'jD': dict(directions=[], buttons=['HeavyKick'], priority=5),
    'jCD': dict(directions=[], buttons=['HeavyPunch', 'HeavyKick'], priority=9, exactButtons=True,
                matchHeldChord=True, chordWindowFrames=0, maxSequenceFrames=1, buttonToleranceFrames=0,
                bufferLifetimeFrames=2),
    # Dedicated guard-cancel chord for 255; shares C+D keys with jCD but is only
    # consumed by GuardCancelDefinition during the 150/152 block-shake window.
    'gcCD': dict(directions=[], buttons=['HeavyPunch', 'HeavyKick'], priority=10, exactButtons=True,
                 matchHeldChord=True, chordWindowFrames=0, maxSequenceFrames=1, buttonToleranceFrames=0,
                 bufferLifetimeFrames=0),
    # CMD `"a+b"` = source `x+a` (LP+LK) or 6th-button alias `z` (Zero2k0.cmd L337-345).
    # 700 = !holdback (neutral/forward), 750 = holdback. exactButtons matches !(a+b+c).
    'DodgeBack': dict(directions=['Back'], buttons=['LightPunch', 'LightKick'], priority=10,
                      exactButtons=True, chordWindowFrames=0,
                      maxSequenceFrames=1, buttonToleranceFrames=0, bufferLifetimeFrames=2,
                      matchHeldDirection=True),
    'DodgeForward': dict(directions=[], buttons=['LightPunch', 'LightKick'], priority=9,
                         exactButtons=True, matchHeldChord=True, chordWindowFrames=0,
                         maxSequenceFrames=1, buttonToleranceFrames=0, bufferLifetimeFrames=2),
    # Guard-cancel dodge uses the same physical a+b chord; separate command ids keep the
    # 150/152 GuardCancel variant distinct from the neutral dodge (same pattern as gcCD vs jCD).
    'DodgeGuardBack': dict(directions=['Back'], buttons=['LightPunch', 'LightKick'], priority=10,
                           exactButtons=True, chordWindowFrames=0,
                           maxSequenceFrames=1, buttonToleranceFrames=0, bufferLifetimeFrames=2,
                           matchHeldDirection=True),
    'DodgeGuardForward': dict(directions=[], buttons=['LightPunch', 'LightKick'], priority=10,
                              exactButtons=True, matchHeldChord=True, chordWindowFrames=0,
                              maxSequenceFrames=1, buttonToleranceFrames=0, bufferLifetimeFrames=2),
    # CMD `"x" && "holdfwd" && !"holddown"` (Zero2k0.cmd L768/L791): forward held + LP.
    # Input pressed during the long 5C hitstop must survive to the thaw (native rel13 -> rel56).
    '6A': dict(directions=['Forward'], buttons=['LightPunch'], priority=6,
               matchHeldDirection=True, bufferLifetimeFrames=2,
               bufferPolicy=dict(preserveDuringHitPause=True, helperTicks=0,
                                 helperHeldDecay=1, helperReleasedDecay=1)),
}

# CMD State -1 260 whiff-cancel windows (AnimElem first..until, exclusive until).
WHIFF260 = {
    200: (3, 5), 205: (3, 5), 210: (7, 9), 215: (5, 7), 220: (4, 6), 225: (4, 6),
    230: (4, 8), 235: (4, 7), 400: (3, 5), 410: (7, 9), 420: (3, 5), 430: (5, 7),
}

# State 260/265 幻魔刻翔.  Source HitDefs execute at AnimElem=8 (ticks 19/13).
SPECIALS = {
    260: dict(move_id='CloneZero2000Special260', display='幻魔刻翔', action=260, command='6A',
              base=18, counter=21, height='High', hitstun=19, blockstun=18,
              # Native trace: attacker state time advances on the hit tick, so it freezes 10
              # subsequent frames (pausetime 11,11 / guard 11,9); defender freezes 11/9.
              hitstop_hit=(10, 11), hitstop_block=(10, 9),
              ground=Fraction(0), block=Fraction(207, 20), friction=Fraction(17, 20),
              guard_defaults_to_ground=False, get=285, give=20, cancel_only=False,
              # Zero2k0.cns L1394 ground.velocity=-1/0.85,20 / L1396 air.velocity=2,20.
              # Positive source y is downward; AirLaunchVelocityX is signed away-from-attacker.
              launch_x=Fraction(20, 17), air_launch_x=Fraction(-2), launch_y=Fraction(20),
              launch_gravity=Fraction(11, 20), knockdown=30, wakeup=27, force_knockdown=True,
              ground_slam=dict(bounce_start=20, bounce_end=12,
                               impact_retention=Fraction(3, 4), lying_retention=Fraction(17, 20))),
    265: dict(move_id='CloneZero2000Special265', display='幻魔刻翔（取消）', action=265, command='6A',
              base=13, counter=16, height='Mid', hitstun=19, blockstun=18,
              hitstop_hit=(10, 11), hitstop_block=(10, 9),
              ground=Fraction(207, 20), block=Fraction(0), friction=Fraction(17, 20),
              guard_defaults_to_ground=True, get=186, give=20, cancel_only=True),
}

# State 700/705/750/755 emergency dodge (Zero2k0.cns L2409-2686; AIR actions 700/705/750/755).
# Source 700/750 use VelSet 5.5 / -7.5 during AnimElem2..9 then VelSet 0; the native
# trace shows the final 0.85-friction step (5.5*0.85=4.675 etc.) on elem10.
# 705/755 are the same moves entered from guard states 150/152 (PrevStateNo branch):
# anim +5, VelSet 6 / -9, Pause(10,10), PowerAdd -1000, NotHitBy SCA whole state.
DODGES = {
    700: dict(move_id='CloneZero2000Special700', display='緊急回避 前', action=700,
              command='DodgeForward', guard=False, total_ticks=33,
              step_first=8, step_count=17, step_x=Fraction(11, 2),
              friction_frame=25, friction_x=Fraction(187, 40), invulnerable_last=23, sounds_state=700),
    750: dict(move_id='CloneZero2000Special750', display='緊急回避 後', action=750,
              command='DodgeBack', guard=False, total_ticks=33,
              step_first=8, step_count=17, step_x=Fraction(-15, 2),
              friction_frame=25, friction_x=Fraction(-51, 8), invulnerable_last=23, sounds_state=750),
    705: dict(move_id='CloneZero2000Special705', display='緊急回避 前（防御取消）', action=705,
              command='DodgeGuardForward', guard=True, total_ticks=35,
              step_first=5, step_count=21, step_x=Fraction(6),
              friction_frame=26, friction_x=Fraction(51, 10), invulnerable_last=34, sounds_state=700),
    755: dict(move_id='CloneZero2000Special755', display='緊急回避 後（防御取消）', action=755,
              command='DodgeGuardBack', guard=True, total_ticks=34,
              step_first=5, step_count=22, step_x=Fraction(-9),
              friction_frame=27, friction_x=Fraction(-153, 20), invulnerable_last=33, sounds_state=750),
}


def lower_fields(section):
    result = {}
    for field in section['fields']:
        result[field['key'].lower()] = field['value']
    return result


def verified_hitdef(state, action, time_zero):
    """Read the actual HitDef controller's ID, !var(9) and execution trigger.

    Never infer the source HitDef ID from the state number, and never silently drop
    extra source triggers on implemented moves.
    """
    controllers = [c for c in state['controllers']
                   if lower_fields(c).get('type', '').lower() == 'hitdef']
    if len(controllers) != 1:
        raise SystemExit(f"expected exactly one HitDef controller, found {len(controllers)}")
    ctrl = controllers[0]
    id_fields = [f for f in ctrl['fields'] if f['key'].lower() == 'id']
    if len(id_fields) != 1 or not re.fullmatch(r'\s*\d+\s*', id_fields[0]['value']):
        raise SystemExit(f"missing/ambiguous integer HitDef ID in {ctrl['section']}")
    source_id = int(id_fields[0]['value'])
    triggers = [(f['key'], f['value'].strip(), f.get('line', ctrl['line']))
                for f in ctrl['fields'] if f['key'].lower().startswith('trigger')]
    compacts = [re.sub(r'\s+', '', value).lower() for _, value, _ in triggers]
    requires_var9 = '!var(9)' in compacts
    if time_zero:
        tick = 0
        exec_key = 'time=0'
    else:
        elem_values = [int(m.group(1)) for _, value, _ in triggers
                       if (m := re.fullmatch(r'animelem\s*=\s*(-?\d+)', value, re.I))]
        if not elem_values:
            raise SystemExit(f"expected AnimElem HitDef trigger in {ctrl['section']}")
        elem = elem_values[-1]
        elem_count = len(action['frames'])
        if elem < 1 or elem > elem_count:
            raise SystemExit(
                f"AnimElem {elem} out of valid 1..{elem_count} range in {ctrl['section']}")
        tick = elem_starts(action)[elem - 1]
        exec_key = f'animelem={elem}'
    # MUGEN trigger semantics: same group = AND, distinct triggerN groups = OR,
    # triggerall ANDs into every group. Pure conjunction !var(9) AND exec_key holds
    # iff every resulting DNF term consists of exactly those two atoms.
    all_terms = []
    groups = {}
    for (key, _, _), value in zip(triggers, compacts):
        mk = re.fullmatch(r'trigger(?:all|(\d+))', key.strip(), re.I)
        if mk is None:
            raise SystemExit(f"unsupported trigger key {key!r} in {ctrl['section']}")
        if key.strip().lower() == 'triggerall':
            all_terms.append(value)
        else:
            groups.setdefault(int(mk.group(1)), []).append(value)
    terms = [set(all_terms) | set(g) for g in groups.values()]
    expected = {'!var(9)', exec_key}
    if not groups or any(term != expected for term in terms):
        raise SystemExit(
            f"unsupported or unproven HitDef triggers in {ctrl['section']} line {ctrl['line']}: "
            f"{[v for _, v, _ in triggers]}")
    return {
        'id': source_id, 'requiresVar9Clear': requires_var9, 'tick': tick,
        'line': ctrl['line'], 'idLine': id_fields[0].get('line', ctrl['line']),
        'triggerLines': [line for _, _, line in triggers],
    }


def all_source_hitdef_ids(parsed):
    ids = set()
    for file in parsed:
        for section in file['sections']:
            d = lower_fields(section)
            if d.get('type', '').lower() != 'hitdef':
                continue
            values = [f['value'] for f in section['fields'] if f['key'].lower() == 'id']
            if values and re.fullmatch(r'\s*\d+\s*', values[-1]):
                ids.add(int(values[-1]))
    return ids


def source_states_by_action(parsed):
    st = states(parsed)
    return st


def move_sounds(state, action, action_frames):
    """Deterministic PlaySnd only (single trigger, no triggerall/Random). Mirrors build_profiles."""
    sounds = []
    for controller in state['controllers']:
        values = fields(controller)
        triggers = [f['value'].lower() for f in controller['fields'] if f['key'].startswith('trigger')]
        if values.get('type', '').lower() != 'playsnd' or len(triggers) != 1:
            continue
        sample = None
        import re
        m = re.fullmatch(r'[sS](\d+)\s*,\s*(\d+)', values.get('value', ''))
        if not m:
            continue
        trigger = re.fullmatch(r'animelem\s*=\s*(\d+)', triggers[0])
        at_time = re.fullmatch(r'time\s*=\s*(\d+)', triggers[0])
        if trigger:
            frame = int(trigger[1]) - 1
            if frame >= len(action_frames):
                continue
            tick = sum(max(0, f['time']) for f in action_frames[:frame])
        elif at_time:
            tick = int(at_time[1])
        else:
            continue
        path = ROOT / 'data/characters' / VISUAL_ID / f'audio/{m[1]}-{m[2]}.wav'
        if path.exists():
            sounds.append({'tick': tick, 'sound': f'res://data/characters/{VISUAL_ID}/audio/{path.name}',
                           'original': f'{m[1]},{m[2]}'})
    return sounds


def build():
    parsed = json.loads(PARSED.read_text(encoding='utf-8'))
    st = states(parsed)
    raw_air = next(RAW_AIR.rglob('*.air'))
    actions_list, _ = parse_air(raw_air.read_text(encoding='latin1'))
    actions = {a['action']: a for a in actions_list}

    binding_path = ROOT / 'data/characters' / VISUAL_ID / 'binding.json'
    presentation_path = ROOT / 'data/presentation' / f'{FIGHTER_ID}.json'
    binding = json.loads(binding_path.read_text(encoding='utf-8'))
    presentation = json.loads(presentation_path.read_text(encoding='utf-8'))

    # 1) Crouch: source AIR Action 11 is the authoritative crouch animation.
    #    It references group 0 sprites (source has no dedicated crouch sheet);
    #    replacing the magenta silhouette placeholder keeps the original frames.
    binding['clips']['crouch'] = {'action': 11, 'loop': True}
    # Guard art bindings traced to Zero2k0_common.cns:
    #   state 130 (guard-ready stance) anim 130 -> clip "guard"
    #   states 150/151 (standing guard shake/slide) anim 150 -> clip "block_hit"
    #   states 152/153 (crouching guard shake/slide) anim 151 -> clip "guard_crouch"
    binding['clips']['guard'] = {'action': 130, 'loop': True}
    binding['clips']['block_hit'] = {'action': 150, 'loop': False}
    binding['clips']['guard_crouch'] = {'action': 151, 'loop': False}
    presentation['states']['Blockstun'] = 'block_hit'

    commands = []
    for cid, spec in COMMANDS.items():
        cmd = {'commandId': cid, 'directions': spec['directions'], 'buttons': spec['buttons'],
               'maxSequenceFrames': spec.get('maxSequenceFrames', 20),
               'buttonToleranceFrames': spec.get('buttonToleranceFrames', 3),
               'priority': spec['priority'],
               'bufferLifetimeFrames': spec.get('bufferLifetimeFrames', 8),
               'chargeHoldFrames': 0, 'chargeReleaseToleranceFrames': 3}
        if spec.get('matchHeldDirection'):
            cmd['matchHeldDirection'] = True
        if spec.get('exactButtons'):
            cmd['exactButtons'] = True
        if spec.get('matchHeldChord'):
            cmd['matchHeldChord'] = True
        if 'chordWindowFrames' in spec:
            cmd['chordWindowFrames'] = spec['chordWindowFrames']
        if 'bufferPolicy' in spec:
            cmd['bufferPolicy'] = spec['bufferPolicy']
        commands.append(cmd)

    moves = []
    move_sounds_map = {}
    move_clips = {}
    presentation_moves = {}

    for state_no, spec in MOVES.items():
        state = st[state_no]
        header = state['header']
        anim_text = header['anim']
        action_no = int(anim_text)
        action = actions[action_no]
        ticks = frame_ticks(action)
        total = len(ticks)
        first_active_tick, segments = attack_segments(action)
        active_ticks = [i for i, (c, _) in enumerate(frame_boxes(action)) if c]
        startup = first_active_tick
        active = active_ticks[-1] - first_active_tick + 1
        recovery = total - startup - active
        assert startup >= 1 and active >= 1 and recovery >= 1, (state_no, startup, active, recovery)

        move_id = f'{FIGHTER_ID}Normal{state_no}'
        cmd_id = spec['cmd']
        move = {
            'moveId': move_id,
            'displayName': f"{cmd_id}",
            'commandId': cmd_id,
            'actionBufferFrames': 11,
            'allowedFrom': spec['stance'],
            'startupFrames': startup,
            'activeFrames': active,
            'recoveryFrames': recovery,
        }
        if spec.get('near'):
            move['maximumStartBodyDistance'] = frac(strict_below(spec['near']))
        if spec['stance'] == 'Crouching':
            move['returnsToCrouch'] = True
        if not spec.get('air'):
            move['faceOpponentOnStart'] = True
        if spec.get('threat'):
            move['guardThreatFrames'] = spec['threat']
        move['hurtboxTimeline'] = hurtbox_timeline(action)

        hd = verified_hitdef(state, action, time_zero=True)
        if hd['tick'] != 0:
            raise SystemExit(f"normal {state_no} HitDef expected Time=0 tick 0, got {hd['tick']}")
        attacks = []
        for seg in segments:
            # Segment geometry: Clsn1 boxes are already in foot-origin world coords.
            boxes = seg['boxes']
            # Use the first box; all Clone Zero normal segments contain exactly one box.
            assert len(boxes) == 1, (state_no, boxes)
            box = boxes[0]
            offset_x = (box['minX']['numerator'] / box['minX']['denominator'] +
                        box['maxX']['numerator'] / box['maxX']['denominator']) / 2
            offset_y = (box['minY']['numerator'] / box['minY']['denominator'] +
                        box['maxY']['numerator'] / box['maxY']['denominator']) / 2
            half_w = (box['maxX']['numerator'] / box['maxX']['denominator'] -
                      box['minX']['numerator'] / box['minX']['denominator']) / 2
            half_h = (box['maxY']['numerator'] / box['maxY']['denominator'] -
                      box['minY']['numerator'] / box['minY']['denominator']) / 2
            attack = {
                'firstActiveFrame': seg['first'],
                'lastActiveFrame': seg['last'],
                'sourceHitDefId': hd['id'],
                'requiresVar9Clear': hd['requiresVar9Clear'],
                'offsetForward': frac(Fraction(str(offset_x))),
                'offsetUp': frac(Fraction(str(offset_y))),
                'halfWidth': frac(Fraction(str(half_w))),
                'halfHeight': frac(Fraction(str(half_h))),
                'height': spec['height'],
                'damage': 0,
                'dynamicDamage': {'normalBase': spec['base'], 'counterBase': spec['counter'],
                                  'useContactDivisor': False, 'useVariance': False},
                # Source HitDef trigger is Time = 0; State -2 still sees the previous state on
                # the entry tick, so var(5) is latched from that previous state.
                'retainedHitDef': {'identity': f'normal{state_no}', 'ticks': [hd['tick']],
                                   'counterUsesPreviousState': True},
                'hitstunFrames': spec['hitstun'],
                'blockstunFrames': spec['blockstun'],
                'hitstopFrames': max(max(spec['hitstop_hit']), max(spec['hitstop_block'])),
                'hitstopByOutcome': {
                    'hit': {'attackerFrames': spec['hitstop_hit'][0], 'defenderFrames': spec['hitstop_hit'][1]},
                    'block': {'attackerFrames': spec['hitstop_block'][0], 'defenderFrames': spec['hitstop_block'][1]},
                },
                'groundKnockback': frac(spec['knockback']),
                'groundKnockbackFriction': frac(Fraction(17, 20)),
                'blockKnockback': frac(spec['block']),
                'launchVelocityX': frac(Fraction(0)),
                'launchVelocityY': frac(Fraction(0)),
                'knockdownFrames': 0,
                'wakeupFrames': 0,
                'contactOnEdge': True,
                'getPowerHit': spec['get'],
                'getPowerGuard': spec['get'],
                'givePowerHit': spec['give'],
                'givePowerGuard': spec['give'],
            }
            if spec.get('launch'):
                attack['launchVelocityX'] = frac(spec['launch'])
                attack['launchVelocityY'] = frac(spec['launch_y'])
                attack['launchGravity'] = frac(spec['launch_gravity'])
                attack['knockdownFrames'] = spec['knockdown']
                attack['wakeupFrames'] = spec['wakeup']
                attack['forceKnockdown'] = True
            if spec.get('air_combo'):
                attack['launchReaction'] = {
                    'impactFrames': 4,
                    'bounceHorizontalRetention': frac(Fraction(0)),
                    'bounceVerticalVelocity': frac(Fraction(9, 2)),
                    'bounceGravity': frac(Fraction(2, 5)),
                    'lieDownFrames': 30,
                    'wakeupFrames': 27,
                    'riseFrames': 15,
                    'lieImpactFrames': 3,
                    'transitionGravitySteps': 2,
                    'startInFall': False,
                    'airCombo': True,
                }
            elif spec.get('air_launch'):
                attack['launchVelocityX'] = frac(spec['air_launch'])
                attack['launchVelocityY'] = frac(spec['air_launch_y'])
                attack['launchGravity'] = frac(spec['air_gravity'])
                attack['launchOnAirborneOnly'] = True
                attack['knockdownFrames'] = 31
                attack['wakeupFrames'] = 27
            attacks.append(attack)
        move['attacks'] = attacks
        move['cancels'] = []
        move['throws'] = []
        move['projectiles'] = []

        # CMD-derived normal cancel routes (Zero2k0.cmd State -1).
        if state_no in (200, 205):
            # Near variants are listed before far variants so the shared resolver picks
            # the same command variant the CMD's P2BodyDist X branch would pick.
            for target in (205, 200, 225, 220):
                target_id = f'{FIGHTER_ID}Normal{target}'
                same = target == state_no
                # TriggerAll x/a && !holddown; Trigger2/3 !MoveContact && AnimElem=5,>=0.
                move['cancels'].append({
                    'targetMoveId': target_id, 'windowFirstFrame': 7, 'windowLastFrame': total - 1,
                    'phases': 'Recovery', 'allowWhiff': False, 'requiresWhiff': True,
                    'requiresHitConfirm': False, 'requiresBlockConfirm': False, 'allowSameMove': same})
                # MoveContact=[5,8] on 200/205 routes.
                move['cancels'].append({
                    'targetMoveId': target_id, 'windowFirstFrame': 8, 'windowLastFrame': total - 1,
                    'phases': 'Active,Recovery', 'allowWhiff': False, 'requiresHitConfirm': True,
                    'requiresBlockConfirm': True, 'minimumContactAge': 5, 'maximumContactAge': 8,
                    'allowSameMove': same})
            for target in (400, 420):
                target_id = f'{FIGHTER_ID}Normal{target}'
                # 2A/2B routes Trigger2/3: StateNo=200/205 && MoveContact=[5,8].
                move['cancels'].append({
                    'targetMoveId': target_id, 'windowFirstFrame': 8, 'windowLastFrame': total - 1,
                    'phases': 'Active,Recovery', 'allowWhiff': False, 'requiresHitConfirm': True,
                    'requiresBlockConfirm': True, 'minimumContactAge': 5, 'maximumContactAge': 8})
        if state_no in (400, 420):
            # 2A/2B routes Trigger4/5: StateNo=400/420 && !MoveContact &&
            # AnimElem=7,>=0 && AnimElem=15,<0.
            lo, hi = elem_window(action, 7, 15)
            for target in (400, 420):
                target_id = f'{FIGHTER_ID}Normal{target}'
                move['cancels'].append({
                    'targetMoveId': target_id, 'windowFirstFrame': lo, 'windowLastFrame': hi,
                    'phases': 'Recovery', 'allowWhiff': False, 'requiresWhiff': True,
                    'requiresHitConfirm': False, 'requiresBlockConfirm': False,
                    'allowSameMove': target == state_no})

        # CMD State -1 幻魔刻翔（キャンセル）: MoveContact=[1,3] or [1,5] -> 265.
        if state_no in (200, 205, 210, 215, 220, 225, 230, 235, 400, 410, 420, 430):
            max_age = 3 if state_no in (200, 205, 220, 225) else 5
            move['cancels'].append({
                'targetMoveId': 'CloneZero2000Special265', 'windowFirstFrame': 0,
                'windowLastFrame': total - 1, 'phases': 'Active,Recovery',
                'allowWhiff': False, 'requiresHitConfirm': True, 'requiresBlockConfirm': True,
                'minimumContactAge': 1, 'maximumContactAge': max_age, 'allowSameMove': False})
            # CMD State -1 幻魔刻翔 whiff-cancel -> 260.
            first_elem, until_elem = WHIFF260[state_no]
            lo, hi = elem_window(action, first_elem, until_elem)
            move['cancels'].append({
                'targetMoveId': 'CloneZero2000Special260', 'windowFirstFrame': lo,
                'windowLastFrame': hi, 'phases': 'Startup,Active,Recovery',
                'allowWhiff': False, 'requiresWhiff': True, 'requiresHitConfirm': False,
                'requiresBlockConfirm': False, 'allowSameMove': False})

        if spec.get('guard_cancel'):
            move['guardCancel'] = {
                'commandId': cmd_id, 'powerCost': 1000, 'allowDuringBlockShake': True,
            }
            move['superPause'] = {'time': 10, 'movetime': 10}
            # Source NotHitBy AnimElem = 8, < 0: elem 8 starts at tick 14 of anim 255
            # (curtime = tm = MoveElapsedFrames + 1 while unfrozen -> ticks 0..12 inclusive).
            move['invulnerabilityWindows'] = [
                {'firstFrame': 0, 'lastFrame': 12, 'immunity': 'All'},
            ]

        moves.append(move)

        clip = f'move_{state_no}'
        if clip not in binding['clips']:
            binding['clips'][clip] = {'action': action_no, 'clock': 'move', 'loop': False,
                                      'frameSchedule': frame_ticks(action)}
        binding['moves'][move_id] = {phase: clip for phase in ('Startup', 'Active', 'Recovery')}
        presentation_moves[move_id] = {'startup': clip, 'active': clip, 'recovery': clip}
        sounds = move_sounds(state, action, action['frames'])
        if sounds:
            move_sounds_map[move_id] = sounds

    # ---- State 260/265 幻魔刻翔 (CMD 6A shared command; 265 is cancelOnly) ----
    special_totals = {}
    special_actions = {}
    for state_no, spec in SPECIALS.items():
        state = st[state_no]
        action_no = int(state['header']['anim'])
        action = actions[action_no]
        ticks = frame_ticks(action)
        total = len(ticks)
        first_active_tick, segments = attack_segments(action)
        active_ticks = [i for i, (c, _) in enumerate(frame_boxes(action)) if c]
        startup = first_active_tick
        active = active_ticks[-1] - first_active_tick + 1
        recovery = total - startup - active
        assert startup >= 1 and active >= 1 and recovery >= 1, (state_no, startup, active, recovery)
        move_id = spec['move_id']
        move = {
            'moveId': move_id, 'displayName': spec['display'], 'commandId': spec['command'],
            'actionBufferFrames': 11, 'allowedFrom': 'Standing,Crouching',
            'startupFrames': startup, 'activeFrames': active, 'recoveryFrames': recovery,
            'faceOpponentOnStart': True,
            'hurtboxTimeline': hurtbox_timeline(action),
            'cancels': [], 'throws': [], 'projectiles': [],
        }
        if spec['cancel_only']:
            move['cancelOnly'] = True
        hd = verified_hitdef(state, action, time_zero=False)
        if hd['tick'] != startup:
            raise SystemExit(f"special {state_no} HitDef tick {hd['tick']} != startup {startup}")
        attacks = []
        for seg in segments:
            boxes = seg['boxes']
            assert len(boxes) == 1, (state_no, boxes)
            box = boxes[0]
            offset_x = (box['minX']['numerator'] / box['minX']['denominator'] +
                        box['maxX']['numerator'] / box['maxX']['denominator']) / 2
            offset_y = (box['minY']['numerator'] / box['minY']['denominator'] +
                        box['maxY']['numerator'] / box['maxY']['denominator']) / 2
            half_w = (box['maxX']['numerator'] / box['maxX']['denominator'] -
                      box['minX']['numerator'] / box['minX']['denominator']) / 2
            half_h = (box['maxY']['numerator'] / box['maxY']['denominator'] -
                      box['minY']['numerator'] / box['minY']['denominator']) / 2
            attack = {
                'firstActiveFrame': seg['first'],
                'lastActiveFrame': seg['last'],
                'sourceHitDefId': hd['id'],
                'requiresVar9Clear': hd['requiresVar9Clear'],
                'offsetForward': frac(Fraction(str(offset_x))),
                'offsetUp': frac(Fraction(str(offset_y))),
                'halfWidth': frac(Fraction(str(half_w))),
                'halfHeight': frac(Fraction(str(half_h))),
                'height': spec['height'],
                'damage': 0,
                'dynamicDamage': {'normalBase': spec['base'], 'counterBase': spec['counter'],
                                  'useContactDivisor': False, 'useVariance': False},
                # Source HitDef trigger1 = !var(9) is enforced by the var9Rule + requiresVar9Clear gate.
                'retainedHitDef': {'identity': f'special{state_no}', 'ticks': [hd['tick']]},
                'hitstunFrames': spec['hitstun'],
                'blockstunFrames': spec['blockstun'],
                'hitstopFrames': max(max(spec['hitstop_hit']), max(spec['hitstop_block'])),
                'hitstopByOutcome': {
                    'hit': {'attackerFrames': spec['hitstop_hit'][0], 'defenderFrames': spec['hitstop_hit'][1]},
                    'block': {'attackerFrames': spec['hitstop_block'][0], 'defenderFrames': spec['hitstop_block'][1]},
                },
                'groundKnockback': frac(spec['ground']),
                'groundKnockbackFriction': frac(spec['friction']),
                'launchVelocityX': frac(Fraction(0)),
                'launchVelocityY': frac(Fraction(0)),
                'knockdownFrames': 0,
                'wakeupFrames': 0,
                'contactOnEdge': True,
                'getPowerHit': spec['get'],
                'getPowerGuard': spec['get'],
                'givePowerHit': spec['give'],
                'givePowerGuard': spec['give'],
            }
            if spec['guard_defaults_to_ground']:
                # Source omitted guard.velocity: leave blockKnockback absent, not explicit zero.
                attack['guardVelocityDefaultsToGround'] = True
            else:
                attack['blockKnockback'] = frac(spec['block'])
            if spec.get('ground_slam'):
                slam = spec['ground_slam']
                attack['launchVelocityX'] = frac(spec['launch_x'])
                attack['airLaunchVelocityX'] = frac(spec['air_launch_x'])
                attack['launchVelocityY'] = frac(spec['launch_y'])
                attack['launchGravity'] = frac(spec['launch_gravity'])
                attack['knockdownFrames'] = spec['knockdown']
                attack['wakeupFrames'] = spec['wakeup']
                attack['forceKnockdown'] = spec['force_knockdown']
                attack['launchReaction'] = {
                    'impactFrames': 4,
                    'bounceHorizontalRetention': frac(Fraction(0)),
                    'bounceVerticalVelocity': frac(Fraction(9, 2)),
                    'bounceGravity': frac(Fraction(2, 5)),
                    'lieDownFrames': 30,
                    'wakeupFrames': 27,
                    'riseFrames': 15,
                    'lieImpactFrames': 3,

                    'transitionGravitySteps': 2,
                    'startInFall': False,
                    'groundSlamBounceStartDepth': frac(slam['bounce_start']),
                    'groundSlamBounceEndDepth': frac(slam['bounce_end']),
                    'groundSlamImpactHorizontalRetention': frac(slam['impact_retention']),
                    'groundSlamLyingHorizontalRetention': frac(slam['lying_retention']),
                }
            attacks.append(attack)
        move['attacks'] = attacks
        starts = elem_starts(action)
        move['positionSteps'] = [
            {'frame': starts[5], 'x': frac(Fraction(8))},
            {'frame': starts[6], 'x': frac(Fraction(8))},
        ]
        special_totals[state_no] = total
        special_actions[state_no] = action
        moves.append(move)

        clip = f'move_{state_no}'
        if clip not in binding['clips']:
            binding['clips'][clip] = {'action': action_no, 'clock': 'move', 'loop': False,
                                      'frameSchedule': frame_ticks(action)}
        binding['moves'][move_id] = {phase: clip for phase in ('Startup', 'Active', 'Recovery')}
        presentation_moves[move_id] = {'startup': clip, 'active': clip, 'recovery': clip}
        sounds = move_sounds(state, action, action['frames'])
        if sounds:
            move_sounds_map[move_id] = sounds

    # CMD State -1: 265 self reentry MoveContact=[1,5], and 265 whiff AnimElem 8..9 -> 260.
    move_265 = next(m for m in moves if m['moveId'] == SPECIALS[265]['move_id'])
    move_265['cancels'].append({
        'targetMoveId': SPECIALS[265]['move_id'], 'windowFirstFrame': 0,
        'windowLastFrame': special_totals[265] - 1, 'phases': 'Active,Recovery',
        'allowWhiff': False, 'requiresHitConfirm': True, 'requiresBlockConfirm': True,
        'minimumContactAge': 1, 'maximumContactAge': 5, 'allowSameMove': True})
    lo, hi = elem_window(special_actions[265], 8, 9)
    move_265['cancels'].append({
        'targetMoveId': SPECIALS[260]['move_id'], 'windowFirstFrame': lo, 'windowLastFrame': hi,
        'phases': 'Startup,Active,Recovery', 'allowWhiff': False, 'requiresWhiff': True,
        'requiresHitConfirm': False, 'requiresBlockConfirm': False, 'allowSameMove': False})

    # ---- State 700/705/750/755 緊急回避 (CMD a+b = LP+LK; 705/755 guard-cancel variants) ----
    for state_no, spec in DODGES.items():
        action_no = spec['action']
        action = actions[action_no]
        ticks = frame_ticks(action)
        total = len(ticks)
        if total != spec['total_ticks']:
            raise SystemExit(f'dodge {state_no}: action ticks {total} != {spec["total_ticks"]}')
        starts = elem_starts(action)
        startup = starts[1] - starts[0]
        recovery = starts[-1] - starts[-2]
        active = total - startup - recovery
        if startup < 1 or active < 1 or recovery < 1:
            raise SystemExit(f'dodge {state_no}: invalid phase split {startup}/{active}/{recovery}')
        move_id = spec['move_id']
        if spec['step_first'] + spec['step_count'] != spec['friction_frame']:
            raise SystemExit(f'dodge {state_no}: position step range mismatch')
        steps = [{'frame': frame, 'x': frac(spec['step_x'])}
                 for frame in range(spec['step_first'], spec['step_first'] + spec['step_count'])]
        steps.append({'frame': spec['friction_frame'], 'x': frac(spec['friction_x'])})
        immunity = 'All' if spec['guard'] else 'Strike,Projectile'
        move = {
            'moveId': move_id, 'displayName': spec['display'], 'commandId': spec['command'],
            'controlReturnsAt': total - 1,
            'controlReturnsOnFinalFrame': True,
            'actionBufferFrames': 11, 'allowedFrom': 'Standing',
            'startupFrames': startup, 'activeFrames': active, 'recoveryFrames': recovery,
            'hurtboxTimeline': hurtbox_timeline(action),
            'positionSteps': steps,
            'playerPushOffFromFrame': 0,
            'invulnerabilityWindows': [
                {'firstFrame': 0, 'lastFrame': total - 1 if spec['guard'] else spec['invulnerable_last'],
                 'immunity': immunity},
            ],
            'attacks': [], 'cancels': [], 'throws': [], 'projectiles': [],
        }
        if spec['guard']:
            move['guardCancel'] = {'commandId': spec['command'], 'powerCost': 1000,
                                   'allowDuringBlockShake': True, 'forbidHeldDown': True}
            move['superPause'] = {'time': 10, 'movetime': 10}
        moves.append(move)
        clip = f'move_{state_no}'
        if clip not in binding['clips']:
            binding['clips'][clip] = {'action': action_no, 'clock': 'move', 'loop': False,
                                      'frameSchedule': ticks}
        binding['moves'][move_id] = {phase: clip for phase in ('Startup', 'Active', 'Recovery')}
        presentation_moves[move_id] = {'startup': clip, 'active': clip, 'recovery': clip}
        sounds = move_sounds(st[spec['sounds_state']], action, action['frames'])
        if sounds:
            move_sounds_map[move_id] = sounds

    # ---- Throw 800 -> attacker state 810 / target state 820 -> 822 (Zero2k0.cns:2409-2950) ----
    # Source state 800 lasts 1 tick and converts to 215/235 on whiff.  NewKOF keeps a
    # 3-tick (1/1/1) attempt; the attacker hold animation 810 is driven by ThrowVisual.
    throw_specs = [('C', 'HeavyPunch', 215), ('D', 'HeavyKick', 235)]
    binding['clips'].setdefault('move_800', {'action': 800, 'clock': 'move', 'loop': False, 'frameSchedule': [0]})
    binding['clips'].setdefault('state810', {'action': 810, 'clock': 'move', 'loop': False})
    binding['clips'].setdefault('state820', {'action': 820, 'clock': 'move', 'loop': False})
    binding['clips'].setdefault('state822', {'action': 822, 'clock': 'move', 'loop': False})
    # Source 260 ground slam common-state animation phases (Zero2k0_common.cns 5000/5030/5050/
    # 5100/5101/5110/5120; AIR actions below).
    for clip_name, action_no in (
            ('launch_Shake', 5030), ('launch_Lift', 5030), ('launch_Rise', 5035), ('launch_Fall', 5050),
            ('launch_Impact', 5100), ('launch_Bounce', 5160), ('launch_LyingImpact', 5170),
            ('launch_Lying', 5110), ('launch_Wakeup', 5120)):
        binding['clips'].setdefault(clip_name, {'action': action_no, 'clock': 'phase', 'loop': False})

    # Source state 810 TargetBind elements 1..12 cover ticks 0..46 (AIR 810 timing).
    # From tick 47 state 820 AnimElem=9 applies VelSet -10,20 (Turn) for 6 ticks until it
    # lands and enters 822 at tick 53; the bind table carries that travel, then releases
    # at (offset -58, ground) with world velocity -4 (behind the thrower) as in state 822.
    binds = [
        (0, 4, 50, 0),
        (5, 29, 52, 120),
        (30, 33, 50, 115),
        (34, 37, 45, 125),
        (38, 40, 45, 128),
        (41, 43, 8, 145),
        (44, 46, -8, 100),
        (47, 47, -18, 80),
        (48, 48, -28, 60),
        (49, 49, -38, 40),
        (50, 50, -48, 20),
        (51, 52, -58, 0),
    ]
    throw_timeline = {
        'captureTicks': 53,
        'techWindowTicks': 0,
        'targetCaptureClip': 'state820',
        'targetReleaseClip': 'state822',
        'attackerHoldClip': 'state810',
        'binds': [{'firstTick': a, 'lastTick': b, 'offsetX': frac(Fraction(x)), 'offsetY': frac(Fraction(y))}
                  for a, b, x, y in binds],
        'damageEvents': [{'tick': 49, 'damage': {'normalBase': 27, 'counterBase': 27,
                                                 'useContactDivisor': False, 'useVariance': False}}],
        'release': {'velocityX': frac(Fraction(4)), 'velocityY': frac(Fraction(6)),
                    'gravity': frac(Fraction(2, 5)), 'knockdownFrames': 50, 'wakeupFrames': 27},
    }
    for suffix, button, whiff_target in throw_specs:
        cmd_id = f'Throw800{suffix}'
        move_id = f'{FIGHTER_ID}Throw800{suffix}'
        commands.append({
            'commandId': cmd_id, 'directions': ['Back', 'Forward'], 'buttons': [button],
            'maxSequenceFrames': 1, 'buttonToleranceFrames': 0, 'priority': 6,
            'bufferLifetimeFrames': 0, 'chargeHoldFrames': 0, 'chargeReleaseToleranceFrames': 0,
            'groundReservationTarget': {'maximumBodyDistance': frac(Fraction(24)),
                                        'requiresGroundedNonHitstun': True},
            'reserveGroundInput': True})
        moves.append({
            'moveId': move_id, 'displayName': f'投技（{suffix}）', 'commandId': cmd_id,
            # Lock lifetime requires the thrower to stay in the same move instance:
            # total = captureTicks + 1 = 54 ticks (startup 1, active 1, recovery 52).
            'allowedFrom': 'Standing,Crouching', 'startupFrames': 1, 'activeFrames': 1, 'recoveryFrames': 52,
            'faceOpponentOnStart': True,
            'attacks': [],
            'cancels': [],
            'throws': [{
                'throwId': f'{FIGHTER_ID}Throw800{suffix}Grab', 'range': frac(Fraction(55)),
                'firstActiveFrame': 0, 'lastActiveFrame': 0,
                'damage': 0, 'knockdownFrames': 12, 'wakeupFrames': 8,
                'pushDistance': frac(Fraction(0)), 'hitstopFrames': 0,
                'targetStates': 'Standing,Attacking', 'techable': False,
                'timeline': throw_timeline,
            }],
            'projectiles': [],
        })
        binding['moves'][move_id] = {p: 'move_800' for p in ('Startup', 'Active', 'Recovery')}
        presentation_moves[move_id] = {'startup': 'move_800', 'active': 'move_800', 'recovery': 'move_800'}
        # The 810 hold animation is played by ThrowVisual while the lock is active; its
        # sounds belong to the throw move itself (first hold elements only).
        state810 = st[810]
        sounds = move_sounds(state810, actions[810], actions[810]['frames'])
        if sounds:
            move_sounds_map[move_id] = sounds

    # Source p2stateno 231 / 232 / 5120 sprite timelines (clock='phase' -> FighterVisual tick).
    binding['clips'].setdefault('air_combo_231', {'action': 231, 'clock': 'phase', 'loop': False})
    binding['clips'].setdefault('air_combo_232', {'action': 232, 'clock': 'phase', 'loop': True})
    binding['clips'].setdefault('air_combo_5120', {'action': 5120, 'clock': 'phase', 'loop': True})

    # Keep presentation animations in sync with binding clips (audit contract).
    existing = {a['name'] for a in presentation['animations']}
    for name in binding['clips']:
        if name not in existing:
            presentation['animations'].append({
                'name': name, 'loop': bool(binding['clips'][name].get('loop', False)),
                'framesPerStep': 1,
                'frames': [{'width': 40, 'height': 110, 'offsetX': 0, 'offsetY': 0,
                            'rotation': 0, 'color': '#ff00ff'}]})
    presentation['moves'] = presentation_moves

    binding['moveSounds'] = {**binding.get('moveSounds', {}), **move_sounds_map}

    # Distance variants must be ordered by ascending body-distance threshold: near first.
    command_order = {c['commandId']: i for i, c in enumerate(commands)}
    moves.sort(key=lambda m: (command_order[m['commandId']],
                              0 if 'maximumStartBodyDistance' in m else 1))

    # ---- Fighter document ----
    ground_hurtboxes = {}
    for pose, action_id in [('standing', 0), ('crouching', 11)]:
        boxes = boxes_by_frame(actions[action_id])[0][2]
        if not boxes:
            raise SystemExit(f'missing {pose} source Clsn2')
        ground_hurtboxes[pose] = [json_box(b) for b in boxes]

    # Only HitDef IDs actually present on type=HitDef controllers are converted.
    # NumTarget(2030) has no ID=2030 HitDef controller in the package, and 2410..2427 are
    # Projectile IDs in State 2100 (not HitDef IDs); both stay blocked rather than faked.
    latch_ids = [250, 255, 260, 430, 640, 1005, 1106, 1206, 1305]
    excluded_ids = (
        [900, 950]
        + list(range(1000, 1005))
        + list(range(1100, 1106))
        + list(range(1200, 1206))
        + list(range(1300, 1305))
        + list(range(2000, 2030))
    )
    proven_ids = all_source_hitdef_ids(parsed)
    missing_proof = [i for i in latch_ids + excluded_ids if i not in proven_ids]
    if missing_proof:
        raise SystemExit(f'var9Rule contains IDs without a source HitDef controller: {missing_proof}')
    var9_rule = {
        # Zero2k0_-2.cns L247-L285 1v1 subset: set on MoveHit=1 with P2MoveType=H and
        # P2StateType=A or a source-proven HitDef ID; reset on MoveType!=H / StateType=L / 5120.
        'latchHitDefIds': latch_ids,
        'excludedHitDefIds': excluded_ids,
        'resetOnTargetCanAct': True,
        'resetOnTargetLying': True,
        'resetOnTargetWakeupState': True,
    }

    fighter = {
        'schemaVersion': 2,
        'fighterId': FIGHTER_ID,
        'displayName': '克隆零',
        'useCommandPriority': True,
        'legacyAutoTurn': True,
        'allowWallPushOvershoot': True,
        'continueGroundGuardWhileHeld': True,
        'forwardGuardDistance': frac(Fraction(150)),
        'movement': {
            'walkForwardSpeed': frac(Fraction(789, 256)),
            'walkBackwardSpeed': frac(Fraction(789, 256)),
            'preJumpFrames': frac(Fraction(5)),
            'shortHopInitialVelocity': frac(Fraction(33, 5)),
            'highJumpInitialVelocity': frac(Fraction(44, 5)),
            'jumpGravity': frac(Fraction(11, 20)),
            'horizontalJumpSpeed': frac(Fraction(53, 20)),
            'velocityBeforeGravity': True,
            'shortHopCanGuard': False,
            'groundReaction': {
                'velocityRetention': frac(Fraction(17, 20)),
                'lastHitStepScale': frac(Fraction(3, 5)),
                'crouchGuardVelocityRetention': frac(Fraction(41, 50)),
                'crouchHitVelocityRetention': frac(Fraction(41, 50)),
            },
            'advancedMovement': {
                'runForwardSpeed': frac(Fraction(1621, 256)),
                'runStartupFrames': 3,
                'runStopFrames': 3,
                'runMinimumFrames': 13,
                'doubleTapWindowFrames': 10,
                'backDashHorizontalSpeed': frac(Fraction(46, 5)),
                'backDashVerticalSpeed': frac(Fraction(21, 5)),
                'backDashGravity': frac(Fraction(3, 5)),
                'backDashHorizontalRetention': frac(Fraction(946, 1000)),
                'backDashStartupFrames': 3,
                'backDashLandingFrames': 5,
                'downPrefixWindowFrames': 18,
                'hyperJumpHorizontalMultiplier': frac(Fraction(84, 53)),
            },
        },
        'groundBodyWidths': {'front': frac(Fraction(15)), 'back': frac(Fraction(16))},
        'airBodyWidths': {'front': frac(Fraction(11)), 'back': frac(Fraction(12))},
        'damageRules': {
            # Source normals: Ceil((base+var(5))*fvar(1)*1000/145); fvar(1)=1 outside modes.
            'baseScale': {'numerator': 1000, 'denominator': 145},
            'attackMultiplier': frac(Fraction(1)),
            'defenseMultiplier': frac(Fraction(1)),
            'hitstunDefenseMultiplier': frac(Fraction(1)),
            'varianceMaximum': 0,
            'counterGraceTicks': 10,
            'counterAirAttacks': True,
            'hitDefRounding': 'ceil',
            'throwRounding': 'ceil',
        },
        'var9Rule': var9_rule,
        'groundHurtboxes': ground_hurtboxes,
        'commands': commands,
        'moves': moves,
    }

    # Write files preserving the established layout conventions.
    fighter_path = ROOT / 'data/fighters/r17' / f'{FIGHTER_ID}.json'
    fighter_path.write_text(json.dumps(fighter, ensure_ascii=False, indent=2) + '\n',
                            encoding='utf-8', newline='\n')
    binding_bytes = format_binding(binding)
    binding_path.write_bytes(binding_bytes)
    profile = {k: binding[k] for k in ('schemaVersion', 'visualId', 'scale', 'fallback',
                                       'clips', 'states', 'moves', 'moveSounds') if k in binding}
    (ROOT / 'tools/R17/profiles' / f'{VISUAL_ID}.binding.json').write_text(
        json.dumps(profile, ensure_ascii=False, indent=2) + '\n', encoding='utf-8', newline='\n')
    presentation_path.write_bytes(format_presentation(presentation))
    print(f'wrote {fighter_path.name}: {len(moves)} moves, {len(commands)} commands')
    print(f'wrote binding: {len(binding["clips"])} clips, {len(binding["moves"])} move bindings')
    print(f'wrote presentation: {len(presentation["animations"])} animations, {len(presentation["moves"])} move entries')


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--reflection-probe', action='store_true', help='emit only the isolated 9001 battle fixture')
    mode.add_argument('--check-reflection-probe', action='store_true', help='also verify the committed test fixture')
    args = parser.parse_args()
    if args.reflection_probe or args.check_reflection_probe:
        from state9001.convert import build_probe
        build_probe(args.check_reflection_probe)
    else:
        build()
