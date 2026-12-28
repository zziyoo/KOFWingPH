"""Compile a reciprocal first-round opening and one mixed-owner normal."""
from owned_battle import PACKS, ROOT, archive_inputs, build_ir, encode, require, sha256
from mixed_opening import compile_mixed
from mixed_contact import compile_contact
from pathlib import Path
import argparse


def generate(archives, engine, out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'fresh private output file required')
    opening = compile_mixed(archives, engine)
    contact = compile_contact(archives, engine)
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PACKS['CloneZero2000']]
    src, air, missing, prov = archive_inputs(path)
    require(not missing, 'missing owner')
    ir = build_ir(src, air)
    state, = [s for s in ir['states'] if s['number']==-2]
    route, = [c for c in state['controllers'] if c['type']=='changestate'
              and dict(c['entries']).get('value')=='190' and any(v=='RoundState = 0' for k,v in c['entries'])]
    require({k:v for k,v in route['entries'] if not k.startswith('trigger') and k!='type'}=={'value':'190'},
            'unproven special intro')
    require(opening['sessionSha256']=='ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a' and
            opening['host']['archiveSha256']==prov['zipSha256']==contact['attacker']['archiveSha256'] and
            opening['peer']['archiveSha256']==contact['target']['archiveSha256'], 'unbound mixed sources')
    product = dict(scope='owned-normal-foreign-standing-v1',opening=opening, contact=contact,
                   entry=dict(line=route['line'], state=-2, target=int(dict(route['entries'])['value'])),
                   dependencyClosed=False, finalLinked=False)
    data=encode(product)
    out.parent.mkdir(exist_ok=True, parents=True)
    with out.open('xb') as stream:
        stream.write(data)
    print('mixed',sha256(data).hexdigest())


if __name__=='__main__':
    p=argparse.ArgumentParser()
    for arg in ('archives','engine','out'):
        p.add_argument('--'+arg,type=Path,required=True)
    args=p.parse_args()
    generate(args.archives,args.engine,args.out)
