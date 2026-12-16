"""R17-P. Run unchanged exported 60 Hz scenarios; add wall-frame tails and phase-specific gates."""
import argparse
import json
import math
from pathlib import Path
import re
import statistics
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Stage31Validation'))
import performance_first_entry as original


BATCH = re.compile(r'^\[R17Frames\] entry=(\d+) stage=(transition|opening|active|other) hz=(\d+) ticks=(\d+(?:,\d+)*)$')
END = re.compile(r'^\[R17Frames\] entry=(\d+) count=(\d+)$')
LIVE = re.compile(r'^\[MvpRealtime\] backlog=(\d+) phase=(True|False) logic=(-?\d+)$')
BUDGET = 1000 / 60


def distribution(values):
    """Nearest-rank percentiles. Compare before rounding to avoid hiding budget violations."""
    if not values:
        return None
    ordered = sorted(values)
    n = len(ordered)
    def rank(p):
        return round(ordered[math.ceil(n * p / 100) - 1], 4)
    return {'count': n, 'p50Ms': rank(50), 'p95Ms': rank(95), 'p99Ms': rank(99),
            'maxMs': round(ordered[-1], 4), 'overBudgetFrames': sum(x > BUDGET for x in ordered),
            'bins': {'withinBudget': sum(x <= BUDGET for x in ordered),
                     'overBudgetTo25ms': sum(BUDGET < x <= 25 for x in ordered),
                     'over25To50ms': sum(25 < x <= 50 for x in ordered),
                     'over50ms': sum(x > 50 for x in ordered)}}


def first_entry_resources(lines, selected):
    """Check full page requests and actual loads, not just manifest binding."""
    head, marker, _ = '\n'.join(lines).partition('phase=battle-entry-total')
    bound = set(re.findall(r'phase=sprite-bind-parse .*?dir=(\S+)', head))
    atlas = r'.*?path=res://data/(?:imported-)?characters/([^/]+)/atlas-'
    warmed = set(re.findall(r'phase=warmup-request ' + atlas, head))
    loaded = set(re.findall(r'phase=atlas-texture-load ' + atlas, head))
    problems = []
    if not marker or not selected or bound != selected or loaded != selected or not warmed <= selected:
        problems.append('missing or unexpected first-entry sprite bindings / atlas loads')
    return {'expected': sorted(selected), 'bound': sorted(bound), 'warmed': sorted(warmed),
            'loaded': sorted(loaded), 'problems': problems}


def analyse(lines, expected):
    problems = []
    groups = {s: [] for s in ('transition', 'opening', 'active', 'other')}
    fps = {s: [] for s in ('opening', 'active', 'other')}
    entries = []
    sampled = []
    pending = None
    current = None
    battles = 0
    for line in lines:
        if line.startswith('[MvpScreen] Battle'):
            battles += 1
            sampled.append(set())
            if pending is not None:
                problems.append('unpaired Project FPS across battle boundary')
                pending = None
            if current is not None:
                problems.append('incomplete preceding frame trace')
            current = {s: [] for s in groups}
        found = original.FPS_RE.search(line)
        if found and battles:
            if pending is not None:
                problems.append('unpaired Project FPS sample')
            pending = int(found[1])
        live = LIVE.match(line)
        if battles and ((line.startswith('[MvpRealtime]') and not live)
                        or (line.startswith('Project FPS:') and not found)):
            problems.append('malformed FPS or logic sample')
        if live and battles:
            if pending is None:
                problems.append('missing Project FPS sample')
            else:
                paused, logic = live[2] == 'True', int(live[3])
                stage = 'opening' if paused and logic == 0 else 'active' if not paused and logic > 0 else 'other'
                fps[stage].append(pending)
                sampled[-1].add(stage)
                pending = None
            if int(live[1]) > 0:
                problems.append('nonzero logic backlog')
        if not line.startswith('[R17Frames]'):
            continue
        batch, end = BATCH.match(line), END.match(line)
        if current is None or not (batch or end) or int((batch or end)[1]) != battles:
            problems.append('malformed or out-of-order frame trace')
            continue
        if batch:
            ticks = list(map(int, batch[4].split(',')))
            hz = int(batch[3])
            if hz <= 0 or min(ticks) <= 0:
                problems.append('invalid timer data')
                continue
            values = [x * 1000 / hz for x in ticks]
            current[batch[2]].extend(values)
            groups[batch[2]].extend(values)
        elif end:
            if (int(end[2]) != sum(map(len, current.values())) or len(current['transition']) != 1
                    or not current['opening'] or not current['active']):
                problems.append(f'entry {battles}: missing frame data')
            entries.append({s: distribution(v) for s, v in current.items()})
            current = None
    if pending is not None:
        problems.append('unpaired Project FPS sample')
    if current is not None or battles != expected or len(entries) != expected:
        problems.append(f'incomplete battle/trace count {battles}/{len(entries)} expected={expected}')
    for number, stages in enumerate(sampled, 1):
        if not {'opening', 'active'} <= stages:
            problems.append(f'entry {number}: missing opening or active FPS samples')
    # All post-entry samples, including other pauses, must still clear the original gate.
    if not fps['opening'] or any(x < 50 for values in fps.values() for x in values):
        problems.append('missing opening samples or post-entry minimum <50 FPS')
    if not fps['active'] or min(fps['active']) < 59 or statistics.median(fps['active']) != 60:
        problems.append('missing active samples, minimum <59 or median !=60 FPS')
    groups['all'] = [v for values in groups.values() for v in values]
    return {'frames': {s: distribution(v) for s, v in groups.items()},
            'fps': {s: {'count': len(v), 'min': min(v), 'median': statistics.median(v)}
                    if v else None for s, v in fps.items()},
            'entries': entries, 'problems': problems}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', required=True, type=Path)
    parser.add_argument('--expected-fingerprint', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    args = parser.parse_args()
    package, out = args.package_dir.resolve(), args.output.resolve()
    expected = json.loads(args.expected_fingerprint.read_text(encoding='utf-8-sig'))
    fingerprint = original.package_fingerprint(package)
    if not original.expected_matches(expected, fingerprint):
        raise SystemExit('package fingerprint mismatch')
    out.mkdir(parents=True, exist_ok=False)
    before = original.user_profile_hashes()
    bindings = original.load_bindings()
    roster = json.loads((original.ROOT / 'data/roster.json').read_text(encoding='utf-8'))
    selected = {e['visualId'] for e in roster['characters'] if not e.get('hidden', False)}
    if selected != {'terry98-mvp-d-default', 'terry98-mvp-d-mode2'}:
        raise SystemExit('R17 visible roster changed; not comparable')
    results = []
    for i in range(1, 4):
        folder = out / f'round-{i}'
        for scenario in original.build_scenarios(bindings, folder):
            if scenario['name'] not in ('first-60', 'reenter-60'):
                continue
            if original.package_fingerprint(package) != fingerprint:
                raise SystemExit('package changed before run')
            result = original.run_scenario(package, scenario, folder)
            lines = (folder / result['name'] / 'game.log').read_text(encoding='utf-8-sig', errors='replace').splitlines()
            detail = analyse(lines, scenario['expect_battles'])
            resources = first_entry_resources(lines, selected)
            detail['resources'] = resources
            problems = result['problems'] + detail['problems'] + resources['problems']
            count = scenario['expect_battles']
            if (len(result['battleEntryMs']) != count or len(result['firstBattleFrames']) != count
                    or any(row['frames'] != 90 for row in result['firstBattleFrames'])):
                problems.append('missing startup / first-90 timing for a battle')
            if not any('Vulkan ' in line for line in lines):
                problems.append('missing Vulkan renderer')
            if scenario['name'] == 'reenter-60' and not any(
                    '[MvpCycle] done cycles=2 failures=0' in line for line in lines):
                problems.append('training re-entry cycles did not complete')
            results.append({'round': i, 'original': result, 'detail': detail, 'problems': problems})
            print(i, result['name'], detail['fps'], problems, flush=True)
    report = {'package': fingerprint, 'unchanged': fingerprint == original.package_fingerprint(package),
              'profileUnchanged': before == original.user_profile_hashes(), 'results': results,
              'scope': 'numeric checks only; verify hardware, frame tails and regressions separately'}
    (out / 'summary.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    if not report['unchanged'] or not report['profileUnchanged'] or len(results) != 6 or any(r['problems'] for r in results):
        raise SystemExit(1)


if __name__ == '__main__':
    main()
