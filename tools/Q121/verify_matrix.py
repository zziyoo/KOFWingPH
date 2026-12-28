"""Compare live matrix receipts with the independently scanned display geometry."""
import sys,json,hashlib
from pathlib import Path
def require(x,label):
    if not x:raise AssertionError(label)
def verify(candidate,receipts):
    raw=Path(candidate).read_bytes()
    require(hashlib.sha256(raw).hexdigest()=='fdfbe01f4eb9a2227e7684a9b2d99acf41e5cad3dd9c5d6f772bebe157ec8bdc','source candidate pin')
    witnesses={(r['seat'],r['first'],r['second']):r for r in json.loads(raw)}
    seen=set();pre=steps=hits=refusals=first_hits=exact=other=0
    for name in receipts:
        content=json.loads(Path(name).read_bytes())
        require(content['failures']==0 and content['cases']==26 and len(content['receipts'])==26,'matrix suite')
        pre+=content['pre'];steps+=content['steps'];hits+=content['hits'];refusals+=content['refusals']
        for r in content['receipts']:
            key=(r['seat'],r['first'],r['second'])
            k=(r['seed'],)+key
            require(k not in seen and r['seed'] in (1,191702),'duplicate or unproved source scenario')
            seen.add(k);w=witnesses[key]
            require(r['cf']==r['beforeFrame']+w['contactTick']-1 and r['ae']==w['ae'] and r['he']==w['he1'],'display and contact clock')
            if w['he0']==w['he1']:
                require((r['ox'],r['oy'])==(w['overlap']['OverlapX'],w['overlap']['OverlapY']),'same-element independent collision bits')
                exact+=1
            else:
                # The live test separately computes the exact geometry at
                # he1. The old scan records its overlap bits at he0 only.
                other+=1
            require(len(r['latestHits'])==1 and r['life']==1200-sum(r['firstHits'])-sum(r['latestHits']),'cumulative source health')
            require(r['actorReturn']>r['cf'] and r['receiverReturn']>r['cf'],'actual new return')
            first_hits+=len(r['firstHits'])
    require(len(seen)==104 and {(s,)+k for s in (1,191702) for k in witnesses}==seen,'complete matrix')
    require((pre,steps,hits,refusals,first_hits,exact,other)==(9428,4432,104,728,120,96,8),'matrix aggregate')
    print(f'104 routes / {pre} prior restores / {steps} new restores / {first_hits}+{hits} payments / {refusals} restore-scope refusals / {exact} independent same-element collision receipts / {other} different adjacent AIR element checks in live host')
if __name__=='__main__':verify(sys.argv[1],sys.argv[2:])
