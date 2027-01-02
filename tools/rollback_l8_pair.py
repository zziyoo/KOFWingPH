"""Launch a Linux loopback pair on a fresh evidence directory. Optional X11 on an isolated Xvfb display."""
import argparse
import csv
from contextlib import ExitStack
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess
import sys
import time


def cpu():
    path = Path('/sys/fs/cgroup/cpu.stat')
    fields = dict(line.split() for line in path.read_text().splitlines()) if path.exists() else {}
    return {k: int(fields[k]) for k in ('usage_usec', 'throttled_usec', 'nr_throttled') if k in fields}


def assemblies(project):
    binary = project / '.godot/mono/temp/bin/Debug'
    return {name: sha256((binary/name).read_bytes()).hexdigest()
            for name in ('NewKOF.dll', 'NewKOF.BattleCore.dll')}


def observe(peers, folder, interval, until, *, sample_host=False):
    """Sample the two child tasks. All timestamps share Linux CLOCK_MONOTONIC with Stopwatch."""
    paths = [Path(f'/proc/{p.pid}/task/{p.pid}/schedstat') for p in peers]
    # This optional run has its own same-host reference outside Godot. Time
    # fixed, deterministic work separately from both /proc reads and sleep.
    items = range(4096)
    expected = sum(items)
    def sched(file):
        try:
            runtime, wait, slices = map(int, os.pread(file.fileno(), 4096, 0).split())
            return runtime, wait, slices
        except (FileNotFoundError, ProcessLookupError):
            return None, None, None
    start = time.thread_time_ns()
    n = 0
    with ExitStack() as stack:
        tasks = [stack.enter_context(p.open('rb', buffering=0)) for p in paths]
        stat = Path('/sys/fs/cgroup/cpu.stat')
        group = stack.enter_context(stat.open('rb', buffering=0)) if stat.exists() else None
        system = stack.enter_context(open('/proc/stat', 'rb', buffering=0)) if sample_host else None
        extra = ('statStartNs', 'statEndNs', 'stealTicks') if system else ()
        f = stack.enter_context((folder/'observer.csv').open('x', encoding='ascii', newline='', buffering=65536))
        writer = csv.writer(f)
        writer.writerow(('wakeNs', 'sampledNs', 'observerCpuNs', 'throttledUs',
                         'p1RunNs', 'p1WaitNs', 'p1Slices', 'p2RunNs', 'p2WaitNs', 'p2Slices',
                         'workStartNs', 'workEndNs', 'workCpuNs', *extra))
        while all(p.poll() is None for p in peers):
            wake = time.monotonic_ns()
            if wake > until * 1e9:
                raise TimeoutError('Pair deadline exceeded')
            a, b = map(sched, tasks)
            throttle = None
            if group:
                data = os.pread(group.fileno(), 4096, 0)
                throttle = next((int(r.split()[1]) for r in data.splitlines() if r.startswith(b'throttled_usec ')), None)
            if system:
                t = time.monotonic_ns()
                line = os.pread(system.fileno(), 1024, 0).split(b'\n', 1)[0].split()
                if line[0] != b'cpu':
                    raise RuntimeError('Missing aggregate CPU times')
                extra = (t, time.monotonic_ns(), int(line[8]))
            cpu_at = time.thread_time_ns()
            before = time.monotonic_ns()
            value = sum(items)
            after = time.monotonic_ns()
            cpu_end = time.thread_time_ns()
            if value != expected:
                raise RuntimeError('Unexpected observer result')
            writer.writerow((wake, time.monotonic_ns(), cpu_end-start, throttle, *a, *b,
                             before, after, cpu_end-cpu_at, *extra))
            n += 1
            time.sleep(interval / 1000)
    result = dict(samples=n, intervalMs=interval, cpuSeconds=(time.thread_time_ns()-start)/1e9, workItems=len(items))
    if sample_host:
        result.update(stealHz=os.sysconf('SC_CLK_TCK'), hostCpus=os.cpu_count())
    return result


def run(args):
    if args.sample_host and not args.sample_ms:
        raise ValueError('Use --sample-host with --sample-ms 1..20 on Linux')
    display = ['--headless']
    if args.virtual_display:
        if not os.environ.get('DISPLAY'):
            raise ValueError('Use xvfb-run to supply a private display')
        display = ['--display-driver', 'x11', '--rendering-method', 'gl_compatibility',
                   '--rendering-driver', 'opengl3', '--resolution', '480x270', '--disable-vsync']
    if args.ack_losses:
        from rollback_l9_ack import settings
        if (args.profile != 'once' or args.matches != 1 or args.delay != 2 or args.no_witness or
                args.transport != 'redundant' or args.key_probe or args.virtual_display or
                args.jit_dump or args.sample_ms or args.hold_ms != 2265):
            raise ValueError('Use --ack-losses with a single headless D2 redundant --profile once')
        settings(args)
    if args.profile == 'outage' and (
            (args.to, args.round, args.frame, args.matches, args.delay, args.delay_ms) != ('2', 1, 2, 1, 2, 0) or
            args.hold_ms != 2265 or args.no_witness or args.transport != 'redundant' or args.key_probe or
            args.virtual_display or args.jit_dump or args.sample_ms):
        raise ValueError('Use outage only with a headless D2 redundant R1 F2 to P2')
    if args.drop_copies and args.profile not in ('hold', 'retry', 'outage') and not args.ack_losses:
        raise ValueError('Use --drop-copies with --profile hold, retry, outage or an ACK comparison')
    if args.requests_after is not None and args.profile != 'hold':
        raise ValueError('Use --requests-after with --profile hold')
    if args.background_jitter and args.profile not in ('hold', 'retry'):
        raise ValueError('Use --background-jitter with --profile hold or retry')
    if args.retry_losses and args.profile != 'retry':
        raise ValueError('Use --retry-losses only with --profile retry')
    if args.profile == 'retry':
        if (not args.background_jitter or args.to != '2' or args.delay != 2 or args.delay_ms or
                args.transport != 'redundant' or args.hold_ms != 2265 or
                (args.matches, args.round, args.frame) not in ((3, 5, 2), (6, 11, 536))):
            raise ValueError('Use retry with background jitter, D2, to P2, three matches R5 F2 or six R11 F536')
    if args.record_ordered:
        from rollback_l9_ordered import HOLDS
        paired = (args.profile == 'hold' and args.background_jitter and args.delay == 2
                  and not args.delay_ms and args.requests_after is None and not args.partial_reply and
                  HOLDS.get((args.matches, args.round, args.frame, args.hold_ms)) == args.to)
        if (args.profile != 'jitter' and not paired) or args.record_enet or args.transport != 'redundant':
            raise ValueError('Use --record-ordered only for redundant jitter or a supported hold with jitter')
    if args.defer_stats and (not args.record_ordered or args.profile != 'jitter'):
        raise ValueError('Use --defer-stats with --record-ordered --profile jitter')
    if args.partial_reply and (args.profile != 'hold' or args.background_jitter or args.delay != 2 or args.matches != 1):
        raise ValueError('Use --partial-reply with D2 and one isolated hold')
    if args.stall_input or args.sweep_input:
        from rollback_l9_stall import settings
        settings(args)
        if (args.profile != 'hold' or args.background_jitter or args.transport != 'redundant' or
                args.matches != 1 or args.delay != (0 if args.frame == 200 else 2)):
            raise ValueError('Use a single redundant hold at D0 (F200) or D2 (F886, F1074)')
    if not 1 <= args.round <= 2*args.matches or (args.round != 1 and args.profile not in ('once', 'hold', 'retry')):
        raise ValueError('Select a round in the requested matches for --profile hold/once/retry')
    if not 1024 <= args.port <= 65534 - int(args.background_jitter):
        raise ValueError('Expected space for the private loopback relays')
    if (args.record_enet or args.profile == 'step') and (
            args.matches != 1 or args.transport != 'redundant' or args.profile not in ('step', 'loss', 'jitter')):
        raise ValueError('Record ENet for one redundant step, loss or jitter match')
    source = assemblies(args.project)
    folder = args.out.resolve()
    folder.mkdir(parents=True, exist_ok=False)
    initial = cpu()
    start = time.monotonic()
    relays = []
    peers = []
    observer = None

    def launch_relay(cmd, evidence):
        relay = subprocess.Popen(cmd)
        relays.append((relay, evidence))
        while not (evidence/'shaper.json').exists():
            if relay.poll() is not None or time.monotonic() - start > 10:
                raise RuntimeError('Relay not ready')
            time.sleep(.05)

    try:
        if args.profile != 'clean':
            # Only the recorded R2 F328 fixture has P2 as its source.
            # Keep the hold on the sender side, before jitter in both directions.
            hold_port, jitter_port = args.port, args.port+1
            if args.record_ordered and args.profile == 'hold' and args.to == '1':
                hold_port, jitter_port = jitter_port, hold_port
            cmd = [sys.executable, '-B', Path(__file__).with_name('rollback_l8_relay.py'), str(hold_port), folder,
                   '--to', args.to, '--round', str(args.round), '--frame', str(args.frame), '--hold-ms', str(args.hold_ms),
                   '--delay-ms', str(args.delay_ms)]
            if args.drop_copies:
                cmd.append('--drop-copies')
            if args.ack_losses:
                cmd += ['--ack-losses', str(args.ack_losses)]
            if args.stall_input:
                cmd += ['--stall-input', str(args.stall_input)]
            if args.sweep_input:
                cmd.append('--sweep-input')
            if args.partial_reply:
                cmd += ['--partial-reply', str(args.partial_reply)]
            if args.requests_after is not None:
                cmd += ['--requests-after', str(args.requests_after)]
            if args.profile in ('once', 'retry', 'outage'):
                mode = ['--retry', str(args.retry_losses or 3)] if args.profile == 'retry' else ['--' + args.profile]
                cmd[cmd.index('--hold-ms'):cmd.index('--hold-ms')+2] = mode
            elif args.profile in ('burst', 'loss', 'jitter', 'step'):
                cmd = [sys.executable, '-B', Path(__file__).with_name('rollback_loopback.py'),
                       str(args.port), args.profile, folder]
                if args.record_enet:
                    cmd.append('--record-enet')
                if args.record_ordered:
                    cmd.append('--record-ordered')
                if args.defer_stats:
                    cmd.append('--defer-stats')
            launch_relay(cmd, folder)
            if args.background_jitter:
                # Sender <-> hash relay <-> original L7 jitter relay <-> receiver.
                # Keep the original datagram impairment and its counters intact.
                network = folder/'background'
                network.mkdir()
                cmd = [sys.executable, '-B', Path(__file__).with_name('rollback_loopback.py'),
                       str(jitter_port), 'jitter', network]
                if args.profile == 'retry' or args.record_ordered:
                    cmd.append('--record-ordered')
                launch_relay(cmd, network)
        for index, role in enumerate(('host', 'join')):
            port = args.port + index*len(relays)
            # Diagnostic only. The simulation stays at 60 Hz on both peers.
            fps = args.stall_input if args.stall_input and str(index+1) != args.to else 60
            cmd = [args.godot, *display, '--path', args.project.resolve(), '--audio-driver', 'Dummy',
                   '--max-fps', str(fps), '--log-file', folder / f'{role}.log', '--', '--netplay', '--net-auto',
                   f'--net-role={role}', '--net-ip=127.0.0.1', f'--net-port={port}', '--net-trace',
                   f'--net-matches={args.matches}', f'--net-delay={args.delay}', '--net-window=8',
                   f'--net-transport={args.transport}',
                   '--net-no-shots', f'--net-proof={folder}']
            if args.key_probe:
                cmd.append('--net-key-probe')
            if index == 1 and not args.no_witness:
                cmd.append('--net-witness')
            env = None
            if args.jit_dump:
                env = dict(os.environ, DOTNET_PerfMapEnabled='1', DOTNET_PerfMapJitDumpPath=str(folder))
            with (folder / f'{role}.txt').open('wb') as log:
                peers.append(subprocess.Popen(cmd, stdout=log, stderr=subprocess.STDOUT, env=env))
            if args.jit_dump or args.sample_ms:
                (folder/f'{role}.pid').write_text(str(peers[-1].pid), encoding='ascii')
            if index == 0:
                time.sleep(1)
        deadline = time.monotonic() + 90 * args.matches + 60
        if args.sample_ms:
            observer = observe(peers, folder, args.sample_ms, deadline, sample_host=args.sample_host)
        for peer in peers:
            if peer.wait(timeout=max(0, deadline-time.monotonic())):
                raise RuntimeError('Failed peer, see host.txt and join.txt')
    finally:
        for peer in peers:
            if peer.poll() is None:
                peer.terminate()
                peer.wait(timeout=10)
        for _, evidence in relays:
            (evidence/'finish').touch()
        ordered = args.profile == 'retry' or args.record_ordered
        # Both peers are already stopped. The ordered relay now serializes
        # its in-memory packet capture, which can span up to 50 matches.
        exits = [relay.wait(timeout=max(30, 2*args.matches) if ordered else 5) for relay, _ in relays]
        status = next((code for code in exits if code), 0)
        elapsed = time.monotonic() - start
        delta = {k: v - initial[k] for k, v in cpu().items() if k in initial}
        load = dict(elapsed=elapsed, cgroup=delta, profile=args.profile, relayExit=status,
                    backgroundJitter=args.background_jitter, relayExits=exits,
                    delay=args.delay, matches=args.matches, keyProbe=args.key_probe, assemblies=source,
                    recordEnet=args.record_enet or args.profile == 'step',
                    observer=observer, jitDump=args.jit_dump, transport=args.transport.title(), witness=not args.no_witness,
                    sameAssemblies=source == assemblies(args.project),
                    display="x11" if args.virtual_display else "headless",
                    meanCores=delta.get('usage_usec', 0)/(elapsed*1e6) if delta else None)
        if args.stall_input:
            load['stallSenderFps'] = args.stall_input
        if args.sweep_input:
            load['sweepInput'] = True
        if ordered:
            load['recordOrdered'] = True
        if args.defer_stats:
            load['deferStats'] = True
        if args.profile == 'retry':
            load['retryLosses'] = args.retry_losses or 3
        if args.profile == 'outage':
            load['outageDropCopies'] = args.drop_copies
        if args.ack_losses:
            load.update(ackLosses=args.ack_losses, ackDelayMs=args.delay_ms, ackDropCopies=args.drop_copies)
        (folder/'load.json').write_text(json.dumps(load, indent=2) + '\n')
        print(load)
    if status or not load['sameAssemblies'] or not all((folder/seat/'report.json').is_file() for seat in ('p1', 'p2')):
        raise RuntimeError('Missing proof or relay failure')


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('godot', type=Path)
    p.add_argument('project', type=Path)
    p.add_argument('out', type=Path)
    p.add_argument('--profile', choices=('clean', 'once', 'hold', 'retry', 'outage', 'burst', 'loss', 'jitter', 'step'),
                   default='hold', help='outage must exit unsuccessfully when verification times out')
    p.add_argument('--record-ordered', action='store_true',
                   help='Observe channel 0 at jitter ingress, including R2 F328 to P1, R4 F722 or R5 F2 to P2. '
                        'Automatic for retry.')
    p.add_argument('--defer-stats', action='store_true',
                   help='With --record-ordered, write relay statistics at startup and exit only')
    p.add_argument('--retry-losses', type=int, choices=(3, 4),
                   help='Discard this many reliable attempts at the first relay (retry only, default 3)')
    p.add_argument('--sample-host', action='store_true', help='Also record Linux aggregate CPU steal ticks')
    p.add_argument('--delay', type=int, choices=(0, 2, 4, 8), default=2)
    p.add_argument('--matches', type=int, choices=range(1, 51), metavar='1..50', default=1)
    p.add_argument('--record-enet', action='store_true', help='Observe one redundant loss/jitter match before shaping')
    p.add_argument('--key-probe', action='store_true')
    p.add_argument('--transport', choices=('redundant', 'reliable'), default='redundant')
    p.add_argument('--no-witness', action='store_true', help='Let both seats publish from their own rollback session')
    p.add_argument('--jit-dump', action='store_true', help='Linux .NET code-load diagnostic, exclude from timings')
    p.add_argument('--sample-ms', type=int, default=0, choices=range(21), metavar='0..20',
                   help='Optional Linux observer sleep in ms (0 disables). Records gaps, a fixed sum, schedstat and throttling.')
    p.add_argument('--to', choices=('1', '2', 'both'), default='2')
    p.add_argument('--virtual-display', action='store_true')
    p.add_argument('--drop-copies', action='store_true')
    p.add_argument('--ack-losses', type=int, choices=(4, 5),
                   help='Compare lost ACKs for R2 F2 before a single F178 loss (--profile once)')
    p.add_argument('--stall-input', type=int, choices=(12, 15, 60), metavar='FPS',
                   help='Lose six covering bundles at F200 or F1074 and cap only the sending process')
    p.add_argument('--sweep-input', action='store_true',
                   help='Lose F886 bundles to P1 through the datagram containing F905, at 60 FPS')
    p.add_argument('--requests-after', type=int)
    p.add_argument('--partial-reply', type=int, nargs='?', choices=(200, 244), const=200,
                   help='Drop copies F115+ until ordered F200 (4500 ms hold) or F244 (5000 ms hold)')
    p.add_argument('--round', type=int, default=1, help='Round in the uninterrupted session (hold or once)')
    p.add_argument('--background-jitter', action='store_true', help='Chain the L7 datagram jitter schedule after the hash relay')
    p.add_argument('--frame', type=int, default=2)
    p.add_argument('--port', type=int, default=27863)
    p.add_argument('--hold-ms', type=int, default=2265)
    p.add_argument('--delay-ms', type=int, default=0)
    run(p.parse_args())
