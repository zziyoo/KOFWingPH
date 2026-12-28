"""Actual Rugal intro and AI helper sources, private exact product."""
import argparse,sys,json,re
from hashlib import sha256
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q71'))
from global_prefix import ARCHIVE,archive_inputs,build_ir,encode,expr,require
def generate(archives,engine):
    p=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE)
    s,a,g,_=archive_inputs(p);require(not g,'owner gap');ir=build_ir(s,a)
    rows=[]
    for n,count in ((5900,4),(190,3),(191,5),(192,7),(20000,4)):
        r,=[x for x in ir['states'] if x['number']==n]
        require(len(r['controllers'])==count,'opening controller count')
        cc=[]
        for c in r['controllers']:
            params={};all_=[];groups={}
            for k,v in c['entries']:
                # The legacy parser's redirected command comparison otherwise
                # binds its equality after &&. Preserve the actual two
                # independently matched command operands, only for this exact
                # source syntax and matching known token.
                match=re.fullmatch(r'command = "([a-z]+)" && root,command = "\1"',v)
                if n==20000 and match:
                    cmd=match.group(1);v=f'command = "{cmd}" && (root,command = "{cmd}")'
                if k=='triggerall':all_.append(expr(v))
                elif k.startswith('trigger'):groups.setdefault(int(k[7:]),[]).append(expr(v))
                elif k!='type':params[k]=v
            require(sorted(groups)==list(range(1,len(groups)+1)),'trigger groups')
            cc.append(dict(kind=c['type'],all=all_,groups=[groups[i] for i in sorted(groups)],params=params))
        rows.append(dict(state=n,header=dict(r['entries']),controllers=cc))
    actions=[]
    for n in (191,192,7010,9999):
        a,=[x for x in ir['actions'] if x['action']==n]
        actions.append(dict(action=n,durations=[f['time'] for f in a['frames']],loopStart=a['loop_start']))
    native=sha256((engine/'src/bytecode.go').read_bytes()).hexdigest()
    require(native=='919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8','native controller semantics')
    return encode(dict(format=1,archive=ARCHIVE,native=native,states=rows,animations=actions))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args();b=generate(a.archives,a.engine);a.out.write_bytes(b);print(len(b),sha256(b).hexdigest())
