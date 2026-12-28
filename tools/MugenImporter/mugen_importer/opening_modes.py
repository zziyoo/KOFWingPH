"""Original Terry ADV and EX source bodies, logical owner-local HUD requests.

The caller supplies root power/gauge/visibility and denied effect allocations.
No native actor or renderer is created. A logical effect identity is local
to the calling helper token, even when two helpers use the same source ID.
"""
from .opening_product import PINS,require,digest,wire,rows,node,document
from .opening_negative import load
from .opening_tail import f32
from .source_ir import select_archive_positive_states
from .expressions import Expr,evaluate
from copy import deepcopy
import json,math

def compile_modes(ir,tail,pin,engine,archive):
    d=load(tail,pin);require(d['archive']==archive,'foreign mode archive')
    for name,h in PINS.items():require(digest((engine/name).read_bytes())==h,'native source changed')
    root,=[x for x in ir['states'] if x['number']==-2]
    creators=rows(root)[19:21]
    require(creators==d['negative'][0]['rows'][1:3],'changed mode creators')
    selected,_=select_archive_positive_states(ir);bodies=[];animations=set()
    for i,c in zip((7500,7510),creators):
        p=dict(c['params'])
        require(c['kind']=='helper' and p['id']==p['stateno']==str(i) and p['persistent']=='0' and p['keyctrl']=='0','unproved mode creator')
        r,=[x for x in selected['states']if x['number']==i]
        b=dict(state=i,line=r['line'],ownerSha256=ir['sourceFiles'][r['file']],header=r['entries'],rows=rows(r))
        require(dict(r['entries'])=={'type':'S','movetype':'I','physics':'N','anim':'9999','ctrl':'0'},'unproved mode header')
        for x in b['rows']:
            if x['kind']=='explod':
                p=dict(x['params']);animations.add(int(p['anim']))
                require(p.get('removetime','-2') in ('-1','-2') and p['bindtime']=='-1','unproved HUD lifetime')
        bodies.append(b)
    air={}
    for i in sorted(animations):
        a,=[x for x in ir['actions']if x['action']==i]
        times=[x['time']for x in a['frames']]
        require(times and all(x>0 for x in times[:-1]) and (times[-1]>0 or times[-1]==-1),'unproved HUD AIR')
        air[str(i)]=dict(times=times,loopStart=a['loop_start'])
    for b in bodies:
        for x in b['rows']:
            if x['kind']=='explod':
                p=dict(x['params'])
                if p.get('removetime','-2')=='-2':
                    require(air[p['anim']]['times'][-1]==-1,'unproved auto-removal')
    return wire(dict(format=1,archive=archive,tail=pin,creators=creators,bodies=bodies,air=air,dependencyClosed=False,finalLinked=False))

class ModeEffects:
    def __init__(self,product,pin):
        self.source=load(product,pin);self.pin=pin;self.owners={}
        require(set(self.source)=={'format','archive','tail','creators','bodies','air','dependencyClosed','finalLinked'} and self.source['format']==1,'foreign mode product')
    def _body(self,mode):
        b,=[b for b in self.source['bodies']if b['state']==mode];return b
    def create(self,side,mode,token):
        require(type(side)==type(token)==type(mode)==int and side in (1,2) and mode in (7500,7510) and token>0 and side not in self.owners and
                all(x['token']!=token for x in self.owners.values()),'foreign/duplicate mode owner')
        self.owners[side]=dict(side=side,mode=mode,token=token,time=0,retired=False,effects=[])
    def tick(self,side,time,facts):
        require(side in self.owners and type(side)==int and type(time)==int,'unproved owner clock')
        a=self.owners[side];mode=a['mode']
        require(not a['retired'] and time==a['time'] and 0<=time<1000,'stale/retired mode owner')
        require(set(facts)=={'mode','side','rootPower','rootGauge','rootHide','rootSpecial','deniedBirthSites'} and
                type(facts['side'])==type(facts['mode'])==int and facts['side']==side and facts['mode']==mode,'foreign mode observations')
        require(type(facts['rootPower'])==int and 0<=facts['rootPower']<=3000 and all(type(facts[k])==int and facts[k] in (0,1) for k in ('rootHide','rootSpecial')),'unproved power or flags')
        gauge=facts['rootGauge'];require(type(gauge) in (int,float) and math.isfinite(gauge) and 0<=gauge<=3000,'unproved EX gauge')
        gauge=f32(gauge)
        b=self._body(mode);denials=facts['deniedBirthSites']
        sites={r['site'] for r in b['rows']if r['kind']=='explod' and dict(r['params'])['postype'].lower()==('left' if side==1 else 'right')}
        require(type(denials)==list and all(type(x)==int for x in denials) and len(denials)==len(set(denials)) and set(denials)<=sites,'unlinked allocation observation')
        deny=set(denials);effects={e['id']:deepcopy(e)for e in a['effects']};v=[0]*60;fv=[0.]*40;requests=[];visits=[];retired=False
        def literal(x):
            return Expr('number',format(x,'.32f') if type(x)==float else str(x))
        def eval_node(n):
            def rewrite(e):
                if e.kind=='redirect':
                    who,q=e.args
                    require(who==Expr('symbol','root'),'foreign mode redirect')
                    o={Expr('symbol','power'):facts['rootPower'],Expr('call','fvar',(literal(9),)):gauge,
                       Expr('call','var',(literal(37),)):facts['rootHide'],Expr('call','var',(literal(40),)):facts['rootSpecial']}
                    require(q in o,'unlinked mode root fact');return literal(o[q])
                if e.kind=='call' and e.value=='numexplod':
                    require(len(e.args)==1 and e.args[0].kind=='number','unlinked HUD count')
                    i=int(e.args[0].value);require(i in {int(dict(r['params'])['id'])for r in b['rows']if r['kind']=='explod'},'foreign HUD ID')
                    return literal(int(i in effects))
                return Expr(e.kind,e.value,tuple(rewrite(x)for x in e.args))
            return evaluate(rewrite(n),{'time':time,'teamside':side,'power':facts['rootPower'],**{f'var({i})':x for i,x in enumerate(v)},**{f'fvar({i})':x for i,x in enumerate(fv)}})
        def ev(d):return eval_node(node(d))
        def val(s):return ev(document(s))
        def pair(s):
            t=s.split(',');require(len(t)==2,'unlinked HUD tuple');return [f32(val(x)) for x in t]
        for r in b['rows']:
            fired=all(ev(x) for x in r['all']) and any(all(ev(x)for x in g)for g in r['groups'])
            visits.append([r['site'],bool(fired)])
            if not fired:continue
            k=r['kind'];p=dict(r['params']);require(len(p)==len(r['params']),'duplicate mode param')
            e=dict(site=r['site'],kind=k)
            if k=='varset':
                require(set(p) in ({'var(1)'},{'fvar(1)'}),'unlinked mode local')
                if 'var(1)' in p:v[1]=int(val(p['var(1)']));e.update(bank='int',value=v[1])
                else:fv[1]=f32(val(p['fvar(1)']));e.update(bank='float',value=fv[1])
            elif k=='explod':
                i=int(p['id']);anim=int(p['anim']);require(i not in effects and p['postype'].lower()==('left' if side==1 else 'right'),'duplicate/foreign HUD effect')
                require(str(anim) in self.source['air'],'unproved HUD animation')
                q=dict(ownerToken=a['token'],id=i,anim=anim,site=r['site'],scale=pair(p.get('scale','1,1')))
                allocated=r['site'] not in deny
                if allocated:effects[i]=q
                else:deny.remove(r['site'])
                e.update(effect=deepcopy(q),pos=pair(p['pos']),params=p,allocated=allocated)
            elif k=='modifyexplod':
                i=int(p['id']);scale=pair(p['scale']);e.update(id=i,scale=scale,changed=i in effects)
                if i in effects:effects[i]['scale']=scale
            elif k=='removeexplod':
                i=int(p.get('id','-1'));e.update(id=i,removed=[x for x in sorted(effects) if i==-1 or x==i])
                for n in e['removed']:del effects[n]
            elif k=='destroyself':
                require(mode==7510 and r['site']==11 and not effects,'unproved mode retirement')
                retired=True
            else:raise ValueError('unlinked reached mode controller '+k)
            requests.append(e)
        require(not deny,'unobserved denied HUD birth')
        a['time']+=1;a['retired']=retired;a['effects']=[effects[k]for k in sorted(effects)]
        return dict(visits=visits,requests=requests,effects=deepcopy(a['effects']),vars=v,fvars=fv,retired=retired)
    def snapshot(self):
        return wire(dict(product=self.pin,owners=[self.owners[k]for k in sorted(self.owners)]))
    def restore(self,data):
        d=json.loads(data);require(set(d)=={'product','owners'} and d['product']==self.pin and type(d['owners'])==list,'foreign mode checkpoint')
        owners={};tokens=set()
        for a in d['owners']:
            require(set(a)=={'side','mode','token','time','retired','effects'} and type(a['side'])==type(a['token'])==type(a['mode'])==type(a['time'])==int and
                    a['side'] in (1,2) and a['side'] not in owners and a['mode'] in (7500,7510) and a['token']>0 and a['token'] not in tokens and
                    0<=a['time']<=1000 and type(a['retired'])==bool and type(a['effects'])==list,'foreign mode cursor')
            require(not a['retired'] or a['mode']==7510 and a['time']>=3 and not a['effects'],'unproved retired mode')
            require(a['time']!=0 or not a['effects'],'effects before body')
            ids=set();rows=self._body(a['mode'])['rows']
            for e in a['effects']:
                require(set(e)=={'ownerToken','id','anim','site','scale'} and type(e['site'])==type(e['ownerToken'])==type(e['id'])==type(e['anim'])==int and
                    e['ownerToken']==a['token'] and e['id'] not in ids and 0<=e['site']<len(rows),'foreign effect cursor')
                row=rows[e['site']];p=dict(row['params'])
                require(row['kind']=='explod' and int(p['id'])==e['id'] and int(p['anim'])==e['anim'] and p['postype'].lower()==('left' if a['side']==1 else 'right'),'foreign effect source')
                sc=e['scale'];require(type(sc)==list and len(sc)==2 and all(type(x) in (float,int) and math.isfinite(x) and f32(x)==x for x in sc) and sc[1]==1 and
                    (0<=sc[0]<1 if e['id']==(7501 if a['mode']==7500 else 7512) else sc[0]==1),'unproved HUD scale')
                ids.add(e['id'])
            require([x['id']for x in a['effects']]==sorted(ids),'noncanonical effect order')
            owners[a['side']]=deepcopy(a);tokens.add(a['token'])
        self.owners=owners
