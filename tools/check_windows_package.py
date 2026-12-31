"""Fail closed on missing/corrupt authorized resources before installing a staged export.

Checks the PCK itself (not merely the source checkout). The source option also
requires byte-identical gameplay/configuration inputs and compiled assemblies.
Never installs a package or touches a player profile.
"""
import argparse
import hashlib
import json
import mmap
from pathlib import Path
import re
import struct
import subprocess

from verify_tournament import DATA, inventory, write_index, verify as verify_index

from check_windows_super_sparks import read_directory, verify as verify_sparks

TARGET = re.compile(rb'(?m)^path="res://([^"\r\n]+)"\r?$')


def sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def require_tournament_feature(config):
    # Godot 4.7 project.binary settings: ECFG, count, then length-prefixed name and Variant.
    if config[:4] != b"ECFG":
        raise ValueError("Invalid project.binary")
    offset = 4

    def number():
        nonlocal offset
        if offset + 4 > len(config):
            raise ValueError("Truncated project.binary")
        offset += 4
        return struct.unpack_from("<I", config, offset - 4)[0]

    def field():
        nonlocal offset
        length = number()
        if length > len(config) - offset:
            raise ValueError("Invalid project.binary field")
        offset += length
        return config[offset-length:offset]

    found = False
    for _ in range(number()):
        name, value = field(), field()
        if name != b"_custom_features":
            continue
        if found or len(value) < 8:
            raise ValueError("Ambiguous custom features")
        kind, size = struct.unpack_from("<II", value)
        if kind != 4 or size > len(value) - 8 or b"newkof_tournament" not in value[8:8+size].split(b","):
            raise ValueError("Missing newkof_tournament feature")
        found = True
    if not found or offset != len(config):
        raise ValueError("Missing or invalid tournament feature")


def verify(pack, source=None, tournament=False):
    verify_sparks(pack)
    rows = read_directory(pack)
    referenced = set()

    def read(name):
        if name not in rows:
            raise ValueError(f'missing resource: {name}')
        start, length, digest, flags = rows[name]
        data = pack[start:start + length]
        if flags or hashlib.md5(data, usedforsecurity=False).digest() != digest:
            raise ValueError(f'corrupt/unreadable resource: {name}')
        return data

    def resource(name, chain=()):
        name = name.removeprefix('res://')
        if '..' in name.split('/') or name.startswith('/'):
            raise ValueError(f'invalid resource path: {name}')
        if name in chain:
            raise ValueError(f'cyclic resource remap: {name}')
        referenced.add(name)
        if name in rows:
            return read(name)
        for suffix in ('.import', '.remap'):
            if name + suffix in rows:
                targets = TARGET.findall(read(name + suffix))
                if not targets:
                    raise ValueError(f'no imported target: {name + suffix}')
                for target in targets:
                    resource(target.decode(), (*chain, name))
                return None
        raise ValueError(f'missing resource and import/remap: {name}')

    def refs(value):
        if isinstance(value, dict):
            for item in value.values():
                refs(item)
        elif isinstance(value, list):
            for item in value:
                refs(item)
        elif isinstance(value, str) and value.startswith('res://'):
            resource(value)

    if tournament:
        require_tournament_feature(read("project.binary"))
        seen = set()
        for name in rows:
            folded = name.casefold()
            if (folded in seen or "\\" in name or any(part in ("", ".", "..") for part in name.split("/"))
                    or folded.endswith(("/pack.json", ".gd", ".gdc", ".gd.remap", ".gdextension", ".pck"))
                    or "mugenpreview" in folded
                    or folded.startswith("data/imported-characters/") or not (
                        folded.startswith(("data/", "scripts/", "scenes/", ".godot/"))
                        or folded in ("project.binary", "icon.svg", "icon.svg.import", "third_party_notices.txt"))):
                raise ValueError(f"Unexpected tournament PCK entry: {name}")
            seen.add(folded)
        for slot in ("menu", "select", "battle-dawn"):
            resource(f"data/audio/bgm/{slot}.mp3")

    documents = {}
    for name in rows:
        data = read(name)  # verify every entry, including unreferenced audio/maps
        if name.startswith('data/') and name.endswith('.json'):
            documents[name] = json.loads(data.decode('utf-8-sig'))
            refs(documents[name])
    roster = documents['data/roster.json']['characters']
    profiles = {}
    optional_absences = []
    for entry in roster:
        path = entry['fighterPath'].removeprefix('res://')
        fighter = documents[path]
        if fighter['fighterId'] != entry['fighterId']:
            raise ValueError(f'roster/fighter ID mismatch: {path}')
        visual = f"data/characters/{entry['visualId']}"
        binding = documents[visual + '/binding.json']
        manifest = documents[visual + '/manifest.json']
        if binding.get('visualId') != entry['visualId']:
            raise ValueError(f'{visual}: binding visualId mismatch')
        presentations = [value for name,value in documents.items() if name.startswith('data/presentation/')
                         and value.get('fighterId') == entry['fighterId']]
        if len(presentations) != 1 or presentations[0].get('visualId') != entry['visualId']:
            raise ValueError(f'{visual}: missing/ambiguous fighter presentation mapping')
        actions = {item['action']: item for item in manifest['actions']}
        used_actions = set()
        for clip, definition in binding['clips'].items():
            if definition['action'] not in actions:
                # FighterVisual explicitly tests SelfAnimExist for native Back
                # descent: missing AIR5060 continues AIR5050 with its old clock.
                if clip == 'launch_authored_descend_0' and definition['action'] == 5060 and 5050 in actions:
                    optional_absences.append({'visual': visual, 'clip': clip, 'action': 5060,
                                              'behavior': 'retain AIR5050 (native SelfAnimExist contract)'})
                    continue
                raise ValueError(f'{visual}: clip {clip} missing AIR {definition["action"]}')
            used_actions.add(definition['action'])
            if any(type(i) is not int or not 0 <= i < len(actions[definition['action']]['frames'])
                   for i in definition.get('frameSchedule', [])):
                raise ValueError(f'{visual}: invalid frame schedule for {clip}')
        for move in fighter['moves']:
            mapped = binding.get('moves', {}).get(move['moveId'])
            if not mapped or any(mapped.get(phase) not in binding['clips'] for phase in ('Startup','Active','Recovery')):
                raise ValueError(f'{visual}: move has incomplete animation binding: {move["moveId"]}')
            for projectile in move.get('projectiles', []):
                if 'projectile_' + projectile['projectileTypeId'] not in binding['clips']:
                    raise ValueError(f'{visual}: missing projectile sprite: {projectile["projectileTypeId"]}')
        for number in used_actions:
            action = actions[number]
            for frame in action['frames']:
                index = frame.get('sprite_index')
                if index is None:
                    if frame['group'] >= 0 and frame['image'] >= 0:
                        raise ValueError(f'{visual}: missing sprite in AIR {action["action"]}')
                    continue
                if not 0 <= index < len(manifest['sprites']):
                    raise ValueError(f'{visual}: invalid sprite index {index}')
                sprite = manifest['sprites'][index]
                resource(f'{visual}/atlas-{sprite["region"]["page"]:03}.png')
        if source:
            for name in (path, visual + '/binding.json', visual + '/manifest.json'):
                if (source / name).read_bytes() != read(name):
                    raise ValueError(f'source/export mismatch: {name}')
        profiles[entry['fighterId']] = {'moves': len(fighter['moves']), 'hidden': entry['hidden'],
                                      'visualId': entry['visualId']}
    if source:
        for name in documents:
            original = source / name
            if (tournament or original.is_file()) and (not original.is_file() or original.read_bytes() != read(name)):
                raise ValueError(f'source/export mismatch: {name}')
        if tournament:
            for folder in ('stages', 'presentation', 'localization'):
                for file in (source / 'data' / folder).glob('*.json'):
                    if file.relative_to(source).as_posix() not in documents:
                        raise ValueError(f'missing official {folder} data: {file.name}')
    return {'pckEntries': len(rows), 'resourceReferences': len(referenced), 'profiles': profiles,
            'superSparks': 'passed', 'allEntryChecksums': 'passed', 'nativeOptionalAbsences': optional_absences}


def tournament_source(package, source):
    # Keep private authorized art inputs out of Git, but require a clean, identifiable
    # code base. Also compare runtime dependencies, not only the two game assemblies.
    subprocess.run(['git', '-C', str(source), 'diff', '--quiet', 'HEAD', '--'], check=True)
    untracked = subprocess.check_output([
        'git', '-C', str(source), 'ls-files', '--others', '--exclude-standard', '--',
        'scripts', 'scenes', 'core', 'data', 'tools', '*.csproj', '*.props', '*.targets',
    ], text=True)
    if untracked:
        raise ValueError(f'Untracked source inputs in event checkout: {untracked.splitlines()[:5]}')
    build = source / '.godot/mono/temp/bin/ExportRelease/win-x64'
    expected = {f"{DATA}/{path.name}": sha(path) for path in build.iterdir() if path.is_file()}
    actual = {name: digest for name, digest in inventory(package).items() if name.startswith(DATA + '/')}
    if not expected or actual != expected:
        raise ValueError("Tournament runtime files differ from the clean Windows build")
    return subprocess.check_output(['git', '-C', str(source), 'rev-parse', 'HEAD'], text=True).strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('package', type=Path)
    parser.add_argument('--source', type=Path)
    parser.add_argument('--report', type=Path, required=True)
    parser.add_argument('--tournament-lock', type=Path, help='Issue a pinned index after all release checks')
    args = parser.parse_args()
    if args.tournament_lock and not args.source:
        parser.error('A tournament index requires --source')
    if args.tournament_lock and args.report.resolve().is_relative_to(args.package.resolve()):
        parser.error('Keep the verification report outside the tournament package')
    package = args.package.resolve()
    with (package / 'NewKOF.pck').open('rb') as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as pack:
        report = verify(pack, args.source.resolve() if args.source else None, bool(args.tournament_lock))
    names = ['NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
             'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll']
    report['files'] = {name: sha(package / name) for name in names}
    if args.source:
        source = args.source.resolve()
        compiled = {
            'NewKOF.dll': source / '.godot/mono/temp/bin/ExportRelease/win-x64/NewKOF.dll',
            'NewKOF.BattleCore.dll': source / 'core/BattleCore/bin/ExportRelease/net8.0/NewKOF.BattleCore.dll',
        }
        for name, path in compiled.items():
            if not path.is_file() or sha(path) != report['files']['data_NewKOF_windows_x86_64/' + name]:
                raise ValueError(f'compiled source/export assembly mismatch: {name}')
        report['sourceAssemblies'] = 'passed (ExportRelease Windows x64)'
    if args.tournament_lock:
        revision = tournament_source(package, source)
        digest = write_index(package, args.tournament_lock, revision)
        verified = verify_index(package, args.tournament_lock, digest)
        report['tournament'] = {'commit': revision, 'indexSha256': digest, 'files': len(verified['files'])}
        print(f'Tournament index SHA-256 (publish separately): {digest}')
    args.report.parent.mkdir(parents=True, exist_ok=True)
    args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'Package resources passed: {report["pckEntries"]} entries; {len(report["profiles"])} fighters.')


if __name__ == '__main__':
    try:
        main()
    except (ValueError, KeyError, OSError, TypeError, struct.error, subprocess.CalledProcessError) as exc:
        raise SystemExit(f"Package verification failed: {exc}") from exc
