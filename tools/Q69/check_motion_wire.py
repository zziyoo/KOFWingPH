"""Verify the reviewed v1 wire identities without installing any private data."""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/Q64'))
from owned_motion import Q65, q65_bytes, require


def run():
    source = (ROOT/'core/BattleCore/Combat/SourceOwnedCommonMotionProgram.cs').read_text()
    entries = re.findall(r'\["([0-9a-f]{64})"\]="(\w+)"', source)
    pins = dict(entries)
    canonical = '0164eaf6b954228a020de766001514c5e0c3a2c1838079bd57325328bd814d83'
    require(len(entries) == 4 and pins == {**{v: k for k, v in Q65.items()}, canonical: 'Terry98'},
            'two reviewed Terry wire identities, unchanged other owners')
    require(Q65['Terry98'] == '8163d9a00cff010c3a34383b9a7f575b9e61783b5022f15fd67d84fbe0510509',
            'missing previous pin')
    try:
        q65_bytes('Terry98', dict(format=1, forged=True))
    except ValueError as exc:
        require(canonical in str(exc) and Q65['Terry98'] in str(exc), 'show both reviewed pins')
    else:
        raise ValueError('admitted forged data')
    print('motion v1 wire policy matched; private execution requires originals')


if __name__ == '__main__':
    run()
