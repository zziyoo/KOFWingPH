"""Linux cgroup v2 sampler for the headless L8 loopback launcher.

Usage: python3 -B tools/rollback_l8_load.py GODOT PROJECT FRESH_DIRECTORY [pair options].
Records only aggregate load, not process identities. No claim about the host outside this cgroup.
"""
import csv
import os
from pathlib import Path
import subprocess
import sys
import time

GROUP = Path('/sys/fs/cgroup')
HZ = os.sysconf('SC_CLK_TCK')


def sample(launcher):
    usage = dict(line.split() for line in (GROUP / 'cpu.stat').read_text().splitlines())
    peers, other = {}, [0, 0]
    for pid in (GROUP / 'cgroup.procs').read_text().split():
        try:
            name, fields = (Path('/proc') / pid / 'stat').read_text().rsplit(')', 1)
        except (FileNotFoundError, ProcessLookupError):
            continue
        name = name.split('(', 1)[1].lower()
        fields = fields.split()
        if fields[0] == 'Z':
            continue
        if int(fields[1]) == launcher and name.startswith('godot'):
            peers[pid, fields[19]] = int(fields[11]) + int(fields[12])
        else:
            other[0] += int(name.startswith('godot'))
            other[1] += int(name == 'dotnet')
    return time.monotonic_ns(), int(usage['usage_usec']), int(usage['nr_throttled']), peers, other


def measure(before, after, capacity, phase):
    elapsed = (after[0] - before[0]) / 1e9
    busy = (after[1] - before[1]) * 1e-6
    # Disappeared peers get no credit for their final fractional second.
    peers = sum(v - before[3].get(k, 0) for k, v in after[3].items()) / HZ
    scale = 100 / (elapsed * capacity)
    return (phase, after[0], round(elapsed, 6), capacity, round(busy * scale, 4),
            round(peers * scale, 4), round(max(0, busy - peers) * scale, 4),
            *after[4], after[2] - before[2], len(after[3]))


def main():
    if len(sys.argv) < 4:
        raise SystemExit(__doc__)
    quota, period = (GROUP / 'cpu.max').read_text().split()
    cap = len(os.sched_getaffinity(0))
    if quota != 'max':
        cap = min(cap, int(quota) / int(period))
    folder = Path(sys.argv[3])
    if folder.exists():
        raise SystemExit('Use a new proof directory')
    data = []
    previous = sample(-1)
    for _ in range(8):
        time.sleep(1)
        current = sample(-1)
        data.append(measure(previous, current, cap, 'pre'))
        previous = current
    with subprocess.Popen([sys.executable, '-B', Path(__file__).with_name('rollback_l8_pair.py'),
                           *sys.argv[1:]]) as process:
        while process.poll() is None:
            time.sleep(1)
            current = sample(process.pid)
            data.append(measure(previous, current, cap, 'pair'))
            previous = current
    if folder.is_dir():
        with (folder / 'load.csv').open('x', newline='') as f:
            writer = csv.writer(f)
            writer.writerow('phase,endNs,seconds,cores,systemPercent,pairPercent,otherPercent,otherGodot,otherDotnet,throttles,peers'.split(','))
            writer.writerows(data)
    if process.returncode:
        raise SystemExit(process.returncode)
    if not any(row[-1] == 2 for row in data):
        raise SystemExit('Could not identify both direct Godot children in this cgroup')


if __name__ == '__main__':
    main()
