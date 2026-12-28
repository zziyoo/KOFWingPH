"""Red on the previous public-stand/walk adapter, green on the real owned product."""
import argparse
from copy import deepcopy
from pathlib import Path
from owned_root import (PACKS, archive_inputs, build_ir, compile_owned, compile_root,
                        encode, require, sha256)
from mugen_importer.actual_neutral import compile_neutral

MOTION = '923b50bad8ee0109aa17b8f3c6d9e54019a94a8f96319bbedd9713a2fb426ca4'
ROOT = '2f5610133a1d2c04889b7d1be5a9225ac9f9b3fc21c7ff8cfb20cb373d1b0f9a'


def run(archives, engine):
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PACKS['CloneZero2000']]
    src, air, missing, prov = archive_inputs(path)
    require(not missing, 'archive gaps')
    try:
        compile_neutral(src, air, prov, ikemen_root=engine)
    except ValueError as exc:
        require('actual authored standing and public walk' in str(exc), 'unexpected previous refusal')
    else:
        raise ValueError('unproved public walk substitution')
    motion = compile_owned(src, air, prov, engine)
    ir = build_ir(src, air)
    root = compile_root(ir, motion)
    require(sha256(encode(motion)).hexdigest() == MOTION and sha256(encode(root)).hexdigest() == ROOT,
            'owned input drift')
    require([len(s['controllers']) for s in root['states']] == [117, 88, 42] and len(root['commands']) == 98
            and len(root['display']['controllers']) == 69 and not root['finalLinked']
            and not root['dependencyClosed'], 'incomplete inventory')
    negatives = 0
    selected = [s for s in ir['states'] if s['number'] in (-3, -2, -1, 8000)]
    # Copy only the state bodies that this gate mutates.
    for fault in ('earlier', 'duplicate', 'global', 'child', 'cmd', 'helper', 'owner'):
        bad = {**ir, 'states': deepcopy(selected), 'commands': deepcopy(ir['commands'])}
        trial = dict(motion)
        if fault == 'earlier':
            bad['states'].append(dict(number=-4))
        elif fault == 'duplicate':
            bad['states'].append(next(s for s in bad['states'] if s['number'] == -2))
        elif fault in ('global', 'child'):
            bad['states'].remove(next(s for s in bad['states'] if s['number'] == (-3 if fault == 'global' else 8000)))
        elif fault == 'cmd':
            bad['commands'].remove(next(c for c in bad['commands'] if dict(c['entries'])['command'] == '/$F'))
        elif fault == 'helper':
            site = next(c for s in bad['states'] if s['number'] == -2 for c in s['controllers']
                        if c['type'] == 'helper' and dict(c['entries']).get('stateno') == '8000')
            site['entries'] = [(k, '1' if k == 'keyctrl' else v) for k, v in site['entries']]
        else:
            trial['ownerSha256'] = '0'*64
        try:
            compile_root(bad, trial)
        except ValueError:
            negatives += 1
        else:
            raise ValueError('admitted ' + fault)
    print('old adapter refused, owned root matched, negatives', negatives)


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--archives', type=Path, required=True)
    p.add_argument('--engine', type=Path, required=True)
    args = p.parse_args()
    run(args.archives, args.engine)
