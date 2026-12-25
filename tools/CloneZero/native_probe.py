"""Run isolated Ikemen-GO native probes for Clone Zero using the R19T instrumented runtime.

This reuses the existing scratch probe runtime (build/isolated/r19t/build/probe-runtime)
and the already-extracted read-only raw source under local-mugen/r17/raw.  It never
modifies the official NewKOF package or any committed R19 worktree source.
"""
from __future__ import annotations

import argparse
import json
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNTIME = Path(r'C:\Users\32360\Desktop\NewKOF\build\isolated\r19t\build\probe-runtime')
RAW = ROOT / 'local-mugen/r17/raw/clone-zero-2000'
DLL_DIR = r'C:\Users\32360\Desktop\Ikemen-GO\test-runtime\tools\msys64\mingw64\bin'


def run(name: str, max_frames: int, inputs: list[dict], p1: str, p2: str, output: Path,
        stage: str = 'stages/kfm.def', extra: dict | None = None):
    output = output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    trace = output / f'{name}.ndjson'
    if trace.exists():
        trace.unlink()
    scenario = output / f'{name}.scenario.json'
    payload = {'name': name, 'maxFrames': max_frames, 'seed': 1337,
               'inputs': inputs, 'assertInputs': []}
    if extra:
        payload.update(extra)
    scenario.write_text(json.dumps(payload), encoding='utf-8')
    env = dict(os.environ)
    env['PATH'] = DLL_DIR + os.pathsep + env.get('PATH', '')
    env['R19T_TRACE'] = str(trace)
    env['R19T_SCENARIO'] = str(scenario)
    argv = [str(RUNTIME / 'Ikemen_GO.exe'), '-p1', p1, '-p2', p2,
            '-s', stage, '-time', '99', '-rounds', '1',
            '-windowed', '-nojoy', '-nosound']
    proc = subprocess.run(argv, cwd=str(RUNTIME), env=env, capture_output=True, timeout=180)
    err = proc.stderr.decode('utf-8', errors='replace')
    (output / f'{name}.stderr.log').write_text(err, encoding='utf-8')
    print('rc', proc.returncode, 'trace', trace.stat().st_size if trace.exists() else 0)
    print(err[-1200:])
    return proc.returncode, trace


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('--name', default='smoke')
    ap.add_argument('--frames', type=int, default=80)
    ap.add_argument('--inputs', default='[]')
    ap.add_argument('--p1', default='clonezero/Zero2k0Boss.def')
    ap.add_argument('--p2', default='cz_dummy/r19t_def.def')
    ap.add_argument('--output', type=Path, default=ROOT / 'build/clone-zero-native/smoke')
    args = ap.parse_args()
    code, _ = run(args.name, args.frames, json.loads(args.inputs), args.p1, args.p2, args.output)
    sys.exit(code)
