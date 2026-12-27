"""Run all importer tests. Restore only the four historical adapter tests' data root."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import unittest

from legacy_assets import HISTORICAL, ROOT, TEST, prepare

PARTS = 8
ZIP = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'


def require(ok, message):
    if not ok:
        raise ValueError(message)


def audit(work, original, archives):
    destination = work / 'audit'
    archive, = [p for p in archives.glob('*.zip') if hashlib.sha256(p.read_bytes()).hexdigest() == ZIP]
    reference = original / 'data/imported-characters'
    target = destination / 'data/imported-characters'
    (destination / 'local-mugen').mkdir(parents=True)
    shutil.copyfile(archive, destination / 'local-mugen/terry.zip')
    for folder in ['terry98'] + [f'terry98-stage{i}-final' for i in range(24, 31)]:
        (target / folder).mkdir(parents=True)
        for path in (reference / folder).iterdir():
            if path.is_file() and (path.suffix == '.json' or (folder == 'terry98' and path.suffix == '.png')):
                shutil.copyfile(path, target / folder / path.name)
    manifest = json.loads((target / 'terry98/manifest.json').read_bytes())
    require(manifest['sources']['zip_sha256'] == ZIP, 'legacy manifest belongs to a different archive')
    # The live checkout intentionally keeps the newer mainline actor. Never
    # rewrite that binding or weaken the installed asset verifier to make it pass.
    prepare(work / 'r19c', original)
    require((work / 'r19c' / TEST).read_bytes() == (ROOT / TEST).read_bytes(), 'copied asset test differs')


def enumerate_tests(suite):
    for item in suite:
        if isinstance(item, unittest.TestSuite):
            yield from enumerate_tests(item)
        else:
            yield item


def fingerprint(ids):
    return hashlib.sha256(('\n'.join(sorted(ids)) + '\n').encode('utf-8')).hexdigest()


def run(work, part):
    os.environ['NEWKOF_TERRY_AUDIT'] = str(work / 'audit')
    require(Path(os.environ['R19_ROOT_THROW_ARCHIVE']).is_file() and
            (work / 'audit/local-mugen/terry.zip').is_file(), 'original authorizations required')
    folder = ROOT / TEST.parent
    tests = list(enumerate_tests(unittest.defaultTestLoader.discover(folder)))
    require(not unittest.defaultTestLoader.errors and len(tests) == len(set(t.id() for t in tests)), 'test inventory')
    frozen = [test for test in tests if test.id().startswith(TEST.stem + '.')]
    remaining = [test for test in tests if test not in frozen]
    require(len(frozen) == 4, 'historical resource contract changed')
    modules = sorted(set(t.id().split('.')[0] for t in remaining))
    chosen = set(modules[part::PARTS]) if part < PARTS else set()
    batch = [test for test in remaining if test.id().split('.')[0] in chosen] if chosen else frozen
    require(batch and (part == PARTS) == (batch == frozen), 'missing partition')
    if part == PARTS:
        # New interpreter, identical discovery path relative to the original
        # three pinned inputs. The importer itself is always the current one.
        staged = work / 'r19c' / TEST
        require(staged.read_bytes() == (ROOT / TEST).read_bytes(), 'archived test body changed')
        run = subprocess.run([sys.executable, '-B', '-m', 'unittest', 'discover', '-s', staged.parent,
                              '-p', TEST.name, '-v'], cwd=ROOT, capture_output=True, text=True)
        print(run.stdout + run.stderr)
        require(run.returncode == 0 and 'Ran 4 tests' in run.stderr and run.stderr.rstrip().endswith('OK'),
                'historical asset verification')
    else:
        result = unittest.TextTestRunner(verbosity=2).run(unittest.TestSuite(batch))
        require(result.wasSuccessful() and not (result.skipped or result.expectedFailures or result.unexpectedSuccesses)
                and result.testsRun == len(batch), 'incomplete importer tests')
    receipt = dict(inventory=fingerprint(t.id() for t in tests), total=len(tests),
                   tests=[t.id() for t in batch], inputRevision=HISTORICAL if part == PARTS else 'current')
    (work / f'tests-{part}.json').write_text(json.dumps(receipt), encoding='ascii')
    print('Passed partition', part, len(batch), 'of', len(tests), flush=True)


def verify(work):
    parts = [json.loads((work / f'tests-{i}.json').read_bytes()) for i in range(PARTS+1)]
    ids = [test for batch in parts for test in batch['tests']]
    digest = fingerprint(ids)
    require(len(ids) == len(set(ids)) and all(b['inventory'] == digest and b['total'] == len(ids) for b in parts)
            and [b['inputRevision'] for b in parts] == ['current'] * PARTS + [HISTORICAL], 'test partition drift')
    return dict(count=len(ids), current=len(ids) - 4, adapterInputs=HISTORICAL, historical=4, inventory=digest)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', type=Path, required=True)
    parser.add_argument('--original', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--part', type=int, choices=range(PARTS+1))
    args = parser.parse_args()
    directory = args.work.resolve()
    require(directory.drive.lower() == 'd:' and shutil.disk_usage('D:/').free > 3 * 1024**3 + 128 * 1024**2,
            'private D: inputs and 3 GiB reserve')
    if args.original and args.archives:
        audit(directory, args.original, args.archives)
    elif args.part is not None:
        run(directory, args.part)
    else:
        print(verify(directory))
