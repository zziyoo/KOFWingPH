"""Private source-derived far light-punch body, native CMD route and gap envelope."""
import argparse,sys,re
from hashlib import sha256
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q71'))
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q64'))
from global_prefix import ARCHIVE,archive_inputs,build_ir,encode,expr,require,split_values
from owned_motion import collision_boxes
def generate(archives):
    peers=[]
    for archive in (ARCHIVE,'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'):
        p=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==archive)
        s,a,_,prov=archive_inputs(p);ir=build_ir(s,a)
        size,=[dict(x['entries']) for x in ir['otherSections'] if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='size']
        neutral,=[x for x in ir['actions'] if x['action']==0]
        peermax=max(box[2] for frame in collision_boxes(neutral,2,normalize_edges=True) for box in frame)
        peers.append(dict(archive=archive,front=int(size['ground.front']),hurtReach=peermax))
        if archive==ARCHIVE:owner=ir
    r,=[x for x in owner['states'] if x['number']==200]
    negative,=[x for x in owner['states'] if x['number']==-1]
    route=negative['controllers'][36]
    require(route['type']=='changestate' and dict(route['entries'])['value']=='200','far route')
    cmds=[dict(c['entries']) for c in owner['commands'] if dict(c['entries'])['name'] in ('"x"','"holdx"')]
    require(len(cmds)==2 and all(c['time']=='1' and c.get('buffer.time','1')=='1' for c in cmds),'command timing')
    require({c['command'] for c in cmds}=={'x','/$x'},'raw command')
    rows=[]
    for c in r['controllers']:
        p={};a=[];g={}
        for k,v in c['entries']:
            if k=='triggerall':a.append(expr(v))
            elif k.startswith('trigger'):g.setdefault(int(k[7:]),[]).append(expr(v))
            else:p[k]=v
        kind=c['type']
        require(kind in ('playsnd','hitdef','changestate') and sorted(g)==list(range(1,len(g)+1)),'body')
        effect={k:v for k,v in p.items() if k not in ('type','persistent','ignorehitpause')}
        if kind=='hitdef':
            effect['damageExpr']=expr(effect['damage'])
            h=split_values(effect['hitsound']);require(len(h)==2 and h[0].startswith('S'),'hitsound')
            effect['hitSoundGroup']=int(h[0][1:]);effect['hitSoundSample']=expr(h[1])
            effect['getPowerExpr']=[expr(v) for v in split_values(effect['getpower'])]
            effect['givePowerExpr']=[expr(v) for v in split_values(effect['givepower'])]
        rows.append(dict(kind=kind,all=a,groups=[g[i] for i in sorted(g)],effect=effect))
    anim,=[x for x in owner['actions'] if x['action']==200]
    boxes=collision_boxes(anim,1,normalize_edges=True)
    require(anim['loop_start'] is None and all(f['time']>0 for f in anim['frames']) and all(f['x']==0 and f['y']==0 and not f['flip'] for f in anim['frames']),'AIR scope')
    header=dict(r['entries']);require(header['anim']=='200' and header['ctrl']=='0' and header['velset']=='0,0' and header['movetype']=='A','entry')
    return encode(dict(format=1,archive=ARCHIVE,routeOrdinal=36,routeState=int(dict(route['entries'])['value']),header=header,controllers=rows,durations=[f['time'] for f in anim['frames']],boxes=boxes,reach=max(b[2] for frame in boxes for b in frame),peers=peers,commands=cmds))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args();b=generate(a.archives);a.out.write_bytes(b);print(len(b),sha256(b).hexdigest())
