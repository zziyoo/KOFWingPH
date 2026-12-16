"""R16 exported Vulkan package: real-input flow, lifecycle and synthetic roster checks."""
import argparse
import copy
import json
from pathlib import Path
import re
from r15_practice_check import ROOT, run_case, taps, require, profile_hashes
from performance_first_entry import package_fingerprint


def audits(text):
    return [json.loads(line.partition('[FlowAudit] ')[2]) for line in text.splitlines()
            if line.startswith('[FlowAudit] ')]


def checkpoints(text):
    result = {}
    label = None
    for line in text.splitlines():
        if line.startswith('[FlowCheckpoint] '):
            label = line.split(' ', 1)[1]
        elif label and line.startswith('[FlowAudit] '):
            result[label] = json.loads(line.split(' ', 1)[1])
            label = None
    return result


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--package-dir', type=Path, required=True)
    ap.add_argument('--output', type=Path, required=True)
    ap.add_argument('--only', action='append')
    args = ap.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    pkg = args.package_dir.resolve()
    before = profile_hashes()
    results = []

    def case(name, extra, check):
        if args.only and name not in args.only:
            return
        r, text = run_case(pkg / 'NewKOF.exe', out / name, name,
                           ['--ui-flow-audit', '--ui-quit-frame=6500', *extra], timeout=180,
                           engine_args=['--disable-vsync'])
        try:
            require(r['exit'] == 0 and not r['errors'], str(r))
            require('Vulkan ' in text, 'Vulkan renderer missing')
            check(text)
            r['status'] = 'verified'
        except (AssertionError, KeyError) as e:
            r['status'], r['reason'] = 'FAILED', str(e)
        results.append(r)
        print(name, r['status'], r.get('reason', ''), flush=True)

    for mode in ('pvp', 'cpu', 'team', 'training'):
        expected = 'TeamSelect' if mode == 'team' else 'CharacterSelect'

        def check_pause(text, expected=expected, mode=mode):
            c = checkpoints(text)
            require('[FlowScenario] complete' in text, 'scenario timed out')
            for label in ('live', 'restarted', 'reentered'):
                require(c[label]['screen'] == 'Battle' and not c[label]['paused'], label)
            require(c['reselect']['screen'] == expected, 'wrong reselect screen')
            require(c['stage']['screen'] == 'StageSelect', 'confirm did not reach stage')
            require(c['stage-back']['screen'] == expected, 'wrong stage cancel screen')
            require(c['entry']['stage'] == c['restarted']['stage'], 'restart changed map')
            require(c['entry']['team1'] == c['restarted']['team1'] and
                    c['entry']['team2'] == c['restarted']['team2'], 'restart changed team order')
            require(c['main']['screen'] == 'MainMenu' and not c['main']['battle'] and
                    not c['main']['pauseMenu'] and not c['main']['intro'], 'stale battle at main')
            require(c['restarted']['round'] == 1, 'restart did not reset round')
            reset = next((s for s in audits(text) if s['render'] > c['restart-request']['render']
                          and s['screen'] == 'Battle' and s['logic'] == 0), None)
            if mode == 'training':
                reset = c['restarted']
            require(reset is not None and reset['health'] == [1000, 1000], 'restart health')
            require(reset['power'] == [0, 0], 'restart power')
            require(c['entry']['stage'] != c['reentered']['stage'], 'map change not exercised')
        case(mode + '-pause-cycle', [f'--ui-auto-start={mode}', '--ui-flow-scenario=pause',
                                    '--ui-shot-frames=450,900,1150'], check_pause)

    for mode in ('pvp', 'cpu', 'team'):
        for action in ('rematch', 'reselect', 'main'):
            def check_result(text, mode=mode, action=action):
                c = checkpoints(text)
                require('[FlowScenario] complete' in text, 'scenario timed out')
                require(c['results']['screen'] == 'Results', 'missing results')
                if action == 'main':
                    require(c['result-destination']['screen'] == 'MainMenu' and
                            not c['result-destination']['battle'], 'main did not clear battle')
                    return
                if action == 'reselect':
                    require(c['result-destination']['screen'] ==
                            ('TeamSelect' if mode == 'team' else 'CharacterSelect'), 'wrong result reselect')
                n = c['next-live']
                require(n['screen'] == 'Battle' and not n['paused'], 'next match stalled')
                if action == 'rematch':
                    for key in ('stage', 'p1', 'p2', 'team1', 'team2'):
                        require(n[key] == c['entry'][key], f'rematch changed {key}')
                    reset = next((s for s in audits(text) if s['render'] > c['results']['render']
                                  and s['screen'] == 'Battle' and s['logic'] == 0), None)
                    require(reset is not None and reset['round'] == 1 and reset['power'] == [0, 0]
                            and reset['health'] == [1000, 1000], 'rematch state not reset')
                if mode == 'team':
                    a = audits(text)
                    require({1, 2, 3}.issubset({s['round'] for s in a}), 'missing team succession')
                    require(c['results']['remaining1'] == 0 and c['results']['remaining2'] == 0,
                            'last simultaneous elimination did not settle')
                    require(c['results']['reason'] == 'TimeOverDraw', 'wrong team timeout reason')
            case(f'{mode}-result-{action}', [f'--ui-auto-start={mode}',
                 f'--ui-flow-scenario=result-{action}', '--ui-rounds=1', '--ui-round-time=1'], check_result)

    # Each fixture has real unique IDs and reuses existing combat data and art.
    base = json.loads((ROOT / 'data/roster.json').read_text(encoding='utf-8-sig'))['characters'][0]
    source = json.loads((ROOT / base['fighterPath'].removeprefix('res://')).read_text(encoding='utf-8-sig'))
    for count in (1, 3, 41):
        fixture = out / f'fixture-{count}'
        fixture.mkdir()
        entries = []
        for i in range(count):
            entry, fighter = copy.deepcopy(base), copy.deepcopy(source)
            entry['fighterId'] = fighter['fighterId'] = f'R16Fixture{i}'
            entry['displayNameZh'] = f'测试角色{i + 1}'
            path = fixture / f'{i}.fighter.json'
            path.write_text(json.dumps(fighter, ensure_ascii=False), encoding='utf-8')
            entry['fighterPath'] = str(path)
            entries.append(entry)
        roster = fixture / 'roster.json'
        roster.write_text(json.dumps({'schemaVersion': 1, 'characters': entries}, ensure_ascii=False), encoding='utf-8')
        for mode in ('pvp', 'team'):
            def check_roster(text, count=count):
                a = audits(text)
                require(a and all(s['count'] == count for s in a), 'fixture not loaded')
                require('[FlowScenario] complete' in text, 'fixture flow stalled')
                c = checkpoints(text)
                if c['nav-1']['screen'] == 'CharacterSelect':
                    require(c['nav-1']['index1'] == count - 1 and c['nav-2']['index1'] == 0,
                            'roster boundary wrap failed')
                    require(c['nav-1']['index2'] == c['nav-0']['index2'], 'P1 moved P2 focus')
            case(f'roster-{count}-{mode}', [f'--ui-roster={roster}', f'--ui-auto-start={mode}',
                 '--ui-flow-scenario=pause', '--ui-shot-frames=100,900',
                 '--ui-initial-window=960x540' if count < 41 else '--ui-initial-window=1600x900'], check_roster)

    after = profile_hashes()
    summary = {'package': str(pkg), 'fingerprint': package_fingerprint(pkg),
               'settingsBefore': before, 'settingsAfter': after, 'settingsUnchanged': before == after,
               'cases': results, 'passed': sum(r['status'] == 'verified' for r in results)}
    (out / 'summary.json').write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding='utf-8')
    require(before == after, 'user settings changed')
    require(summary['passed'] == len(results), 'flow cases failed')


if __name__ == '__main__':
    main()
