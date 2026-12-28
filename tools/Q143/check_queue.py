"""Compare a source-owned detector subhost and generic queue with actual native
action observations. Non-detector bodies are external boundary callbacks, not
implemented playback; no detector event, allocation ID, slot or count may be
provided as an execution instruction. The host has no trace reader.
"""
from pathlib import Path
import sys,json,collections,hashlib
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.opening_scheduler import OrderedQueue,compile_detector,DetectorProgram,Actor, MT_I,MT_A,MT_H
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,digest,wire
from mugen_importer.opening_negative import compile_prefix
from mugen_importer.opening_menu import compile_menu
from mugen_importer.opening_actor import compile_actor
from mugen_importer.opening_command import compile_command

def source(archive,engine):
    s,a,g,p=archive_inputs(archive,act_request='1');assert not g
    ir=build_ir(s,a)
    o=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
    pr=compile_prefix(ir,o,engine,s.sprite_source);m=compile_menu(ir,pr,o,engine)
    ac=compile_actor(ir,o,pr,m,engine);cmd=compile_command(ir,pr,o,ac,engine)
    d=compile_detector(ir,o,cmd,engine)
    assert d==compile_detector(ir,o,cmd,engine)
    return d,cmd

def reject(fn):
    try:fn()
    except (ValueError,KeyError,TypeError):return 1
    raise AssertionError('unproved operation accepted')

def basic(program):
    # Source priority independent from observed native logs: all exact branches,
    # both flags cancellation, stable lower ID, same-tick appended actor.
    q=OrderedQueue(program,6,((0,10),(1,11)),source_seats=(0,1))
    q.begin();a=q.next();assert a.id==10
    ids=[]
    for source,move in ((100,MT_I),(101,MT_A),(102,MT_H),(103,MT_I),(104,MT_H),(105,MT_A)):
        x=q.spawn(a.id,source,move,False);assert x is not None;ids.append(x.id)
    assert q.spawn(a.id,106,MT_I,False) is None
    # Destroying does not free a slot until prune, even though NumHelper
    # immediately excludes the actor.
    seen=[a.id];q.mark(ids[0]);assert q.count(0,100)==0
    assert q.spawn(a.id,106,MT_I,False) is None
    while (a:=q.next()) is not None:seen.append(a.id)
    assert seen==[10,11]+ids
    assert q.finish()==[(ids[0],0,1,100)]
    q.actor(ids[1]).last=True
    q.actor(ids[2]).first=True
    q.actor(ids[3]).first=q.actor(ids[3]).last=True
    q.actor(11).move=MT_H
    q.begin();seen=[]
    while (a:=q.next()) is not None:
        seen.append(a.id)
        if a.id==10:
            x=q.spawn(a.id,106,MT_I,False);assert x.slot==1 and x.id==ids[-1]+1
    assert seen==[ids[2],ids[5],10,11,ids[3],ids[4],ids[1],ids[-1]+1]
    assert q.finish()==[]
    snap=q.snapshot();r=OrderedQueue(program,6,((0,10),(1,11)),source_seats=(0,1));r.restore(snap);assert r.snapshot()==snap
    z=json.loads(snap);z['actors'][2]['slot']=0
    n=reject(lambda:r.restore(wire(z)))
    z=json.loads(snap);z['lastId']=1;n+=reject(lambda:r.restore(wire(z)))
    z=json.loads(snap);z['actors'][2]['seat']=4;n+=reject(lambda:r.restore(wire(z)))
    z=json.loads(snap);z['program']='bad';n+=reject(lambda:r.restore(wire(z)))
    z=json.loads(snap);z['sourceSeats']=[0];n+=reject(lambda:r.restore(wire(z)))
    o=OrderedQueue(program,6,((0,10),(1,11)),source_seats=(1,));o.begin()
    first=o.next();assert first.seat==0
    n+=reject(lambda:program.negative(o,first))
    return n


def source_only(program):
    # Independent input-driven dual-owner fixture. No prerecorded actor
    # identities, birth/retirement times, source counts or output data.
    q=OrderedQueue(program,3,((0,10),(1,11)),source_seats=(0,1))
    births=[];marks=[];denials=0;refusals=0
    for t in range(7):
        q.begin()
        while (a:=q.next()) is not None:
            if a.marked:continue
            if a.slot==0 and t==0:
                assert q.spawn(a.id,7600,MT_I,True)
                assert q.spawn(a.id,99999,MT_I,True)
            if a.key0:
                n=program.negative(q,a,hitpause=(t==1 and a.slot==0))
                if n['created'] is not None:
                    b=q.actor(n['created']);births.append((t,b.seat,b.slot,a.source,b.id))
                    assert b.move==MT_I
                if t==2 and a.source in (7600,99999):
                    assert n['counts']==[0] and n['created'] is None;denials+=1
                if t==1 and a.slot==0:
                    assert n['counts']==[1] and n['write']==(0,-1)
            if a.source==30000:
                r=program.body(q,a,1,['a','AI'] if t==1 else [])
                assert a.move==MT_A
                if r['destroyRequested']:marks.append((t,a.seat,a.slot,a.id))
            if a.source==7600 and t==4:q.mark(a.id)
        prunes=q.finish()
        assert [x[0]for x in prunes if x[3]==30000]==list(reversed([x[3]for x in marks if x[0]==t]))
        if t==0:assert all(q.count(seat,30000)==1 for seat in (0,1))
        if t==1:assert all(q.root(seat).v59==-1 for seat in (0,1))
        if t>=2:assert all(q.count(seat,30000)==0 for seat in (0,1))
        snap=q.snapshot();r=OrderedQueue(program,3,((0,10),(1,11)),source_seats=(0,1));r.restore(snap)
        assert r.snapshot()==snap
    for seat in (0,1):
        own=[(t,slot,parent)for t,o,slot,parent,_ in births if o==seat]
        assert own==[(0,3,0),(3,3,7600),(4,3,7600),(5,1,99999),(6,1,99999)],own
    assert denials==4
    assert len({x[4]for x in births})==10
    q.begin();a=q.next()
    assert a.slot==0
    assert program.negative(q,a,early_transfer=200)=={'counts':[],'created':None,'write':None}
    refusals+=reject(lambda:q.spawn(a.id,30000,MT_A,True))
    refusals+=reject(lambda:q.snapshot())
    refusals+=reject(lambda:program.negative(q,a,early_transfer=201))
    refusals+=reject(lambda:program.negative(q,a,hitpause=True,early_transfer=200))
    refusals+=reject(lambda:q.finish())
    refusals+=reject(lambda:q.mark(a.id))
    return dict(births=len(births),marks=len(marks),capacityDenials=denials,refusals=refusals)


NAMES=['a','b','c','x','y','z','start','AI','/command']
COMMON=('BIRTH ','STEP ','Q142 ','Q142LIFE ','Q142VAR59 ','Q142READY ')

def read_native(path,baseline):
    lines=path.read_text().splitlines()
    assert [l for l in lines if l.startswith(COMMON)]==[l for l in baseline.read_text().splitlines() if l.startswith(COMMON)],'new observational hook perturbs native'
    ticks=collections.defaultdict(list);snap={}
    for l in lines:
        if l.startswith('Q143'):
            parts=l.split()
            ticks[int(parts[1])].append((parts[0][4:],parts[2:]))
        elif l.startswith('Q142 '):
            r=json.loads(l[5:]);snap[r['tick'],r['stage']]=r
    assert sorted(ticks)==list(range(420))
    return ticks,snap

def tp(s):assert s in ('true','false');return s=='true'
def actor_tuple(a):return (a.id,a.seat,a.slot,a.source,a.parent,a.move,a.key0,a.v59,a.marked)
def execute(q,program,events,snaps,seat,number):
    pre,finish,after=(snaps[number,x] for x in ('pre','finish','tick'))
    sorting=[v for k,v in events if k=='SORT']
    # Only MoveType and priority flags of unrelated controllers are input
    # boundary observations. Actual order and identities must already agree.
    assert q.order==[int(x[0]) for x in sorting]
    assert q.order==[x['id'] for x in pre['queue']]
    for row in sorting:
        ident,owner,slot,move=map(int,row[:4]);first,last=map(tp,row[4:])
        a=q.actor(ident);assert (a.seat,a.slot)==(owner,slot)
        if a.source==30000:assert (a.move,a.first,a.last)==(move,first,last)
        else:a.move=move;a.first=first;a.last=last
    runs={}
    queue_meta={v['id']:v for v in finish['queue']}
    blocks=[];block=None;prunes=[]
    for k,v in events:
        if k=='SORT':continue
        if k=='RUN':
            assert block is None
            block=[];blocks.append(block);runs[int(v[0])]=v
        if k=='PRUNE':
            assert block is None
            prunes.append(tuple(map(int,v)));continue
        assert block is not None,(number,k,v)
        block.append((k,v))
        if k=='AFTER':block=None
    assert block is None
    q.begin();nrun=nbody=nnegative=ncount=nbirth=nmark=external=0
    for block in blocks:
        k,entry=block[0];assert k=='RUN'
        a=q.next();assert a is not None
        ident,owner,slot,source_id,state,move=map(int,entry[:6])
        assert (a.id,a.seat,a.slot,a.source)==(ident,owner,slot,source_id),(number,'queue mismatch',a,entry)
        assert not tp(entry[6]) and not tp(entry[7]) and int(entry[8])==3,'scope only active first-round passes'
        if a.source==30000:assert a.move==move and move in (MT_I,MT_A)
        else:a.move=move
        assert a.key0==queue_meta[a.id]['keyctrl'][0]
        nrun+=1
        # All actual *non-detector* allocations are explicitly supplied by
        # the not-yet-linked caller bodies; identity and slot are calculated.
        def alloc(v):
            nonlocal external
            i,o,sl,parent=map(int,v)
            child=runs[i];source=int(child[3]);mt=int(child[5]);key=queue_meta[i]['keyctrl'][0]
            assert source!=30000 and parent==a.id
            c=q.spawn(parent,source,mt,key)
            assert c is not None
            assert (c.id,c.seat,c.slot,c.parent)==(i,o,sl,parent),(number,'external allocation',c,v)
            external+=1
        negative=[i for i,x in enumerate(block) if x[0]=='NEG']
        assert len(negative)==int(a.key0), (number,'negative eligibility',a,negative)
        boundary=negative[0] if negative else 1
        for k,v in block[1:boundary]:
            if k=='ALLOC':alloc(v)
            else:assert k=='COUNT' and int(v[3])==-2,(number,k,v)
        pending=block[boundary+1:-1] if negative else block[1:-1]
        if negative:
            v=block[boundary][1];assert tuple(map(int,v[:4]))==(a.id,a.seat,a.source,a.v59)
            prior_state=int(v[4]);hp=tp(v[5])
        allocs=[v for k,v in pending if k=='ALLOC']
        det_allocs=[tuple(map(int,v)) for v in allocs if int(runs[int(v[0])][3])==30000]
        if owner==seat and negative:
            end,=[v for k,v in pending if k=='NEGEND']
            i,state_after=map(int,end[:2]);assert i==a.id
            changed=tp(end[2]);early=None
            if changed:
                # This is an observation from the preceding source body, not
                # an inferred detector output. Only the actual earlier site
                # 67 State200 is admitted in this scoped native host.
                assert a.slot==0 and prior_state==0 and state_after==200 and not hp
                early=200
            n=program.negative(q,a,hitpause=hp,early_transfer=early);nnegative+=1
            expected=[int(v[4]) for k,v in pending if k=='COUNT' and int(v[3])==-1]
            assert n['counts']==expected,(number,source_id,n,expected)
            ncount+=len(expected)
            assert (n['created'] is not None)==bool(det_allocs)
            if det_allocs:
                assert len(det_allocs)==1
                c=q.actor(n['created']);assert (c.id,c.seat,c.slot,c.parent)==det_allocs[0]
                nbirth+=1
        else:assert not det_allocs
        for v in allocs:
            if int(runs[int(v[0])][3])!=30000:alloc(v)
        bodies=[v for k,v in pending if k=='BODY']
        if source_id==30000:
            assert len(bodies)==1
            v=bodies[0]
            i,o,phase,local=map(int,v[:4]);assert (i,o,local)==(a.id,a.seat,a.v59)
            cmd=[name for name,value in zip(NAMES,v[4:])if tp(value)]
            assert len(v[4:])==len(NAMES)
            result=program.body(q,a,phase,cmd);nbody+=1
            marks=[v for k,v in pending if k=='MARK']
            assert len(marks)==int(result['destroyRequested'])
            if marks:
                m=marks[0];assert tuple(map(int,m[:4]))==(a.id,a.seat,a.slot,a.source) and not tp(m[4]) and a.marked
                nmark+=1
        else:
            assert not bodies
            for k,v in pending:
                if k=='MARK':
                    i,o,sl,hid=map(int,v[:4])
                    assert hid!=30000 and (i,o,sl,hid)==(a.id,a.seat,a.slot,a.source) and not tp(v[4])
                    q.mark(i)
        k,v=block[-1];assert k=='AFTER'
        i,o,sl,hid,bank=map(int,v[:5])
        assert (a.id,a.seat,a.slot,a.source,a.v59,a.marked)==(i,o,sl,hid,bank,tp(v[5])),(number,a,v)
    assert q.next() is None
    assert q.order==[x['id'] for x in finish['queue']]
    helper_meta={v['id']:v for v in finish['helpers'] or [] if v['index']>=0}
    for i in q.order:
        a=q.actor(i);b=queue_meta[i]
        assert (a.seat,a.source,a.marked,a.key0)==(b['seat'],b['helperId'],b['destroyed'],b['keyctrl'][0])
        # Unrelated positive states may change MoveType; that is the next
        # scheduler input and is not claimed as implemented by this host.
        if a.source==30000:assert a.move==b['moveType']
        else:a.move=b['moveType']
        if a.slot:
            h=helper_meta[i];assert (a.slot,a.parent,a.v59,a.marked)==(h['index'],h['parent'],h['v59'],h['destroyed'])
        else:assert a.v59==next(r['v59'] for r in finish['roots'] if r['id']==i)
    assert q.finish()==prunes,(number,'reverse prune mismatch',prunes)
    assert q.order==[x['id'] for x in after['queue']]
    for h in after['helpers'] or []:
        if h['index']<0:assert h['id'] not in q.actors
        else:
            a=q.actor(h['id']);assert (a.slot,a.parent,a.source,a.v59)==(h['index'],h['parent'],h['helperId'],h['v59'])
    return nrun,nbody,nnegative,ncount,nbirth,nmark,external,len(prunes)

def native(program,native,baseline,repeat):
    repeat_hash=hashlib.sha256();repeat_rows=0
    receipts=[];totals=[0]*8;restores=0
    for path in sorted(native.glob('*.log')):
        _,s,_,=path.stem.split('-');seat=int(s)
        ticks,snaps=read_native(path,baseline/path.name)
        both=tuple(x.encode() for x in COMMON)+(b'Q143',)
        a=[l for l in path.read_bytes().splitlines() if l.startswith(both)]
        b=[l for l in (repeat/path.name).read_bytes().splitlines() if l.startswith(both)]
        assert a==b,'detailed hook repeat diverged'
        for l in a:repeat_hash.update(l+b'\n')
        repeat_rows+=len(a)
        roots=tuple((r['seat'],r['id']) for r in sorted(snaps[0,'pre']['roots'],key=lambda x:x['id']))
        q=OrderedQueue(program,56,roots,source_seats=(seat,))
        counts=[0]*8
        for t in range(420):
            snapshot=q.snapshot()
            r=OrderedQueue(program,56,roots,source_seats=(seat,));r.restore(snapshot)
            assert r.snapshot()==snapshot
            result=execute(q,program,ticks[t],snaps,seat,t)
            alt=execute(r,program,ticks[t],snaps,seat,t)
            assert result==alt and q.snapshot()==r.snapshot()
            restores+=1
            counts=[i+j for i,j in zip(counts,result)]
        totals=[i+j for i,j in zip(totals,counts)]
        receipts.append(dict(route=path.stem,counts=counts,checkpoint=digest(q.snapshot())))
        print(path.stem,counts,flush=True)
    assert len(receipts)==8 and totals[4]==1668 and totals[5]==1664 and restores==3360
    return dict(totals=totals,restores=restores,routes=receipts,repeatRows=repeat_rows,repeatDigest=repeat_hash.hexdigest())

if __name__=='__main__':
    archive,engine=map(Path,sys.argv[1:3])
    product,cmd=source(archive,engine)
    p=DetectorProgram(product,digest(product),cmd)
    n=basic(p);independent=source_only(p)
    if len(sys.argv)>3:
        result=native(p,Path(sys.argv[3]),Path(sys.argv[4]),Path(sys.argv[5]))
        result.update(product=digest(product),synthetic_refusals=n,independent=independent)
        print(json.dumps(result,indent=2))
    else:print('basic',n,independent)
