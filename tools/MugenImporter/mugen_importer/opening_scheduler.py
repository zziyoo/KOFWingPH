"""Opt-in source-owned detector subhost and native-ordered actor queue.

The queue is executable and contains no observation/replay reader. Other
actors still need their actual negative/positive/physics callbacks; this is
not a full battle or final linked package. Checkpoints are tick boundaries.
"""
from dataclasses import dataclass,asdict
import json
from .opening_product import PINS,require,digest,wire,rows,node,document
from .opening_negative import load
from .opening_command import ai_helper_tick
from .expressions import Expr,evaluate

MT_I,MT_H,MT_A=32768,65536,131072
MOVES=(MT_I,MT_H,MT_A)

def compile_detector(ir,opening,command,engine):
    for path,pin in PINS.items():require(digest((engine/path).read_bytes())==pin,'native source changed')
    o=load(opening,digest(opening));c=load(command,digest(command))
    require(o['archive']==c['archive'],'foreign detector source')
    n,=[x for x in ir['states'] if x['number']==-1]
    orig,=[x for x in o['negative'] if x['state']==-1]
    rr=rows(n)
    require(rr==orig['rows'] and orig['ownerSha256']==ir['sourceFiles'][n['file']],'changed root negative source')
    creator,copy,normal=rr[86],rr[95],rr[67]
    require(creator==c['creators'][1] and creator['kind']=='helper' and copy['kind']=='varset','foreign detector sites')
    p=dict(creator['params']);w=dict(copy['params']);h=dict(c['aiBody']['header'])
    require(p['id']==p['stateno']=='30000' and p['keyctrl']=='1' and h['movetype'].upper()=='A'
            and normal['kind']=='changestate' and dict(normal['params']).get('value')=='200' and w=={'var(59)':'Helper(30000),var(59)','ignorehitpause':'1'},'unproved detector semantics')
    return wire(dict(format=1,archive=o['archive'],opening=digest(opening),command=digest(command),native=PINS,
                     create=creator,copy=copy,priorNormal=normal,move=MT_A,dependencyClosed=False,finalLinked=False))

class DetectorProgram:
    def __init__(self,product,pin,command):
        self.source=load(product,pin);self.pin=pin;self.command=command;self.command_pin=digest(command)
        c=load(command,self.command_pin)
        require(self.source['command']==self.command_pin and self.source['native']==PINS
                and self.source['archive']==c['archive'] and self.source['create']==c['creators'][1]
                and self.source['move']==MT_A,'foreign detector program')
    def negative(self,q,caller,*,hitpause=False,early_transfer=None):
        require(q.program is self and q.current==caller.id and caller.seat in q.source_seats and caller.key0 and not caller.marked,'unproved negative invocation')
        require(type(hitpause)==bool and early_transfer in (None,200),'unproved negative execution boundary')
        if early_transfer is not None:
            require(caller.slot==0 and caller.v59==-1 and not hitpause,'unproved earlier normal transfer')
            return dict(counts=[],created=None,write=None)
        counts=[];created=None;write=None
        def num(n):return Expr('number',str(n))
        def ev(raw):
            def rewrite(e):
                if e==Expr('call','numhelper',(num(30000),)):
                    v=q.count(caller.seat,30000);counts.append(v);return num(v)
                if e.kind=='redirect':
                    require(e.args==(Expr('call','helper',(num(30000),)),Expr('call','var',(num(59),))),'unproved detector redirect')
                    h=q.helpers(caller.seat,30000);require(len(h)==1,'unproved detector identity')
                    return num(h[0].v59)
                return Expr(e.kind,e.value,tuple(rewrite(x)for x in e.args))
            return evaluate(rewrite(node(raw)),{'ishelper':int(caller.slot>0),'var(59)':caller.v59})
        def fired(row):return all(ev(x)for x in row['all']) and any(all(ev(x)for x in group)for group in row['groups'])
        a,b=self.source['create'],self.source['copy']
        if not hitpause and fired(a):
            # HelperInit buffers its state; its first appended actionRun
            # enters with native default MT_I, then StateChange2 commits A.
            created=q._spawn(caller.id,30000,MT_I,True)
        if fired(b):
            p=dict(b['params'])
            v=int(ev(document(p['var(59)'])))
            require(v in (-1,1),'unproved detector latch')
            write=(caller.v59,v);caller.v59=v
        return dict(counts=counts,created=created.id if created is not None else None,write=write)
    def body(self,q,a,phase,commands):
        require(q.program is self and q.current==a.id and a.seat in q.source_seats and a.source==30000 and a.move in (MT_I,MT_A) and not a.marked,
                'unproved detector body')
        a.move=self.source['move']
        r=q.root(a.seat)
        res=ai_helper_tick(self.command,self.command_pin,commands,phase,a.v59,r.v59)
        a.v59=res['var59']
        if res['destroyRequested']:q.mark(a.id)
        return res

@dataclass
class Actor:
    id:int
    seat:int
    slot:int
    source:int
    parent:int
    move:int
    key0:bool
    v59:int=0
    marked:bool=False
    first:bool=False
    last:bool=False

class OrderedQueue:
    """Native CharList order, appended child pass, owner count and slots.

    The queue must be advanced explicitly by the host in source-controller
    order. spawn accepts only external non-detector body requests. The
    detector's allocation must come from the bound source product.
    """
    def __init__(self,program,limit,roots,*,source_seats):
        require(isinstance(program,DetectorProgram) and type(limit)==int and 1<=limit<=56,'unproved capacity')
        roots=tuple(roots)
        require(len(roots)==2 and {s for s,_ in roots}=={0,1} and all(type(s)==type(i)==int and i>0 for s,i in roots)
                and len({i for _,i in roots})==2,'unproved root identities')
        source_seats=tuple(source_seats)
        require(source_seats and len(set(source_seats))==len(source_seats) and all(type(s)==int and s in (0,1)for s in source_seats),'unproved source ownership')
        self.program=program;self.limit=limit;self.root_ids=dict(roots);self.source_seats=tuple(sorted(source_seats))
        self.actors={i:Actor(i,s,0,0,-1,MT_I,True) for s,i in roots}
        self.order=list(self.actors);self.last_id=max(self.order);self.tick=0;self.cursor=None;self.current=None
    def actor(self,i):return self.actors[i]
    def root(self,seat):return self.actor(self.root_ids[seat])
    def helpers(self,seat,source=0):
        self.root(seat)
        return sorted((a for a in self.actors.values() if a.seat==seat and a.slot>0 and not a.marked
                       and (source<=0 or a.source==source)),key=lambda a:a.slot)
    def count(self,seat,source):return len(self.helpers(seat,source))
    @staticmethod
    def priority(a):
        if a.first and not a.last:return 100
        if a.last and not a.first:return -100
        if a.move==MT_A:return 5
        if a.slot==0:return 4 if a.move==MT_I else 3
        return 2 if a.move==MT_I else 1
    def begin(self):
        require(self.cursor is None,'tick already running')
        self.order.sort(key=lambda i:(-self.priority(self.actor(i)),i))
        for a in self.actors.values():a.first=a.last=False
        self.cursor=0;self.current=None
    def next(self):
        require(self.cursor is not None,'tick not running')
        if self.cursor==len(self.order):self.current=None;return None
        self.current=self.order[self.cursor];self.cursor+=1
        return self.actor(self.current)
    def spawn(self,parent,source,move,key0):
        require(source!=30000,'detector requires source-owned request')
        return self._spawn(parent,source,move,key0)
    def _spawn(self,parent,source,move,key0):
        require(self.cursor is not None and self.current==parent,'unproved creator cursor')
        p=self.actor(parent)
        require(not p.marked and type(source)==int and source>0 and move in MOVES and type(key0)==bool,'unproved helper header')
        used={a.slot for a in self.actors.values() if a.seat==p.seat}
        slot=next((x for x in range(1,self.limit+1)if x not in used),None)
        if slot is None:return None
        i=self.last_id+1;require(i<2**31,'identity overflow')
        self.last_id=i;a=Actor(i,p.seat,slot,source,parent,move,key0)
        self.actors[i]=a;self.order.append(i)
        return a
    def mark(self,i):
        require(self.cursor is not None and i in self.actors and self.actor(i).slot>0,'unproved helper mark')
        self.actor(i).marked=True
    def finish(self):
        require(self.cursor==len(self.order) and self.current is None,'incomplete action queue')
        pruned=[]
        for i in reversed(self.order):
            a=self.actor(i)
            if not a.marked:continue
            require(a.slot>0,'root physical prune')
            for child in self.actors.values():
                if child.parent==i:child.parent=-1
            pruned.append((i,a.seat,a.slot,a.source))
            del self.actors[i]
        self.order=[i for i in self.order if i in self.actors]
        self.cursor=None;self.current=None;self.tick+=1
        return pruned
    def snapshot(self):
        require(self.cursor is None,'mid-action checkpoints not admitted')
        return wire(dict(program=self.program.pin,limit=self.limit,roots=self.root_ids,sourceSeats=self.source_seats,tick=self.tick,
                         lastId=self.last_id,order=self.order,actors=[asdict(self.actor(i)) for i in sorted(self.actors)]))
    def restore(self,data):
        require(self.cursor is None,'cannot replace running queue')
        d=json.loads(data)
        require(set(d)=={'program','limit','roots','sourceSeats','tick','lastId','order','actors'} and d['program']==self.program.pin
                and d['limit']==self.limit and d['sourceSeats']==list(self.source_seats) and d['roots']=={str(s):i for s,i in self.root_ids.items()},'foreign queue checkpoint')
        require(type(d['tick'])==type(d['lastId'])==int and d['tick']>=0 and 0<d['lastId']<2**31,'unproved clock')
        require(type(d['actors'])==list and type(d['order'])==list,'unproved queue')
        actors={};slots=set()
        for raw in d['actors']:
            require(set(raw)==set(Actor.__dataclass_fields__),'foreign actor schema')
            a=Actor(**raw)
            require(all(type(getattr(a,k))==int for k in ('id','seat','slot','source','parent','move','v59'))
                    and all(type(getattr(a,k))==bool for k in ('key0','marked','first','last'))
                    and 0<a.id<=d['lastId'] and a.id not in actors and a.seat in self.root_ids
                    and 0<=a.slot<=self.limit and (a.seat,a.slot)not in slots and a.move in MOVES
                    and not a.marked and a.v59 in (-1,0,1),'unproved actor state')
            if a.slot==0:require(a.id==self.root_ids[a.seat] and a.source==0 and a.parent==-1 and a.key0,'foreign root')
            else:require(a.id not in self.root_ids.values() and a.source>0 and (a.parent==-1 or 0<a.parent<a.id)
                         and (a.source!=30000 or a.move==MT_A and a.key0),'foreign helper')
            actors[a.id]=a;slots.add((a.seat,a.slot))
        require(set(self.root_ids.values())<=set(actors) and len(d['order'])==len(actors) and all(type(i)==int for i in d['order'])
                and set(d['order'])==set(actors),'unproved order or roots')
        for a in actors.values():
            if a.parent!=-1:require(a.parent in actors and actors[a.parent].seat==a.seat,'foreign parent')
        self.actors=actors;self.order=list(d['order']);self.tick=d['tick'];self.last_id=d['lastId']
