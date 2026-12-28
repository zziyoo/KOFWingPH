"""Private owner-bound extension to the public pair. No trajectory inputs."""
from pathlib import Path
from hashlib import sha256
import sys
import argparse
import re

HERE = Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q129'))
from public_pair import PIN, PEER, archive_inputs, build_ir, identity, encode, require, ROOT, SYSTEM
from mixed_opening import select
from mugen_importer.expressions import parse_expression
from mugen_importer.state200 import collision_boxes

PAIR='74b6fcbd1a4a9ae50e5bb046709a43416be7303e4cbafac6a581240fc6554963'


def compile_cast(archives,engine,pair):
    require(sha256(pair.read_bytes()).hexdigest()==PAIR,'wrong base pair')
    def load(owner):
        path,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==owner]
        src,air,missing,prov=archive_inputs(path,ikemen_root=engine,act_request='1')
        require(not missing and prov['zipSha256']==owner,'incomplete archive')
        return path,prov,build_ir(src,air)
    path,prov,ir=load(PIN)
    _,_,peer=load(PEER)

    def expression(raw):
        return parse_expression(raw).document()
    def controller(row):
        all_, groups, effect=[],{},{}
        for k,v in row['entries']:
            if k=='triggerall':
                all_.append(expression(v))
            elif re.fullmatch('trigger[1-9][0-9]*',k):
                groups.setdefault(int(k[7:]),[]).append(expression(v))
            else:
                require(k not in effect,'duplicate effect')
                effect[k]=expression(v) if k=='poweradd' else v
        require(sorted(groups)==list(range(1,len(groups)+1)),'sparse guard')
        return dict(line=row['line'],kind=effect.pop('type').lower(),all=all_,
                    groups=[groups[k] for k in sorted(groups)],effect=effect)
    def state(n):
        s=select(ir,prov,n)
        head=dict(s['entries'])
        require(len(head)==len(s['entries']) and head['ctrl']=='0' and head['velset']=='0,0','unknown axes')
        head['anim']=expression(head['anim'])
        return dict(state=n,line=s['line'],header=head,controllers=[controller(c) for c in s['controllers']])
    states=[state(2000),state(2010),state(2020)]
    require([len(s['controllers']) for s in states]==[11,16,11],'controller inventory')
    helper,=[c['effect'] for c in states[1]['controllers'] if c['kind']=='helper']
    require(helper['helpertype']=='normal' and helper['keyctrl']=='0' and
            int(helper['stateno'])==states[2]['state'],'unproved helper')
    cmd,ff=([dict(c['entries']) for c in ir['commands'] if dict(c['entries'])['command'].replace(' ','')==v]
            for v in ('~F,B,F,x','F,F'))
    command,=cmd
    tap,=ff
    change,=[c for s in ir['states'] if s['number']==-1 for c in s['controllers']
             if dict(c['entries']).get('value')=='2000' and command['name'] in str(c['entries'])]
    def air(source,n):
        a,=[a for a in source['actions'] if a['action']==n]
        row=dict(action=n,durations=[f['time'] for f in a['frames']],loop=a['loop_start'])
        if n==2020:
            row['attack']=collision_boxes(a,1,normalize_edges=True)
        return row
    cues={(9,1),(10,32),(10,22),(12,4),(12,5)}
    host=identity(path,prov,cues)
    common=(engine/'data/common1.cns.zss').read_bytes()
    require(sha256(common).hexdigest()=='d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0',
            'unproved common gethit')
    constants=(engine/'data/common.const').read_text()
    rate,=re.findall(r'^Super\.GetHit\.LifeToPowerMul\s*=\s*([\d.]+)',constants,re.M)
    return encode(dict(scope='public-parent-cast-v1',systemSha256=SYSTEM,pairSha256=PAIR,owner=host,
        receiver=PEER,commonSha256=sha256(common).hexdigest(),getHitRate=rate,shake=air(peer,5030),
        command=command,tap=tap,changeSite=change['line'],states=states,
        air=[air(ir,n) for n in (2000,2005,2010,2015,2020,2025,4025,4130,4135,7000,7010)],
        dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    for key in ('archives','engine','pair','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),
            'private output only')
    data=compile_cast(a.archives,a.engine,a.pair)
    with a.out.open('xb') as stream:
        stream.write(data)
    print('cast',sha256(data).hexdigest())
