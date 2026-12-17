"""Check R18-A source assets, baseline preservation and exact player JSON in a PCK."""
import argparse
from copy import deepcopy
import hashlib
import json
from pathlib import Path
import zipfile

from build_strong_waves import ROOT, ZIP_SHA, read_json


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify(package, baseline):
    def require(value, message):
        if not value:
            raise AssertionError(message)
    archive = ROOT / 'local-mugen/terry.zip'
    require(digest(archive) == ZIP_SHA, 'Unreviewed source archive')
    report = {'package': str(package.relative_to(ROOT)).replace('\\', '/'), 'files': {},
              'sourceData': {}, 'profiles': {}, 'regressionProfiles': {}, 'baselinePreserved': {}}
    for file in ['NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
                 'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll']:
        report['files'][file] = digest(package / file)
    pck = (package / 'NewKOF.pck').read_bytes()
    with zipfile.ZipFile(archive) as z:
        members = {name.lower().replace('\\', '/'): name for name in z.namelist()}
        def raw(name):
            key = next(key for key in members if key.endswith('/' + name.lower()))
            return z.read(members[key])
        profiles = []
        paths = [ROOT / 'data/roster.json']
        for mode, number in [('default', 1010), ('mode2', 1060)]:
            d = ROOT / f'data/characters/terry98-mvp-d-{mode}'
            manifest = read_json(d / 'manifest.json')
            expected = {'zip_sha256': ZIP_SHA}
            for field, name in [('def_sha256', 'Terry-KOF98.def'), ('sff_sha256', 'Terry.sff'),
                                ('air_sha256', 'Terry.air'), ('act_sha256', manifest['options']['palette'])]:
                expected[field] = hashlib.sha256(raw(name)).hexdigest()
            require(manifest['sources'] == expected, mode + ' provenance')
            pages = {sprite['region']['page'] for sprite in manifest['sprites']}
            assets = {f'atlas-{page:03}.png': digest(d / f'atlas-{page:03}.png') for page in sorted(pages)}
            paths += [d / f'{mode}.fighter.json', d / 'binding.json', d / 'manifest.json']
            profile = read_json(d / f'{mode}.fighter.json')
            require(len(profile['moves']) == (45 if mode == 'default' else 43), mode + ' move count')
            old = read_json(baseline / f'{mode}.fighter.json')
            old_binding = read_json(baseline / f'{mode}.binding.json')
            strong = f'TerryPowerWave{number}'
            cleaned = deepcopy(profile)
            cleaned['commands'] = [c for c in cleaned['commands'] if c['commandId'] != strong]
            cleaned['moves'] = [m for m in cleaned['moves'] if m['moveId'] != strong]
            for move in cleaned['moves']:
                move['cancels'] = [r for r in move['cancels'] if r['targetMoveId'] != strong]
                if move.get('reservedCancels') is not None:
                    move['reservedCancels'] = [r for r in move['reservedCancels'] if r['commandId'] != strong]
            require(cleaned == old, mode + ' changed an existing move or command')
            binding = read_json(d / 'binding.json')
            for section, value in old_binding.items():
                if isinstance(value, dict):
                    require(all(binding[section][key] == item for key, item in value.items()), mode + ' existing binding')
                else:
                    require(binding[section] == value, mode + ' existing binding header')
            report['profiles'][mode] = {'sourceSha256': manifest['sources'], 'atlasSha256': assets,
                'moves': len(profile['moves']), 'baselineMovesPreserved': len(old['moves']),
                'baselineFighterSha256': digest(baseline / f'{mode}.fighter.json'),
                'baselineBindingSha256': digest(baseline / f'{mode}.binding.json')}
            profiles.append(manifest['sources'])
        require(profiles[0] == profiles[1], 'Two modes use different source material')
    for path in paths:
        data = path.read_bytes()
        require(data in pck, str(path) + ' bytes absent from PCK')
        report['sourceData'][str(path.relative_to(ROOT)).replace('\\', '/')] = {
            'sha256': hashlib.sha256(data).hexdigest(), 'exactBytesPresentInPck': True}
    roster = read_json(ROOT / 'data/roster.json')['characters']
    hidden = [entry for entry in roster if entry['hidden']]
    require(len(hidden) == 4 and len(roster) == 6, 'Roster visibility changed')
    report['hiddenFighters'] = [entry['fighterId'] for entry in hidden]
    # Guard every local profile referenced by the baseline tests, including conditional legacy tests.
    expected_profiles = [
        ('data/characters/terry98-mvp-d-default', ['default']),
        ('data/characters/terry98-mvp-d-mode2', ['mode2']),
        ('data/characters/terry98-stage32-default', ['default']),
        ('data/characters/terry98-stage33-mode2', ['mode2']),
        ('data/imported-characters/terry98-stage28-final', ['default', 'mode2']),
        ('data/imported-characters/terry98-stage32-tackle-r1', ['default', 'mode2']),
        ('data/imported-characters/terry98-stage33-wave-r1', ['default', 'mode2']),
        ('data/imported-characters/terry98-mvp-d-throws-r1', ['default', 'mode2'])]
    for directory, modes in expected_profiles:
        for mode in modes:
            path = ROOT / directory / f'{mode}.fighter.json'
            report['regressionProfiles'][str(path.relative_to(ROOT)).replace('\\', '/')] = digest(path)
    # Fingerprint the existing formal package without writing to it.
    for path in [ROOT / 'build/windows/NewKOF.exe', ROOT / 'build/windows/NewKOF.pck',
                 ROOT / 'build/windows/data_NewKOF_windows_x86_64/NewKOF.dll',
                 ROOT / 'build/windows/data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll']:
        report['baselinePreserved'][str(path.relative_to(ROOT)).replace('\\', '/')] = digest(path)
    return report


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', type=Path, required=True)
    parser.add_argument('--baseline-dir', type=Path, default=ROOT / 'build/r18a/pre-r18a')
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    report = verify(args.package_dir.resolve(), args.baseline_dir.resolve())
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    print('Verified both source manifests, existing moves/bindings, hidden roster and exact PCK JSON.')
