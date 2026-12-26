"""Native evidence capture for Clone Zero State 700/705/750/755 emergency dodge.

Runs the pinned R19T instrumented runtime against the authorized raw package and
writes a compact, sanitized JSON bundle (no raw traces, engine binaries or
private assets).  The committed bundle is replayed frame-by-frame both seats
by BattleCore tests.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

import native_compare as compare
import native_probe as probe

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build/clone-zero-dodge-native'
DOC = ROOT / 'docs/clone-zero-import/dodge-native.json'


def case(name, inputs, *, p1_x=-70, p2_x=-10, wide=True, nsw=True, frames=220,
         max_rel=55, power=None, p1_life=None):
    return dict(name=name, inputs=inputs, p1_x=p1_x, p2_x=p2_x, wide=wide, nsw=nsw,
                frames=frames, max_rel=max_rel, power=power, p1_life=p1_life)


P = compare.press
CASES = [
    # ---- original stage 9 baseline cases ----
    case('dodge_fwd', [P(['x', 'a'], 5, 2)], max_rel=55),
    case('dodge_fwd_mirror', [P(['x', 'a'], 5, 2)], p1_x=70, p2_x=10, max_rel=55),
    case('dodge_back', [P(['left'], 5, 20), P(['x', 'a'], 10, 2)], max_rel=55),
    case('dodge_from_run', [P(['right'], 5, 2), P(['right'], 9, 20), P(['x', 'a'], 20, 2)],
         p1_x=-300, p2_x=300, frames=240, max_rel=60),
    case('dodge_crouch_reject', [P(['down'], 5, 20), P(['x', 'a'], 8, 2)], max_rel=30),
    case('dodge_guard_back755', [P(['left'], 10, 20), P(['b'], 5, 2, seat=1),
                                 P(['x', 'a'], 13, 1)], power=2000, max_rel=55),
    case('dodge_guard_fwd705', [P(['left'], 10, 3), P(['b'], 5, 2, seat=1),
                                P(['x', 'a'], 13, 1)], power=2000, max_rel=55),
    case('dodge_guard_back755_mirror', [P(['right'], 10, 20), P(['b'], 5, 2, seat=1),
                                        P(['x', 'a'], 13, 1)], p1_x=70, p2_x=10,
         power=2000, max_rel=55),
    case('dodge_guard_low_power_reject', [P(['left'], 10, 20), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 13, 1)], power=900, max_rel=55),
    case('dodge_fwd_vs_strike', [P(['x', 'a'], 5, 2), P(['b'], 5, 2, seat=1)], max_rel=50),
    case('dodge_fwd_after_window_hit', [P(['x', 'a'], 5, 2), P(['b'], 26, 2, seat=1)], max_rel=50),

    # ---- P2 seat normal dodge (forward / back) ----
    case('dodge_p2_fwd', [P(['x', 'a'], 5, 2, seat=1)], p1_x=-70, p2_x=10, max_rel=45),
    case('dodge_p2_back', [P(['right'], 5, 20, seat=1), P(['x', 'a'], 10, 2, seat=1)],
         p1_x=-70, p2_x=10, max_rel=48),

    # ---- 150 guard-cancel window edges (k13 first, k22 last, k12/k23 reject) ----
    case('dodge_guard_back755_last', [P(['left'], 10, 20), P(['b'], 5, 2, seat=1),
                                      P(['x', 'a'], 22, 1)], power=2000, max_rel=62),
    case('dodge_guard_early_reject_k12', [P(['left'], 10, 20), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 12, 1)], power=2000, max_rel=32),
    case('dodge_guard_late_reject_k23', [P(['left'], 10, 20), P(['b'], 5, 2, seat=1),
                                         P(['x', 'a'], 23, 1)], power=2000, max_rel=35),

    # ---- 152 crouch guard cancel: must release Down (source !holddown), same window ----
    case('dodge_guard_152_holddown_reject', [P(['down', 'left'], 0, 140), P(['b'], 5, 2, seat=1),
                                             P(['x', 'a'], 13, 1)], power=2000, max_rel=30),
    case('dodge_guard_152_release_first', [P(['down', 'left'], 0, 13), P(['left'], 13, 60),
                                           P(['x', 'a'], 13, 1), P(['b'], 5, 2, seat=1)],
         power=2000, max_rel=60),
    case('dodge_guard_152_release_last', [P(['down', 'left'], 0, 22), P(['left'], 22, 60),
                                          P(['x', 'a'], 22, 1), P(['b'], 5, 2, seat=1)],
         power=2000, max_rel=66),
    case('dodge_guard_152_early_reject', [P(['down', 'left'], 0, 12), P(['left'], 12, 60),
                                          P(['x', 'a'], 12, 1), P(['b'], 5, 2, seat=1)],
         power=2000, max_rel=30),
    case('dodge_guard_152_late_reject', [P(['down', 'left'], 0, 23), P(['left'], 23, 60),
                                         P(['x', 'a'], 23, 1), P(['b'], 5, 2, seat=1)],
         power=2000, max_rel=35),

    # ---- power boundaries 980/999/1000 at first/last shake frames ----
    case('dodge_guard_pw980_k13_reject', [P(['left'], 10, 30), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 13, 1)], power=980, max_rel=30),
    case('dodge_guard_pw980_k14_accept', [P(['left'], 10, 30), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 14, 1)], power=980, max_rel=60),
    case('dodge_guard_pw980_k22_accept', [P(['left'], 10, 30), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 22, 1)], power=980, max_rel=65),
    case('dodge_guard_pw999_k13_reject', [P(['left'], 10, 30), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 13, 1)], power=999, max_rel=30),
    case('dodge_guard_pw999_k22_accept', [P(['left'], 10, 30), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 22, 1)], power=999, max_rel=65),
    case('dodge_guard_pw1000_k13_accept', [P(['left'], 10, 30), P(['b'], 5, 2, seat=1),
                                           P(['x', 'a'], 13, 1)], power=1000, max_rel=60),
    case('dodge_guard_pw1000_k22_accept', [P(['left'], 10, 30), P(['b'], 5, 2, seat=1),
                                           P(['x', 'a'], 22, 1)], power=1000, max_rel=65),

    # ---- pre-held chord, repeated chord / single consumption ----
    case('dodge_guard_prehold_before_block', [P(['left'], 10, 80), P(['b'], 5, 2, seat=1),
                                              P(['x', 'a'], 10, 30)], power=2000, max_rel=45),
    case('dodge_guard_prehold_reject', [P(['left'], 10, 80), P(['b'], 5, 2, seat=1),
                                        P(['x', 'a'], 11, 30)], power=2000, max_rel=30),
    case('dodge_guard_repeat', [P(['left'], 10, 90), P(['b'], 5, 2, seat=1),
                                P(['x', 'a'], 13, 1), P(['x', 'a'], 17, 1),
                                P(['x', 'a'], 52, 1)], power=2600, max_rel=70),
    case('dodge_guard_hold_through', [P(['left'], 10, 90), P(['b'], 5, 2, seat=1),
                                      P(['x', 'a'], 13, 60)], power=2600, max_rel=70),

    # ---- real command throw vs normal dodge and guard-cancel dodge ----
    case('dodge_throw_700_mid', [P(['x', 'a'], 5, 2), P(['left', 'y'], 21, 2, seat=1)],
         max_rel=80, frames=260),
    case('dodge_throw_700_recover', [P(['x', 'a'], 5, 2), P(['left', 'y'], 28, 2, seat=1)],
         max_rel=40),
    case('dodge_p2_throw', [P(['x', 'a'], 5, 2, seat=1), P(['left', 'y'], 21, 2)],
         p1_x=-10, p2_x=-70, max_rel=35),
    case('dodge_guard_705_throw_immune', [P(['left'], 8, 1), P(['x', 'a'], 9, 1),
                                          P(['x'], 5, 2, seat=1), P(['left', 'y'], 30, 2, seat=1)],
         power=2000, max_rel=45),
    case('dodge_guard_755_throw_immune', [P(['left'], 0, 70), P(['x', 'a'], 9, 1),
                                          P(['x'], 5, 2, seat=1), P(['left'], 30, 14, seat=1),
                                          P(['left', 'y'], 39, 2, seat=1)],
         p1_x=-990, p2_x=-950, power=2000, max_rel=42),

    # ---- PlayerPush=0 / restoration: opponent moving and wall corners ----
    case('dodge_push_opp_left', [P(['x', 'a'], 5, 2), P(['left'], 5, 30, seat=1)], max_rel=48),
    case('dodge_wall_corner_right', [P(['x', 'a'], 5, 2)], p1_x=900, p2_x=980, max_rel=45),
    case('dodge_wall_corner_right_pinned', [P(['x', 'a'], 5, 2)], p1_x=900, p2_x=1000, max_rel=45),
    case('dodge_wall_corner_left_mirror', [P(['x', 'a'], 5, 2)], p1_x=-900, p2_x=-980, max_rel=45),

    # ---- CtrlSet at AnimTime=-1 (last action tick) ----
    case('dodge_ctrl_last_attack', [P(['x', 'a'], 5, 2), P(['x'], 38, 1)], max_rel=44),
    case('dodge_ctrl_before_last_noop', [P(['x', 'a'], 5, 2), P(['x'], 37, 1)], max_rel=42),
    case('dodge_guard_ctrl_last_attack', [P(['left'], 10, 40), P(['b'], 5, 2, seat=1),
                                          P(['x', 'a'], 13, 1), P(['x'], 47, 1)],
         power=2000, max_rel=52),
]

FIELDS = ('st', 'tm', 'an', 'x', 'y', 'f', 'lf', 'pw', 'ctrl', 'sh', 'hp', 'spt', 'pm', 'sm')


def hitby_text(actor):
    return '|'.join(f'{int(h["flag"])}:{int(bool(h["not"]))}:{int(h["time"])}'
                    for h in actor.get('hitby') or [] if h.get('time', 0) > 0)


def scenario_payload(spec):
    payload = {'name': spec['name'], 'maxFrames': spec['frames'], 'seed': compare.SEED,
               'inputs': spec['inputs'], 'assertInputs': [], 'suppressAi': True}
    if spec['power'] is not None:
        payload['p1Power'] = spec['power']
    if spec['p1_life'] is not None:
        payload['p1Life'] = spec['p1_life']
    return payload


def project_case(spec, rows, gate_result, meta):
    start = gate_result['done']['rs2FirstFrame']
    last = spec['max_rel']
    frames = []
    for row in rows:
        if row.get('phase') != 'before-command':
            continue
        frame = row['frame']
        if not start <= frame <= start + last:
            continue
        roots = sorted((a for a in row['actors'] if a['role'] == 'root'), key=lambda a: a['p'])
        p1, p2 = roots
        item = {'f': frame - start}
        for key in FIELDS:
            item['p1' + key] = p1[key]
            item['p2' + key] = p2[key]
        item['p1hb'] = hitby_text(p1)
        item['p2hb'] = hitby_text(p2)
        frames.append(item)
    if [item['f'] for item in frames] != list(range(last + 1)):
        raise SystemExit(f'{spec["name"]}: incomplete frame projection 0..{last}')
    return {'case': spec['name'], 'kind': 'dodge',
            'stage': {'p1_x': spec['p1_x'], 'p2_x': spec['p2_x'], 'wide': spec['wide'],
                      'noScreenWall': spec['nsw']},
            'scenario': meta['scenario'], 'traceSha256': meta['traceSha256'],
            'p1Life0': 1500, 'p2Life0': 1500, 'frames': frames}


def check_case(spec, frames):
    name = spec['name']
    by = {row['f']: row for row in frames}

    def expect(rel, **want):
        row = by[rel]
        for key, value in want.items():
            got = row[key]
            if isinstance(value, float):
                if abs(got - value) > 0.002:
                    raise SystemExit(f'{name}: rel {rel} {key} {got} != {value}')
            elif got != value:
                raise SystemExit(f'{name}: rel {rel} {key} {got} != {value}')

    if name in ('dodge_fwd', 'dodge_fwd_mirror'):
        sign = 1 if name == 'dodge_fwd' else -1
        expect(6, p1st=700, p1tm=1, p1an=700, p1x=-70.0 * sign, p1hb='9351:0:1')
        expect(14, p1x=-64.5 * sign, p1hb='9351:0:1')
        expect(29, p1hb='9351:0:1')
        expect(30, p1x=23.5 * sign, p1hb='')
        expect(31, p1x=28.175 * sign)
        expect(38, p1st=700, p1tm=33, p1ctrl=True, p1x=28.175 * sign)
        expect(39, p1st=0, p1x=28.175 * sign)
        if name == 'dodge_fwd_mirror' and any(row['p1f'] != -1 for row in frames[6:39]):
            raise SystemExit(f'{name}: mirror facing not -1')
        if any(row['p1lf'] != 1500 or row['p1pw'] != 0 for row in frames):
            raise SystemExit(f'{name}: dodge changed life/power')
        idle_p2 = -10 if name == 'dodge_fwd' else 10
        if any(row['p2x'] != idle_p2 for row in frames[6:39]):
            raise SystemExit(f'{name}: idle P2 pushed during dodge')
    elif name == 'dodge_back':
        expect(11, p1st=750, p1tm=1, p1an=750, p1x=-85.41, p1hb='9351:0:1')
        expect(19, p1x=-92.91)
        expect(34, p1hb='9351:0:1')
        expect(35, p1x=-212.91, p1hb='')
        expect(36, p1x=-219.285)
        expect(43, p1st=750, p1tm=33, p1ctrl=True)
        expect(44, p1st=0)
    elif name == 'dodge_from_run':
        expect(20, p1st=100)
        expect(21, p1st=700, p1tm=1, p1an=700, p1x=-243.18, p1hb='9351:0:1')
        expect(44, p1hb='9351:0:1')
        expect(45, p1x=-149.68, p1hb='')
        expect(46, p1x=-145.005)
        expect(53, p1tm=33, p1ctrl=True)
        expect(54, p1st=0)
    elif name == 'dodge_crouch_reject':
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: crouch entered dodge')
        expect(9, p1st=400)
    elif name in ('dodge_guard_back755', 'dodge_guard_fwd705', 'dodge_guard_back755_mirror'):
        if name == 'dodge_guard_fwd705':
            st, anim, exit_rel, final_x = 700, 705, 49, 61.1
            expect(14, p1st=st, p1tm=1, p1an=anim, p1x=-70, p1pw=1020, p1spt=10, p1hb='7:1:1')
            expect(19, p1x=-64)
            expect(39, p1x=56)
            expect(40, p1x=61.1, p1hb='7:1:1')
            expect(48, p1st=st, p1ctrl=True)
            expect(exit_rel, p1st=0, p1x=final_x)
            expect(24, p1spt=0)
        else:
            sign = -1 if name.endswith('mirror') else 1
            expect(14, p1st=750, p1tm=1, p1an=755, p1x=-70 * sign, p1pw=1020, p1spt=10, p1hb='7:1:1')
            expect(19, p1x=-79 * sign)
            expect(40, p1x=-268 * sign)
            expect(41, p1x=-275.65 * sign, p1hb='7:1:1')
            expect(47, p1st=750, p1ctrl=True)
            expect(48, p1st=0, p1x=-275.65 * sign)
            expect(24, p1spt=0)
    elif name == 'dodge_guard_back755_last':
        expect(22, p1st=150, p1sh=0)
        expect(23, p1st=750, p1tm=1, p1an=755, p1pw=1020, p1spt=10, p1hb='7:1:1')
        expect(56, p1st=750, p1ctrl=True)
        expect(57, p1st=0, p1x=-275.65)
    elif name in ('dodge_guard_early_reject_k12', 'dodge_guard_late_reject_k23'):
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: rejected window still entered dodge')
        expect(23, p1st=151)
        if any(row['p1pw'] not in (2000, 2020) for row in frames[14:]):
            raise SystemExit(f'{name}: rejected cancel changed power')
    elif name == 'dodge_guard_low_power_reject':
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: low power entered dodge')
        if any(row['p1pw'] != 920 for row in frames[14:]):
            raise SystemExit(f'{name}: low power changed meter')
        expect(13, p1st=150)
    elif name == 'dodge_fwd_vs_strike':
        expect(6, p1st=700, p1an=700)
        expect(39, p1st=0)
        expect(6, p2st=230)
        if any(row['p1lf'] != 1500 for row in frames):
            raise SystemExit(f'{name}: strike damaged dodging P1')
    elif name == 'dodge_fwd_after_window_hit':
        expect(6, p1st=700, p1an=700)
        expect(31, p1hb='')
        expect(32, p1st=5000)
        if by[31]['p1lf'] != 1500 or by[33]['p1lf'] != 1382:
            raise SystemExit(f'{name}: post-window damage mismatch')
    elif name == 'dodge_p2_fwd':
        expect(6, p2st=700, p2tm=1, p2an=700, p2x=10, p2hb='9351:0:1')
        expect(14, p2x=4.5)
        expect(29, p2hb='9351:0:1')
        expect(30, p2x=-83.5, p2hb='')
        expect(31, p2x=-88.175)
        expect(38, p2st=700, p2tm=33, p2ctrl=True, p2x=-88.175)
        expect(39, p2st=0, p2f=1, p2x=-88.175)
        expect(40, p1x=-64.088, p2x=-94.088)
        expect(43, p1x=-64.088, p2x=-94.088, p1f=-1)
    elif name == 'dodge_p2_back':
        expect(6, p2st=20, p2x=13.083)
        expect(11, p2st=750, p2tm=1, p2an=750, p2x=25.41, p2hb='9351:0:1')
        expect(36, p2x=159.285, p2hb='')
        expect(43, p2st=750, p2ctrl=True)
        expect(44, p2st=0, p2x=159.285)
    elif name == 'dodge_guard_152_holddown_reject':
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: chord with Down held entered dodge')
        expect(13, p1st=152)
        expect(23, p1st=153)
    elif name in ('dodge_guard_152_release_first', 'dodge_guard_152_release_last'):
        entry = 14 if name.endswith('first') else 23
        exit_rel = entry + 34
        expect(entry - 1, p1st=152)
        expect(entry, p1st=750, p1tm=1, p1an=755, p1pw=1020, p1spt=10, p1hb='7:1:1')
        expect(exit_rel - 1, p1st=750, p1ctrl=True)
        expect(exit_rel, p1st=20)
    elif name in ('dodge_guard_152_early_reject', 'dodge_guard_152_late_reject'):
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: rejected 152 window entered dodge')
        if any(row['p1pw'] not in (2000, 2020) for row in frames[14:]):
            raise SystemExit(f'{name}: rejected 152 changed power')
    elif name.startswith('dodge_guard_pw'):
        accept = name.endswith('_accept')
        has_dodge = any(row['p1st'] in (700, 750) for row in frames)
        if accept != has_dodge:
            raise SystemExit(f'{name}: dodge={has_dodge} expected accept={accept}')
        k = int(name.split('_k')[1].split('_')[0])
        power = int(name.split('_pw')[1].split('_')[0])
        entry = k + 1
        if accept:
            expect(entry, p1st=750, p1an=755, p1pw=power + 20 - 1000, p1spt=10)
        else:
            expect(14, p1pw=power + 20)
    elif name == 'dodge_guard_prehold_before_block':
        expect(11, p1st=750, p1an=750, p1pw=2000, p1hb='9351:0:1')
        if any(row['p1pw'] != 2000 for row in frames):
            raise SystemExit(f'{name}: pre-held normal dodge consumed power')
    elif name == 'dodge_guard_prehold_reject':
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: pre-held chord cancelled guard')
    elif name == 'dodge_guard_repeat':
        expected_pw = spec['power'] + 20 - 1000
        expect(14, p1st=750, p1an=755, p1pw=expected_pw)
        if any(row['p1pw'] != expected_pw for row in frames[14:]):
            raise SystemExit(f'{name}: repeated chord double-consumed or changed power')
        expect(48, p1st=20)
        expect(53, p1st=750, p1an=750, p1pw=expected_pw, p1spt=0)
    elif name == 'dodge_guard_hold_through':
        expected_pw = spec['power'] + 20 - 1000
        expect(14, p1st=750, p1an=755, p1pw=expected_pw)
        expect(48, p1st=20)
        if any(row['p1st'] == 750 and row['p1an'] == 750 for row in frames[48:]):
            raise SystemExit(f'{name}: held chord retriggered normal dodge')
        if any(row['p1pw'] != expected_pw for row in frames[14:]):
            raise SystemExit(f'{name}: power changed while holding')
    elif name == 'dodge_throw_700_mid':
        expect(6, p1st=700)
        expect(21, p1st=700)
        expect(22, p2st=810, p1st=820)
        expect(72, p1st=820, p1lf=1313)
        expect(75, p1st=822)
    elif name == 'dodge_throw_700_recover':
        expect(28, p1st=700)
        expect(29, p1st=820, p2st=810)
    elif name == 'dodge_p2_throw':
        expect(21, p2st=700)
        expect(22, p1st=810, p2st=820)
    elif name == 'dodge_guard_705_throw_immune':
        expect(9, p1st=150)
        expect(10, p1st=700, p1an=705, p1pw=1020)
        if any(row['p1st'] != 700 or row['p1lf'] != 1500 for row in frames[10:45]):
            raise SystemExit(f'{name}: guard dodge did not remain uninterrupted')
        if any(row['p2st'] in (810, 820) for row in frames):
            raise SystemExit(f'{name}: throw grabbed immune dodge')
        if not any(row['p2st'] == 800 for row in frames):
            raise SystemExit(f'{name}: P2 real throw attempt missing')
    elif name == 'dodge_guard_755_throw_immune':
        expect(10, p1st=750, p1an=755, p1x=-1000)
        if any(row['p1st'] != 750 or row['p1lf'] != 1500 for row in frames[10:]):
            raise SystemExit(f'{name}: corner guard dodge interrupted')
        if any(row['p2st'] in (810, 820) for row in frames):
            raise SystemExit(f'{name}: corner throw grabbed immune dodge')
        if not any(row['p2st'] == 800 for row in frames):
            raise SystemExit(f'{name}: corner throw attempt missing')
    elif name == 'dodge_push_opp_left':
        expect(6, p1st=700, p2st=20, p2x=-13.082)
        expect(14, p1x=-64.5, p2x=-37.738)
        expect(24, p1x=-9.5, p2x=-68.559)
        expect(30, p1x=23.5, p1hb='')
        expect(39, p1st=0, p1x=28.175, p2st=0, p2x=-102.461)
    elif name in ('dodge_wall_corner_right', 'dodge_wall_corner_right_pinned',
                  'dodge_wall_corner_left_mirror'):
        sign = -1 if name.endswith('mirror') else 1
        expect(30, p1x=993.5 * sign, p2x=(-980 if name.endswith('mirror') else 1000 if name.endswith('pinned') else 980))
        expect(39, p1st=0, p1x=998.175 * sign)
        if name == 'dodge_wall_corner_right_pinned':
            expect(40, p1x=970, p2x=1000)
        elif name == 'dodge_wall_corner_right':
            expect(40, p1x=1000, p2x=968.175)
        else:
            expect(40, p1x=-1000, p2x=-968.175)
    elif name == 'dodge_ctrl_last_attack':
        expect(37, p1st=700, p1ctrl=False)
        expect(38, p1st=700, p1tm=33, p1ctrl=True)
        if by[39]['p1st'] not in (200, 205):
            raise SystemExit(f'{name}: last-tick attack not accepted: {by[39]["p1st"]}')
    elif name == 'dodge_ctrl_before_last_noop':
        expect(38, p1st=700, p1ctrl=True)
        expect(39, p1st=0)
        if any(row['p1st'] in (200, 205) for row in frames):
            raise SystemExit(f'{name}: pre-last input unexpectedly attacked')
    elif name == 'dodge_guard_ctrl_last_attack':
        expect(47, p1st=750, p1tm=34, p1ctrl=True)
        expect(48, p1st=200)
    else:
        raise SystemExit(f'unknown dodge case {name}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, default=OUT)
    cache_mode = parser.add_mutually_exclusive_group()
    cache_mode.add_argument('--repack', action='store_true', help='Reuse captured raw traces and validate hashes')
    parser.add_argument('--only', default=None, help='Capture/print only one case (no bundle write)')
    cache_mode.add_argument('--resume', action='store_true', help='Reuse matching raw scenario/trace without rerunning')
    args = parser.parse_args()
    compare.verify_runtime_source()
    raw = next(compare.RAW.iterdir())
    for path in raw.iterdir():
        if path.suffix.lower() in ('.act', '.sff', '.snd'):
            loaded = compare.RUNTIME_CHAR / path.name
            if compare.sha256_file(loaded) != compare.sha256_file(path):
                raise SystemExit(f'runtime asset differs from authorized source: {path.name}')
    gate = {
        'engineHash': compare.sha256_file(compare.ENGINE),
        'probeSourceHash': compare.sha256_file(compare.PROBE_SRC),
        'rawSourceHash': compare.raw_source_hash(),
        'runtime': 'Ikemen-GO R19T instrumented scratch runtime',
        'traceIntegrity': 'sha256 trace digest + contiguous unique frames + root actors',
    }
    expected = json.loads((ROOT / 'docs/clone-zero-import/native-probe.json')
                          .read_text(encoding='utf-8'))['gate']
    for key in ('engineHash', 'probeSourceHash', 'rawSourceHash'):
        if gate[key] != expected[key]:
            raise SystemExit(f'{key}: {gate[key]} != {expected[key]}')
    args.output.mkdir(parents=True, exist_ok=True)
    manifest_path = args.output / 'manifest.json'
    previous = None
    if args.repack:
        if not manifest_path.is_file():
            raise SystemExit(f'capture manifest missing: {manifest_path}')
        previous = json.loads(manifest_path.read_text(encoding='utf-8'))
        if previous.get('gate') != gate:
            raise SystemExit('previous capture runtime fingerprints differ')
    results = []
    for spec in CASES:
        if args.only and spec['name'] != args.only:
            continue
        name = spec['name']
        stage, stage_hash = compare.ensure_stage(
            spec['p1_x'], spec['p2_x'], 0, 0, spec['wide'], 0, spec['nsw'])
        payload = scenario_payload(spec)
        directory = args.output / 'raw' / name
        trace = directory / f'{name}.ndjson'
        digest = None
        scenario_path = directory / f'{name}.scenario.json'
        if args.resume and trace.exists() and scenario_path.exists() and \
                json.loads(scenario_path.read_text(encoding='utf-8')) == payload:
            pass
        elif previous is not None:
            meta = previous.get('cases', {}).get(name)
            if meta is None or meta['stageHash'] != stage_hash or meta['scenario'] != payload:
                raise SystemExit(f'{name}: previous capture fingerprints differ')
            digest = meta['traceSha256']
        else:
            extra = {'suppressAi': True}
            extra.update({k: payload[k] for k in ('p1Power', 'p1Life') if k in payload})
            code, trace = probe.run(name, spec['frames'], spec['inputs'], compare.P1, compare.P2,
                                    directory, stage=stage, extra=extra)
            if code:
                raise SystemExit(f'{name}: engine rc={code}')
        rows, gate_result = compare.gate_trace(name, trace, trace.with_name(f'{name}.stderr.log'),
                                               trace.with_name(f'{name}.scenario.json'), payload, digest)
        if gate_result['errors']:
            raise SystemExit(f'{name}: {gate_result["errors"]}')
        meta = {'gate': gate, 'stageHash': stage_hash, 'traceSha256': gate_result['traceSha256'],
                'scenario': payload}
        projected = project_case(spec, rows, gate_result, meta)
        check_case(spec, projected['frames'])
        results.append({'case': meta, 'result': projected})
        print('captured', name, flush=True)
        if args.only:
            return
    if previous is None:
        manifest = {'gate': gate, 'cases': {item['result']['case']: {
            'stageHash': item['case']['stageHash'], 'traceSha256': item['case']['traceSha256'],
            'scenario': item['case']['scenario']} for item in results}}
        manifest_path.write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    bundle = {'runtime': gate['runtime'], 'gate': gate,
              'cases': [item['result'] for item in results]}
    DOC.write_text(json.dumps(bundle, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
    print(f'wrote {DOC.name}: {len(results)} cases, {DOC.stat().st_size} bytes')


if __name__ == '__main__':
    main()
