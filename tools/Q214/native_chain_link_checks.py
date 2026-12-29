"""Verify stationary hitshake boundary and trip system bank at contact, not inferred from later poses."""
import sys,json,hashlib,collections
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/Q188'))
from native_body_cases import observations,demand
PARENT='c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f'
def main():
    orig,extended,parent,out=map(Path,sys.argv[1:]);data=parent.read_bytes();demand(hashlib.sha256(data).hexdigest()==PARENT,'foreign Q200 parent');d=json.loads(data);stats=collections.Counter();proof=[]
    for e in d['epochs']:
        for f in e['frames']:
            r=f.get('receiver')
            if not r:continue
            name=e['entry']['route'];seat=1-e['entry']['seat'];tick=f['contact']['tick'];pos=f['geometry']['peerPos']+[0,0];times={v['tick']:v['before']['state']for v in r['timeline']};a,b=(observations(orig/run/name)for run in ('run1','run2'));demand(a==b,'native repeats disagree');seen=set();firstLife=None
            for l in a.splitlines():
                if not l.startswith(b'Q182 '):continue
                v=json.loads(l[5:]);t=v['tick']
                if v.get('seat')!=seat:continue
                if t in times and v['event']=='body'and v['state']==times[t]:
                    demand(t not in seen and v['xyvvBits']==pos,'stationary hitshake boundary changed');seen.add(t);stats['shakeBodies']+=1
                if t==tick+1 and v['event']=='end':firstLife=v['life']
            demand(seen==set(times)and firstLife==f['contact']['receiverLife']-f['contact']['pending']['damage'],'committed actual native payment differs');stats['payments']+=1
            sysvars=None
            if r['initial']['state']==5070:
                ys=[]
                for run in ('run1','run2'):
                    for l in observations(extended/run/name).splitlines():
                        if not l.startswith(b'Q182 '):continue
                        v=json.loads(l[5:]);
                        if v.get('seat')==seat and v['tick']==tick and v['event']=='end':demand(v['xyvvBits']==pos,'native trip position differs');ys.append(v['q210SysVars']);break
                demand(ys==[[0,0,0],[0,0,0]],'trip initial system variables not zero');sysvars=ys[0];stats['tripBanks']+=1
            proof.append(dict(route=name,seat=seat,contactTick=tick,shakeTicks=sorted(seen),xyvvBits=pos,paidLife=firstLife,tripSysvars=sysvars));stats['contacts']+=1
    demand(stats['contacts']==24 and stats['shakeBodies']==312 and stats['payments']==24 and stats['tripBanks']==4,'foreign linkage scope');result=json.dumps(dict(parent=PARENT,stats=dict(stats),cases=proof),sort_keys=True,separators=(',',':')).encode();demand(not out.exists()and not out.resolve().is_relative_to(ROOT),'private fresh output');out.write_bytes(result);out.chmod(0o600);print(dict(stats),hashlib.sha256(result).hexdigest())
if __name__=='__main__':main()
