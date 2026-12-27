"""Exercise the production atlas path on the actual selected slots. Private output only."""
from pathlib import Path
import argparse
import sys

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent / 'Native'))
from verify import TERRY, SLOTS, read, write, digest, fingerprint, require, guard
from mugen_importer.__main__ import run
from mugen_importer.combat import archive_inputs
from mugen_importer.palette_birth import decode


def verify(archive, work, slot):
    guard(work)
    directory = work / str(slot)
    report = read(directory / 'import-report.json')
    sources, _, missing, origin = archive_inputs(archive, act_request=SLOTS[slot])
    require(not missing and origin['zipSha256'] == report['zipSha256'] == TERRY, 'different archive')
    output = directory / 'art/terry98'
    run(archive, output, 'terry98', sff_suffix=sources.sprite_source[0],
        air_suffix=origin['dependencies']['anim'], def_suffix=origin['definition'],
        palette_policy='source-v1-selected', selected_act=sources.act_selection,
        proved_air_selection=report.get('sourceAirSelection'))
    manifest = read(output / 'manifest.json')
    sites = report['objectBirthProducts']
    palette = sites[0]['palette']
    binding = read(directory / 'binding.json')
    require(not binding['moves'] and sites[0]['clips'] == sites[1]['clips'], 'unexpected binding')
    # The entire atlas comes from the source ZIP. There is no replacement
    # actor or placeholder frame for the source's unrelated missing action.
    binding['clips'].update(sites[0]['clips'])
    write(output / 'binding.json', binding)
    require(manifest['paletteSelection'] == sources.act_selection.receipt() and
            manifest['sources']['act_sha256'] == palette['actSha256'] and
            manifest['sources']['sff_sha256'] == palette['sffSha256'] and
            manifest['localcoord'] == 320, 'wrong atlas provenance')
    sprites = manifest['sprites']
    controls = decode(sources, {(0, 0), (9000, 0)})['sprites']
    claims = palette['sprites'] + controls
    lookup = {(r['group'], r['image']): r for r in claims}
    keys = set()
    for clip in sites[0]['clips'].values():
        action, = [a for a in manifest['actions'] if a['action'] == clip['action']]
        for f in action['frames']:
            key = f['group'], f['image']
            require(lookup[key]['spriteIndex'] == f['sprite_index'], 'wrong AIR lookup')
            keys.add(key)
    require(len(keys) == 9, 'incomplete birth draws')
    pages, summary = {}, []
    for r in claims:
        sprite = sprites[r['spriteIndex']]
        region = sprite['region']
        page = region['page']
        if page not in pages:
            with Image.open(output / f'atlas-{page:03d}.png') as img:
                require(img.mode == 'RGBA', 'wrong atlas format')
                pages[page] = (img.width, img.tobytes())
        width, pixels = pages[page]
        x, y, w, h = (region[k] for k in ('x', 'y', 'w', 'h'))
        require((w, h) == (r['width'], r['height']), 'sprite dimensions')
        rgba = b''.join(pixels[4*((y+i)*width+x):4*((y+i)*width+x+w)] for i in range(h))
        require(digest(rgba) == r['rgbaSha256'] and 255 in rgba[3::4], 'sprite decode mismatch')
        summary.append(dict(group=r['group'], image=r['image'], region=region, rgba=digest(rgba)))
    write(directory / 'visual-check.json', summary)
    receipt = dict(slot=slot, sprites=len(sprites), checked=len(summary), pages=len(pages),
                   imageDigest=fingerprint(summary), unresolvedDiagnostics=len(manifest['diagnostics']))
    write(directory / 'atlas.json', receipt)
    print(receipt)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', required=True, type=Path)
    parser.add_argument('--archives', required=True, type=Path)
    parser.add_argument('--slot', type=int, choices=SLOTS, required=True)
    args = parser.parse_args()
    archive, = [p for p in args.archives.glob('*.zip') if digest(p.read_bytes()) == TERRY]
    verify(archive, args.work.resolve(), args.slot)
