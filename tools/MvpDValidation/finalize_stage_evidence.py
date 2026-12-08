"""Collect the screenshots/logs produced by d0_stage_evidence.py into evidence.json."""

from __future__ import annotations

import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build' / 'mvp-d0-stages'
SHOTS = ROOT / 'docs' / 'mvp-d' / 'screenshots' / 'stages'
DATA = ROOT / 'data' / 'stages'


def main() -> None:
    SHOTS.mkdir(parents=True, exist_ok=True)
    stages = []
    checks = []
    for path in sorted(DATA.glob('wing-*.json')):
        data = json.loads(path.read_text(encoding='utf-8'))
        stage_id = data['stageId']
        folder = OUT / stage_id
        candidates = sorted(folder.glob('ui-01000*.png')) if folder.is_dir() else []
        shot = candidates[0] if candidates else None
        copied = SHOTS / f'{stage_id}.png'
        if shot is not None:
            shutil.copyfile(shot, copied)
        marker = None
        log = folder / 'run.log'
        if log.is_file():
            for line in log.read_text(encoding='utf-8', errors='replace').splitlines():
                if line.startswith('[MvpStage] id='):
                    marker = line
        loaded = marker is not None and f'id={stage_id} ' in marker
        ok = loaded and copied.is_file()
        stages.append({'stage': stage_id, 'category': data.get('category'),
                       'loaded': loaded, 'marker': marker,
                       'bgm': data.get('bgm', ''), 'shot': copied.name if copied.is_file() else None,
                       'source': shot.name if shot is not None else None})
        checks.append({'stage': stage_id, 'pass': ok})
        print(f'{stage_id}: {"PASS" if ok else "FAIL"} {marker}', flush=True)
    evidence = ROOT / 'docs' / 'mvp-d' / 'evidence.json'
    document = json.loads(evidence.read_text(encoding='utf-8')) if evidence.is_file() else {}
    document['stages'] = {'stages': stages, 'checks': checks}
    evidence.write_text(json.dumps(document, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    failures = [check for check in checks if not check['pass']]
    print(f'{len(checks) - len(failures)}/{len(checks)} stage screenshots PASS')
    raise SystemExit(1 if failures else 0)


if __name__ == '__main__':
    main()
