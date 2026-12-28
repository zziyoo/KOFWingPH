"""Scoped logical actor lifecycle for source menu requests.

Not a game host: caller provides clocks, commands and geometry. No actual
native allocation, rendering, negative dispatch past Q128, or root combat.
"""
from .opening_product import PINS,require,digest,wire,rows,node
from .opening_negative import load,execute_prefix,config_prefix,_bank
from .opening_menu import menu_tick
from .opening_config import config_tick
from .expressions import Expr,evaluate
from copy import deepcopy
import json

def compile_actor(ir,opening,prefix,menu,engine):
    for name,h in PINS.items():require(digest((engine/name).read_bytes())==h,'native source changed')
    p=load(prefix,digest(prefix));m=load(menu,digest(menu));o=json.loads(opening)
    require(p['opening']==digest(opening) and m['prefix']==digest(prefix) and p['archive']==m['archive']==o['archive'],'foreign opening products')
    r,=[x for x in ir['states']if x['number']==-2]
    reserve=rows(r)[18]
    original,=[x for x in o['negative']if x['state']==-2]
    require(reserve==original['rows'][18] and reserve['kind']=='helper','unproved Reserve source')
    params=dict(reserve['params'])
    require(params['id']==params['stateno']=='9900','unproved Reserve identity')
    return wire(dict(format=1,archive=p['archive'],prefix=digest(prefix),menu=digest(menu),opening=digest(opening),
                     reserve=reserve,transfers=m['terminalTransfers'],dependencyClosed=False,finalLinked=False))

class OpeningActors:
    """Capacity-bounded deterministic logical ledger, private product-bound."""
    def __init__(self,product,pin,prefix,menu,limit):
        self.source=load(product,pin)
        require(self.source['prefix']==digest(prefix) and self.source['menu']==digest(menu),'foreign actor source')
        require(type(limit)==int and 3<=limit<=4,'unproved logical helper capacity')
        self.pin=pin;self.prefix=prefix;self.menu_product=menu;self.menu_source=load(menu,digest(menu));self.limit=limit
        self.roots={};self.actors=[];self.effects=[];self.next=1
    def _root(self,side):
        require(type(side)==int and side in self.roots,'unallocated root')
        return self.roots[side]
    def _actor(self,side,source_id):
        self._root(side)
        a=[x for x in self.actors if x['owner']==side and x['sourceId']==source_id and not x['destroyed']]
        require(len(a)==1,'missing or ambiguous live actor')
        return a[0]
    def count(self,side,source_id):
        self._root(side)
        # Native numHelper uses playerNo scope, filters CSF_destroy immediately.
        return sum(a['owner']==side and a['sourceId']==source_id and not a['destroyed'] for a in self.actors)
    def _spawn(self,side,i):
        require(not self.count(side,i),'duplicate tracked source ID')
        if sum(a['owner']==side and not a['destroyed'] for a in self.actors)>=self.limit:return False
        self.actors.append(dict(owner=side,sourceId=i,token=self.next,destroyed=False,bank=[0]*60,time=0,configured=False))
        self.next+=1
        return True
    def create(self,side,pal,x):
        require(type(side)==int and side in (1,2) and side not in self.roots and type(x)==int,'duplicate/foreign root')
        a=execute_prefix(self.prefix,self.source['prefix'],dict(side=side,pal=pal,existing=False,life=load(self.prefix,self.source['prefix'])['lifeMax'],vars=[0]*60))
        self.roots[side]=dict(pal=pal,x=x,bank=a['vars'],pendingMarker=True)
        # Root marker lacks source sprite; actual allocation is not proven, do
        # not fabricate a drawable or claim native allocation. Other root sites
        # have a separately scoped successful logical allocation.
        for e in a['requests']:
            if e['kind']=='helper':require(self._spawn(side,e['id']),'initial logical capacity')
    def configure(self,side):
        a=self._actor(side,40000);require(not a['configured'],'already visited first Config prefix')
        r=self._root(side);q=config_prefix(self.prefix,self.source['prefix'],a['bank'],r['bank'])
        a['bank']=q['local'];r['bank']=q['parent'];a['configured']=True
        return len(q['writes'])
    def config_full(self,side,root_state,peer_state,time,peer_time):
        a=self._actor(side,40000);r=self._root(side)
        require(a['time']==time,'foreign Config actor clock')
        q=config_tick(self.prefix,self.source['prefix'],dict(side=side,root=r['bank'],local=a['bank'],
            explods=self.explods(side,40000),rootState=root_state,peerState=peer_state,time=time,peerTime=peer_time))
        r['bank']=q['root'];a['bank']=q['local'];a['configured']=True;a['time']+=1
        for e in q['requests']:
            if e['kind']=='explod':
                require(e['id']not in self.explods(side,40000),'duplicate Config effect')
                self.effects.append(dict(ownerToken=a['token'],id=e['id'],params=e['params']))
            elif e['kind']=='removeexplod':
                self.effects=[x for x in self.effects if not(x['ownerToken']==a['token'] and x['id']==e['id'])]
        return q
    def reserve(self,side):
        a=self._actor(side,40000);row=self.source['reserve']
        def ev(d):
            def rewrite(x):
                if x.kind=='redirect':
                    require(x.args[0]==Expr('call','helper',(Expr('number','40000'),)) and x.args[1]==Expr('call','var',(Expr('number','10'),)),'unlinked Reserve dependency')
                    return Expr('number',str(a['bank'][10]))
                if x.kind=='call' and x.value=='numhelper':
                    require(x.args==(Expr('number','9900'),),'foreign Reserve count')
                    return Expr('number',str(self.count(side,9900)))
                return Expr(x.kind,x.value,tuple(rewrite(n)for n in x.args))
            return evaluate(rewrite(node(d)),{'teammode':'single','single':'single','turns':'turns'})
        if all(ev(x)for x in row['all']) and any(all(ev(x)for x in g)for g in row['groups']):
            return self._spawn(side,9900)
        return False
    def explods(self,side,source_id):
        owners=[a['token']for a in self.actors if a['owner']==side and a['sourceId']==source_id]
        return [e['id']for e in self.effects if e['ownerToken']in owners]
    def menu(self,side,time,phase,commands,p2dist):
        a=self._actor(side,7600);c=self._actor(side,40000);r=self._root(side)
        require(c['configured'] and a['time']==time,'foreign/stale actor clock')
        q=menu_tick(self.menu_product,self.source['menu'],dict(side=side,pal=r['pal'],time=time,roundstate=phase,
            rootX=r['x'],p2dist=p2dist,commands=commands,explods=self.explods(side,7600),config=c['bank'],root=r['bank'],local=a['bank']))
        a['bank']=q['local'];r['bank']=q['root'];a['time']+=1
        for e in q['requests']:
            if e['kind']=='explod':
                require(e['id']not in self.explods(side,7600),'duplicate source effect')
                self.effects.append(dict(ownerToken=a['token'],id=e['id'],params=e['params']))
            elif e['kind']=='removeexplod':
                # Native removeExplod matches caller's char ID, not helper ID.
                self.effects=[x for x in self.effects if not(x['ownerToken']==a['token'] and x['id']==e['id'])]
            elif e['kind']=='destroyself':
                # Native default DestroySelf leaves other Explods attached and
                # immediately excludes this actor from subsequent NumHelper.
                a['destroyed']=True
        return q
    def transfer_ready(self,side,state,element_time):
        self._root(side)
        require(type(element_time)==int and 0<=element_time<=1000 and state in (191,192,193),'unproved terminal observation')
        t,=[x for x in self.source['transfers']if x['state']==state]
        def ev(d):
            def rewrite(x):
                if x.kind=='call' and x.value=='numhelper':
                    require(x.args==(Expr('number','7600'),),'foreign terminal query')
                    return Expr('number',str(self.count(side,7600)))
                if x.kind=='call' and x.value=='animelemtime':
                    return Expr('number',str(element_time))
                return Expr(x.kind,x.value,tuple(rewrite(n)for n in x.args))
            return evaluate(rewrite(node(d)),{})
        r=t['row']
        return all(ev(x)for x in r['all']) and any(all(ev(x)for x in g)for g in r['groups'])
    def snapshot(self):
        d=dict(product=self.pin,limit=self.limit,roots=self.roots,actors=self.actors,effects=self.effects,next=self.next)
        if any(a['sourceId']==40000 and a['time']>0 for a in self.actors):
            d['quietConfigFull']=True
        return wire(d)
    def restore(self,data):
        d=json.loads(data)
        keys={'product','limit','roots','actors','effects','next'}
        require(set(d) in (keys,keys|{'quietConfigFull'}) and d['product']==self.pin and d['limit']==self.limit,'foreign actor checkpoint')
        full=any(a['sourceId']==40000 and a['time']>0 for a in d['actors'])
        require((d.get('quietConfigFull') is True) if full else ('quietConfigFull' not in d),'foreign Config checkpoint mode')
        roots={int(k):v for k,v in d['roots'].items()}
        require(set(roots)<= {1,2} and len(roots)==len(d['roots']),'foreign roots')
        for r in roots.values():
            require(set(r)=={'pal','x','bank','pendingMarker'} and type(r['pal'])==int and 1<=r['pal']<=12 and type(r['x'])==int and r['pendingMarker'] is True,'unproved root')
            _bank(r['bank'])
            require(r['bank'][9]in (0,1) and r['bank'][10]in (0,1,2) and
                    all(x==0 for i,x in enumerate(r['bank'])if i not in (9,10,56,57)),
                    'unproved root bank')
        actors=d['actors'];ids=set();tokens=set()
        require(type(d['next'])==int and d['next']==len(actors)+1,'token cursor')
        for index,a in enumerate(actors,1):
            require(set(a)=={'owner','sourceId','token','destroyed','bank','time','configured'} and a['owner']in roots and a['sourceId']in (40000,7600,99999,9900) and a['token']==index and type(a['destroyed'])==bool and type(a['configured'])==bool and type(a['time'])==int and 0<=a['time']<=1001,'foreign actor')
            require((a['owner'],a['sourceId'])not in ids,'duplicate actor identity')
            require((not a['configured'] or a['sourceId']==40000) and (not a['destroyed'] or a['sourceId']==7600),'unproved lifecycle')
            _bank(a['bank'])
            if a['sourceId']==40000:
                expected=[0]*60
                if a['configured']:expected[1]=5;expected[2]=1;expected[3]=1;expected[10]=1
                require(a['bank']==expected and (a['configured'] or a['time']==0),'unproved Config cursor')
            elif a['sourceId']==7600:
                require(a['bank'][1]==int(a['destroyed']) and a['bank'][3]in (0,1) and 0<=a['bank'][2]<=a['time'] and
                        all(x==0 for i,x in enumerate(a['bank'])if i not in (1,2,3)),'unproved menu cursor')
            else:require(a['bank']==[0]*60 and a['time']==0,'dormant actor advanced')
            ids.add((a['owner'],a['sourceId']));tokens.add(a['token'])
        for side in roots:
            require({(side,x) for x in (40000,7600,99999)}<=ids and sum(a['owner']==side and not a['destroyed']for a in actors)<=self.limit,'root child/capacity invariant')
            c=next(a for a in actors if a['owner']==side and a['sourceId']==40000)
            require(roots[side]['bank'][56]==roots[side]['bank'][57]==(6 if c['configured'] else 0),'Config parent authority')
            require((side,9900)not in ids or c['configured'],'Reserve before Config')
        effect_keys=set()
        for e in d['effects']:
            require(set(e)=={'ownerToken','id','params'} and e['ownerToken']in tokens and e['id']in (7560,7561,7562,7600),'foreign effect')
            a=actors[e['ownerToken']-1]
            require((e['ownerToken'],e['id'])not in effect_keys and (not a['destroyed'] or e['id']==7562),'unproved effect lifecycle')
            if a['sourceId']==40000:
                require(a['configured'] and a['time']>0 and e['id']==7600,'unproved Config effect')
                b,=[x for x in load(self.prefix,self.source['prefix'])['helpers']if x['state']==40000]
                row=22 if a['owner']==1 else 25
                expected=dict(b['rows'][row]['params'])
            else:
                require(a['sourceId']==7600 and e['id']in (7560,7561,7562),'foreign menu effect')
                row=(14 if e['id']==7560 else 17 if e['id']==7561 else 26)+a['owner']-1
                expected=dict(self.menu_source['body']['rows'][row]['params'])
            require(e['params']==expected,'effect source identity')
            effect_keys.add((e['ownerToken'],e['id']))
        self.roots=deepcopy(roots);self.actors=deepcopy(actors);self.effects=deepcopy(d['effects']);self.next=d['next']
