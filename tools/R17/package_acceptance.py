"""R17 real Vulkan resource/input checks using ordinary menu and keyboard event paths."""
import argparse
import copy
import json
from pathlib import Path
import re
import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Stage31Validation'))
from r15_practice_check import run_case, profile_hashes, require, taps
from r16_flow_check import audits
from performance_first_entry import package_fingerprint
from import_characters import ROOT, save_json


def logical_key(tick, key, hold=1):
    return [f'--ui-logic-key={tick}:down:{key}', f'--ui-logic-key={tick+hold}:up:{key}']


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--package-dir', type=Path)
    ap.add_argument('--engine', type=Path)
    ap.add_argument('--output', required=True, type=Path)
    ap.add_argument('--only', action='append')
    args = ap.parse_args()
    if bool(args.engine) == bool(args.package_dir): ap.error('choose engine or package-dir')
    out = args.output.resolve(); out.mkdir(parents=True, exist_ok=False)
    roster = json.loads((ROOT / 'data/roster.json').read_text(encoding='utf-8'))
    entries = [copy.deepcopy(e) for e in roster['characters'] if e['fighterId'] in
               ('Rugal2002', 'KyoOrochiType', 'Krizalid', 'CloneZero2000')]
    for e in entries: e['hidden'] = False
    before = profile_hashes(); results = []
    executable = args.engine.resolve() if args.engine else args.package_dir.resolve() / 'NewKOF.exe'
    engine_args = ['--disable-vsync'] + (['--path', str(ROOT)] if args.engine else [])
    inputs = []
    for index, key in enumerate(('J', 'U', 'K', 'I')):
        inputs += logical_key(40+index*100, key)
        inputs += logical_key(440+index*100, key)
        inputs += logical_key(900+index*140, 'W', 20)
        inputs += logical_key(910+index*140, key)
    inputs += logical_key(420, 'S', 380)
    common = ['--ui-flow-audit', '--perf-probe', '--move-audit', '--training-audit']

    def case(name, selected, mode, extra, check):
        if args.only and name not in args.only: return
        path = out / (name + '-roster.json')
        save_json(path, {'schemaVersion': 1, 'characters': selected})
        auto = [] if mode.startswith('manual') else [f'--ui-auto-start={mode}',
            '--ui-auto-stage=' + ('interactive-training' if mode == 'training' else 'wing-cathedral')]
        result, text = run_case(executable, out / name, name,
            [*common, f'--ui-roster={path}', *auto, *extra],
            timeout=180, engine_args=engine_args)
        try:
            require(result['exit'] == 0 and not result['errors'], str(result))
            require('Vulkan ' in text, 'missing Vulkan renderer')
            require('geometric fallback' not in text and 'Invalid optional MUGEN' not in text, 'invalid/missing sprite binding')
            check(text, result)
            result['status'] = 'verified'
        except (AssertionError, KeyError) as error:
            result['status'], result['reason'] = 'FAILED', str(error)
        results.append(result); print(name, result['status'], result.get('reason', ''), flush=True)

    for entry in entries:
        def check(text, result, entry=entry):
            fighter = entry['fighterId']
            require(f'[MvpTraining] start p1={fighter} dummy={fighter}' in text, 'wrong fighter or mirror')
            manifest = json.loads((ROOT / 'docs/r17/characters' / (entry['visualId'] + '.json')).read_text(encoding='utf-8'))
            for move in manifest['normalActions']:
                require('move=' + move['moveId'] in text, 'normal input not executed ' + move['moveId'])
            bound = re.findall(r'\[PerfProbe\].*sprite-bind-parse.*', text)
            require(any(entry['visualId'] in line for line in bound), 'sprite parse audit missing')
            require(result['shots'], 'missing actual screenshot')
            require('[TrainingAudit]' in text, 'training did not run')
        case(entry['visualId'] + '-normals', [entry], 'training',
            ['--ui-quit-frame=2050', '--ui-shot-frames=365,850,1250', *inputs], check)

    def check_cross(text, result):
        live = [a for a in audits(text) if a['screen'] == 'Battle' and (a['logic'] or -1) >= 90]
        require(live, 'cross-character battle did not advance')
        require(live[-1]['team1'][0] != live[-1]['team2'][0], 'mirror used in cross-character case')
        require(result['shots'], 'missing screenshot')
    case('cross-pvp', entries[:2], 'pvp', ['--ui-quit-frame=800', '--ui-shot-frames=700'], check_cross)
    case('cross-cpu', entries[2:], 'cpu', ['--ui-quit-frame=800', '--ui-shot-frames=700'], check_cross)

    def check_team(text, result):
        live = [a for a in audits(text) if a['screen'] == 'Battle' and (a['logic'] or -1) >= 90]
        require(live, 'mixed team battle did not advance')
        require(len(live[-1]['team1']) == 3 and len(live[-1]['team2']) == 3, 'team size')
        require(len(set(live[-1]['team1'] + live[-1]['team2'])) >= 3, 'independent members not selected')
        require(result['shots'], 'missing screenshot')
    schedule = [(20,'Enter'), (40,'Down'), (60,'Down'), (80,'Enter'), (100,'S'), (120,'S'),
        (140,'D'), (160,'D'), (180,'Down'), (200,'Right'), (220,'Right'), (240,'Down'),
        (260,'Right'), (280,'Right'), (300,'J'), (320,'Kp1'), (340,'Enter')]
    team_keys = [arg for tick,key in schedule for arg in taps([tick], key)]
    case('mixed-team', entries, 'manual-team',
         ['--ui-quit-frame=1050', '--ui-shot-frames=290,800', *team_keys], check_team)
    summary = {'cases': results, 'passed': sum(r['status'] == 'verified' for r in results),
               'settingsUnchanged': before == profile_hashes(), 'combatAcceptance': False,
               'scope': 'source-normal input/animation and independent-resource plumbing only',
               'fingerprint': package_fingerprint(args.package_dir.resolve()) if args.package_dir else None}
    save_json(out / 'summary.json', summary)
    require(summary['settingsUnchanged'], 'user settings changed')
    require(summary['passed'] == len(results), 'R17 cases failed')


if __name__ == '__main__': main()
