"""Verify exact candidate JSON and preservation of the R18-A and formal baselines."""
import argparse
from copy import deepcopy
import hashlib
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_specials import ROOT, STATES, move_id, read_json, inspect


def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def require(test, message):
    if not test:
        raise AssertionError(message)


def verify(package, baseline):
    audit, _, _ = inspect(ROOT/'local-mugen/terry.zip')
    report = {'sourceZipSha256': audit['zipSha256'], 'profiles': {}, 'files': {}, 'preserved': {}}
    for name in ['NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
                 'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll']:
        report['files'][name] = digest(package/name)
    pck = (package/'NewKOF.pck').read_bytes()
    new_ids = {move_id(s) for s in STATES}
    for mode, expected in [('default', 49), ('mode2', 47)]:
        d = ROOT/f'data/characters/terry98-mvp-d-{mode}'
        f = read_json(d/f'{mode}.fighter.json')
        old = read_json(baseline/f'{mode}.fighter.json')
        clean = deepcopy(f)
        clean['moves'] = [m for m in clean['moves'] if m['moveId'] not in new_ids]
        clean['commands'] = [c for c in clean['commands'] if c['commandId'] not in new_ids]
        for move in clean['moves']:
            move['cancels'] = [r for r in move.get('cancels', []) if r['targetMoveId'] not in new_ids]
            if move.get('reservedCancels') is not None:
                move['reservedCancels'] = [r for r in move['reservedCancels'] if r['commandId'] not in new_ids]
        require(clean == old, f'{mode} modified existing R18-A moves or input data')
        require(len(f['moves']) == expected, 'Unexpected move count')
        old_binding, binding = read_json(baseline/f'{mode}.binding.json'), read_json(d/'binding.json')
        for section, value in old_binding.items():
            if isinstance(value, dict):
                require(all(binding[section][k] == v for k, v in value.items()), f'{mode} old {section} modified')
            else:
                require(binding[section] == value, f'{mode} old binding header modified')
        manifest = read_json(d/'manifest.json')
        report['profiles'][mode] = {'moveCount': expected, 'preservedMoves': len(old['moves']),
            'sourceSha256': manifest['sources'], 'assets': {}, 'json': {}}
        for name in [f'{mode}.fighter.json', 'binding.json', 'manifest.json']:
            path = d/name
            require(path.read_bytes() in pck, f'{mode}/{name} bytes absent from PCK')
            report['profiles'][mode]['json'][name] = digest(path)
        for page in {s['region']['page'] for s in manifest['sprites']}:
            path = d/f'atlas-{page:03}.png'
            report['profiles'][mode]['assets'][path.name] = digest(path)
        for path in sorted((d/'sounds').glob('r18b-*.wav')):
            report['profiles'][mode]['assets'][path.name] = digest(path)
    require(report['profiles']['default']['sourceSha256'] == report['profiles']['mode2']['sourceSha256'], 'Different source fingerprints')
    historical = [('data/characters/terry98-stage32-default', ['default']),
                  ('data/characters/terry98-stage33-mode2', ['mode2']),
                  ('data/imported-characters/terry98-stage28-final', ['default', 'mode2']),
                  ('data/imported-characters/terry98-stage32-tackle-r1', ['default', 'mode2']),
                  ('data/imported-characters/terry98-stage33-wave-r1', ['default', 'mode2']),
                  ('data/imported-characters/terry98-mvp-d-throws-r1', ['default', 'mode2'])]
    report['regressionProfiles'] = {}
    for directory, modes in historical:
        for mode in modes:
            path = ROOT/directory/f'{mode}.fighter.json'
            require(path.is_file(), f'Required regression profile absent: {path}')
            report['regressionProfiles'][str(path.relative_to(ROOT)).replace('\\', '/')] = digest(path)
    roster = ROOT/'data/roster.json'
    require(roster.read_bytes() in pck, 'Roster bytes absent from PCK')
    entries = read_json(roster)['characters']
    require(len(entries) == 6 and sum(e['hidden'] for e in entries) == 4, 'Character visibility changed')
    report['hiddenFighters'] = [e['fighterId'] for e in entries if e['hidden']]
    for name, expected in read_json(baseline.parent/'protected-files.json').items():
        actual = digest(ROOT/name)
        require(actual == expected, f'Protected baseline changed: {name}')
        report['preserved'][name] = actual
    return report


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--package-dir', type=Path, required=True)
    p.add_argument('--baseline-dir', type=Path, default=ROOT/'build/r18b/baseline/profiles')
    p.add_argument('--output', type=Path, required=True)
    a = p.parse_args()
    report = verify(a.package_dir.resolve(), a.baseline_dir.resolve())
    a.output.parent.mkdir(parents=True, exist_ok=True)
    a.output.write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
    print('Verified exact candidate JSON, R18-A preservation, source fingerprints and formal package.')
