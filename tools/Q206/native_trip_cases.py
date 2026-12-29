"""Private oracle: ordered native trip flight after Q200 transfer."""
import sys,json,hashlib,collections
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/Q188'))
from native_body_cases import observations,demand
PARENT='c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f'
NATIVE='c06d00a0ff07d91a9a28a430ff9336b695cd01e6366dd314d1aeeb3c809ca897'
KEYS=('state','time','anim','air','animTime','ctrl','face','prev','rng','xyvvBits','typeText','physicsText','moveText')
def snap(d):return {k:d[k]for k in KEYS}
def main():
    proof,parent,out=map(Path,sys.argv[1:]);data=parent.read_bytes();demand(hashlib.sha256(data).hexdigest()==PARENT,'foreign parent')
    doc=json.loads(data);demand(doc['receiverNativeDigest']==NATIVE,'foreign native source');cases=[];stats=collections.Counter();dig=hashlib.sha256()
    for e in doc['epochs']:
        for fr in e['frames']:
            r=fr.get('receiver')
            if not r or r['initial']['state']!=5070:continue
            name=e['entry']['route'];start=r['timeline'][-1]['tick'];seat=1-e['entry']['seat']
            a,z=(observations(proof/run/name)for run in ('run1','run2'));demand(a==z,'native repeat mismatch');dig.update(name.encode()+b'\n'+a)
            grouped=collections.defaultdict(list)
            for line in a.splitlines():
                if not line.startswith(b'Q182 '):continue
                v=json.loads(line[5:]);t=v['tick']
                if v.get('seat')==seat and start-1<=t<=start+40:grouped[t].append(v)
            seq=[]
            for t in range(start,start+40):
                rows=grouped[t];body,=[v for v in rows if v['event']=='body'and v['state']==5071];bk=body['seq'];after=next(v for v in rows if v['seq']>bk and v['event']=='postBody' and (v['state']==5071 or v['state']==5100))
                # nested authored state0 postBody is first on the return tick; direct sites remain inside 5001.
                sites=[v['site']for v in rows if v['event']=='controller'and v.get('minus')==0 and v['state']==5071 and v['seq']>bk]
                draws=[(v['before'],v['after'])for v in rows if v['event']=='random'and v.get('minus')==0 and v['state']==5071 and v['seq']>bk]
                prior,=[v for v in grouped[t-1]if v['event']=='end'];pre,=[v for v in rows if v['event']=='preCollision'];end,=[v for v in rows if v['event']=='end']
                demand(pre['xyvvBits']==end['xyvvBits'],'external motion intervened')
                target=next((v for v in rows if v['event']=='state'and v['seq']>bk and v['state']==5100),None)
                seq.append(dict(tick=t,body=snap(body),sites=sites,draws=draws,priorHit=prior['hitTime'],slide=prior['slide'],hitX=prior['hitX'],hitY=prior['hitY'],pre=snap(pre),end=snap(end),hitTime=end['hitTime'],target=None if target is None else snap(target)))
                stats['ticks']+=1;stats['draws']+=len(draws)
                if target is not None:
                    demand(end['state']==5100 and not end['ctrl'],'return missing');break
            else:raise ValueError('unclosed trip flight')
            demand(seq[0]['body']['time']==0 and seq[0]['body']['air']==0 and seq[0]['body']['prev']==5070,'missing Q200 handoff')
            cases.append(dict(route=name,seat=seat,attack=e['entry']['expected']['state'],attackFacing=fr['geometry']['attackFace'],var40=fr['native']['vars'][40],frames=seq));stats['cases']+=1;stats['returns']+=1
    demand(stats['cases']==4 and stats['returns']==4,'trip episode count')
    payload=json.dumps(dict(parent=PARENT,native=NATIVE,subsetDigest=dig.hexdigest(),stats=dict(stats),cases=cases),sort_keys=True,separators=(',',':')).encode()
    demand(not out.exists()and not out.resolve().is_relative_to(ROOT),'private fresh output');out.write_bytes(payload);out.chmod(0o600);print(dict(stats),hashlib.sha256(payload).hexdigest())
if __name__=='__main__':main()
