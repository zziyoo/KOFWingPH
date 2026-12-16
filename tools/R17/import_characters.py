"""Reproducible R17 source inventory and visual import. Original archives stay read-only."""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import struct
import sys
import shutil
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
from mugen_importer.__main__ import run as import_visuals

CHARACTERS = [
    ('rugal-2002', 'Rugal2002', '卢卡尔（2002）', 'U7卢卡尔（2002版）.zip', 'Rugal_01.act'),
    ('kyo-orochi', 'KyoOrochiType', '草薙京（大蛇型）', 'Kyo-OrochiType.zip', 'Paletas/Kyo-98-Original.act'),
    ('krizalid', 'Krizalid', '古利查力度', 'Krizalid.zip', 'act/kz00-01.ACT'),
    ('clone-zero-2000', 'CloneZero2000', '克隆 ZERO（2000）', 'V1.3克隆Zero（2000版）.zip', 'Zero2k0_01.act'),
]


def digest(data):
    return hashlib.sha256(data).hexdigest()


def save_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    data = json.dumps(value, ensure_ascii=False, indent=2) + '\n'
    if not path.exists() or path.read_text(encoding='utf-8') != data:
        path.write_text(data, encoding='utf-8', newline='\n')


def archive_name(info):
    name = info.filename
    if not info.flag_bits & 0x800:
        try:
            name = name.encode('cp437').decode('gb18030')
        except (UnicodeError, LookupError):
            pass
    path = PurePosixPath(name.replace('\\', '/'))
    if path.is_absolute() or any(p in ('..', '') or ':' in p for p in path.parts):
        raise ValueError(f'unsafe archive member {name!r}')
    return path


def decode_source(data):
    for encoding in ('utf-8-sig', 'cp932', 'gb18030', 'latin1'):
        try:
            return data.decode(encoding)
        except UnicodeError:
            continue
    raise AssertionError('latin1 always decodes')


def sections(text):
    """Preserve duplicate MUGEN keys and locations. Never evaluate source expressions."""
    result = []
    for line_no, raw in enumerate(text.splitlines(), 1):
        line = raw.partition(';')[0].strip()
        if line.startswith('[') and ']' in line:
            result.append({'section': line[1:line.index(']')], 'line': line_no, 'fields': []})
        elif result and '=' in line:
            key, value = line.split('=', 1)
            result[-1]['fields'].append({'key': key.strip().lower(), 'value': value.strip(), 'line': line_no})
    return result


def sound_samples(data):
    if len(data) < 24 or data[:12] != b'ElecbyteSnd\0':
        raise ValueError('invalid SND')
    count, offset = struct.unpack_from('<II', data, 16)
    seen, samples = set(), []
    for _ in range(count):
        if offset in seen or offset < 24 or offset + 16 > len(data):
            raise ValueError('invalid SND linked list')
        seen.add(offset)
        nxt, size, group, index = struct.unpack_from('<IIII', data, offset)
        wav = data[offset + 16:offset + 16 + size]
        if len(wav) != size or wav[:4] != b'RIFF' or wav[8:12] != b'WAVE':
            raise ValueError('invalid WAV payload')
        samples.append((group, index, wav))
        offset = nxt
    return samples


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--downloads', type=Path, default=Path.home() / 'Downloads')
    ap.add_argument('--only', choices=[c[0] for c in CHARACTERS])
    ap.add_argument('--inventory-only', action='store_true')
    args = ap.parse_args()
    for visual_id, fighter_id, name, archive, palette in CHARACTERS:
        if args.only and args.only != visual_id:
            continue
        source = args.downloads / archive
        raw_root = ROOT / 'local-mugen/r17/raw' / visual_id
        records, parsed = [], []
        with zipfile.ZipFile(source) as z:
            if sum(i.file_size for i in z.infolist()) > 512 * 1024 * 1024:
                raise ValueError('archive exceeds extraction bound')
            paths = set()
            for info in z.infolist():
                path = archive_name(info)
                if info.is_dir():
                    continue
                relative = Path(*path.parts)
                if str(relative).casefold() in paths:
                    raise ValueError(f'duplicate extraction path {path}')
                paths.add(str(relative).casefold())
                payload = z.read(info)
                target = raw_root / relative
                target.parent.mkdir(parents=True, exist_ok=True)
                if target.exists() and target.read_bytes() != payload:
                    raise ValueError(f'refusing to overwrite modified original {target}')
                if not target.exists():
                    target.write_bytes(payload)
                records.append({'archiveMember': info.filename, 'path': relative.as_posix(),
                                'bytes': len(payload), 'sha256': digest(payload)})
                if path.suffix.lower() in ('.cns', '.cmd', '.def'):
                    parsed.append({'path': relative.as_posix(), 'sections': sections(decode_source(payload))})
        controllers = Counter(f['value'].lower() for p in parsed for s in p['sections']
                              for f in s['fields'] if f['key'] == 'type'
                              and s['section'].lower().startswith('state '))
        summary = {'fighterId': fighter_id, 'visualId': visual_id, 'displayName': name,
                   'archive': archive, 'archiveSha256': digest(source.read_bytes()),
                   'sourceInfo': [s for p in parsed if p['path'].lower().endswith('.def')
                                  for s in p['sections'] if s['section'].lower() == 'info'],
                   'files': records, 'controllers': dict(sorted(controllers.items())),
                   'stateDefinitions': [{'path': p['path'], 'section': s['section'], 'line': s['line']}
                       for p in parsed for s in p['sections'] if s['section'].lower().startswith('statedef')],
                   'commands': [{'path': p['path'], **s} for p in parsed for s in p['sections']
                                if s['section'].lower() == 'command']}
        save_json(ROOT / 'docs/r17/sources' / f'{visual_id}.json', summary)
        save_json(ROOT / 'local-mugen/r17/parsed' / f'{visual_id}.json', parsed)
        print(f'{visual_id}: {len(records)} files, {len(summary["stateDefinitions"])} states, '
              f'{len(summary["commands"])} commands', flush=True)
        if args.inventory_only:
            continue
        output = ROOT / 'data/characters' / visual_id
        regenerate = False
        if (output / 'manifest.json').exists():
            previous = json.loads((output / 'manifest.json').read_text(encoding='utf-8'))
            if previous['sources']['zip_sha256'] != summary['archiveSha256']:
                raise ValueError('existing visual import came from another archive')
            regenerate = previous['options'].get('palette_policy') != 'character' or previous['options']['palette'] != palette
            if regenerate:
                build_root = (ROOT / 'build').resolve()
                build_root.mkdir(exist_ok=True)
                temporary = Path(tempfile.mkdtemp(prefix=f'r17-{visual_id}-', dir=build_root)).resolve()
                if not temporary.is_relative_to(build_root):
                    raise ValueError('regeneration directory escaped build root')
                try:
                    import_visuals(source, temporary, visual_id, palette, palette_policy='character')
                    if {p.name for p in temporary.glob('atlas-*.png')} != {p.name for p in output.glob('atlas-*.png')}:
                        raise ValueError('palette-only regeneration changed atlas layout')
                    for generated in temporary.iterdir():
                        (output / generated.name).write_bytes(generated.read_bytes())
                finally:
                    # Both resolved paths are checked before this generated-only recursive cleanup.
                    if not temporary.is_relative_to(build_root):
                        raise ValueError('unsafe temporary cleanup path')
                    shutil.rmtree(temporary)
        else:
            import_visuals(source, output, visual_id, palette, palette_policy='character')
        snd = next(raw_root.rglob('*.snd'))
        sample_records = []
        for group, index, wav in sound_samples(snd.read_bytes()):
            target = output / 'audio' / f'{group}-{index}.wav'
            target.parent.mkdir(exist_ok=True)
            if not target.exists() or target.read_bytes() != wav:
                target.write_bytes(wav)
            sample_records.append({'group': group, 'index': index, 'path': f'audio/{target.name}',
                                   'bytes': len(wav), 'sha256': digest(wav)})
        save_json(output / 'sounds.json', sample_records)
        save_json(ROOT / 'docs/r17/sources' / f'{visual_id}-sounds.json', sample_records)


if __name__ == '__main__':
    main()
