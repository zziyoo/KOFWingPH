"""Rebuild five archives in scratch space and exercise all four R17 previews.

python tools/R17/recheck_bindings.py --godot <Godot .NET console executable>
Use --downloads for the archive directory including terry.zip. No game export is required.
"""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import tempfile
from unittest.mock import patch

from PIL import Image
import build_profiles as profiles
import import_characters as source
from import_characters import ROOT, digest
from mugen_importer.reaction_bindings import from_archive


TERRY = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
# Ordered atlas digests from the existing legacy Terry import (2048, act01).
TERRY_PAGES = (
    '3d3e672ff04b51bb15ccce59194e45f3e2f98c64fc3f69a4a509b4b71369e6c0',
    '2e1bae3131de9359ebe7ca8f682a91f00ba50eaac9509d3d332e2016ff50690a',
    '91108306d4c4c85adb5d017e09e072f8e96585a744dc9559c2129aa904e44dae',
    'dffa6cea9e2f0a47b13667c285a880cf043e62cc4a3d21d70290f51c584dca58',
    '676724bde1abe98d8f019d0e786da464a00059c9c0050e55c7300c8edac38afe',
    '3684946611d3235f3610e8b75cd2185c598aa1e2dce9f70fa2f4846871a8a70b',
    '35a870925d23cd701157786f265d4fe3b11e1a44648523866181419e2ec8d4ef',
    'eb5fa9e236033cf7aa2f1b9d64f92ab98770d0901d1fbfbd2443d20c562d6120',
)


def read(path):
    return json.loads(path.read_text(encoding='utf8'))


def require(condition, context):
    if not condition:
        raise ValueError(context)


def check_assets(scratch, visual, fighter):
    directory = scratch / 'data/characters' / visual
    manifest = read(directory / 'manifest.json')
    binding = read(directory / 'binding.json')
    for path in (Path('data/characters') / visual / 'binding.json',
                 Path('tools/R17/profiles') / f'{visual}.binding.json',
                 Path('data/presentation') / f'{fighter}.json',
                 Path('docs/r17/sources') / f'{visual}.json',
                 Path('docs/r17/sources') / f'{visual}-sounds.json'):
        require(read(scratch / path) == read(ROOT / path), f'rebuild mismatch: {path}')

    # Compare the entire atlas, audio and AIR/SFF inventory with frozen R17.
    # E20 counts physical lines in AIR. Only the diagnostic line number changed.
    for entry in read(ROOT / 'docs/r17/resources' / f'{visual}.json')['files']:
        path = directory / entry['path']
        if path.name in ('fighter.json', 'binding.json'):
            continue
        payload = path.read_bytes()
        if visual == 'krizalid' and path.name == 'manifest.json':
            payload = payload.replace(b'line 5263: duplicate action 7060', b'line 5283: duplicate action 7060')
        require(digest(payload) == entry['sha256'], f'resource mismatch: {path}')

    listed = read(ROOT / 'docs/r17/resources' / f'{visual}.json')['files']
    require({p.name for p in directory.glob('atlas-*.png')} ==
            {e['path'] for e in listed if e['path'].startswith('atlas-')}, 'atlas page set changed')
    keys = {}
    for i, sprite in enumerate(manifest['sprites']):
        keys.setdefault((sprite['group'], sprite['image']), i)
    actions = manifest['actions']
    missing = blanks = 0
    for action in actions:
        for frame in action['frames']:
            expected = keys.get((frame['group'], frame['image']))
            require(frame['sprite_index'] == expected, (visual, action['action'], frame))
            if min(frame['group'], frame['image']) < 0:
                blanks += 1
            elif expected is None:
                missing += 1
    for name, clip in binding['clips'].items():
        matches = [a for a in actions if a['action'] == clip['action']]
        require(len(matches) == 1 and matches[0]['frames'] and
                all(f['sprite_index'] is not None for f in matches[0]['frames']), (visual, name))

    # Lowest opaque pixel in source coordinates, inclusive. A shared ground
    # origin does not imply every authored boot or coat hem ends on row zero.
    bottoms = {'rugal-2002': {47: [0, 0], 151: [0]},
               'kyo-orochi': {47: [0, 0], 151: [5], 152: [-45]},
               'clone-zero-2000': {47: [0, 0, 0, 0], 151: [0]},
               'krizalid': {47: [3], 151: [0], 152: [-64]}}[visual]
    by_id = {a['action']: a for a in actions}
    if visual == 'rugal-2002':
        frame, = by_id[152]['frames']
        require((frame['group'], frame['image'], frame['sprite_index']) == (9999, 0, None)
                and 'air_guard' not in binding['clips'], 'Rugal AIR 152 is unresolved')
    for number, expected in bottoms.items():
        rows = []
        for frame in by_id[number]['frames']:
            sprite = manifest['sprites'][frame['sprite_index']]
            r = sprite['region']
            require(not frame['flip'], (visual, number, frame))
            x, y = r['x'], r['y']
            with Image.open(directory / f"atlas-{r['page']:03}.png") as atlas:
                bounds = atlas.crop((x, y, x+r['w'], y+r['h'])).getchannel('A').getbbox()
            require(bounds, f'{visual} empty AIR {number}')
            rows.append(frame['y'] - sprite['origin_y'] + bounds[3] - 1)
        require(rows == expected, (visual, number, rows))
    print(f"{visual}: {len(manifest['sprites'])} sprites, {len(actions)} AIR blocks, "
          f"{len(binding['clips'])} complete clips, {missing} missing and {blanks} blank unbound frames", flush=True)


def evidence(scratch, downloads):
    reports = {}
    for visual, fighter, _, archive, _ in [*source.CHARACTERS, ('terry98', 'Terry98', '', 'terry.zip', '')]:
        directory = scratch / 'data/characters' / visual
        manifest = read(directory / 'manifest.json')
        report = from_archive(downloads / archive, manifest)
        pages = [digest(p.read_bytes()) for p in sorted(directory.glob('atlas-*.png'))]
        report.update(atlasSha256=pages, sprites=len(manifest['sprites']), blocks=len(manifest['actions']),
                      frames=sum(len(a['frames']) for a in manifest['actions']))
        if visual == 'terry98':
            require(report['sourceSha256'] == TERRY and tuple(pages) == TERRY_PAGES, 'Terry archive or atlas')
        else:
            check_assets(scratch, visual, fighter)
            binding = read(directory / 'binding.json')
            report['previewClips'] = len(binding['clips'])
            require(all(binding['clips'].get(k) == v for k, v in report['clips'].items()), visual)
            require(not set(report['rejected']).intersection(binding['clips']), visual)
        reports[visual] = report
    return reports


def verify_probe(output):
    for visual, clips, samples in [('rugal-2002', 29, 1692), ('kyo-orochi', 31, 1202),
                                    ('krizalid', 31, 1498), ('clone-zero-2000', 29, 1606)]:
        require(f'{visual} clips={clips} samples={samples}' in output.splitlines(), visual)
    require('R19_BINDINGS_PASS' in output.splitlines(), 'probe did not run')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--downloads', type=Path, default=Path.home() / 'Downloads')
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--evidence', type=Path, help='optional sanitized JSON output')
    args = parser.parse_args()
    build = ROOT / 'build'
    build.mkdir(exist_ok=True)
    probe = ROOT / 'tests/GodotHudAcceptance/R19BindingProbe'
    with tempfile.TemporaryDirectory(dir=build, prefix='r19-binding-') as temp:
        scratch = Path(temp)
        for visual, fighter, name, archive, _ in source.CHARACTERS:
            require(digest((args.downloads / archive).read_bytes()) == profiles.APPROVED[visual], archive)
            with patch.object(source, 'ROOT', scratch), patch.object(profiles, 'ROOT', scratch), \
                    patch.object(sys, 'argv', ['import_characters', '--only', visual, '--downloads', str(args.downloads)]):
                source.main()
                profiles.build(visual, fighter, name, args.downloads)
        terry = args.downloads / 'terry.zip'
        require(digest(terry.read_bytes()) == TERRY, 'terry.zip')
        source.import_visuals(terry, scratch / 'data/characters/terry98', 'terry98', reaction_bindings=True)
        reports = evidence(scratch, args.downloads)
        subprocess.run(['dotnet', 'build', 'NewKOF.csproj',
                        '-p:NuGetAudit=false', '-p:UseSharedCompilation=false',
                        f'-p:CustomAfterMicrosoftCommonTargets={probe}.targets'], cwd=ROOT, check=True)
        result = subprocess.run([args.godot.resolve(), '--headless', '--log-file', str(scratch / 'engine.log'), '--path', str(ROOT), '--quit-after', '30',
                                 'res://tests/GodotHudAcceptance/R19BindingProbe.tscn', '--',
                                 f'res://build/{scratch.name}/data/characters/'],
                                cwd=ROOT, stdout=subprocess.PIPE, text=True, encoding='utf8', errors='replace')
        print(result.stdout)
        result.check_returncode()
        verify_probe(result.stdout)
        if args.evidence:
            source.save_json(args.evidence, reports)


if __name__ == '__main__':
    main()
