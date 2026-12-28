"""Negative checks on private, in-memory receiver IR. No assets are written."""
import argparse
from copy import deepcopy
from hashlib import sha256
from pathlib import Path

from mixed_opening import PEER, archive_inputs, body, build_ir, common_entry, identity, require, select
from mixed_contact import _role, _air


def run(archives, engine):
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PEER]
    src, air, gaps, prov = archive_inputs(path, ikemen_root=engine)
    require(not gaps, 'unresolved receiver')
    ir = build_ir(src, air)
    wanted = select(ir, prov, 192)
    idle = select(ir, prov, 0)
    hurt = _air(ir, 0)
    required = {(10, 0), (10, 1)}
    common_entry(src, ir)
    body(ir, prov, 192, required)
    identity(path, prov, required)
    _role(ir, prov, idle, hurt, 'hurt')
    rejects = 0
    for defect in ('shadow', 'tie', 'ctrl', 'volume', 'loop', 'sound', 'immunity', 'coords', 'scale'):
        row = deepcopy(wanted)
        trial = {**ir, 'states': [row if s is wanted else s for s in ir['states']]}
        if defect == 'shadow':
            trial['states'].append(dict(number=5900))
        elif defect == 'tie':
            trial['states'].append(deepcopy(row))
        elif defect == 'ctrl':
            row['entries'].append(('ctrl', '1'))
        elif defect == 'volume':
            cue, = [c for c in row['controllers'] if c['type']=='playsnd']
            cue['entries'].append(('volume', '0'))
        elif defect == 'loop':
            trial['actions'] = [{**a,'loop_start':0} if a['action']==192 else a for a in ir['actions']]
        elif defect == 'immunity':
            trial['states'].append(dict(number=-2, controllers=[dict(type='nothitby')]))
        elif defect == 'coords':
            trial['sourceInfo'] = {**ir['sourceInfo'], 'localcoord':'640,480'}
        elif defect == 'scale':
            trial['otherSections'] = deepcopy(ir['otherSections'])
            for s in trial['otherSections']:
                if s['file']==prov['dependencies']['cns'] and s['title']=='size':
                    s['entries'] = [(k,'2' if k=='xscale' else v) for k,v in s['entries']]
        try:
            if defect == 'shadow':
                common_entry(src, trial)
            elif defect == 'sound':
                identity(path, prov, required | {(999999, 0)})
            elif defect in ('immunity', 'coords', 'scale'):
                _role(trial, prov, idle, hurt, 'hurt')
            else:
                body(trial, prov, 192, set())
        except ValueError:
            rejects += 1
        else:
            raise AssertionError('mixed compiler admitted '+defect)
    print('mixed receiver, opening and resources confirmed, rejects', rejects)


if __name__ == '__main__':
    parser=argparse.ArgumentParser()
    for flag in ('archives','engine'):
        parser.add_argument('--'+flag, type=Path, required=True)
    args=parser.parse_args()
    run(args.archives, args.engine)
