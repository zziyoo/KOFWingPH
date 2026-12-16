"""Bounded real-time lifecycle probe (requires psutil); never substitutes for a multi-hour soak."""
import argparse
import json
from pathlib import Path
import subprocess
import time
import re
import psutil
from r15_practice_check import profile_hashes
from r16_flow_check import audits
from performance_first_entry import package_fingerprint


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--package-dir', type=Path, required=True)
    ap.add_argument('--output', type=Path, required=True)
    ap.add_argument('--seconds', type=int, default=600)
    ap.add_argument('--active-ai', action='store_true')
    args = ap.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    pkg = args.package_dir.resolve()
    before = profile_hashes()
    log = out / 'game.log'
    samples = []
    start = time.monotonic()
    with (out / 'console.log').open('w', encoding='utf-8') as console:
        proc = subprocess.Popen([str(pkg / 'NewKOF.exe'), '--log-file', str(log), '--',
            '--frozen-default-bindings', '--ui-auto-start=training', '--ui-training-cycles=12',
            '--ui-flow-audit', '--ui-fps-audit', '--perf-probe', '--ui-maxfps=60',
            f'--ui-quit-frame={args.seconds * 60}',
            *(['--training-stance=Ai'] if args.active_ai else [])],
            stdout=console, stderr=subprocess.STDOUT)
        monitor = psutil.Process(proc.pid)
        while proc.poll() is None:
            try:
                m = monitor.memory_info()
                samples.append({'seconds': round(time.monotonic() - start, 2),
                                'rss': m.rss, 'private': getattr(m, 'private', None),
                                'handles': monitor.num_handles()})
            except psutil.NoSuchProcess:
                break
            if time.monotonic() - start > args.seconds + 120:
                proc.kill()
                raise TimeoutError('lifecycle probe exceeded duration plus 120 seconds')
            time.sleep(1)
        proc.wait()
    text = log.read_text(encoding='utf-8-sig')
    a = audits(text)
    menu = [s for s in a if s['screen'] == 'MainMenu']
    # The legacy driver's final "done" branch is unreachable after its early return;
    # require each independently reported running cycle instead.
    cycles = [int(v) for v in re.findall(r'\[MvpCycle\] cycle=(\d+) entry=\d+ now=\d+ running=True', text)]
    summary = {'fingerprint': package_fingerprint(pkg), 'exit': proc.returncode,
        'durationSeconds': time.monotonic() - start,
        'activeAi': args.active_ai,
        'cyclesPassed': cycles == list(range(1, 13)), 'cycles': cycles,
        'settingsUnchanged': profile_hashes() == before,
        'peakRss': max(s['rss'] for s in samples),
        'peakPrivate': max(s['private'] or 0 for s in samples),
        'menuNodeCounts': [s['nodes'] for s in menu],
        'maxBacklog': max([int(v) for v in re.findall(r'\[MvpRealtime\] backlog=(\d+)', text)] or [0]),
        'hitchesMs': [float(v) for v in re.findall(r'\[PerfProbe\] hitch ms=([0-9.]+)', text)],
        'samples': samples,
        'errors': [s for s in text.splitlines() if s.startswith(('ERROR', 'SCRIPT ERROR'))]}
    (out / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
    assert proc.returncode == 0 and summary['cyclesPassed'] and summary['settingsUnchanged']
    assert not summary['errors'], summary['errors']
    assert summary['maxBacklog'] == 0, summary['maxBacklog']
    print(json.dumps({k: v for k, v in summary.items() if k not in ('samples', 'fingerprint')}))


if __name__ == '__main__':
    main()
