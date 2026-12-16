"""Switch all four modes and maps in one exported process through real key events."""
import argparse
import json
from pathlib import Path
from r15_practice_check import run_case, taps, require, profile_hashes
from r16_flow_check import audits
from performance_first_entry import package_fingerprint


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--package-dir', required=True, type=Path)
    ap.add_argument('--output', required=True, type=Path)
    args = ap.parse_args()
    before = profile_hashes()
    events = [(20, 'Enter'), (40, 'Enter'), (60, 'J'), (80, 'Kp1'), (100, 'Enter'),
              (400, 'Escape'), (420, 'Down'), (440, 'Down'), (460, 'Down'), (480, 'Enter'),
              (620, 'Down'), (640, 'Enter'), (660, 'J'), (670, 'Left'), (680, 'Enter'),
              (1000, 'Escape'), (1020, 'Down'), (1040, 'Down'), (1060, 'Down'), (1080, 'Enter'),
              (1220, 'Down'), (1240, 'Down'), (1260, 'Enter'), (1280, 'J'), (1300, 'Kp1'),
              (1310, 'Left'), (1320, 'Enter'), (1600, 'Escape'), (1620, 'Down'),
              (1640, 'Down'), (1660, 'Down'), (1680, 'Enter'),
              (1820, 'Down'), (1840, 'Down'), (1860, 'Down'), (1880, 'Enter'),
              (1900, 'J'), (1920, 'J'), (1930, 'Left'), (1940, 'Enter'),
              (2200, 'Escape'), (2220, 'Down'), (2240, 'Down'), (2260, 'Down'),
              (2280, 'Down'), (2300, 'Enter')]
    extra = ['--ui-flow-audit', '--ui-quit-frame=2380', '--ui-shot-frames=360,960,1560,2160']
    for frame, key in events:
        extra += taps([frame], key)
    out = args.output.resolve()
    require(not out.exists(), 'output exists')
    r, text = run_case(args.package_dir.resolve() / 'NewKOF.exe', out, 'four-mode-cycle', extra,
                       engine_args=['--disable-vsync'])
    a = {s['render']: s for s in audits(text)}
    require(r['exit'] == 0 and not r['errors'], str(r))
    for frame, mode in [(360, 'Duel'), (960, 'Cpu'), (1560, 'Team'), (2160, 'Training')]:
        require(a[frame]['screen'] == 'Battle' and a[frame]['mode'] == mode and
                not a[frame]['paused'] and a[frame]['logic'] > 0, f'{mode} did not run')
    for frame in (510, 1110, 1710, 2340):
        require(a[frame]['screen'] == 'MainMenu' and not a[frame]['battle'] and
                not a[frame]['intro'] and not a[frame]['pauseMenu'], f'old session at {frame}')
    r['status'] = 'verified'
    summary = {'case': r, 'settingsUnchanged': before == profile_hashes(),
               'fingerprint': package_fingerprint(args.package_dir.resolve())}
    (out / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
    require(summary['settingsUnchanged'], 'user profile changed')
    print('four modes in one process: verified')


if __name__ == '__main__':
    main()
