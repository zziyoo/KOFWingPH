"""Sequential DLL/config A/B/A/B diagnostic; never changes acceptance thresholds.

Records first-battle-entry phase timings (``--perf-probe``) and, when a package
is supplied, the joint EXE/PCK/core-DLL fingerprint consistency check.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import time

import psutil

ROOT = Path(__file__).resolve().parents[2]
DLLS = ('NewKOF.dll', 'NewKOF.BattleCore.dll')
PACKAGE_FILES = ('NewKOF.exe', 'NewKOF.pck',
                 'data_NewKOF_windows_x86_64/NewKOF.dll',
                 'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll')
PERF_PHASE = re.compile(r'^\[PerfProbe\][^]]*phase=(\S+) ms=([0-9.]+)')
PERF_FIRST_FRAMES = re.compile(r'^\[PerfProbe\][^]]*phase=battle-first-frames n=(\d+) maxMs=([0-9.]+)')
PERF_FRAME = re.compile(r'^\[PerfProbe\][^]]*frame=(\d+) ms=([0-9.]+)')


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def package_fingerprint(package):
    """Return the four-file fingerprint and its combined digest for one package."""
    hashes = {name: digest(package / name) for name in PACKAGE_FILES}
    combined = hashlib.sha256('\n'.join(f'{name}:{hashes[name]}' for name in PACKAGE_FILES).encode()).hexdigest()
    return {'hashes': hashes, 'combinedSha256': combined}


def expected_fingerprint_matches(expected, actual):
    hashes = expected.get('hashes', expected)
    return all(hashes.get(name) == actual['hashes'][name] for name in PACKAGE_FILES)


def parse_perf_probe(lines):
    phases = {}
    frames = []
    first = None
    for line in lines:
        text = line.strip()
        match = PERF_PHASE.match(text)
        if match:
            phases.setdefault(match[1], []).append(float(match[2]))
            continue
        match = PERF_FIRST_FRAMES.match(text)
        if match:
            first = {'frames': int(match[1]), 'maxMs': float(match[2])}
            continue
        match = PERF_FRAME.match(text)
        if match:
            frames.append({'frame': int(match[1]), 'ms': float(match[2])})
    return {'phases': phases, 'firstBattleFrames': first, 'frameSamples': frames}


def stop_run(process, descendants=()):
    """The Windows console launcher owns a graphical child holding the DLLs."""
    owned = {child.pid: child for child in descendants}
    try:
        parent = psutil.Process(process.pid)
        owned.update((child.pid, child) for child in parent.children(recursive=True))
        owned[parent.pid] = parent
    except psutil.NoSuchProcess:
        pass
    for child in owned.values():
        try:
            child.terminate()
        except psutil.NoSuchProcess:
            pass
    _, alive = psutil.wait_procs(list(owned.values()), timeout=5)
    for child in alive:
        try:
            child.kill()
        except psutil.NoSuchProcess:
            pass
    _, alive = psutil.wait_procs(alive, timeout=5)
    if alive:
        raise RuntimeError(f'Owned Godot processes did not exit: {[p.pid for p in alive]}')
    process.wait()


def system_snapshot():
    gpu = subprocess.run(['nvidia-smi', '--query-gpu=name,driver_version,temperature.gpu,utilization.gpu,power.draw,clocks.current.graphics',
                          '--format=csv,noheader'], capture_output=True, text=True)
    power = subprocess.run(['powercfg', '/getactivescheme'], capture_output=True)
    return {'gpu': gpu.stdout.strip(), 'gpuExit': gpu.returncode,
            'powerSchemeRaw': power.stdout.decode(errors='replace'),
            'cpuTemperature': None, 'cpuTemperatureReason': 'No CPU temperature sensor exposed by psutil',
            'processes': [{'pid': p.pid, 'name': p.info['name']} for p in psutil.process_iter(['name'])]}


def main():
    parser = argparse.ArgumentParser(__doc__)
    parser.add_argument('--baseline-bin', required=True, type=Path)
    parser.add_argument('--command-file', required=True, type=Path)
    parser.add_argument('--candidate-profile', required=True)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--package-dir', type=Path,
                        help='Optional exported package whose EXE/PCK/two DLLs are fingerprinted.')
    parser.add_argument('--expected-fingerprint', type=Path,
                        help='Optional JSON with the four expected package SHA-256 values.')
    args = parser.parse_args()
    package_info = None
    if args.package_dir is not None:
        package_info = package_fingerprint(args.package_dir)
        if args.expected_fingerprint is not None:
            expected = json.loads(args.expected_fingerprint.read_text(encoding='utf-8-sig'))
            package_info['matchesExpected'] = expected_fingerprint_matches(expected, package_info)
            if not package_info['matchesExpected']:
                raise SystemExit('package fingerprint mismatch: EXE/PCK/DLL version consistency failed')
    elif args.expected_fingerprint is not None:
        raise ValueError('--expected-fingerprint requires --package-dir')
    args.output.mkdir(parents=True, exist_ok=False)
    active = [p.pid for p in psutil.process_iter(['name']) if (p.info['name'] or '').lower().startswith('godot')]
    if active:
        raise RuntimeError(f'Godot processes already running: {active}')
    # Commands produced by the existing runner have no quoted/space-containing paths here.
    command = args.command_file.read_text(encoding='utf-8-sig').strip().split()
    if any('"' in part or "'" in part for part in command):
        raise ValueError('Use a runner command without quoted paths')
    installed = ROOT / '.godot/mono/temp/bin/Debug'
    saved = args.output / 'candidate-dll'
    saved.mkdir()
    for name in DLLS:
        shutil.copy2(installed / name, saved / name)
    results = []
    try:
        for audit in (True, False):
            for iteration, variant in enumerate(('A', 'B', 'A', 'B')):
                lane = args.output / f'audit-{audit}-{iteration}-{variant}'
                lane.mkdir()
                source = args.baseline_bin if variant == 'A' else saved
                profile = 'data/imported-characters/terry98-stage30-final' if variant == 'A' else args.candidate_profile
                for name in DLLS:
                    shutil.copy2(source / name, installed / name)
                run = []
                for arg in command:
                    if arg == '--sprite-frame-audit' and not audit:
                        continue
                    if arg.startswith(('--p1-fighter-file=', '--p2-fighter-file=')):
                        arg = arg.split('=')[0] + '=res://' + profile + '/default.fighter.json'
                    elif arg.startswith(('--p1-visual=', '--p2-visual=')):
                        arg = arg.split('=')[0] + ('=terry98-stage30-default' if variant == 'A' else '=terry98-stage31-default')
                    elif arg.startswith('--shot='):
                        arg = '--shot=' + (lane.resolve() / 'end.png').as_posix()
                    elif arg.startswith('--capture-dir='):
                        arg = '--capture-dir=' + (lane.resolve() / 'frames').as_posix()
                    run.append(arg)
                if '--' in run and '--perf-probe' not in run:
                    run.append('--perf-probe')
                identity = {str(path): digest(path) for path in
                            [*(installed / name for name in DLLS), ROOT / profile / 'default.fighter.json', ROOT / 'project.godot']}
                record = {'variant': variant, 'audit': audit, 'command': run, 'identity': identity,
                          'inputSha256': hashlib.sha256('\n'.join(a for a in run if a.startswith('--renderkey=')).encode()).hexdigest(),
                          'before': system_snapshot(), 'samples': []}
                (lane / 'identity.json').write_text(json.dumps(record, indent=2), encoding='utf-8')
                begin = time.monotonic()
                with (lane / 'duel.log').open('wb') as output:
                    process = subprocess.Popen(run, cwd=ROOT, stdout=output, stderr=subprocess.STDOUT)
                    descendants = {}
                    try:
                        while process.poll() is None:
                            try:
                                descendants.update((p.pid, p) for p in psutil.Process(process.pid).children(recursive=True))
                            except psutil.NoSuchProcess:
                                pass
                            record['samples'].append({'seconds': time.monotonic() - begin, 'cpuPercent': psutil.cpu_percent(interval=0.5)})
                            if time.monotonic() - begin > 90:
                                raise TimeoutError(str(lane))
                    finally:
                        stop_run(process, descendants.values())
                lines = (lane / 'duel.log').read_text(encoding='utf-8-sig', errors='replace').splitlines()
                probe = parse_perf_probe(lines)
                battle_seen = False
                first_battle_fps = []
                all_fps = []
                for line in lines:
                    if line.startswith('[MvpScreen] Battle'):
                        battle_seen = True
                    match = re.match(r'Project FPS: (\d+)', line)
                    if match:
                        value = int(match[1])
                        all_fps.append(value)
                        if battle_seen:
                            first_battle_fps.append(value)
                record.update(exitCode=process.returncode, seconds=time.monotonic() - begin, after=system_snapshot(),
                              fps=all_fps, firstBattleFps=first_battle_fps,
                              firstEntry={'phasesMs': probe['phases'],
                                          'firstBattleFrames': probe['firstBattleFrames'],
                                          'battleEntryTotalMs': probe['phases'].get('battle-entry-total', []),
                                          'frameSamples': probe['frameSamples']},
                              backlog=[line for line in lines if '帧积压' in line],
                              auditRows=sum(line.startswith(('[SpriteFrameAudit]', '[SpriteRenderAudit]', '[ProjectileSetAudit]')) for line in lines),
                              logBytes=(lane / 'duel.log').stat().st_size,
                              auditDuration=None, nativeWriteFlushCount=None,
                              instrumentationLimit='Native GD.Print duration/write/flush counts are not instrumented; no per-frame timing attribution claimed.')
                (lane / 'result.json').write_text(json.dumps(record, indent=2), encoding='utf-8')
                results.append(record)
                print(f'{lane.name}: exit={process.returncode}, fps={record["fps"]}, backlog={len(record["backlog"])}', flush=True)
    finally:
        try:
            summary = {'results': results, 'package': package_info}
            (args.output / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
        finally:
            for name in DLLS:
                shutil.copy2(saved / name, installed / name)
            assert all(digest(installed / name) == digest(saved / name) for name in DLLS)


if __name__ == '__main__':
    main()
