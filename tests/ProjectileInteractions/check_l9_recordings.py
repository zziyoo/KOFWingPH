"""Exercise the offline whitelist with explicitly pinned public test recordings."""
import argparse
import json
from pathlib import Path
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/AiPolicies/Recordings'))
from check_priority import PINS, check, digest, snapshot, verify


def run(dll, positive, mixed, pins, work):
    def fixture(path, name, pin):
        check(not path.is_symlink() and path.is_file() and path.stat().st_size < 1_000_000,
              'expected synthetic recording')
        data = path.read_bytes()
        check(digest(data) == pin and data[:20] == struct.pack('<4s4i', b'NKMR', 1, 23, 60, 30)
              and digest(data[:-32]) == data[-32:].hex().upper(), 'unexpected NKMR or checksum')
        config = 20
        for actor in (b'ContactGroupExampleA', b'ContactGroupExampleB', b'compat-arena'):
            check(data[config:config+1+len(actor)] == bytes([len(actor)]) + actor, 'different arena or actors')
            config += 1 + len(actor)
        check(data[config+64:config+72] == struct.pack('<I4B', 1337, 2, 5, 99, 255), 'different rules')
        setup = data[config:config+64].decode('ascii')
        check(len(setup) == 64 and all(c in '0123456789ABCDEF' for c in setup), 'missing setup')
        (work / name).write_bytes(data)
        return dict(file=name, sha256=pin, setupSha256=setup, split='test')

    def invoke(command, name, *, reject=False):
        before = snapshot(work)
        proc = subprocess.run(['dotnet', dll, command, work / name], cwd=work, stdin=subprocess.DEVNULL,
                              capture_output=True, timeout=180)
        check(snapshot(work) == before, 'CLI modified the selection')
        if reject:
            # Pin conflicts have a different error. A valid first entry must
            # not yield a partial index when the second profile is unknown.
            check(proc.returncode == 2 and not proc.stdout and
                  proc.stderr.strip() == b'Invalid arguments, model or replay.', 'expected profile rejection')
        else:
            check(proc.returncode == 0, 'whitelist control failed')
        return proc.stdout

    def index(entries, *, reject=False):
        (work / 'manifest.json').write_text(json.dumps(dict(version=1, files=entries)), encoding='utf8')
        return invoke('dataset-index', 'manifest.json', reject=reject)

    first = fixture(positive, 'first.nkmr', PINS['first'][0])
    control = invoke('read-recording', first['file'])
    report = json.loads(control)
    expected = json.loads((ROOT / 'docs/ai-l8-priority/summary.json').read_bytes())['fixtures']['first']
    check(verify('first', report) == expected, 'priority evaluation drift')
    weights = report['rewards']['weights']
    check(len(weights) == 14 and not any(weights.values()), 'nonzero default weights')
    baseline = index([first])
    doc = json.loads(baseline)
    check(doc['weightsSha256'] == report['rewards']['weightsSha256'] and
          [(p['split'], p['samples']) for p in doc['partitions']] ==
          [('train', 0), ('validation', 0), ('test', 2152)], 'unexpected control samples')
    for seat, pin in enumerate(pins, 1):
        name = f'mixed-p{seat}.nkmr'
        candidate = fixture(mixed / name, name, pin.upper())
        check(candidate['setupSha256'] not in {p[1] for p in PINS.values()}, 'unexpected priority setup')
        invoke('read-recording', name, reject=True)
        index([first, candidate], reject=True)
        index([candidate, first], reject=True)
    check(invoke('read-recording', first['file']) == control and index([first]) == baseline,
          'control changed after rejection')
    return dict(verifiedSamples=2152, directRejections=2, mixedIndexRejections=4,
                weightsSha256=doc['weightsSha256'], indexSha256=doc['indexSha256'])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('dll', type=Path)
    parser.add_argument('--first', type=Path, required=True, help='pinned public 3/1 control')
    parser.add_argument('--mixed', type=Path, required=True, help='NEWKOF_PROJECTILE_L9_EXPORT directory')
    parser.add_argument('--sha256', nargs=2, required=True, metavar=('P1', 'P2'), help='pins from the two fixture tests')
    args = parser.parse_args()
    with TemporaryDirectory() as folder:
        print(json.dumps(run(args.dll.resolve(), args.first, args.mixed, args.sha256, Path(folder)), sort_keys=True))
