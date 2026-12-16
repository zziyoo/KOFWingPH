"""Independent seat/mirror selection and ordered repeat teams with a 41-entry fixture."""
import argparse
import json
from pathlib import Path
from r15_practice_check import run_case, taps, require, profile_hashes
from r16_flow_check import audits
from performance_first_entry import package_fingerprint


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--package-dir', required=True, type=Path)
    ap.add_argument('--roster', required=True, type=Path)
    ap.add_argument('--output', required=True, type=Path)
    args = ap.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    before = profile_hashes()
    results = []
    common = ['--ui-flow-audit', f'--ui-roster={args.roster.resolve()}']
    schedules = {
        'mirror': [(20, 'Enter'), (40, 'Enter'), (60, 'A'), (80, 'Left'), (100, 'J'),
                   (120, 'D'), (140, 'A'), (160, 'J'), (180, 'Left'), (200, 'Kp1'), (220, 'Escape')],
        'team-order': [(20, 'Enter'), (40, 'Down'), (60, 'Down'), (80, 'Enter'), (100, 'A'),
                       (120, 'S'), (140, 'D'), (160, 'W'), (180, 'D'), (200, 'Left'),
                       (220, 'Down'), (240, 'Left'), (260, 'Down'), (280, 'Left'),
                       (300, 'J'), (320, 'Kp1'), (340, 'Escape')],
    }
    for name, schedule in schedules.items():
        extra = common + ['--ui-quit-frame=400', '--ui-shot-frames=90,150,240,365',
                          '--ui-initial-window=960x540' if name == 'mirror' else '--ui-initial-window=1600x900']
        for frame, key in schedule:
            extra += taps([frame], key)
        r, text = run_case(args.package_dir.resolve() / 'NewKOF.exe', out / name, name, extra,
                           engine_args=['--disable-vsync'])
        a = {s['render']: s for s in audits(text)}
        require(r['exit'] == 0 and not r['errors'], str(r))
        if name == 'mirror':
            require(a[90]['index1'] == 40 and a[90]['index2'] == 0, 'seat focus crossed')
            require(a[210]['screen'] == 'StageSelect' and a[210]['index1'] == a[210]['index2'] == 40,
                    'mirror selection failed')
            require(a[240]['screen'] == 'CharacterSelect' and
                    not a[240]['ready1'] and not a[240]['ready2'], 'cancel retained confirmation')
        else:
            require(a[330]['screen'] == 'StageSelect', 'team confirm failed')
            require(a[330]['team1'] == ['R16Fixture0', 'R16Fixture2', 'R16Fixture0'], 'P1 order/repeats')
            require(a[330]['team2'] == ['R16Fixture0', 'R16Fixture40', 'R16Fixture0'], 'P2 order/repeats')
            require(a[360]['screen'] == 'TeamSelect', 'team cancel failed')
        r['status'] = 'verified'
        results.append(r)
    summary = {'cases': results, 'settingsUnchanged': before == profile_hashes(),
               'fingerprint': package_fingerprint(args.package_dir.resolve())}
    (out / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
    require(summary['settingsUnchanged'], 'user settings changed')
    print('navigation 2/2 verified')


if __name__ == '__main__':
    main()
