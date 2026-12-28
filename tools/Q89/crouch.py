"""Private exact Rugal owned crouch body and raw command contract."""
import argparse,sys,re
from pathlib import Path
from hashlib import sha256
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q71'))
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q64'))
from global_prefix import ARCHIVE,archive_inputs,build_ir,encode,expr,require
from owned_motion import q65_bytes,compile_owned,PINS
from mugen_importer.state200 import collision_boxes
def generate(archives,engine):
    src=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE)
    s,a,gaps,prov=archive_inputs(src);require(not gaps,'exact archive dependencies');ir=build_ir(s,a)
    owner=prov['dependencies']['stcommon']
    motion=q65_bytes('Rugal2002',compile_owned(s,a,prov,engine))
    rows=[]
    for n,count in ((10,3),(11,1),(12,1)):
        row,=[r for r in ir['states'] if r['number']==n]
        require(row['file']==owner and len(row['controllers'])==count,'actual unique owner state')
        header=dict(row['entries'])
        require(header['anim']==str(n) and header['type']==('S' if n==12 else 'C') and header['physics']==header['type'],'authored crouch header')
        compiled=[]
        for c in row['controllers']:
            params={};all_=[];groups={}
            for k,v in c['entries']:
                if k=='triggerall':all_.append(expr(v))
                elif k.startswith('trigger'):groups.setdefault(int(k[7:]),[]).append(expr(v))
                elif k!='type':params[k]=v
            require(sorted(groups)==list(range(1,len(groups)+1)),'trigger order')
            compiled.append(dict(kind=c['type'],all=all_,groups=[groups[i] for i in sorted(groups)],params=params))
        rows.append(dict(state=n,header=header,controllers=compiled))
    actions=[]
    for n in (6,10,11,12):
        a,=[a for a in ir['actions'] if a['action']==n]
        duration=[f['time'] for f in a['frames']]
        require((duration==[-1] if n==11 else all(t>0 for t in duration)) and not any(collision_boxes(a,1,normalize_edges=True)),'actual nonattack crouch AIR')
        actions.append(dict(action=n,durations=duration,loopStart=a['loop_start']))
    commands=[]
    for c in ir['commands']:
        d=dict(c['entries'])
        if d.get('name') in ('"down"','"holddown"'):
            require(d['command']==('D' if d['name']=='"down"' else '/$D') and d.get('time')=='1' and d.get('buffer.time','1')=='1','source raw down route')
            commands.append(dict(name=d['name'].strip('"'),command=d['command'],time=1))
    require(len(commands)==2,'both down commands')
    constants={}
    r,=[r for r in ir['otherSections'] if r['file']==ir['sourceInfo']['characterCnsMember'] and r['title']=='movement']
    d=dict(r['entries'])
    for k in ('stand.friction','crouch.friction'):constants[k]=d[k]
    require(constants=={'stand.friction':'.85','crouch.friction':'.82'},'actual friction')
    return encode(dict(format=1,archive=ARCHIVE,motionSha256=sha256(motion).hexdigest(),ownerSha256=ir['sourceFiles'][owner],nativeSources=PINS,
         states=rows,animations=actions,commands=commands,constants=constants))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();b=generate(a.archives,a.engine);a.out.write_bytes(b);print(len(b),sha256(b).hexdigest())
