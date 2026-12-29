"""Bind the source-owned normal to a non-falling public air response."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q174'))
from launch_product import PINS,ENGINE,archive_inputs,build_ir,select,tracks,identity,encode,require


def product(archives,engine,subject,peer):
    for file,pin in ENGINE.items():
        require(sha256((engine/file).read_bytes()).hexdigest()==pin,'engine drift '+file)

    def load(index,root):
        archive,expected=PINS[index]
        require(sha256(root.read_bytes()).hexdigest()==expected,'unknown root')
        p,=[f for f in archives.glob('*.zip') if sha256(f.read_bytes()).hexdigest()==archive]
        src,air,missing,prov=archive_inputs(p,ikemen_root=engine,act_request='1')
        require(not missing and json.loads(root.read_bytes())['archiveSha256']==archive,'unbound owner')
        return p,src,prov,build_ir(src,air)

    p,src,prov,ir=load(0,subject)
    land=select(ir,prov,52)
    require(dict(land['entries'])==dict(type='S',physics='S',ctrl='0',anim='47',veladd='0,0'),
            'different landing header')
    ops=[]
    for c in land['controllers']:
        fields=dict(c['entries'])
        require(len(fields)==len(c['entries']),'ambiguous landing')
        kind=fields.pop('type').lower()
        symbol,age=fields.pop('trigger1').lower().replace(' ','').split('=')
        ops.append(dict(kind=kind,clock=symbol,age=int(age),site=c['line'],fields=fields))
    require([(o['kind'],o['clock']) for o in ops]==[
        ('playsnd','time'),('velset','time'),('posset','time'),('ctrlset','time'),('changestate','animtime')]
        and all(o['age']==0 for o in ops if o['kind']!='ctrlset'),'unlinked landing controller')
    require([o['fields'] for o in ops]==[dict(value='s4,0'),dict(x='0',y='0'),dict(y='0'),
            dict(value='1'),dict(value='0',ctrl='1')],'unlinked landing effect')
    victim=identity(p,prov,{(4,0)})
    air=tracks(ir,src,(105,106,47,5000,5040))
    p,src,prov,ir=load(1,peer)
    punch=select(ir,prov,200)
    hit,finish=punch['controllers']
    fields=dict(hit['entries'])
    require(len(hit['entries'])==len(fields) and fields['type']=='HitDef' and
            fields['attr'].replace(' ','')=='S,NA' and fields['hitflag']=='MAF' and fields['guardflag']=='MA' and
            fields['animtype']=='Light' and fields['air.type']=='High' and
            not {'fall','air.fall','air.animtype','yaccel','air.juggle'}.intersection(fields),
            'unverified air HitDef')
    # Common1 chooses the high light shake variant. AnimTime and hitOver are
    # evaluated by the pinned public state machine, independent of dash age.
    common=(engine/'data/common1.cns.zss').read_text()
    body=common.split('[StateDef 5020;',1)[1].split('[StateDef 5050;',1)[0]
    require('hitVelSet{x: 1; y: 1}' in body and 'hitOver' in body and 'changeState{value: 52}' in body,
            'air response drift')
    feedback=int(re.search(r'anim = 5000 \|\| anim = 5010 \{\s*forceFeedback\{time: (\d+)',body)[1])
    host=(engine/'src/char.go').read_text()
    gravity=float(re.search(r'yaccel:\s+([0-9.]+) / originLs',host)[1])
    require('ghv.hittime += 1' in host and 'ghv.hittime = hd.air_hittime' in host,'air timer drift')
    return encode(dict(scope='source-air-normal-v1',receiver=victim,actor=identity(p,prov,set()),
        site=hit['line'],engine=ENGINE,hitflag=fields['hitflag'],guardflag=fields['guardflag'],
        velocity=list(map(float,fields['air.velocity'].split(','))),hitTime=int(fields['air.hittime']),
        pause=list(map(int,fields['pausetime'].split(','))),gravity=gravity,feedback=feedback,
        animations=air,landing=ops,dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','subject','peer','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),
            'private output only')
    data=product(a.archives,a.engine,a.subject,a.peer)
    with a.out.open('xb') as f:
        f.write(data)
    print('product',sha256(data).hexdigest())
