"""Recheck private native captures with the original E5 observers, without recapturing."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]
E5 = '2e9e83406b8bd69fa7ef22ecfd5eac4c9868ed8e'
DOC = Path('docs/clone-zero-import')
TOOLS = Path('tools/CloneZero')
sys.path.insert(0, str(ROOT / TOOLS))

import build_hidden
import hidden_source


def require(ok, message):
    if not ok:
        raise ValueError(message)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def check_space(work):
    for location in (ROOT, work):
        require(shutil.disk_usage(location).free >= 3 * 1024**3, f'Less than 3 GiB free on {location}')


def prepare(work, build, archive):
    # Keep all writes, including the original scripts' temporary KFM stages, in work.
    def pinned(path):
        return subprocess.check_output(['git', 'show', f'{E5}:{path.as_posix()}'], cwd=ROOT)

    def install(relative, data):
        target = work / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)

    inputs = {}
    documents = ('state1000.json', 'state1000.csv', 'state1000-joint.json',
                 'state1000-route.json', 'state9001-native.json')
    files = [DOC / name for name in documents] + [
        TOOLS / 'State1000Route/route.json', TOOLS / 'State1000Route/settlement.json',
        TOOLS / 'State1000Route/CloneZero2000.json', Path('tests/BattleCore.Tests/Fixtures/ReflectionSource.json')]
    for path in files:
        original = Path('data/fighters/r17/CloneZero2000.json') if path.name == 'CloneZero2000.json' else path
        data = pinned(original)
        require((ROOT / path).read_bytes().replace(b'\r\n', b'\n') == data, f'Changed evidence: {path}')
        inputs[path.as_posix()] = digest(data)
        if path.parent == DOC:
            install(path, data)

    # Only the Python observers and their historical source hashes are needed.
    # No old C# simulator or executable is used to produce candidate outputs.
    for name in ('native_probe.py', 'native_compare.py', 'state1000.py', 'state1000_route.py',
                 'joint_native.py', 'probe/pinned-source.json', 'probe/state1000.patch',
                 'state9001/capture.py', 'state9001/fixture.py', 'state9001/gate.py'):
        install(TOOLS / name, pinned(TOOLS / name))
    install(DOC / 'native-probe.json', pinned(DOC / 'native-probe.json'))
    members = hidden_source.package_files(archive)
    for path, data in members.items():
        install(Path('local-mugen/r17/raw/clone-zero-2000') / path, data)

    # The observer verifies the engine digest, Go sources, and the exact fixture
    # overlay on both character directories, even in saved-trace mode.
    engine = build / 'ik'
    sources = json.loads((work / DOC / 'state1000.json').read_bytes())['provenance']['sources']
    dependencies = [engine / 'Observed.exe', engine / 'stages/kfm.def']
    dependencies.extend(engine / 'src' / name for name in sources)
    for actor in ('clonezero', 'joint'):
        dependencies.extend(p for p in (engine / 'chars' / actor).rglob('*') if p.is_file())
    for path in dependencies:
        dest = work / 'build/ik' / path.relative_to(engine)
        dest.parent.mkdir(parents=True, exist_ok=True)
        try:
            os.link(path, dest)
        except OSError:
            shutil.copyfile(path, dest)
    return dict(evidenceSHA256=inputs, archiveSHA256=digest(archive.read_bytes()), members=len(members))


def check(work, build, state1000, archive):
    work.mkdir(parents=True)
    check_space(work)
    report = dict(source=E5, **prepare(work, build, archive))
    derived = build_hidden.encode(archive)
    require(derived == build_hidden.encode(None), 'Source and offline inputs differ')
    (work / 'Hidden.json').write_bytes(derived)
    report['hiddenSHA256'] = digest(derived)
    check_space(work)
    sys.path.insert(0, str(work / TOOLS))
    import joint_native as joint
    import state1000 as audit
    import state1000_route

    # Original 16 single-attacker controls plus two clashes (observer only).
    pin = audit.verify_source(joint.IK, audit.native.RAW)
    audit.OUT = state1000
    frames, summary = audit.collect(False)
    summary['csvSha256'] = digest(frames.encode())
    require(frames == (audit.DOC / 'state1000.csv').read_text(encoding='utf8'), 'State 1000 CSV drift')
    encoded = json.dumps(dict(provenance=pin, **summary), indent=2) + '\n'
    require(encoded == (audit.DOC / 'state1000.json').read_text(encoding='utf8'),
            'State 1000 provenance or per-case summary drift')
    report['observer'] = pin
    report['ground'] = dict(cases=len(summary['cases']), frames=sum(c['frames'] for c in summary['cases']),
                            restores=sum(len(c.get('restoredAt', [])) for c in summary['cases']),
                            clashControls=len(summary['clashes']), csvRows=len(frames.splitlines()) - 1)

    check_space(work)
    joint.OUT = build / 'e5-joint'
    pair = joint.collect(False)
    require(pair == json.loads(joint.DOC.read_bytes()), 'Joint or mirrored route drift')
    routes = list(state1000_route.collect(joint.IK, audit.native.RAW, False))
    require(routes == json.loads((audit.DOC / 'state1000-route.json').read_bytes()), 'Route drift')
    report['joint'] = dict(frames=[len(c['frames']) for c in pair['cases']],
                           restores=[len(c['cuts']) for c in pair['cases']],
                           controls=[len(routes), len(pair['controls'])])

    check_space(work)
    sys.path.insert(0, str(work / TOOLS / 'state9001'))
    import capture
    capture.OUT = build / 'e5-reflection'
    reflection = capture.bundle()
    capture.validate(reflection)
    require(reflection == json.loads(capture.DOC.read_bytes()), 'State 9001 observer drift')
    report['reflection'] = dict(cases=len(reflection['cases']), sha256=capture.digest(reflection),
                                frames=sum(len(c['frames']) for c in reflection['cases'].values()))
    receipt = json.dumps(report, indent=2) + '\n'
    (work / 'summary.json').write_text(receipt, encoding='utf8', newline='\n')
    print(receipt)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', type=Path, required=True, help='New private output directory')
    parser.add_argument('--build', type=Path, required=True, help='E5 build with ik, e5-joint and e5-reflection')
    parser.add_argument('--state1000', type=Path, required=True, help='Original normal/restore trace directory')
    parser.add_argument('--archive', type=Path, required=True, help='R17 Clone Zero ZIP')
    check(**{key: path.resolve() for key, path in vars(parser.parse_args()).items()})
