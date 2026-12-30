"""Launch a Linux loopback pair on a fresh evidence directory. Optional X11 on an isolated Xvfb display."""
import argparse
import csv
from collections import Counter
import json
import os
from pathlib import Path
import subprocess
import sys
import time


def check_sounds(folder):
    """Compare actual SFX node creation with the ordered confirmed events."""
    kinds = dict(Hit='hit', ProjectileHit='hit', ThrowDamage='hit', Blocked='guard',
                 ProjectileBlocked='guard', Knockout='ko', DoubleKnockout='ko')
    traces = []
    for seat, role in (('p1', 'host'), ('p2', 'join')):
        with (folder / seat / 'frames.csv').open(encoding='utf-8-sig') as stream:
            expected = [kinds[kind] for row in csv.DictReader(stream)
                        for event in row['events'].split('|')
                        if (kind := event.split('-')[-1]) in kinds]
        log = (folder / (role + '.txt')).read_text(encoding='utf-8-sig')
        actual = [line.split()[-1] for line in log.splitlines() if line.startswith('[RollbackSound] ')]
        if actual != expected or set(actual) != {'hit', 'guard', 'ko'} or actual.count('ko') != 2:
            raise RuntimeError(f'{role}: confirmed {expected}, observed {actual}')
        traces.append(actual)
    if traces[0] != traces[1]:
        raise RuntimeError('Sound order differs across peers')
    print('Confirmed SFX per peer', dict(Counter(traces[0])))


def cpu():
    path = Path('/sys/fs/cgroup/cpu.stat')
    fields = dict(line.split() for line in path.read_text().splitlines()) if path.exists() else {}
    return {k: int(fields[k]) for k in ('usage_usec', 'throttled_usec', 'nr_throttled') if k in fields}


def run(args):
    display = ['--headless']
    if args.virtual_display:
        if not os.environ.get('DISPLAY'):
            raise ValueError('Use xvfb-run to supply a private display')
        display = ['--display-driver', 'x11', '--rendering-method', 'gl_compatibility',
                   '--rendering-driver', 'opengl3', '--resolution', '480x270', '--disable-vsync']
    if args.drop_copies and args.profile != 'hold':
        raise ValueError('Use --drop-copies with --profile hold')
    folder = args.out.resolve()
    folder.mkdir(parents=True, exist_ok=False)
    initial = cpu()
    start = time.monotonic()
    relay = None
    peers = []
    try:
        if args.profile != 'clean':
            cmd = [sys.executable, '-B', Path(__file__).with_name('rollback_l8_relay.py'), str(args.port), folder,
                   '--to', args.to, '--frame', str(args.frame), '--hold-ms', str(args.hold_ms),
                   '--delay-ms', str(args.delay_ms)]
            if args.drop_copies:
                cmd.append('--drop-copies')
            if args.profile == 'once':
                cmd[cmd.index('--hold-ms'):cmd.index('--hold-ms')+2] = ['--once']
            elif args.profile == 'burst':
                cmd = [sys.executable, '-B', Path(__file__).with_name('rollback_loopback.py'),
                       str(args.port), 'burst', folder]
            relay = subprocess.Popen(cmd)
            while not (folder / 'shaper.json').exists():
                if relay.poll() is not None or time.monotonic() - start > 10:
                    raise RuntimeError('Relay not ready')
                time.sleep(.05)
        for index, role in enumerate(('host', 'join')):
            port = args.port + int(index == 1 and relay is not None)
            cmd = [args.godot, *display, '--path', args.project.resolve(), '--audio-driver', 'Dummy',
                   '--max-fps', '60', '--log-file', folder / f'{role}.log', '--', '--netplay', '--net-auto',
                   f'--net-role={role}', '--net-ip=127.0.0.1', f'--net-port={port}', '--net-trace',
                   '--net-no-shots', f'--net-proof={folder}']
            if args.sound_probe:
                cmd.insert(cmd.index('--'), 'res://tools/ContactGroup/RollbackSoundProbe.tscn')
            if index == 1:
                cmd.append('--net-witness')
            if getattr(args, 'cold', False):
                cmd.append('--net-cold')
            with (folder / f'{role}.txt').open('wb') as log:
                peers.append(subprocess.Popen(cmd, stdout=log, stderr=subprocess.STDOUT))
            if index == 0:
                time.sleep(1)
        for peer in peers:
            if peer.wait(timeout=150):
                raise RuntimeError('Failed peer, see host.txt and join.txt')
    finally:
        for peer in peers:
            if peer.poll() is None:
                peer.terminate()
                peer.wait(timeout=10)
        status = 0
        if relay:
            (folder/'finish').touch()
            status = relay.wait(timeout=5)
        elapsed = time.monotonic() - start
        delta = {k: v - initial[k] for k, v in cpu().items() if k in initial}
        load = dict(elapsed=elapsed, cgroup=delta, profile=args.profile, relayExit=status,
                    display="x11" if args.virtual_display else "headless",
                    meanCores=delta.get('usage_usec', 0)/(elapsed*1e6) if delta else None)
        (folder/'load.json').write_text(json.dumps(load, indent=2) + '\n')
        print(load)
    if status or not all((folder/seat/'report.json').is_file() for seat in ('p1', 'p2')):
        raise RuntimeError('Missing proof or relay failure')
    if args.sound_probe:
        check_sounds(folder)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('godot', type=Path)
    p.add_argument('project', type=Path)
    p.add_argument('out', type=Path)
    p.add_argument('--profile', choices=('clean', 'once', 'hold', 'burst'), default='hold')
    p.add_argument('--to', choices=('1', '2', 'both'), default='2')
    p.add_argument('--virtual-display', action='store_true')
    p.add_argument('--sound-probe', action='store_true', help='Check confirmed hit, guard and KO sound order')
    p.add_argument('--cold', action='store_true', help='Skip the existing demo warm-up on both peers')
    p.add_argument('--drop-copies', action='store_true')
    p.add_argument('--frame', type=int, default=2)
    p.add_argument('--port', type=int, default=27863)
    p.add_argument('--hold-ms', type=int, default=2265)
    p.add_argument('--delay-ms', type=int, default=0)
    run(p.parse_args())
