"""Build private, compile-only manifests from the five authorized, pinned ZIPs."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path, PurePosixPath
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'tools/R19E'))
import batch_import_audit as batch
from mugen_importer.source_ir import build_ir

TERRY = 'Terry98'
TERRY_ARCHIVE = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
TERRY_DEF = 'eb6507b8e5fed6e4f71107a539616c7c6f0d4a568e67f7b9c8fc5cd7445471d7'
R17 = ('clone-zero-2000', 'kyo-orochi', 'rugal-2002', 'krizalid')


def read(path):
    return json.loads(path.read_bytes())


def save(path, data):
    with path.open('x', encoding='ascii', newline='\n') as stream:
        json.dump(data, stream, sort_keys=True, indent=2, ensure_ascii=True)
        stream.write('\n')


def inventory():
    yield TERRY, TERRY_ARCHIVE, TERRY_DEF, ROOT / 'tools/MugenImporter/profiles/terry98.binding.json', None
    for slug in R17:
        record = read(ROOT / f'docs/r17/sources/{slug}.json')
        definition, = [row for row in record['files'] if row['path'].lower().endswith('.def')]
        binding = ROOT / f'tools/R17/profiles/{slug}.binding.json'
        yield record['fighterId'], record['archiveSha256'], definition['sha256'], binding, record


def verify(path, record, def_sha):
    # Check every member without extracting it. The DEF basename stays local.
    # R17's normalized 'path' decodes non-UTF8 names as GB18030. New Python
    # versions can also honor Unicode path extras, unlike the old 'archiveMember'.
    with zipfile.ZipFile(path, metadata_encoding='gb18030' if record else None) as archive:
        files = [info for info in archive.infolist() if not info.is_dir()]
        definition, = [info for info in files if info.filename.lower().endswith('.def')]
        if hashlib.sha256(archive.read(definition)).hexdigest() != def_sha:
            raise ValueError('DEF fingerprint mismatch')
        if record:
            expected = Counter((item['path'], item['bytes'], item['sha256'])
                               for item in record['files'])
            actual = Counter((info.filename, info.file_size, hashlib.sha256(archive.read(info)).hexdigest())
                             for info in files)
            if expected != actual:
                raise ValueError('R17 member inventory mismatch')
        elif archive.testzip() is not None:
            raise ValueError('invalid member CRC')
        return PurePosixPath(definition.filename.replace('\\', '/')).name, len(files)


def diagnostic_policy(profile, reference_layout=False):
    policy = read(ROOT / 'tests/fixtures/generic-import/policy.json')
    native = read(ROOT / 'tools/R19D/native-combat-policy.json')
    native.pop('note')
    # action_profile.load_adapter_inputs expects three peer keys. Preserve
    # compare_whole_coverage's nested layout only for the original reproduction.
    if reference_layout:
        policy['attack'] = native
    else:
        policy.update(native)
    binding = read(profile)
    for key in ('moves', 'moveSounds', 'effects'):
        binding.pop(key, None)
    policy['binding'] = binding
    return policy


def diagnostic_domain(mode):
    domain = read(ROOT / 'tests/fixtures/whole-import/domain.json')
    domain.update(entryPostures=['S', 'C', 'A'], nativeTerminals={}, sourceObjects={'schemaVersion': 2})
    if mode == 'ordered':
        domain['routeModel'] = 'E3'
    if mode == 'neutral':
        domain.update(entryPostures=['S'], nativeTerminals={'0': 'Standing'}, rootNeutralState=0)
    return domain


def prepare(directory, work, reference_layout):
    if not work.resolve().is_relative_to((ROOT / 'build').resolve()):
        raise ValueError('private files must stay under build/')
    archives = {batch.digest(path): path.resolve() for path in directory.iterdir()
                if path.suffix.lower() == '.zip' and not path.is_symlink() and path.is_file()}
    cases = []
    for label, sha, def_sha, profile, record in inventory():
        if sha not in archives:
            raise ValueError(f'{label}: pinned archive required')
        path = archives[sha]
        definition, count = verify(path, record, def_sha)
        cases.append((label, path, sha, definition, profile))
        print(f'{label}: {count} verified members, ZIP {sha}, DEF {def_sha}')

    work.mkdir(parents=True, exist_ok=False)
    manifests = {'standard': [], 'ordered': []}
    if not reference_layout:
        manifests['neutral'] = []
    for label, path, sha, definition, profile in cases:
        policy = f'{label}.policy.json'
        save(work / policy, diagnostic_policy(profile, reference_layout))
        for mode, rows in manifests.items():
            if mode == 'neutral':
                source, air, _, _ = batch.archive_inputs(path, definition)
                if sum(s['number'] == 0 for s in build_ir(source, air)['states']) != 1:
                    continue  # never supply a native stand-in for a missing source zero
            domain = f'{label}.{mode}.domain.json'
            save(work / domain, diagnostic_domain(mode))
            rows.append(dict(caseId=label, archive=path.as_posix(), archiveSha256=sha,
                             defFile=definition, policy=policy, sourceDomain=domain))
    for mode, rows in manifests.items():
        save(work / f'{mode}.json', dict(schemaVersion=1, cases=rows))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archives', type=Path, required=True)
    parser.add_argument('--work', type=Path, required=True)
    parser.add_argument('--reference-layout', action='store_true', help='reproduce the nested comparison policy')
    args = parser.parse_args()
    prepare(args.archives, args.work, args.reference_layout)
