"""Private Krizalid owned State 0 body for post-hit return."""
import argparse,sys
from pathlib import Path
from hashlib import sha256
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q77'))
from contact import KRIZ,archive_inputs,build_ir,encode,require
from global_prefix import expr
def generate(archives,engine):
    p=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==KRIZ)
    s,a,g,prov=archive_inputs(p,ikemen_root=engine);require(not g,'peer gap');ir=build_ir(s,a)
    r,=[r for r in ir['states'] if r['number']==0]
    require(r['file']==ir['sourceInfo']['characterCnsMember'] and dict(r['entries'])=={'type':'S','physics':'S','sprpriority':'0'},'owned neutral header')
    rows=[]
    for c in r['controllers']:
        params={};all_=[];groups={}
        for k,v in c['entries']:
            if k=='triggerall':all_.append(expr(v))
            elif k.startswith('trigger'):groups.setdefault(int(k[7:]),[]).append(expr(v))
            elif k!='type':params[k]=v
        require(c['type'] in ('changeanim','velset','changestate') and sorted(groups)==list(range(1,len(groups)+1)),'neutral controller')
        rows.append(dict(kind=c['type'],all=all_,groups=[groups[i] for i in sorted(groups)],effect={k:expr(v) for k,v in params.items()}))
    require(len(rows)==4,'neutral body inventory')
    anim,=[a for a in ir['actions'] if a['action']==0]
    require(anim['loop_start'] is None and all(f['time']>0 for f in anim['frames']),'finite neutral AIR')
    return encode(dict(format=1,archive=KRIZ,ownerSha=ir['sourceFiles'][r['file']],header=dict(r['entries']),controllers=rows,durations=[f['time'] for f in anim['frames']]))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args();b=generate(a.archives,a.engine);a.out.write_bytes(b);print(len(b),sha256(b).hexdigest())
