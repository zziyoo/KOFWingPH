"""Production Terry KO/outro/team succession through real movement and attack inputs."""
import argparse
import json
from pathlib import Path
from r15_practice_check import run_case, require, profile_hashes
from r16_flow_check import checkpoints, audits
from performance_first_entry import package_fingerprint


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--package-dir', type=Path, required=True)
    ap.add_argument('--output', type=Path, required=True)
    args = ap.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    before = profile_hashes()
    results = []
    for name, mode, style in [('pvp-jab', 'pvp', 'jab'), ('team-jab', 'team', 'jab'),
                              ('pvp-projectile', 'pvp', 'wave'), ('pvp-super', 'pvp', 'super')]:
        extra = [f'--ui-auto-start={mode}', '--ui-flow-scenario=result-main', '--ui-flow-audit',
                 '--hp=1', '--ui-rounds=1', '--ui-round-time=30', '--ui-quit-frame=6500', '--move-audit']
        if style == 'jab':
            extra += ['--ui-logic-key=5:down:D', '--ui-logic-key=50:up:D']
            for frame in range(55, 300, 20):
                extra += [f'--ui-logic-key={frame}:down:J', f'--ui-logic-key={frame + 1}:up:J']
        elif style == 'wave':
            extra += ['--ui-logic-key=5:down:S', '--ui-logic-key=8:down:D',
                      '--ui-logic-key=11:up:S', '--ui-logic-key=12:down:J',
                      '--ui-logic-key=14:up:D', '--ui-logic-key=14:up:J']
        else:
            extra += ['--power=1000', '--ui-logic-key=5:down:D', '--ui-logic-key=50:up:D',
                      '--ui-logic-key=55:down:S', '--ui-logic-key=58:up:S',
                      '--ui-logic-key=61:down:A', '--ui-logic-key=64:up:A',
                      '--ui-logic-key=67:down:D', '--ui-logic-key=70:down:J',
                      '--ui-logic-key=72:up:D', '--ui-logic-key=72:up:J']
        r, text = run_case(args.package_dir.resolve() / 'NewKOF.exe', out / name, name, extra,
                           timeout=180, engine_args=['--disable-vsync'])
        c = checkpoints(text)
        ok = (r['exit'] == 0 and not r['errors'] and '[FlowScenario] complete' in text and
              c.get('results', {}).get('reason') == 'Knockout')
        if mode == 'team':
            ok = ok and c.get('results', {}).get('remaining2') == 0 and c['results']['remaining1'] == 3
        if style == 'wave':
            ok = ok and 'move=TerryPowerWave1000' in text
        if style == 'super':
            ok = ok and 'move=TerryPowerGeyserWeak3000' in text
        r['status'] = 'verified' if ok else 'FAILED'
        results.append(r)
        print(name, r['status'], c.get('results', {}).get('reason'), flush=True)
    summary = {'cases': results, 'settingsUnchanged': before == profile_hashes(),
               'fingerprint': package_fingerprint(args.package_dir.resolve())}
    (out / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
    require(summary['settingsUnchanged'] and all(r['status'] == 'verified' for r in results), 'KO check failed')


if __name__ == '__main__':
    main()
