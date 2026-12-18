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

from check_windows_super_sparks import read_directory, verify as verify_sparks

TARGET = re.compile(rb'(?m)^path="res://([^"\r\n]+)"\r?$')


def sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def verify(pack, source=None):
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
            if original.is_file() and original.read_bytes() != read(name):
                raise ValueError(f'source/export mismatch: {name}')
    return {'pckEntries': len(rows), 'resourceReferences': len(referenced), 'profiles': profiles,
            'superSparks': 'passed', 'allEntryChecksums': 'passed', 'nativeOptionalAbsences': optional_absences}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('package', type=Path)
    parser.add_argument('--source', type=Path)
    parser.add_argument('--report', type=Path, required=True)
    args = parser.parse_args()
    package = args.package.resolve()
    with (package / 'NewKOF.pck').open('rb') as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as pack:
        report = verify(pack, args.source.resolve() if args.source else None)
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
    args.report.parent.mkdir(parents=True, exist_ok=True)
    args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'Package resources passed: {report["pckEntries"]} entries; {len(report["profiles"])} fighters.')


if __name__ == '__main__':
    main()
