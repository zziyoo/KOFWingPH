"""Replay or verify E5 native controls without rewriting the E3/E4 evidence."""
import argparse
import json
import os
import sys
import tempfile
from pathlib import Path

import joint_native as joint

OUT = joint.native.ROOT / 'build'


def check_motion(capture):
    joint.OUT = OUT / 'e5-joint'
    expected = json.loads(joint.DOC.read_text(encoding='utf8'))
    joint.audit.require(joint.collect(capture) == expected, 'joint or mirror control drift')
    routes = json.loads((joint.audit.DOC/'state1000-route.json').read_text(encoding='utf8'))
    joint.audit.require(len(routes) == 18, 'original route count')
    for trial in routes:
        stage, digest = joint.native.ensure_stage(*trial['startX'], wide=True, no_screen_wall=True)
        joint.audit.require(digest == trial['stageSha256'], 'route stage')
        spec = trial['scenario']
        if capture:
            _, actual, _ = joint.run(spec, stage, 0, False, joint=False)
        else:
            _, actual, _ = joint.audit.gate(spec)
        joint.audit.require(actual == trial['traceSha256'], spec['name'])
    print('Native motion confirmed: two 212-tick trials with 30 restores each, 18+6 controls')


def check_reflection(runtime):
    # The historical harness uses sibling module imports. Keep the same pinned
    # package, engine and gates, isolating only its writable scratch root.
    sys.path.insert(0, str(Path(__file__).resolve().parent / 'state9001'))
    import capture
    capture.OUT = OUT / 'e5-reflection'
    if runtime is not None:
        capture.OUT.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=capture.OUT) as temp:
            scratch = Path(temp)
            stage, meta = capture.prepare(runtime.resolve(), joint.native.RAW, scratch)
            for mode in capture.fixture.MODES:
                for seat in (1, 2):
                    payload = capture.fixture.scenario(mode, seat)
                    sha = capture.run(scratch, stage, payload, mode, seat)
                    (capture.OUT / payload['name'] / 'meta.json').write_text(
                        json.dumps(dict(meta, fixtureSha256=sha)), encoding='utf8')
    data = capture.bundle()
    capture.validate(data)
    joint.audit.require(data == json.loads(capture.DOC.read_text(encoding='utf8')), '9001 evidence drift')
    print('Native reflection confirmed:', capture.digest(data))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--capture', type=Path, metavar='R19T', help='recapture with a pinned R19T runtime and build/ik')
    args = parser.parse_args()
    os.environ['GOMAXPROCS'] = '2'
    check_motion(args.capture is not None)
    check_reflection(args.capture)
