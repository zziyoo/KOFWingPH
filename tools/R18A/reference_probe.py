"""Read-only original-character probes using an isolated copy of the pinned IKEMEN engine."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def summarize(path, mode, seat, guard):
    records = [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines()]
    ticks = [r for r in records if r['phase'] == 'after-collision' and 'chars' in r]
    state = 1010 if mode == 'default' else 1060
    action = [r for r in ticks if r['chars'][seat]['state'] == state]
    assert action, 'Strong physical command did not enter the original state'
    start = action[0]['frame']
    end = next(r for r in ticks if r['frame'] > start and r['chars'][seat]['state'] != state)
    # A Helper hit may request a global pause; root StateTime is the effective clock.
    effective = max(r['chars'][seat]['time'] for r in action)
    assert effective == (58 if mode == 'default' else 57), 'Effective root duration mismatch'
    assert all(r['chars'][seat]['vars']['var10'] == (0 if mode == 'default' else 2) for r in action), 'Wrong native mode'
    helpers = [(r, h) for r in ticks for h in r['chars'][seat]['helpers'] or []
               if h['state'] == (1020 if mode == 'default' else 1070)]
    assert helpers, 'No original Helper'
    first, helper = helpers[0]
    assert helper['helperId'] == 1010, 'Weak Helper was substituted for the strong branch'
    expected_spawn = 19 if mode == 'default' else 17
    assert first['frame'] - start == expected_spawn, 'Helper release mismatch'
    target = [r['chars'][1-seat] for r in ticks]
    assert min(c['life'] for c in target) < 1000, 'No contact'
    assert any(c['guarded'] for c in target) == guard, 'Wrong contact outcome'
    movement = end['chars'][seat]['pos'][0] - action[0]['chars'][seat]['pos'][0]
    expected_motion = 21.66905 if mode == 'default' else 0
    assert abs(abs(movement) - expected_motion) < 0.001, 'Original forward motion differs'
    speed = 5 if mode == 'default' else 7
    assert abs(abs(helper['vel'][0]) - speed) < 0.001, 'Original strong speed differs'
    entry_power = action[0]['chars'][seat]['power'] - ticks[0]['chars'][seat]['power']
    final_gain = ticks[-1]['chars'][seat]['power'] - ticks[0]['chars'][seat]['power']
    target_gain = ticks[-1]['chars'][1-seat]['power'] - ticks[0]['chars'][1-seat]['power']
    assert (entry_power, final_gain, target_gain) == (78, 187, 15), 'Original meter contract differs'
    return {'mode': mode, 'seat': seat, 'guard': guard, 'sourceState': state,
            'entryFrame': start, 'exitFrame': end['frame'], 'wallTicks': end['frame'] - start,
            'effectiveTicks': effective,
            'helperReleaseTick': first['frame'] - start, 'helperState': helper['state'],
            'helperSpeed': helper['vel'][0], 'rootDisplacement': movement,
            'entryPower': entry_power, 'totalActorPowerGain': final_gain, 'targetPowerGain': target_gain,
            'minimumTargetLife': min(c['life'] for c in target), 'traceSha256': sha(path)}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    report = {'engineSha256': sha(args.engine / 'Ikemen_GO.exe'), 'cases': []}
    for mode in ['default', 'mode2']:
        for seat in [0, 1]:
            for guard in [False, True]:
                name = f'{mode}-p{seat+1}-strong-{"guard" if guard else "hit"}'
                schedule = {'P1': [], 'P2': []}
                schedule[f'P{seat+1}'] = [[10, 13, 'D'], [12, 15, 'F'], [14, 15, 'y']]
                if guard: schedule[f'P{2-seat}'] = [[0, 130, 'B']]
                case = f'{mode}-standing-heavy-kick-r18a-{name}'
                command = [sys.executable, str(ROOT / 'tools/Stage33Validation/native_dual_probe.py'),
                           '--engine', str(args.engine), '--output', str(args.output), '--case', case,
                           '--distance', '120', '--inputs', json.dumps(schedule), '--last-frame', '130',
                           # Palette 10 retains Grant/MOW but selects ADV. Palette 7 selects EX,
                           # whose independent var(9)=1 PowerSet must not be mistaken for MOW.
                           '--p1-pal', '4' if mode == 'default' else '10',
                           '--p2-pal', '4' if mode == 'default' else '10', '--all-seats', '--name', name]
                result = {'name': name, 'status': 'FAILED'}
                try:
                    with (args.output / f'{name}-driver.json').open('w', encoding='utf-8') as out:
                        subprocess.run(command, cwd=ROOT, stdout=out, stderr=subprocess.STDOUT, check=True, timeout=180)
                    result.update(status='verified', evidence=summarize(args.output / f'{name}.jsonl', mode, seat, guard))
                except Exception as error:
                    result['reason'] = str(error)
                report['cases'].append(result)
                (args.output / 'summary.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
                print(name, result['status'], result.get('reason', ''), flush=True)
    raise SystemExit(0 if all(c['status'] == 'verified' for c in report['cases']) else 1)
