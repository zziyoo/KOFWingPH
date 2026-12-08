"""Load every imported Wing stage through the normal game entry and capture it."""

from __future__ import annotations

import argparse
import json
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build' / 'mvp-d0-stages'
SHOTS = ROOT / 'docs' / 'mvp-d' / 'screenshots' / 'stages'


def stages() -> list[tuple[str, str]]:
    result = []
    for path in sorted((ROOT / 'data' / 'stages').glob('wing-*.json')):
        data = json.loads(path.read_text(encoding='utf-8'))
        result.append((data['stageId'], data.get('category', 'competitive')))
    return result


def run(godot: Path, stage_id: str, category: str) -> str:
    folder = OUT / stage_id
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    mode = 'training' if category == 'training' else 'duel'
    command = [
        str(godot), '--path', str(ROOT), '--rendering-method', 'forward_plus',
        '--rendering-driver', 'vulkan', '--audio-driver', 'Dummy', '--',
        '--ui-maxfps=60', '--frozen-default-bindings', f'--ui-auto-start={mode}',
        f'--ui-auto-stage={stage_id}', f'--ui-shot-dir={folder.as_posix()}',
        '--ui-shot-frames=1000', '--ui-quit-frame=1080', '--ui-logic',
    ]
    log = folder / 'run.log'
    with log.open('wb') as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=180)
    text = log.read_bytes().decode('utf-8', errors='replace')
    if result.returncode != 0:
        raise RuntimeError(f'{stage_id}: exit {result.returncode}; {log}')
    return text


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--only', action='append')
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    SHOTS.mkdir(parents=True, exist_ok=True)
    report = {'stages': [], 'checks': []}
    for stage_id, category in stages():
        if args.only and stage_id not in args.only:
            continue
        text = run(args.godot, stage_id, category)
        marker = next((line for line in text.splitlines()
                       if line.startswith('[MvpStage] id=')), None)
        loaded = marker is not None and f'id={stage_id} ' in marker
        candidates = sorted((OUT / stage_id).glob('ui-01000*.png'))
        shot = candidates[0] if candidates else None
        copied = SHOTS / f'{stage_id}.png'
        if shot is not None:
            shutil.copyfile(shot, copied)
        bgm = ''
        if marker:
            bgm = marker.split('bgm=', 1)[1] if 'bgm=' in marker else ''
        check = {'stage': stage_id, 'category': category, 'loaded': loaded,
                 'marker': marker, 'bgm': bgm, 'shot': copied.name if copied.is_file() else None,
                 'source': shot.name if shot is not None else None}
        report['stages'].append(check)
        report['checks'].append({'stage': stage_id, 'pass': loaded and copied.is_file()})
        print(f'{stage_id}: {"PASS" if loaded and copied.is_file() else "FAIL"} {marker}',
              flush=True)
    path = ROOT / 'docs' / 'mvp-d' / 'evidence.json'
    existing = json.loads(path.read_text(encoding='utf-8')) if path.is_file() else {}
    existing['stages'] = report
    path.write_text(json.dumps(existing, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    failures = [check for check in report['checks'] if not check['pass']]
    raise SystemExit(1 if failures else 0)


if __name__ == '__main__':
    main()
