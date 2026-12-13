"""Run pinned/audit IKEMEN GO probes for both-seat Mode 2 evidence.

The audit engine is an independent copy of the pinned Stage 31 source with one
read-only extension: RESEARCH_MODE_ALL_SEATS=1 records var10/palNo/Grant for
both seats in the -mode trace. Combat rules are unchanged.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
TERRY = 'terry/Terry-KOF98.def'
STAGE = 'stages/kfm.def'
MINGW = Path('C:/Users/32360/Desktop/Ikemen-GO/test-runtime/tools/msys64/mingw64/bin')


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--engine', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--case', required=True)
    parser.add_argument('--distance', type=float, required=True)
    parser.add_argument('--inputs', required=True, help='JSON object with P1/P2 ranges')
    parser.add_argument('--last-frame', type=int, default=160)
    parser.add_argument('--p1-pal', type=int, default=7)
    parser.add_argument('--p2-pal', type=int, default=7)
    parser.add_argument('--all-seats', action='store_true')
    parser.add_argument('--name', required=True)
    parser.add_argument('--power', type=int, choices=(1000, 3000), help='native command-line starting power override')
    parser.add_argument('--max-power-mode', action='store_true', help='enable native training max-power mode')
    args = parser.parse_args()
    args.engine = args.engine.resolve()
    args.output = args.output.resolve()

    args.output.mkdir(parents=True, exist_ok=True)
    trace = args.output / f'{args.name}.jsonl'
    mode = args.output / f'{args.name}-mode.jsonl'
    stdout = args.output / f'{args.name}-stdout.txt'
    stderr = args.output / f'{args.name}-stderr.txt'

    env = dict(os.environ)
    env['PATH'] = str(MINGW) + os.pathsep + env.get('PATH', '')
    env.update({
        'RESEARCH_CASE': args.case,
        'RESEARCH_DISTANCE': repr(args.distance),
        'RESEARCH_SEED': '1337',
        'RESEARCH_LAST_FRAME': str(args.last_frame),
        'RESEARCH_PHYSICAL_INPUTS': args.inputs,
        'RESEARCH_TRACE': str(trace),
        'RESEARCH_MODE_TRACE': str(mode),
    })
    if args.all_seats:
        env['RESEARCH_MODE_ALL_SEATS'] = '1'
    command = [
        str(args.engine / 'Ikemen_GO.exe'),
        '-p1', TERRY, '-p2', TERRY, '-s', STAGE,
        '-time', '99', '-rounds', '1', '-windowed', '-nojoy', '-nosound',
        '-p1.pal', str(args.p1_pal), '-p2.pal', str(args.p2_pal),
    ]
    if args.power is not None:
        command.extend(['-p1.power', str(args.power)])
    if args.max_power_mode:
        command.append('-maxpowermode')
    with stdout.open('wb') as out, stderr.open('wb') as err:
        run = subprocess.run(command, cwd=args.engine, env=env, stdout=out, stderr=err, timeout=300)
    text = stderr.read_text(encoding='utf-8', errors='replace')
    if run.returncode != 0 or f'COMBAT_RESEARCH_DONE {args.case}' not in text:
        sys.exit(f'probe did not complete: exit={run.returncode}; see {stderr}')
    print(json.dumps({
        'case': args.case, 'name': args.name, 'auditEngine': sha(args.engine / 'Ikemen_GO.exe'),
        'trace': sha(trace), 'modeTrace': sha(mode) if mode.exists() else None, 'distance': args.distance,
        'p1Pal': args.p1_pal, 'p2Pal': args.p2_pal, 'lastFrame': args.last_frame,
        'inputs': json.loads(args.inputs),
    }, indent=2))


if __name__ == '__main__':
    main()
