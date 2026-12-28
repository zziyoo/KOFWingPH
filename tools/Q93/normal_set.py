"""Exact private source for the twelve authored Rugal standing/crouch normals."""
import argparse,sys
from pathlib import Path
from hashlib import sha256
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q71'))
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q64'))
from global_prefix import ARCHIVE,archive_inputs,build_ir,encode,expr,require,split_values
from owned_motion import collision_boxes,PINS
STATES=(200,205,210,215,220,225,230,235,400,410,420,430)
def row(c):
    params={};all_=[];groups={}
    for k,v in c['entries']:
        if k=='triggerall':all_.append(expr(v))
        elif k.startswith('trigger'):groups.setdefault(int(k[7:]),[]).append(expr(v))
        elif k!='type':
            require(k not in params,'duplicate source parameter');params[k]=v
    require(sorted(groups)==list(range(1,len(groups)+1)),'source trigger order')
    out=dict(kind=c['type'],all=all_,groups=[groups[i] for i in sorted(groups)],params=params)
    if c['type']=='hitdef':
        h=split_values(params['hitsound']);require(len(h)==2 and h[0].startswith('S'),'literal source hit sound group')
        out.update(damageExpr=expr(params['damage']),hitSoundGroup=int(h[0][1:]),hitSoundSample=expr(h[1]),
                   getPowerExpr=[expr(v) for v in split_values(params['getpower'])],givePowerExpr=[expr(v) for v in split_values(params['givepower'])])
    return out
def generate(archives,engine):
    for file,h in PINS.items():
        require(sha256((engine/file).read_bytes()).hexdigest()==h,'pinned native source')
    src=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE)
    s,a,g,prov=archive_inputs(src);require(not g,'exact archive dependencies');ir=build_ir(s,a)
    negative,=[r for r in ir['states'] if r['number']==-1]
    states=[];routes=[];commands=[]
    for n,site in zip(STATES,range(36,48)):
        route=negative['controllers'][site];rr=row(route)
        require(rr['kind']=='changestate' and int(rr['params']['value'])==n,'authored normal route')
        routes.append(dict(site=site,state=n,controller=rr))
        r,=[r for r in ir['states'] if r['number']==n]
        h=dict(r['entries']);posture='C' if n>=400 else 'S'
        require(h['anim']==str(n) and h['type']==h['physics']==posture and h['movetype']=='A' and h['ctrl']=='0' and h['velset']=='0,0','exact owner attack header')
        controllers=[row(c) for c in r['controllers']]
        require(all(c['kind'] in ('playsnd','hitdef','posadd','changestate') for c in controllers),'normal positive effect coverage')
        require(controllers[-1]['kind']=='changestate' and controllers[-1]['params']==dict(value='11' if posture=='C' else '0',ctrl='1'),'source recovery target')
        action,=[a for a in ir['actions'] if a['action']==n]
        require(action['loop_start'] is None and all(f['time']>0 for f in action['frames']),'finite original attack AIR')
        geometryGap=None
        try: boxes=collision_boxes(action,1,normalize_edges=True)
        except ValueError as exc:
            require(n==215 and str(exc)=="Clsn1 must have positive area on element 7",'unexpected geometry gap')
            boxes=None;geometryGap=str(exc)
        states.append(dict(state=n,header=h,controllers=controllers,durations=[f['time'] for f in action['frames']],
                           offsets=[[f['x'],f['y'],f['flip']] for f in action['frames']],boxes=boxes,geometryGap=geometryGap,rawCollision=action['collisions'] if geometryGap else None))
    expected=dict(x='x',y='y',a='a',b='b',holdx='/$x',holdy='/$y',holda='/$a',holdb='/$b',down='D',holddown='/$D',holdfwd='/$F',ya='a+y')
    for c in ir['commands']:
        d=dict(c['entries']);n=d.get('name','').strip('"')
        if n in expected:
            require(d['command']==expected[n] and d.get('time')=='1' and d.get('buffer.time','1')=='1','exact command timing')
            commands.append(dict(name=n,sequence=d['command'],time=1))
    require(len(commands)==len(expected),'exact command inventory')
    owner,=[dict(x['entries']) for x in ir['otherSections'] if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='size']
    return encode(dict(format=1,archive=ARCHIVE,commandSha256=ir['sourceFiles'][ir['sourceInfo']['commandMember']],nativeSources=PINS,
                       front=int(owner['ground.front']),routes=routes,states=states,commands=commands,
                       dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();b=generate(a.archives,a.engine);a.out.write_bytes(b);print('private 12 moves',len(b),sha256(b).hexdigest())
