"""Source-ordered command-helper timer and AI detector requests.

Named commands are externally observed native trigger truths, not a physical
key decoder. The local checkpoint binds logical owner/actor identity only.
"""
from .opening_product import PINS,require,digest,wire,rows,node,document
from .opening_negative import load,_bank
from .opening_tail import f32
from .source_ir import select_archive_positive_states
from .expressions import Expr,evaluate
import json,re,math
from copy import deepcopy
from functools import lru_cache

@lru_cache(maxsize=2)
def _loaded(product,pin):return load(product,pin)

def compile_command(ir,prefix,opening,actor,engine):
    for name,h in PINS.items():require(digest((engine/name).read_bytes())==h,'native source changed')
    p=load(prefix,digest(prefix));a=load(actor,digest(actor));o=json.loads(opening)
    require(p['opening']==digest(opening) and a['prefix']==digest(prefix) and p['archive']==a['archive']==o['archive'],'foreign actor source')
    selected,_=select_archive_positive_states(ir)
    bodies=[];names=set()
    def scan(x):
        if x.kind=='binary' and x.value in ('=','!=') and x.args[0]==Expr('symbol','command'):
            require(x.args[1].kind=='string','unproved command name');names.add(x.args[1].value)
        for arg in x.args:scan(arg)
    for i in (99999,30000):
        r,=[x for x in selected['states']if x['number']==i]
        b=dict(state=i,line=r['line'],ownerSha256=ir['sourceFiles'][r['file']],rows=rows(r),header=r['entries'])
        if i==99999:
            src,=[x for x in p['helpers']if x['state']==i]
            require(src['rows']==b['rows'] and src['ownerSha256']==b['ownerSha256'],'changed command helper source')
        for q in b['rows']:
            for e in q['all']+sum(q['groups'],[]):scan(node(e))
            if q['kind']in ('varset','varadd'):
                for k,v in q['params']:
                    if k!='ignorehitpause':scan(node(document(v)))
        bodies.append(b)
    defs=[]
    for c in ir['commands']:
        v=dict(c['entries']);name=v.get('name','').strip('"')
        if name in names:
            require(len(v)==len(c['entries']) and 'command'in v,'ambiguous command definition')
            defs.append(dict(name=name,entries=c['entries'],line=c['line'],ownerSha256=ir['sourceFiles'][c['file']]))
    require({x['name']for x in defs}==names,'unlinked named command definition')
    neg,=[r for r in o['negative']if r['state']==-1]
    creators=[p['negative'][1]['rows'][16],neg['rows'][86]]
    for i,c in zip((99999,30000),creators):
        k=dict(c['params']);require(c['kind']=='helper' and k['id']==k['stateno']==str(i) and k['keyctrl']=='1','unproved keyctrl owner')
    defaults,=[x for x in ir['otherSections'] if x['file']==ir['sourceInfo']['commandMember'] and x['title']=='defaults']
    remap,=[x for x in ir['otherSections'] if x['file']==ir['sourceInfo']['commandMember'] and x['title']=='remap']
    input_pin='8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'
    require(digest((engine/'src/input.go').read_bytes())==input_pin,'native input source changed')
    return wire(dict(format=1,actor=digest(actor),prefix=digest(prefix),archive=p['archive'],commandBody=bodies[0],aiBody=bodies[1],
                     defaults=defaults['entries'],remap=remap['entries'],inputNative=input_pin,
                     creators=creators,definitions=defs,dependencyClosed=False,finalLinked=False))

def source_body(d,body,vars_,fvars,commands,root_x,dist,phase,root59):
    v=_bank(vars_)
    require(type(fvars)==list and len(fvars)==40 and all(type(x)in (int,float) and math.isfinite(x) for x in fvars),'unproved float bank')
    fv=[f32(x)for x in fvars]
    names={c['name']for c in d['definitions']}
    require(type(commands)==list and len(commands)==len(set(commands)) and all(type(x)==str for x in commands) and set(commands)<=names,'unlinked named command observation')
    commands=set(commands);out=[];visits=[]
    def ev(x):
        def rewrite(e):
            if e.kind=='redirect':
                require(e.args[0]==Expr('symbol','root'),'unproved command helper redirect')
                t=e.args[1]
                if t==Expr('symbol','pos x'):return Expr('number',str(root_x))
                if t==Expr('call','var',(Expr('number','59'),)):return Expr('number',str(root59))
                raise ValueError('unlinked root observation')
            if e.kind=='binary' and e.value in ('=','!=') and e.args[0]==Expr('symbol','command'):
                require(e.args[1].kind=='string' and e.args[1].value in names,'unlinked command')
                found=e.args[1].value in commands
                return Expr('number',str(int(found if e.value=='='else not found)))
            return Expr(e.kind,e.value,tuple(rewrite(n)for n in e.args))
        return evaluate(rewrite(node(x)),{'ishelper':1,'p2dist x':dist,'roundstate':phase,
                **{f'var({i})':t for i,t in enumerate(v)},**{f'fvar({i})':t for i,t in enumerate(fv)}})
    destroy=False
    for row in body['rows']:
        fire=all(ev(x)for x in row['all']) and any(all(ev(x)for x in g)for g in row['groups'])
        visits.append([row['site'],bool(fire)])
        if not fire:continue
        k=row['kind'];p=dict(row['params']);require(len(p)==len(row['params']),'duplicate reached parameter')
        e=dict(site=row['site'],kind=k)
        if k in ('varset','varadd'):
            q={x:y for x,y in p.items()if x!='ignorehitpause'}
            require(len(q)==1,'unproved helper bank write')
            name,value=next(iter(q.items()));m=re.fullmatch(r'(f?var)\((\d+)\)',name);require(m,'unlinked slot')
            i=int(m[2]);b=v if m[1]=='var'else fv;require(0<=i<len(b),'helper slot')
            n=ev(document(value))
            if k=='varadd':n+=b[i]
            b[i]=int(n)if b is v else f32(n)
            e.update(bank='int'if b is v else'float',slot=i,value=b[i])
        elif k=='posset':e.update(x=ev(document(p['x'])),y=ev(document(p['y'])))
        elif k in ('assertspecial','nothitby','hitby','attackdist','turn','ctrlset'):e['params']=p
        elif k=='destroyself':require(body['state']==30000 and row['site']==6,'unproved helper retirement');destroy=True
        else:raise ValueError('unlinked reached command helper '+k)
        out.append(e)
    return dict(vars=v,fvars=fv,visits=visits,requests=out,destroyRequested=destroy)

def ai_helper_tick(product,pin,commands,phase,local59,root59):
    d=_loaded(product,pin)
    require(phase in (0,1,2) and local59 in (-1,0,1) and root59 in (-1,0,1),'unproved detector scope')
    v=[0]*60;v[59]=local59
    q=source_body(d,d['aiBody'],v,[0]*40,commands,0,0,phase,root59)
    q['var59']=q['vars'][59]
    return q

class CommandHelperHost:
    """Bounded named observation state, attached to actual source actor ledger."""
    def __init__(self,product,pin,actors):
        self.d=_loaded(product,pin);self.pin=pin;self.actors=actors;self.helpers={}
        require(self.d['actor']==actors.pin,'foreign logical actor authority')
    def _ensure(self,side):
        owner=self.actors._actor(side,99999)
        if side not in self.helpers:
            self.helpers[side]=dict(side=side,token=owner['token'],time=0,vars=[0]*60,fvars=[0.]*40)
        a=self.helpers[side]
        require(a['token']==owner['token'],'changed command helper identity')
        return a
    def tick(self,side,time,commands,dist):
        a=self._ensure(side);r=self.actors._root(side)
        require(type(time)==int and 0<=time<=1000 and time==a['time'] and type(dist)==int,'stale/foreign command helper clock')
        q=source_body(self.d,self.d['commandBody'],a['vars'],a['fvars'],commands,r['x'],dist,0,0)
        require(not q['destroyRequested'],'foreign command helper retirement')
        a['vars']=q['vars'];a['fvars']=q['fvars'];a['time']+=1
        return q
    def snapshot(self):
        return wire(dict(product=self.pin,actors=json.loads(self.actors.snapshot()),helpers=[self.helpers[k]for k in sorted(self.helpers)]))
    def restore(self,data):
        d=json.loads(data)
        require(set(d)=={'product','actors','helpers'} and d['product']==self.pin,'foreign command checkpoint')
        self.actors.restore(wire(d['actors']));helpers={}
        allowed={int(m[1])for row in self.d['commandBody']['rows']for k,_ in row['params']if (m:=re.fullmatch(r'var\((\d+)\)',k))}
        for a in d['helpers']:
            require(set(a)=={'side','token','time','vars','fvars'} and a['side']not in helpers and type(a['time'])==int and 0<=a['time']<=1001,'unproved command cursor')
            require(a['token']==self.actors._actor(a['side'],99999)['token'],'foreign helper token')
            v=_bank(a['vars']);require(all((i in allowed and -3<=n<=12)or n==0 for i,n in enumerate(v)),'unproved command bank')
            f=a['fvars'];require(type(f)==list and len(f)==40 and all(type(x)in (float,int) and math.isfinite(x) and 0<=x<=a['time']+16 and x==int(x) and (i in (1,2,3,4,5,6)or x==0)for i,x in enumerate(f)) and f[3]<=16 and f[6]<=16,'unproved charge bank')
            helpers[a['side']]=deepcopy(a)
        self.helpers=helpers
