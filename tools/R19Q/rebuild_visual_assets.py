"""Regenerate the four R17 preview characters' visual assets in an isolated worktree.

The original R17 importer refuses a non-empty output directory; this wrapper imports
into a staging directory from the authorized ZIP and merges generated files beside the
tracked binding.json without touching source archives or committed JSON.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
sys.path.insert(0, str(ROOT / 'tools/R17'))
from mugen_importer.__main__ import run as import_visuals  # noqa: E402
from import_characters import CHARACTERS, digest, save_json, sound_samples  # noqa: E402


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--downloads', type=Path, default=Path.home() / 'Downloads')
    parser.add_argument('--only', choices=[c[0] for c in CHARACTERS])
    args = parser.parse_args()
    for visual, fighter, name, archive_name, palette in CHARACTERS:
        if args.only and args.only != visual:
            continue
        archive = args.downloads / archive_name
        recorded = json.loads((ROOT / 'docs/r17/sources' / f'{visual}.json').read_text(encoding='utf-8'))
        digest_now = hashlib.sha256(archive.read_bytes()).hexdigest()
        if digest_now != recorded['archiveSha256']:
            raise SystemExit(f'{archive}: archive SHA-256 differs from R17 source record')
        output = ROOT / 'data/characters' / visual
        staging = (ROOT / 'build/r19q-staging' / visual).resolve()
        if staging.exists():
            shutil.rmtree(staging)
        import_visuals(archive, staging, visual, palette, palette_policy='character')
        output.mkdir(parents=True, exist_ok=True)
        for item in staging.iterdir():
            target = output / item.name
            if item.is_dir():
                if target.exists():
                    shutil.rmtree(target)
                shutil.copytree(item, target)
            else:
                shutil.copy2(item, target)
        raw_root = ROOT / 'local-mugen/r17/raw' / visual
        snd = next(raw_root.rglob('*.snd'))
        audio = output / 'audio'
        if audio.exists():
            shutil.rmtree(audio)
        audio.mkdir(parents=True)
        sample_records = []
        for group, index, wav in sound_samples(snd.read_bytes()):
            target = audio / f'{group}-{index}.wav'
            target.write_bytes(wav)
            sample_records.append({'group': group, 'index': index, 'path': f'audio/{target.name}',
                                   'bytes': len(wav), 'sha256': digest(wav)})
        save_json(output / 'sounds.json', sample_records)
        print(f'{visual}: staged {len(list(output.glob("atlas-*.png")))} atlas pages, '
              f'{len(sample_records)} sound samples', flush=True)


if __name__ == '__main__':
    main()
