"""Bind an owned crouching normal and its public crouch bodies to the guard receiver."""
from argparse import ArgumentParser
from pathlib import Path
from hashlib import sha256
import json
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q175'))
from route_product import (PINS,ENGINE,archive_inputs,build_ir,compile_library,select,encode,
                           require,identity,tracks,_expr,section)
from launch_product import read_sff,Counter


def posture(src,ir,lib,engine):
    # Only the pinned library is lowered. Keep the source trigger and operand order.
    lines=src.native_common.text.splitlines()
    require(lib['sha256']=='d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0','common drift')
    threshold='crouch.friction.threshold'
    default=(engine/'src/char.go').read_text().splitlines()[541]
    require(default.strip().startswith('cm.crouch.friction_threshold = '),'unknown threshold')
    value=section(ir,'movement').get(threshold,default.split('=')[1].strip())
    rows=[]
    for n,end in ((10,50),(11,61),(12,69)):
        start=lib['declarations'][str(n)]
        require(n in lib['selected'] and f'anim: {n};' in lines[start-1],'shadowed posture')
        ops=[]
        for i in range(start+2,end,3):
            test=re.fullmatch(r'if (.+) \{',lines[i-1].strip())
            op=re.fullmatch(r'(velMul|velSet|changeAnim|changeState)\{(x|value): (.+)\}',lines[i].strip())
            require(test and op and lines[i+1].strip()=='}','unlinked common operation')
            cond=test[1].replace('const(movement.'+threshold+')',value)
            ops.append(dict(line=i+1,kind=op[1].lower(),trigger=_expr(cond),effect={op[2]:_expr(op[3])}))
        require(len(ops)=={10:3,11:2,12:1}[n],'missing common operations')
        rows.append(dict(state=n,header=lines[start-1],line=start,controllers=ops))
    return rows


def compile_low(archives,engine,peer,session):
    def pinned(path,pin):
        wire=path.read_bytes()
        require(sha256(wire).hexdigest()==pin,'different VM or root product')
        return wire
    for file,pin in ENGINE.items():
        pinned(engine/file,pin)
    parent=json.loads(pinned(peer,'ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a'))
    victim=json.loads(pinned(session,'65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd'))['roots'][0]
    require(victim['owner']['archiveSha256']==PINS[0][0] and parent['archiveSha256']==PINS[1][0],'owner drift')
    path,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PINS[1][0]]
    src,air,missing,prov=archive_inputs(path,ikemen_root=engine,act_request='1')
    require(not missing,'missing original dependency')
    ir=build_ir(src,air)
    lib=compile_library(src,air,ir,standing_only=True)
    commands=[]
    for name,keys in [('holddown','/$D'),('x','x')]:
        row,=[c for c in ir['commands'] if dict(c['entries']).get('name')=='"'+name+'"']
        require(dict(row['entries'])==dict(name='"'+name+'"',command=keys,time='1'),'input binding drift')
        commands.append(dict(line=row['line'],name=name,keys=keys))
    required=[_expr('command = "'+name+'"') for name in ('x','holddown')]
    route,=[c for s in parent['states'] if s['state']==-1 for c in s['controllers']
            if c['kind']=='changestate' and c['effect']=={'value':400} and c['all']==required]
    require(ir['sourceFiles'][route['file']]==route['sha256'],'different command file')
    state=select(ir,prov,400)
    header=dict(state['entries'])
    require(header==dict(type='C',movetype='A',physics='C',juggle='20',ctrl='0',anim='400',sprpriority='2'),
            'unverified normal header')
    hit,end=state['controllers']
    h=dict(hit['entries'])
    require(h.pop('type').lower()=='hitdef' and h.pop('trigger1')=='AnimElem = 2' and
            set(h)==set('attr damage priority animtype hitflag guardflag pausetime sparkno guard.sparkno sparkxy hitsound guardsound ground.type ground.slidetime ground.hittime ground.velocity air.velocity air.hittime'.split())
            and h['attr']=='C, NA' and h['hitflag']=='MAF' and h['guardflag']=='MA' and h['ground.type']=='Low'
            and h['animtype']=='Light' and h['priority']=='3','unproved low HitDef')
    e=dict(end['entries'])
    require(e=={'type':'ChangeState','trigger1':'AnimTime = 0','value':'11','ctrl':'1'},'unknown return')
    def sound(key):
        return tuple(map(int,re.fullmatch(r'[sS](\d+),\s*(\d+)',h[key]).groups()))
    spark=int(h['sparkno'][1:])
    guard=int(h['guard.sparkno'][1:])
    def ints(k):
        return list(map(int,h[k].split(',')))
    authored=dict(damage=_expr(h['damage']),sound=sound('hitsound'),spark=spark,offset=ints('sparkxy'),
                  pause=ints('pausetime'),hit=int(h['ground.hittime'])+1,slide=int(h['ground.slidetime']),
                  velocity=[float(h['ground.velocity'])],ground=2,authored=h)
    body=dict(state=400,source=ir['sourceFiles'][state['file']],header=header,line=state['line'],controllers=[
        dict(line=hit['line'],kind='hitdef',trigger=_expr(dict(hit['entries'])['trigger1']),effect=authored),
        dict(line=end['line'],kind='changestate',trigger=_expr(e['trigger1']),
             effect={k:_expr(e[k]) for k in ('value','ctrl')})])
    receipt=dict(victim['incoming'])
    require(receipt['attackerSha256']==body['source'] and receipt['attackerFile']==state['file'],'attack source')
    receipt.update(state=400,controllerIndex=0,attackerLine=hit['line'],attackerPause=authored['pause'][0]-1,
                   shakeTime=authored['pause'][1],hitTime=authored['slide'],slideTime=authored['slide'],
                   ctrlTime=authored['slide'],guardVelocity=authored['velocity'][0])
    row=dict(state=400,receipt=receipt,mask=h['guardflag'],spark=guard,sound=sound('guardsound'))
    effect,=[a for a in ir['actions'] if a['action']==spark]
    sprites=Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))
    frames=effect['frames']
    absent=[(i,f['group'],f['image']) for i,f in enumerate(frames) if not sprites[f['group'],f['image']]]
    require(absent==[(11,7000,11)] and effect['loop_start'] is None and all(f['time']>0 for f in frames),
            'hit spark inventory drift')
    return encode(dict(scope='low-normal-v1',owner=identity(path,prov,{sound('hitsound'),sound('guardsound')}),
        receiver=victim['owner']['archiveSha256'],commands=commands,site=route['line'],attack=body,guard=row,
        common=lib['sha256'],posture=posture(src,ir,lib,engine),animations=tracks(ir,src,(10,11,12,400,guard)),
        hitSpark=dict(action=spark,durations=[f['time'] for f in frames],missing=absent),
        dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','peer','session','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),'private output only')
    wire=compile_low(a.archives,a.engine,a.peer,a.session)
    with a.out.open('xb') as f:
        f.write(wire)
    print('product',sha256(wire).hexdigest())
