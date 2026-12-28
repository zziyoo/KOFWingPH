"""Private original checks. Alter one dependency at a time and require refusal."""
from argparse import ArgumentParser
from copy import deepcopy
from hashlib import sha256
from pathlib import Path
from owned_battle import (PACKS,archive_inputs,build_ir,compile_battle,compile_owned,
                          compile_root,encode,require,resources,select_positive)

EXPECTED = '45c9ac2eb06ad2647af2073204f4e8ac48d53df980cb3180c8bda4fd90aec5a5'


def run(archives, engine):
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PACKS['CloneZero2000']]
    src, air, gaps, prov = archive_inputs(path)
    require(not gaps, 'unresolved DEF inputs')
    ir = build_ir(src,air)
    root = compile_root(ir,compile_owned(src,air,prov,engine))
    identity = resources(path,prov)
    product = compile_battle(ir,prov,engine,root,identity)
    require(sha256(encode(product)).hexdigest()==EXPECTED, 'first-round product drift')
    primary, masked = select_positive(ir,prov['dependencies'],190)
    require(len(masked)==1 and primary['file']!=prov['dependencies']['stcommon'] and
            masked[0]==ir['sourceFiles'][prov['dependencies']['stcommon']], 'wrong positive precedence')
    subset = [s for s in ir['states'] if s['number'] in (190,5900,200,20000,-1,-2,120,130,140,150,151,5000,5001)]
    bad = {**ir,'states':list(reversed(subset))}
    require(select_positive(bad,prov['dependencies'],190)==(primary,masked), 'inventory order affected winner')
    require(compile_battle({**ir,'states':subset},prov,engine,root,identity)==product, 'invalid mutation baseline')
    rejects=0
    for fault in ('duplicate','missing','ambiguous','flag','switch','transfer','mask','normal','guard','reaction','air','collision'):
        trial = {**ir,'states':deepcopy(subset),'actions':list(ir['actions'])}
        def body(n):
            return select_positive(trial,prov['dependencies'],n)[0]
        if fault=='duplicate':
            trial['states'].append(deepcopy(primary))
        elif fault=='missing':
            trial['states'].remove(body(5900))
        elif fault=='ambiguous':
            trial['states'].remove(body(190))
        elif fault=='flag':
            body(190)['controllers'][0]['entries'].append(['flag2','Invisible'])
        elif fault=='switch':
            body(5900)['controllers'][0]['entries'].append(['keyctrl','0'])
        elif fault=='transfer':
            trial['states']=[s for s in trial['states'] if s['number']!=-1]
        elif fault=='mask':
            trial['states']=[s for s in trial['states'] if s['number']!=-2]
        elif fault in ('normal','guard','reaction'):
            body({'normal':200,'guard':150,'reaction':5001}[fault])['controllers'].pop()
        else:
            number=190 if fault=='air' else 5005
            trial['actions']=[a for a in trial['actions'] if a['action']!=number]
        try:
            compile_battle(trial,prov,engine,root,identity)
        except ValueError:
            rejects+=1
        else:
            raise AssertionError('unproved input admitted: '+fault)
    print('positive owner and shadow confirmed, rejects',rejects)


if __name__=='__main__':
    parser=ArgumentParser()
    for option in ('archives','engine'):
        parser.add_argument('--'+option,type=Path,required=True)
    args=parser.parse_args()
    run(args.archives,args.engine)
