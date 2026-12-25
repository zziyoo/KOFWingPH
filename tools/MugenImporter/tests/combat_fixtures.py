"""Synthetic, licensed-free source variants for runtime loader integration tests."""
from copy import deepcopy
import json
from pathlib import Path

ROOT=Path(__file__).resolve().parents[3]/'tests/fixtures/generic-import'


def cases():
    source=(ROOT/'sample.cns').read_text(encoding='utf-8')
    air=(ROOT/'sample.air').read_text(encoding='utf-8')
    policy=json.loads((ROOT/'policy.json').read_text(encoding='utf-8'))
    second=source[source.index('[Statedef 200]'):].replace('200','201')
    second_air=air+'\n'+air.replace('200','201')
    yield 'transition',source.replace('trigger1 = animtime = 0\nvalue = 0','trigger1 = time = 7\nvalue = 201')+'\n'+second,second_air,deepcopy(policy)
    route='''\n[Statedef -1]
[State -1, follow]
type=ChangeState
triggerall=command="wave"
trigger1=stateno=200
trigger1=movehit
trigger1=time>=4
trigger1=time<=8
value=201
'''
    yield 'cancel',source+route+second,second_air,deepcopy(policy)
    projectile=source.replace('type = HitDef','type = Projectile').replace('attr = S, SA','attr = S, SP')
    projectile=projectile.replace('pausetime = 2, 3','pausetime = 0, 3').replace('guard.pausetime = 1, 2','guard.pausetime = 0, 2')
    projectile=projectile.replace('damage = 42+8*2, 3','damage = 42+8*2, 3\nprojid=9\nprojanim=300\nprojremovetime=4\nvelocity=3,0\noffset=10,-20\nedgebound=40')
    projectile_air=air+'''\n[Begin Action 300]
Clsn1Default: 1
Clsn1[0] = -8,-8,8,8
0,0,0,0,2
0,1,0,0,2
'''
    policy=deepcopy(policy);policy['projectileMaxAlive']=8
    yield 'projectile',projectile,projectile_air,policy


if __name__=='__main__':
    import argparse
    from mugen_importer.combat import compile_character
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--output',type=Path,required=True)
    a=p.parse_args();a.output.mkdir(parents=True,exist_ok=False)
    for name,source,air,policy in cases():
        f,b,r=compile_character({'synthetic.cns':source},air,policy,'ImportedFixture','imported-fixture')
        if r['gaps']:raise ValueError(r['gaps'])
        dest=a.output/name;dest.mkdir()
        for filename,value in [('fighter.json',f),('binding.json',b)]:
            (dest/filename).write_text(json.dumps(value,indent=2)+'\n',encoding='utf-8')
