"""Import named visual members from a ZIP without extracting archive paths."""
import argparse
import hashlib
import json
import re
import zipfile
from pathlib import Path
from .air import parse_air
from .atlas import Atlas,DEFAULT_ATLAS_SIZE
from .pcx import decode_pcx, read_act
from .sff import read_sff

def localcoord(definition):
    match = re.search(r'^\s*localcoord\s*=\s*(\d+)', definition.decode('latin1'), re.I | re.M)
    value = int(match.group(1)) if match else 320
    if not 1 <= value <= 8192:
        raise ValueError('invalid localcoord width')
    return value

def member(archive, suffix, required=True):
    matches = [i for i in archive.infolist() if i.filename.lower().endswith(suffix.lower()) and not i.is_dir()]
    if not matches and not required:
        return None
    if len(matches) != 1:
        raise ValueError(f'expected one ZIP member ending in {suffix}, found {len(matches)}')
    info = matches[0]
    if info.file_size > 128 * 1024 * 1024:
        raise ValueError(f'ZIP member too large: {suffix}')
    return archive.read(info)

def run(zip_path, output, character, act='act/act01.act', atlas_size=DEFAULT_ATLAS_SIZE,
        sff_suffix='.sff', air_suffix='.air', def_suffix='.def', palette_policy='legacy',selected_act=None, *, verified_width=None, proved_air_selection=None, proved_sff_selection=None, reaction_bindings=False):
    if not re.fullmatch(r'[a-z0-9_-]+', character):
        raise ValueError('character ID must contain only lowercase ASCII letters, digits, _ or -')
    if verified_width is not None and (type(verified_width) is not int or not 1 <= verified_width <= 8192):
        raise ValueError('invalid verified source width')
    if atlas_size < 32 or atlas_size > 4096:
        raise ValueError('atlas size must be between 32 and 4096')
    if palette_policy not in ('legacy', 'character','source-v1-selected'):
        raise ValueError('unknown SFF palette policy')
    if (palette_policy=='source-v1-selected')!=(selected_act is not None):
        raise ValueError('selected SFF palette policy requires resolved DEF ACT provenance')
    if output.exists() and any(output.iterdir()):
        raise ValueError('output directory must be empty to avoid stale generated files')
    output.mkdir(parents=True, exist_ok=True)
    archive_digest = hashlib.sha256()
    with zip_path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            archive_digest.update(chunk)
    with zipfile.ZipFile(zip_path) as archive:
        sff_bytes = member(archive, sff_suffix)
        air_bytes = member(archive, air_suffix)
        def_bytes = member(archive, def_suffix)
        if selected_act is not None:
            act=selected_act.member
            act_bytes=archive.read(act)
            if act_bytes!=selected_act.contents:
                raise ValueError('selected ACT source changed before atlas decode')
        else:
            act_bytes = member(archive, act) if act else None
    act_palette = read_act(act_bytes) if act_bytes else None
    sprites = read_sff(sff_bytes)
    if selected_act is not None:
        from .act_selection import sff_v1_base_slots
        bank_ids,recolored=sff_v1_base_slots(sprites)
    character_palette = None
    if palette_policy == 'character' and act_palette is not None:
        first_body = next((s for s in sprites if (s.group, s.image) == (0, 0)), None)
        if first_body is None or first_body.linked_to is not None or first_body.same_palette:
            raise ValueError('character palette policy requires an independent 0,0 sprite')
        character_palette = decode_pcx(first_body.pcx).palette
    air_text=air_bytes.decode('latin1')
    if proved_air_selection is not None:
        from .combat import decode
        from .air import select_equivalent_air_blocks
        air_text,actual_selection=select_equivalent_air_blocks(decode(air_bytes))
        if actual_selection is None or actual_selection!=proved_air_selection:
            raise ValueError('AIR selection receipt does not match the original archive')
    proved_unused=set()
    if proved_sff_selection is not None:
        from .combat import decode
        from .sff import prove_unreferenced_first_keys
        # Match the actual archived source, not the default Latin-1 visual
        # decoder's projection when the unified importer used another encoding.
        source_air=air_text if proved_air_selection is not None else decode(air_bytes)
        actual=prove_unreferenced_first_keys(sprites,source_air)
        if actual is None or actual!=proved_sff_selection:
            raise ValueError('SFF selection receipt does not match the original archive')
        proved_unused={(r['group'],r['image']) for r in actual['keys']}
        air_text=source_air
    actions, diagnostics = parse_air(air_text)
    atlas = Atlas(output, atlas_size)
    records, keys, shared_palette = [], {}, None
    for i, sprite in enumerate(sprites):
        key = (sprite.group, sprite.image)
        if key in keys:
            if key not in proved_unused:
                diagnostics.append(f'duplicate sprite {key[0]},{key[1]} at {i}; first index {keys[key]} used')
        else:
            keys[key] = i
        if sprite.linked_to is not None:
            region = records[sprite.linked_to]['region']
        else:
            if palette_policy == 'legacy':
                palette = (act_palette or shared_palette) if sprite.same_palette else None
                image = decode_pcx(sprite.pcx, palette)
                if not sprite.same_palette:
                    shared_palette = image.palette
            elif selected_act is not None:
                native=decode_pcx(sprite.pcx,shared_palette if sprite.same_palette else None)
                shared_palette=native.palette
                image=decode_pcx(sprite.pcx,act_palette) if bank_ids[i] in recolored else native
            else:
                # Sharing follows the preceding independent PCX palette bank. ACT replaces
                # the character bank, including its first independent 0,0 frame. Independent
                # effect banks keep their own colors, including their shared successors.
                native = decode_pcx(sprite.pcx, shared_palette if sprite.same_palette else None)
                shared_palette = native.palette
                image = decode_pcx(sprite.pcx, act_palette) if character_palette is not None and native.palette == character_palette else native
            region = atlas.add(image)
        records.append({'index': i, 'group': sprite.group, 'image': sprite.image,
                        'origin_x': sprite.x, 'origin_y': sprite.y, 'link': sprite.linked_to,
                        'same_palette': sprite.same_palette, 'region': region})
    atlas.flush()
    for action in actions:
        for index, frame in enumerate(action['frames']):
            key = (frame['group'], frame['image'])
            frame['sprite_index'] = keys.get(key) if key[0] >= 0 and key[1] >= 0 else None
            if frame['sprite_index'] is None and key[0] >= 0 and key[1] >= 0:
                diagnostics.append(f"action {action['action']} frame {index}: missing sprite {key[0]},{key[1]}")
    digest = lambda b: hashlib.sha256(b).hexdigest() if b is not None else None
    manifest = {'format': 1, 'importer': '0.2', 'character': character, 'localcoord': localcoord(def_bytes) if verified_width is None else verified_width,
                'sources': {'zip_sha256': archive_digest.hexdigest(), 'sff_sha256': digest(sff_bytes), 'air_sha256': digest(air_bytes),
                            'act_sha256': digest(act_bytes), 'def_sha256': digest(def_bytes)},
                'options': {'palette': act, 'atlas_size': atlas.size, 'sff_suffix': sff_suffix,
                            'air_suffix': air_suffix, 'def_suffix': def_suffix},
                'sprites': records, 'actions': actions, 'diagnostics': diagnostics}
    if proved_air_selection is not None:
        manifest['sourceAirSelection']=proved_air_selection
    if proved_sff_selection is not None:
        manifest['sourceSffSelection']=proved_sff_selection
    if selected_act is not None:
        manifest['paletteSelection']=selected_act.receipt()
    if palette_policy != 'legacy':
        manifest['importer'] = '0.3'
        manifest['options']['palette_policy'] = palette_policy
    (output / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=True, indent=2) + '\n', encoding='utf8', newline='\n')
    if reaction_bindings:
        from .reaction_bindings import from_archive
        report = from_archive(zip_path, manifest, def_suffix)
        binding = dict(schemaVersion=2, visualId=character, scale=1,
                       clips=report['clips'], states=report['states'])
        for name, value in [('reaction-report.json', report), ('binding.json', binding)]:
            (output / name).write_text(json.dumps(value, indent=2) + '\n', encoding='utf8', newline='\n')
    print(f'{len(sprites)} sprites, {sum(s.linked_to is not None for s in sprites)} links, '
          f'{len(actions)} actions, {sum(len(a["frames"]) for a in actions)} frames; '
          f'{len(diagnostics)} diagnostics, {atlas.page+1} atlas pages')

def main():
    import sys
    if "--action-bank" in sys.argv[1:]:
        from .action_bank import main as actions
        return actions()
    if "--command-bank" in sys.argv[1:]:
        from .command_bank import main as commands
        return commands()
    if "--bound-capture" in sys.argv[1:]:
        from .bound_capture import main as capture
        return capture()
    if "--admitted-route" in sys.argv[1:]:
        from .admitted_route import main as admitted
        return admitted()
    if {"--root-throw-1500", "--root-throw-800"}.intersection(sys.argv[1:]):
        # Separate opt-in mode. It neither decodes nor publishes visual assets.
        from .root_throw import main as throws
        return throws()
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('zip_path', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--character', required=True)
    parser.add_argument('--act', default='act/act01.act', help='ZIP suffix, or empty for embedded palette')
    parser.add_argument('--sff', default='.sff', help='unique ZIP member suffix')
    parser.add_argument('--air', default='.air', help='unique ZIP member suffix')
    parser.add_argument('--def-file', default='.def', help='unique ZIP member suffix')
    parser.add_argument('--atlas-size', type=int, default=DEFAULT_ATLAS_SIZE)
    parser.add_argument('--palette-policy', choices=['legacy', 'character'], default='legacy')
    parser.add_argument('--reaction-bindings', action='store_true',
                        help='emit proven preview reaction clips and a separate source gap report')
    args = parser.parse_args()
    run(args.zip_path, args.output, args.character, args.act, args.atlas_size,
        args.sff, args.air, args.def_file, args.palette_policy, reaction_bindings=args.reaction_bindings)

if __name__ == '__main__':
    main()
