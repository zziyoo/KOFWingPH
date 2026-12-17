"""Read-only R18-B probes with the source-pinned R18-A audit engine."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
# Independent values from the fixed AIR and State controllers, in effective ticks.
TIMING = {1100: (13, 23, 41, 7.5, .8, .2), 1110: (17, 36, 56, 9.5, 1.8, .2),
          1300: (7, 25, 38, 3.5, 6, .6), 1310: (11, 35, 48, 5, 7.5, .6)}
BUTTON = {1100: 'x', 1110: 'y', 1300: 'a', 1310: 'b'}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def summarize(path, mode, seat, state, outcome):
    rows = [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines()]
    ticks = [r for r in rows if r['phase'] == 'after-collision']
    action = [r for r in ticks if r['chars'][seat]['state'] == state]
    assert action, 'Physical 214 command did not start'
    assert all(r['chars'][seat]['vars']['var10'] == (0 if mode == 'default' else 2) for r in action)
    takeoff, landing, total, vx, up, gravity = TIMING[state]
    effective = {}
    for r in action:
        c = r['chars'][seat]
        effective.setdefault(c['time'] - 1, c)
    assert set(range(landing)) <= effective.keys(), 'Missing effective action ticks'
    y = 0
    for t in range(landing):
        c = effective[t]
        if t >= takeoff:
            y += up - gravity * (t - takeoff)
            assert abs(c['pos'][1] + y) < .002, f'Vertical trajectory differs at {t}'
            assert abs(abs(c['vel'][0]) - vx) < .002, f'Horizontal velocity differs at {t}'
            assert c['stateType'] == 4
        else:
            assert c['pos'][1] == 0 and c['stateType'] == 1
    follow = [r for r in ticks if r['frame'] > action[0]['frame'] and r['chars'][seat]['state'] == state + 5]
    assert follow and follow[0]['chars'][seat]['pos'][1] == 0
    assert max(r['chars'][seat]['time'] for r in follow) == total - landing
    drops = []
    for a, b in zip(ticks, ticks[1:]):
        before, after = a['chars'][1-seat]['life'], b['chars'][1-seat]['life']
        if after < before:
            drops.append({'frame': b['frame'], 'damage': before-after,
                          'attackerTime': b['chars'][seat]['time'],
                          'targetState': b['chars'][1-seat]['state']})
    guarded = any(r['chars'][1-seat]['guarded'] for r in ticks)
    if outcome in ('whiff', 'cross'):
        assert not drops and not guarded
    else:
        assert drops and guarded == (outcome == 'guard')
    crossing = None
    if outcome == 'cross':
        end = follow[-1]['chars']
        sign = 1 if seat == 0 else -1
        assert abs(end[seat]['pos'][0] - sign*100) < .002, 'Native crossover displacement differs'
        assert abs(end[1-seat]['pos'][0] - sign*36) < .002, 'Native target push differs'
        crossing = {'actorX': end[seat]['pos'][0], 'targetX': end[1-seat]['pos'][0]}
    return {'state': state, 'mode': mode, 'seat': seat, 'outcome': outcome, 'crossing': crossing,
            'takeoffTick': takeoff, 'landingTick': landing, 'totalEffectiveTicks': total,
            'trajectoryTicksCompared': landing, 'lastNativeHeight': -effective[landing-1]['pos'][1],
            'entryPower': action[0]['chars'][seat]['power'] - ticks[0]['chars'][seat]['power'],
            'actorPowerGain': ticks[-1]['chars'][seat]['power'] - ticks[0]['chars'][seat]['power'],
            'targetPowerGain': ticks[-1]['chars'][1-seat]['power'] - ticks[0]['chars'][1-seat]['power'],
            'lifeDrops': drops, 'traceSha256': sha(path)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--pilot', action='store_true')
    parser.add_argument('--retry-failed', type=Path, help='Retry only failed cases from this prior summary')
    parser.add_argument('--cross-only', action='store_true')
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    report = {'engineSha256': sha(args.engine / 'Ikemen_GO.exe'), 'cases': []}
    failed = {r['name'] for r in json.loads(args.retry_failed.read_text())['cases'] if r['status'] != 'verified'} if args.retry_failed else None
    for mode in ['default', 'mode2']:
        for state in ([1310] if args.cross_only else TIMING):
            for seat, outcome in ([(0, 'cross'), (1, 'cross')] if args.cross_only else [(0, 'whiff'), (1, 'whiff'), (0, 'hit'), (1, 'guard')]):
                name = f'{mode}-{state}-p{seat+1}-{outcome}'
                if failed is not None and name not in failed:
                    continue
                schedule = {'P1': [], 'P2': []}
                schedule[f'P{seat+1}'] = [[10, 13, 'D'], [12, 15, 'B'], [14, 15, BUTTON[state]]]
                if outcome == 'guard':
                    schedule[f'P{2-seat}'] = [[24, 190, 'B']]
                if outcome == 'cross':
                    schedule[f'P{2-seat}'] = [[0, 190, 'D']]
                command = [sys.executable, str(ROOT / 'tools/Stage33Validation/native_dual_probe.py'),
                           '--engine', str(args.engine), '--output', str(args.output),
                           '--case', f'{mode}-standing-heavy-kick-r18b-{name}',
                           '--distance', '40' if outcome == 'cross' else '300' if outcome == 'whiff' else '110',
                           '--inputs', json.dumps(schedule), '--last-frame', '190',
                           '--p1-pal', '4' if mode == 'default' else '10',
                           '--p2-pal', '4' if mode == 'default' else '10', '--all-seats', '--name', name]
                result = {'name': name, 'status': 'FAILED'}
                try:
                    with (args.output / f'{name}-driver.json').open('w', encoding='utf-8') as out:
                        subprocess.run(command, cwd=ROOT, stdout=out, stderr=subprocess.STDOUT, check=True, timeout=240)
                    result.update(status='verified', evidence=summarize(args.output / f'{name}.jsonl', mode, seat, state, outcome))
                except Exception as error:
                    result['reason'] = str(error)
                report['cases'].append(result)
                (args.output / 'summary.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
                print(name, result['status'], result.get('reason', ''), flush=True)
                if args.pilot:
                    return 0 if result['status'] == 'verified' else 1
    return 0 if all(r['status'] == 'verified' for r in report['cases']) else 1


if __name__ == '__main__':
    raise SystemExit(main())
