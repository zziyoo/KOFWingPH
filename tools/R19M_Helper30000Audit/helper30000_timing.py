#!/usr/bin/env python3
"""Static-source-anchor timing model for helper ID 30000 and var(59).

This is an explicit model projection of the pinned Ikemen GO 5dac5caf
scheduling, helper query, State -1/State 30000 controller order, pause and
teamside rules.  It is NOT a full engine run.  It reads only original
synthetic fixture scenarios authored for this audit.

Run:
  python -B tools/R19M_Helper30000Audit/helper30000_timing.py \
      --scenarios tools/R19M_Helper30000Audit/fixtures/scenarios.json \
      --fixture-dir tools/R19M_Helper30000Audit/fixtures \
      --out docs/r19m/helper-timing-scenarios.json
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

MODEL_GRADE = 'static-source-anchor-plus-model'
PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'


def priority(actor, root_cfg):
    if actor['kind'] == 'root':
        if root_cfg.get('runfirst'):
            return 100
        if root_cfg.get('runlast'):
            return -100
        if root_cfg['move_type'] == 'A':
            return 5
        if root_cfg['move_type'] == 'I':
            return 4
        return 3
    # Helper State 30000 has movetype = A in the audited definition.
    if actor['move_type'] == 'A':
        return 5
    if actor['move_type'] == 'I':
        return 2
    return 1


def simulate(scenario):
    root_cfg = dict(scenario.get('root') or {})
    root_cfg.setdefault('move_type', 'I')
    root_cfg.setdefault('runfirst', False)
    root_cfg.setdefault('runlast', False)
    root_cfg.setdefault('controller', 0)

    root = {
        'kind': 'root',
        'id': 1,
        'var59': int(scenario.get('initial_root_var59', 0)),
        'teamside': int(scenario.get('initial_root_teamside', 1)),
        'facing': 1,
        'pos_x': -50,
    }
    next_id = 100
    slots = {0: root}  # slot 0 is root; helper slots start at 1
    max_slot = 0
    helpers = []  # creation-order list (all seeded/born, cleaned ones remain marked)
    events = []
    snapshots = []

    def alloc_slot():
        nonlocal max_slot
        s = 1
        while s in slots and slots[s] is not None:
            s += 1
        if s > max_slot:
            max_slot = s
        return s

    for seed in scenario.get('seed_helpers') or []:
        max_slot += 1
        hid = next_id
        next_id += 1
        h = {
            'kind': 'helper',
            'id': hid,
            'slot': max_slot,
            'helper_id': 30000,
            'var59': int(seed.get('var59', 0)),
            'teamside': int(seed.get('teamside', root['teamside'])),
            'teamside_at_birth': int(seed.get('teamside', root['teamside'])),
            'move_type': 'A',
            'birth_tick': 0,
            'cmd_ready': True,
            'destroyed': bool(seed.get('destroyed_pending', False)),
            'destroy_tick': 0 if seed.get('destroyed_pending', False) else None,
            'cleaned': False,
        }
        slots[max_slot] = h
        helpers.append(h)

    def active_helpers():
        return [h for h in helpers if not h['cleaned'] and not h['destroyed']]

    def first_30000():
        for h in active_helpers():
            if h['helper_id'] == 30000:
                return h
        return None

    def count_30000():
        return sum(1 for h in active_helpers() if h['helper_id'] == 30000)

    creation_enabled = bool(scenario.get('creation_enabled', True))

    for index, tick in enumerate(scenario.get('ticks', []), start=1):
        tick_events = []
        # Start-of-frame maintenance: previous destroy markers free their slots.
        for h in helpers:
            if h['destroyed'] and not h['cleaned'] and h['destroy_tick'] is not None and h['destroy_tick'] < index:
                h['cleaned'] = True
                if slots.get(h['slot']) is h:
                    slots[h['slot']] = None
                tick_events.append({'event': 'cleanup_destroyed_slot', 'helper': h['id'], 'slot': h['slot']})

        if 'root_teamside' in tick and int(tick['root_teamside']) != root['teamside']:
            old = root['teamside']
            root['teamside'] = int(tick['root_teamside'])
            tick_events.append({'event': 'root_teamside_changed', 'from': old, 'to': root['teamside']})
        if tick.get('root_facing_swapped'):
            root['facing'] *= -1
            root['pos_x'] *= -1
            tick_events.append({'event': 'root_position_facing_swapped', 'facing': root['facing'], 'pos_x': root['pos_x']})

        pause = tick.get('pause', 'none')
        root_paused = pause in ('pause', 'superpause')
        root_hitpause = bool(tick.get('hitpause'))

        # updateRunOrder: stable priority computed before any helper birth this tick.
        runnable = [root] + [h for h in helpers if not h['cleaned'] and not h['destroyed']]
        order = sorted(
            runnable,
            key=lambda a: (-priority(a, root_cfg), a['id']),
        )
        queue = list(order)
        state0_observed = None
        idx = 0
        while idx < len(queue):
            actor = queue[idx]
            idx += 1
            if actor['kind'] == 'root':
                if root_paused:
                    tick_events.append({'event': 'root_paused_skip_state_minus1_and_state0'})
                    continue
                # State -1: creation controller (no ignorehitpause).
                if not root_hitpause and creation_enabled and count_30000() == 0 and root['var59'] == 0:
                    slot = alloc_slot()
                    hid = next_id
                    next_id += 1
                    new_h = {
                        'kind': 'helper',
                        'id': hid,
                        'slot': slot,
                        'helper_id': 30000,
                        'var59': 0,
                        'teamside': root['teamside'],
                        'teamside_at_birth': root['teamside'],
                        'move_type': 'A',
                        'birth_tick': index,
                        'cmd_ready': False,
                        'destroyed': False,
                        'destroy_tick': None,
                        'cleaned': False,
                    }
                    slots[slot] = new_h
                    helpers.append(new_h)
                    queue.append(new_h)  # appended after every pre-existing actor
                    tick_events.append({'event': 'helper_created', 'helper': hid, 'slot': slot,
                                        'teamside_copied': new_h['teamside'], 'birth_tick': index})
                elif root_hitpause and creation_enabled and count_30000() == 0 and root['var59'] == 0:
                    tick_events.append({'event': 'root_hitpause_creation_controller_skipped'})
                # State -1: root sync controller (ignorehitpause=1, after creation in controller order).
                first = first_30000()
                if first is not None and first['var59'] != 0:
                    old = root['var59']
                    root['var59'] = first['var59']
                    tick_events.append({'event': 'root_sync_write', 'from': old, 'to': root['var59'],
                                        'source_helper': first['id']})
                # State 0 (not during hitpause because its controllers lack ignorehitpause).
                if not root_hitpause:
                    state0_observed = root['var59']
                else:
                    tick_events.append({'event': 'root_hitpause_state0_skipped'})
            else:
                h = actor
                if h['destroyed']:
                    continue
                # State -1 guard has no variable effect for helper 30000.
                # State 30000 controller 1: var(59) = -1, no root guard.
                if tick.get('minus1') or tick.get('plus1'):
                    if not h['cmd_ready']:
                        tick_events.append({'event': 'helper_command_ignored_cmd_nil', 'helper': h['id']})
                if h['cmd_ready'] and tick.get('minus1'):
                    old = h['var59']
                    h['var59'] = -1
                    tick_events.append({'event': 'helper_write_var59', 'helper': h['id'], 'from': old, 'to': -1})
                # State 30000 controller 2: var(59) = 1, guarded by local/root zero.
                if h['cmd_ready'] and tick.get('plus1') and h['var59'] == 0 and root['var59'] == 0:
                    old = h['var59']
                    h['var59'] = 1
                    tick_events.append({'event': 'helper_write_var59', 'helper': h['id'], 'from': old, 'to': 1})
                # State 30000 controller 3: DestroySelf if root,var(59) truthy.
                if root['var59'] != 0:
                    h['destroyed'] = True
                    h['destroy_tick'] = index
                    tick_events.append({'event': 'helper_destroy_self', 'helper': h['id'], 'root_var59': root['var59']})

        # End of frame tick(): helper.cmd allocated if keyctrl[0] (helper keyctrl=1).
        for h in helpers:
            if h['birth_tick'] == index and not h['cleaned']:
                h['cmd_ready'] = True

        active = active_helpers()
        first = first_30000()
        snapshots.append({
            'tick': index,
            'pause': pause,
            'root_hitpause': root_hitpause,
            'root_paused': root_paused,
            'run_order': [('root' if a['kind'] == 'root' else 'h%d' % a['id']) for a in order],
            'events': tick_events,
            'root_var59': root['var59'],
            'root_teamside': root['teamside'],
            'root_facing': root['facing'],
            'state0_observed_var59': state0_observed,
            'active_helper_ids': [h['id'] for h in active],
            'first_helper_id': first['id'] if first else None,
            'helpers': [
                {'id': h['id'], 'slot': h['slot'], 'var59': h['var59'],
                 'teamside': h['teamside'], 'teamside_at_birth': h['teamside_at_birth'],
                 'birth_tick': h['birth_tick'], 'cmd_ready': h['cmd_ready'],
                 'destroyed': h['destroyed'], 'cleaned': h['cleaned']}
                for h in helpers if not h['cleaned']
            ],
        })

    return {
        'id': scenario['id'],
        'description': scenario.get('description', ''),
        'evidenceGrade': MODEL_GRADE,
        'ticks': snapshots,
        'finalRootVar59': root['var59'],
        'finalActiveHelperCount': len(active_helpers()),
        'finalPendingDestroyCount': len([h for h in helpers if not h['cleaned'] and h['destroyed']]),
    }


def fixture_checks(fixture_dir: Path):
    files = {
        'def': fixture_dir / 'm_fixture.def',
        'cmd': fixture_dir / 'm_fixture.cmd',
        'cns': fixture_dir / 'm_fixture.cns',
    }
    text = {k: p.read_text(encoding='utf-8') for k, p in files.items()}
    checks = [
        {'name': 'def_declares_original_fixture', 'ok': 'M Minimal Helper Fixture' in text['def'] and 'm_fixture.cmd' in text['def']},
        {'name': 'cmd_creates_helper_30000', 'ok': 'stateno = 30000' in text['cmd'] and 'id = 30000' in text['cmd']},
        {'name': 'cmd_creation_gates_numhelper_and_root_var59', 'ok': '!NumHelper(30000)' in text['cmd'] and '!var(59)' in text['cmd']},
        {'name': 'cmd_root_sync_has_ignorehitpause', 'ok': 'Helper(30000), var(59)' in text['cmd'] and 'ignorehitpause = 1' in text['cmd']},
        {'name': 'cmd_keeps_helper_state_guard', 'ok': 'IsHelper(30000)' in text['cmd'] and 'StateNo != 30000' in text['cmd']},
        {'name': 'cns_state_30000_movetype_A_ctrl_0', 'ok': 'movetype = A' in text['cns'] and 'ctrl = 0' in text['cns']},
        {'name': 'cns_writes_minus1_and_plus1', 'ok': 'var(59) = -1' in text['cns'] and 'var(59) = 1' in text['cns']},
        {'name': 'cns_plus1_guarded_by_local_and_root_zero', 'ok': '!var(59) && !root, var(59)' in text['cns']},
        {'name': 'cns_destroyself_on_root_flag', 'ok': 'type = DestroySelf' in text['cns'] and 'root, var(59)' in text['cns']},
        {'name': 'fixture_uses_only_synthetic_ascii_commands', 'ok': 'M_off_a' in text['cns'] and 'M_on_alt1' in text['cns'] and all(ord(ch) < 128 for ch in text['cns'])},
    ]
    return checks


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--scenarios', default='tools/R19M_Helper30000Audit/fixtures/scenarios.json')
    ap.add_argument('--fixture-dir', default='tools/R19M_Helper30000Audit/fixtures')
    ap.add_argument('--out', required=True)
    args = ap.parse_args()
    spec = json.loads(Path(args.scenarios).read_text(encoding='utf-8'))
    results = [simulate(s) for s in spec['scenarios']]
    checks = fixture_checks(Path(args.fixture_dir))
    out = {
        'schemaVersion': 1,
        'tool': 'R19M_Helper30000Audit',
        'model': 'helper30000-timing-v1',
        'referencePin': PIN,
        'evidenceGrade': MODEL_GRADE,
        'scope': 'Explicit model projection of pinned source scheduling; not a full engine or BattleCore run.',
        'assumptions': [
            'Root current state in State 0 is idle (move_type I) unless scenario overrides root.move_type.',
            'Helper State 30000 has move_type A and therefore priority 5; root idle priority is 4.',
            'Root creation controller and sync controller appear in this order in the audited State -1.',
            'A new helper is appended to runOrder and processed later in the same tick; its cmd is nil until tick() at end of tick.',
            'minus1/plus1 scenario flags stand for a qualifying synthetic command branch; real command names are not embedded.',
            'Pause/SuperPause fields model global trap active at actionPrepare: root pauseMovetime/superMovetime = 0, helper MaxInt > 0.',
        ],
        'fixtureChecks': checks,
        'fixtureChecksPassed': sum(1 for c in checks if c['ok']),
        'fixtureChecksTotal': len(checks),
        'scenarios': results,
    }
    Path(args.out).parent.mkdir(parents=True, exist_ok=True)
    Path(args.out).write_text(json.dumps(out, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({'scenarios': len(results), 'fixtureChecks': f"{out['fixtureChecksPassed']}/{out['fixtureChecksTotal']}"}, ensure_ascii=False))


if __name__ == '__main__':
    main()
