"""Private CNS opening body product and isolated positive-controller interpreter.

This is not a root scheduler. The caller must prove the full negative-state
sequence, shared RNG prefix, actor clocks, effects and actual LifeSet readbacks
before using anything in a live match. Transfer requests stop the current body;
they do not execute a successor's body in the same host tick.
"""
from dataclasses import dataclass, asdict, replace
from hashlib import sha256
from copy import deepcopy
import json,re
from .expressions import Expr,parse_expression,evaluate
from .source_ir import select_archive_positive_states

PINS={
 'src/compiler.go':'34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb',
 'src/bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8',
 'src/char.go':'57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed',
 'src/common.go':'1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b',
 'src/anim.go':'6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2',
 'src/system.go':'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1'}
def require(ok,message):
    if not ok:raise ValueError(message)
def digest(b):return sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def document(t):return parse_expression(t).document()
def node(e):return Expr(e['kind'],e['value'],tuple(node(x) for x in e['args']))
def rows(r):
    result=[]
    for i,c in enumerate(r['controllers']):
        guards=[];groups={};params=[]
        for k,v in c['entries']:
            if k=='triggerall':guards.append(document(v))
            elif k.startswith('trigger'):
                require(re.fullmatch(r'trigger[1-9][0-9]*',k),'unproved trigger group')
                groups.setdefault(int(k[7:]),[]).append(document(v))
            elif k!='type':params.append([k,v])
        require(groups and sorted(groups)==list(range(1,len(groups)+1)),'unproved group order')
        result.append(dict(site=i,line=c['line'],kind=c['type'],all=guards,groups=[groups[k] for k in sorted(groups)],params=params))
    return result

def compile_opening(ir,archive,definition,engine,states):
    require(all(re.fullmatch('[0-9a-f]{64}',x) for x in (archive,definition)),'owner identity')
    for name,h in PINS.items():require(digest((engine/name).read_bytes())==h,'pinned native '+name)
    chosen,precedence=select_archive_positive_states(ir)
    require(precedence is not None,'no proven cross-file selection')
    selected=[]
    for n in states:
        r,=[x for x in chosen['states'] if x['number']==n]
        h=dict(r['entries']);require(len(h)==len(r['entries']) and h.get('type')=='S' and set(h)<={'type','ctrl','anim','velset'} and h.get('ctrl','0')=='0' and h.get('velset','0,0')=='0,0','unproved opening header')
        rs=rows(r)
        require(all(c['kind'] in ('changeanim','explod','varrangeset','lifeset','varset','changestate','varrandom','assertspecial','playsnd') for c in rs),'unlinked positive controller')
        for c in rs:
            p=dict(c['params']);require(len(p)==len(c['params']),'duplicate effect key')
            kind=c['kind']
            if kind=='changeanim':
                require(set(p) in ({'value'},{'value','elem'}) and p['value'].isdigit() and p.get('elem','1')=='1','opening animation reset')
                effect=dict(animation=int(p['value']),element=1)
            elif kind=='varrangeset':
                require(p in ({'value':'0'},{'fvalue':'0'}),'opening bank reset')
                effect=dict(bank='int' if 'value'in p else 'float')
            elif kind in ('lifeset','changestate'):
                require(set(p)=={'value'},'opening literal transfer or life')
                effect=dict(value=document(p['value']))
            elif kind=='varset':
                require(len(p)==1,'opening single variable')
                k,v=next(iter(p.items()));m=re.fullmatch(r'var\((\d+)\)',k)
                require(m and 0<=int(m[1])<60,'opening integer bank')
                effect=dict(slot=int(m[1]),value=document(v))
            elif kind=='varrandom':
                require(set(p)=={'v','range'} and p['v'].isdigit(),'literal random slot')
                lo,hi=map(int,p['range'].split(','));require(0<=int(p['v'])<60 and 0<=lo<=hi<=1000,'random range')
                effect=dict(slot=int(p['v']),lo=lo,hi=hi)
            elif kind=='assertspecial':
                require(set(p)=={'flag'} and p['flag'].lower() in ('intro','nobardisplay'),'source intro flag')
                effect=dict(flag=p['flag'].lower())
            elif kind=='playsnd':
                require(set(p) in ({'value'},{'value','volume'}) and re.fullmatch(r's\d+,\s*\d+',p['value'],re.I),'opening voice')
                sound=p['value'][1:].split(',');effect=dict(group=int(sound[0]),sample=int(sound[1]),volume=int(p['volume']) if 'volume'in p else None)
            else:
                # Later-round Explod must remain visible in the source order.
                # The current isolated first-round scope refuses if it fires.
                effect=None
            c['effect']=effect
        selected.append(dict(state=n,owner=r['file'],line=r['line'],ownerSha256=ir['sourceFiles'][r['file']],header=h,rows=rs))
    neg=[]
    for n in (-3,-2,-1):
        r,=[x for x in ir['states']if x['number']==n]
        neg.append(dict(state=n,owner=r['file'],line=r['line'],ownerSha256=ir['sourceFiles'][r['file']],rows=rows(r)))
    actions={}
    for n in sorted({0}|{int(x['header']['anim']) for x in selected if 'anim'in x['header']}|
                        {c['effect']['animation'] for x in selected for c in x['rows'] if c['kind']=='changeanim'}):
        a,=[x for x in ir['actions']if x['action']==n]
        ds=[f['time'] for f in a['frames']]
        require(ds and all(t>0 for t in ds[:-1]) and (ds[-1]>0 or ds[-1]==-1) and a['loop_start'] is None,'source opening AIR')
        actions[str(n)]=ds
    data,=[dict(x['entries']) for x in ir['otherSections'] if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='data']
    return wire(dict(format=1,archive=archive,definition=definition,native=PINS,compilerOrder=precedence['compilerOrder'],
                     precedence=[r for r in precedence['suppressedDefinitions']if r['state']in states],
                     lifeMax=int(data['life']),positive=selected,negative=neg,actions=actions,dependencyClosed=False,finalLinked=False))

def rand(seed,lo,hi):
    # Exact integer formula from pinned common.go Random / Rand / RandI.
    w=seed//127773;seed=(seed-w*127773)*16807-w*2836
    if seed<=0:seed+=2147483647-int(seed==0)
    return seed,lo+seed//(2147483647//(hi-lo+1)+1)

@dataclass(frozen=True)
class OpeningCursor:
    product:str
    initialSeed:int
    seed:int
    draws:int
    state:int
    time:int
    animation:int
    air:int
    life:int
    vars:tuple
    fvars:tuple
    peerName:str
    peerAuthor:str
    initialVar10:int
    facts:tuple
    zeroReadback:int|None=None
    returned:bool=False

@dataclass(frozen=True)
class OpeningStep:
    after:OpeningCursor
    requests:tuple
    visits:int

class OpeningBank:
    """Isolated first-round positive phase only; no authorization to play."""
    def __init__(self,product,expected):
        self.product=digest(product);require(self.product==expected,'changed product')
        d=json.loads(product);require(d['format']==1 and not d['dependencyClosed'] and not d['finalLinked'],'unproved scope')
        self._bodies={x['state']:x for x in d['positive']};self._actions=d['actions'];self._life=d['lifeMax']
    def start(self,seed,life,peer,author,lifeMax,*,initialVar10,facts):
        require(type(seed)==int and 0<seed<2147483647 and lifeMax==self._life and type(life)==int and life==lifeMax,'initial full-life body facts')
        require(isinstance(peer,str) and isinstance(author,str) and peer.casefold() not in
                ('geese','geese howard','andy bogard','training','trm man') and bool(peer) and bool(author),'unadmitted special opponent')
        require(type(initialVar10)==int and initialVar10 in (0,2),'unproved entry variable')
        require(facts=={'roundno':1,'roundsexisted':0,'teammode':'Single','p4name':'','helper7600':0,'explod78000':0,'enemy24':0},'unsupported explicit observation domain')
        require(5900 in self._bodies,'root entry absent')
        v=[0]*60;v[10]=initialVar10
        return OpeningCursor(self.product,seed,seed,0,5900,0,0,0,life,tuple(v),(0,)*40,peer,author,initialVar10,tuple(sorted(facts.items())))
    def restore(self,data):
        d=dict(data);d['vars']=tuple(d['vars']);d['fvars']=tuple(d['fvars']);d['facts']=tuple(tuple(x) for x in d['facts']);f=OpeningCursor(**d)
        origin=self.start(f.initialSeed,self._life,f.peerName,f.peerAuthor,self._life,initialVar10=f.initialVar10,facts=dict(f.facts))
        require(f.facts==origin.facts and f.life==self._life,'initial observations or life drift')
        require(f.product==self.product and type(f.time)==type(f.air)==type(f.draws)==int and type(f.returned)==bool and 0<=f.time<=600 and 0<=f.air<=600 and 0<=f.draws<=2 and len(f.vars)==60 and len(f.fvars)==40 and all(type(x)==int for x in f.vars) and all(x==0 for x in f.fvars) and 0<=f.life<=self._life,'source cursor')
        seed=f.initialSeed
        for _ in range(f.draws):seed,sample=rand(seed,0,2)
        require(f.seed==seed and f.vars[0]==(0 if f.draws==0 else sample),'random cursor')
        require(f.vars[39]in (0,1) and f.vars[10]==(f.initialVar10 if f.state==5900 else 0) and all(x==0 for i,x in enumerate(f.vars)if i not in (0,10,39)),'unlinked variable cursor')
        if f.state==5900:
            require(f.zeroReadback is None and f.vars[39]==0,'unproved entry life observation')
        else:
            require(f.zeroReadback in (0,1,self._life) and f.vars[39]==int(f.zeroReadback==1),'unproved LifeSet observation')
        if f.returned:require(f.state==0 and f.animation==0 and f.time==f.air==0 and f.draws==2,'terminal cursor')
        else:
            require(f.state in self._bodies and str(f.animation)in self._actions,'unlinked body')
            if f.state==5900:require(f.time==f.air==f.draws==0,'root cursor')
            elif f.state==190:require(f.animation==0 and f.time==f.draws and f.draws<2 and f.air==f.time,'random choice cursor')
            else:
                require(f.draws==2 and f.state==191+f.vars[0] and f.animation==f.state and f.air==(0 if f.time==0 else max(1,f.time-48)) and f.time<=48+sum(self._actions[str(f.animation)][:-1])+4,'intro clock')
        return f
    def step(self,f,readbacks=()):
        self.restore(asdict(f));require(not f.returned,'terminal opening')
        pending=list(readbacks);out=[];visits=0;facts=dict(f.facts)
        v=list(f.vars);fv=list(f.fvars);seed,draws=f.seed,f.draws;life=f.life;anim,air=f.animation,f.air;zeroReadback=f.zeroReadback
        def ev(d):
            def rewrite(e):
                if e.kind=='redirect':
                    require(e.args[0]==Expr('symbol','enemy'),'unlinked redirect')
                    if e.args[1]==Expr('symbol','authorname'):return Expr('string',f.peerAuthor)
                    if e.args[1]==Expr('call','var',(Expr('number','24'),)):return Expr('number',str(facts['enemy24']))
                    raise ValueError('unlinked enemy fact')
                if e.kind=='call' and e.value in ('numexplod','numhelper'):
                    require(e.args==((Expr('number','78000'),) if e.value=='numexplod' else (Expr('number','7600'),)),'unlinked object predicate')
                    return Expr('number',str(facts['explod78000' if e.value=='numexplod' else 'helper7600']))
                return Expr(e.kind,e.value,tuple(rewrite(x) for x in e.args))
            ctx={'roundno':facts['roundno'],'roundsexisted':facts['roundsexisted'],'time':f.time,'anim':anim,'life':life,'lifemax':self._life,
                 'p2name':f.peerName,'p4name':facts['p4name'],'teammode':facts['teammode'],'turns':'Turns'}
            for i,n in enumerate(v):ctx[f'var({i})']=n
            ds=self._actions[str(anim)]
            for i in range(len(ds)):ctx[f'animelemtime({i+1})']=air-sum(max(0,t)for t in ds[:i])
            return evaluate(rewrite(node(d)),ctx)
        def fires(r):return all(ev(g) for g in r['all']) and any(all(ev(g)for g in grp)for grp in r['groups'])
        for row in self._bodies[f.state]['rows']:
            visits+=1
            if not fires(row):continue
            k=row['kind'];effect=deepcopy(row['effect']);require(effect is not None,'unlinked reached opening controller')
            if k=='varrangeset':
                if effect['bank']=='int':v=[0]*60
                else:fv=[0]*40
            elif k=='lifeset':
                target=int(ev(effect['value']))
                require(pending and type(pending[0])==int and 0<=pending[0]<=self._life,'actual LifeSet readback required')
                observed=pending.pop(0)
                require(observed in ({0,1,life} if target==0 else {target}),'foreign LifeSet observation')
                if target==0:zeroReadback=observed
                life=observed;effect=dict(value=target,observed=life)
            elif k=='varset':v[effect['slot']]=int(ev(effect['value']))
            elif k=='varrandom':
                seed,sample=rand(seed,effect['lo'],effect['hi']);draws+=1;v[effect['slot']]=sample;effect['sample']=sample
            elif k=='changeanim':anim=effect['animation'];air=0
            elif k=='changestate':
                target=int(ev(effect['value']));require(not pending,'unused life readback')
                require(target in self._bodies or target==0,'unlinked selected successor')
                out.append(dict(kind=k,site=row['site'],effect=dict(value=target)))
                # Transfer request only. The owner-specific actor must execute
                # its next header/negative phase; this local cursor does not.
                nextanim=0 if target==0 else int(self._bodies[target]['header'].get('anim',anim))
                r=OpeningCursor(f.product,f.initialSeed,seed,draws,target,0,nextanim,0,life,tuple(v),tuple(fv),f.peerName,f.peerAuthor,f.initialVar10,f.facts,zeroReadback,target==0)
                return OpeningStep(self.restore(asdict(r)),tuple(out),visits)
            out.append(dict(kind=k,site=row['site'],effect=effect))
        require(not pending,'unused life readback')
        # Only the isolated positive body clock and stationary AIR advance.
        r=replace(f,time=f.time+1,air=air+1,animation=anim,life=life,vars=tuple(v),fvars=tuple(fv),seed=seed,draws=draws,zeroReadback=zeroReadback)
        return OpeningStep(self.restore(asdict(r)),tuple(out),visits)
