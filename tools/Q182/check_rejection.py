"""Negative tests against an existing private observation directory. No writes."""
import json
from pathlib import Path
import sys

from compare import coverage, normalized, note
from collect import ACTIONS, require


def run(folder):
    source = json.loads((folder/'source.json').read_bytes())
    rows = json.loads((folder/'matrix.json').read_bytes())
    lines = normalized(folder/'run1/0-x-near.log.gz').splitlines(keepends=True)
    for tag, field in [('random','before'), ('hitdef','site'), ('command','seq'), ('end','draws')]:
        index = next(i for i,v in enumerate(lines) if v.startswith(b'Q182 ') and json.loads(v[5:])['event']==tag)
        r = json.loads(lines[index][5:])
        r[field] += 1
        corrupt = lines[:index]+[b'Q182 '+json.dumps(r).encode()+b'\n']+lines[index+1:]
        try:
            note(b''.join(corrupt), 0, 'x-near', source)
        except ValueError as exc:
            print(tag, field, 'rejected', exc)
        else:
            raise ValueError('accepted corrupted observation')
    if source['character']=='CloneZero2000':
        require(any(440 in gap for gap in coverage(rows, ACTIONS)), 'wrong role passed crouch coverage')
        print('control fails full Terry coverage')


if __name__=='__main__':
    run(Path(sys.argv[1]))
