"""Replay the four R19C asset contracts on the exact three pinned adapter inputs.

Q1 retained main's newer fighter and binding. The bundled demo report intentionally
rejects those fingerprints. Run the unmodified tests against their original inputs
without overwriting a single present-day configuration. Use the live importer.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
HISTORICAL = '110a0dbfcd48174235a20654c49722ee4759f45b'
TEST = Path('tools/MugenImporter/tests/test_action_assets.py')
FIXTURE = Path('tests/fixtures/real-action/generated')
ART = Path('data/characters/terry98-mvp-d-mode2')


def prepare(work, voice_root):
    if work.drive.lower() != 'd:' or shutil.disk_usage(work.parent).free < 3 * 1024**3 + 128 * 1024**2:
        raise ValueError('D: reserve')
    work.mkdir()
    def copy(relative):
        if relative.is_absolute() or '..' in relative.parts:
            raise ValueError('unexpected relative path')
        dest = work / relative
        dest.parent.mkdir(exist_ok=True, parents=True)
        source = ROOT / relative
        if not source.exists() and (relative.name in ('10-9.wav', '10-9.wav.import') or
                                    relative.name.startswith('10-9.wav-') and relative.suffix == '.sample'):
            source = voice_root / relative
        shutil.copyfile(source, dest)
    copy(TEST)
    for name in ('fighter.json', 'binding.json', 'import-report.json'):
        copy(FIXTURE / name)
    receipt = json.loads((work / FIXTURE / 'import-report.json').read_bytes())
    for name, expected in receipt['inputFingerprints'].items():
        path = Path(name)
        if path.is_absolute() or '..' in path.parts or path.suffix != '.json':
            raise ValueError('unexpected input')
        data = subprocess.check_output(['git', 'show', HISTORICAL + ':' + path.as_posix()], cwd=ROOT)
        # Original capture used Windows data files and an LF profile.
        candidates = {data, data.replace(b'\r\n', b'\n').replace(b'\n', b'\r\n')}
        original, = [b for b in candidates if hashlib.sha256(b).hexdigest() == expected]
        (work / path).parent.mkdir(exist_ok=True, parents=True)
        (work / path).write_bytes(original)
    copy(ART / 'manifest.json')
    manifest = json.loads((work / ART / 'manifest.json').read_bytes())
    action, = [a for a in manifest['actions'] if a['action'] == receipt['sourceAnimation']]
    pages = {manifest['sprites'][f['sprite_index']]['region']['page'] for f in action['frames']}
    resources = [ART / f'atlas-{p:03d}.png' for p in sorted(pages)]
    binding = json.loads((work / FIXTURE / 'binding.json').read_bytes())
    for sounds in binding['moveSounds'].values():
        resources.extend(Path(s['sound'].removeprefix('res://')) for s in sounds)
    for path in resources:
        copy(path)
        meta = path.with_suffix(path.suffix + '.import')
        copy(meta)
        text = (work / meta).read_text(encoding='utf-8-sig')
        for name in re.findall(r'^path(?:\.\w+)?="res://(\.godot/imported/[^/"]+)"', text, re.M):
            copy(Path(name))
            if path.suffix == '.wav':
                md5 = (voice_root / name).with_suffix('.md5').read_text()
                for key, location in [('source', work / path), ('dest', work / name)]:
                    actual = hashlib.md5(location.read_bytes()).hexdigest()
                    if f'{key}_md5="{actual}"' not in md5:
                        raise ValueError('stale Godot voice remap')
    print('Validated all adapter input fingerprints against', HISTORICAL, flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('work', type=Path)
    parser.add_argument('--voice-root', type=Path, required=True)
    args = parser.parse_args()
    location = args.work.resolve()
    prepare(location, args.voice_root.resolve())
    subprocess.run([sys.executable, '-B', '-m', 'unittest', 'discover', '-s', location / TEST.parent,
                    '-p', TEST.name, '-v'], cwd=ROOT, check=True)
