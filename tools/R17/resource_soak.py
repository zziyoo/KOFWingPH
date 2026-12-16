"""Bounded real-time multi-character cache observation on the actual exported package."""
import argparse
import copy
import json
from pathlib import Path
import re
import statistics
import subprocess
import sys
import time
import psutil
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Stage31Validation'))
from r15_practice_check import profile_hashes
from performance_first_entry import package_fingerprint
from import_characters import ROOT, CHARACTERS, save_json


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--package-dir', required=True, type=Path)
    ap.add_argument('--output', required=True, type=Path)
    ap.add_argument('--seconds', type=int, default=150)
    ap.add_argument('--cycles', type=int, default=12)
    args = ap.parse_args()
    out = args.output.resolve(); out.mkdir(parents=True, exist_ok=False)
    roster = json.loads((ROOT / 'data/roster.json').read_text(encoding='utf-8'))
    ids = {c[1] for c in CHARACTERS}
    entries = [copy.deepcopy(e) for e in roster['characters'] if e['fighterId'] in ids]
    for e in entries: e['hidden'] = False
    save_json(out / 'roster.json', {'schemaVersion': 1, 'characters': entries})
    before = profile_hashes(); samples = []; started = time.monotonic()
    pkg = args.package_dir.resolve(); log = out / 'game.log'
    command = [str(pkg / 'NewKOF.exe'), '--log-file', str(log), '--', '--frozen-default-bindings',
        '--ui-auto-start=training', f'--ui-roster={out / "roster.json"}',
        f'--ui-training-cycles={args.cycles}', '--ui-cycle-roster', '--ui-cycle-exit=charselect',
        '--ui-flow-audit', '--ui-fps-audit', '--perf-probe', '--ui-maxfps=60',
        f'--ui-quit-frame={args.seconds * 60}']
    save_json(out / 'command.json', command)
    with (out / 'console.log').open('w', encoding='utf-8') as console:
        process = subprocess.Popen(command, stdout=console, stderr=subprocess.STDOUT)
        monitor = psutil.Process(process.pid)
        while process.poll() is None:
            try:
                mem = monitor.memory_info()
                samples.append({'seconds': round(time.monotonic()-started, 3), 'rss': mem.rss,
                    'private': getattr(mem, 'private', None), 'handles': monitor.num_handles()})
            except psutil.NoSuchProcess: break
            if time.monotonic()-started > args.seconds + 90:
                process.kill(); process.wait(); raise TimeoutError('resource observation exceeded bounded duration')
            time.sleep(1)
        process.wait()
    text = log.read_text(encoding='utf-8-sig', errors='replace')
    starts = re.findall(r'\[MvpTraining\] start p1=(\w+) dummy=(\w+)', text)
    cycles = list(map(int, re.findall(r'\[MvpCycle\] cycle=(\d+) entry=\d+ now=\d+ running=True', text)))
    warmed = re.findall(r'phase=warmup-request.*path=res://data/characters/([^/]+)/atlas-', text)
    first_prefix = text[:text.find('[MvpTraining] start')]
    initially_warmed = set(re.findall(r'phase=warmup-request.*path=res://data/characters/([^/]+)/atlas-', first_prefix))
    # A binding can be parsed synchronously without an atlas warmup request.
    # Include StartManagedTraining itself; require a completed, instrumented entry.
    first_entry, marker, _ = text.partition('phase=battle-entry-total')
    initially_bound = set(re.findall(r'phase=sprite-bind-parse.* dir=(\S+)', first_entry))
    visuals = {e['fighterId']: e['visualId'] for e in entries}
    first_pair = {visuals[f] for f in starts[0]} if starts else set()
    duration = time.monotonic()-started
    def window(low, high):
        selected = [s for s in samples if low <= s['seconds'] < high]
        return {'start':low,'end':high,'samples':len(selected),
            'privateMedian':statistics.median(s['private'] or 0 for s in selected) if selected else None,
            'rssMedian':statistics.median(s['rss'] for s in selected) if selected else None,
            'handlesMedian':statistics.median(s['handles'] for s in selected) if selected else None}
    summary = {'fingerprint':package_fingerprint(pkg),'exit':process.returncode,'durationSeconds':duration,
        'cycles':cycles,'cyclesPassed':cycles == list(range(1,args.cycles+1)),
        'doneMarker':f'[MvpCycle] done cycles={args.cycles} failures=0' in text,
        'entries':starts,'allFourEntered':ids <= {v for pair in starts for v in pair},
        'initiallyWarmedVisuals':sorted(initially_warmed),'warmedVisuals':sorted(set(warmed)),
        'unselectedAtlasWarmupAtFirstEntry':not initially_warmed <= {entries[0]['visualId'],entries[1]['visualId']},
        'initiallyBoundVisuals':sorted(initially_bound),
        'unexpectedFirstEntryBindings':sorted(initially_bound - first_pair),
        'entryMilliseconds':[float(v) for v in re.findall(r'phase=battle-entry-total ms=([0-9.]+)',text)],
        'maxBacklog':max([int(v) for v in re.findall(r'\[MvpRealtime\] backlog=(\d+)',text)] or [0]),
        'hitchesMilliseconds':[float(v) for v in re.findall(r'\[PerfProbe\] hitch ms=([0-9.]+)',text)],
        'peakRss':max(s['rss'] for s in samples),'peakPrivate':max(s['private'] or 0 for s in samples),
        'trendWindows':[window(duration*0.45,duration*0.65),window(duration*0.8,duration)],
        'settingsUnchanged':before == profile_hashes(),
        'errors':[l for l in text.splitlines() if l.startswith(('ERROR','SCRIPT ERROR','Unhandled exception'))],
        'samples':samples,'scope':'bounded cache observation, not multi-hour leak proof'}
    save_json(out / 'summary.json',summary)
    assert process.returncode == 0 and summary['cyclesPassed'] and summary['doneMarker']
    assert summary['allFourEntered'] and summary['settingsUnchanged'] and not summary['errors']
    assert summary['maxBacklog'] == 0 and not summary['unselectedAtlasWarmupAtFirstEntry']
    assert marker and first_pair and initially_bound == first_pair, (initially_bound, first_pair)
    print(json.dumps({k:v for k,v in summary.items() if k not in ('samples','fingerprint')},ensure_ascii=False),flush=True)


if __name__ == '__main__': main()
