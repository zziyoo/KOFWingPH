"""Bind the surviving horizontal X command windows to their actual source names."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q168'))
from command_product import ROOT,PINS,compile_windows,archive_inputs,build_ir,require,encode


def compile_release(archives,engine):
    windows=compile_windows(archives,engine)
    digest=sha256(windows).hexdigest()
    require(digest=='f1b95a08f6fdac0eedbd5458cbe5420c55077e903292731afdb4a440ea30bf80','window drift')
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    roots=json.loads(windows)['roots']
    for root,(pin,_) in zip(roots,PINS,strict=True):
        src,air,missing,_=archive_inputs(packages[pin],ikemen_root=engine,act_request='1')
        require(not missing and root['source']==pin,'foreign movement owner')
        ir=build_ir(src,air)
        for row in root['windows']:
            cmd,=[dict(c['entries']) for c in ir['commands'] if c['line']==row['line']]
            keys=re.sub(r'\s+','',cmd['command'])
            require(keys in ('~F,B,F,x','/F,x','/B,x') and
                    (keys=='~F,B,F,x' or int(cmd['time'])==1),'unverified command on release')
            row.update(name=cmd['name'].strip('"'),keys=keys)
    return encode(dict(scope='standing-release-x-v1',commandDigest=digest,roots=roots,
                       dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('archives','engine','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),
            'private output only')
    blob=compile_release(a.archives,a.engine)
    with a.out.open('xb') as stream:
        stream.write(blob)
    print('release',sha256(blob).hexdigest())
