"""Original Terry opening root source pass with explicitly observed allocations.

Runs source-ordered negative prefix, tail, and positive-body transfer chain
within one logical action pass. This is not a native actor manager: caller
supplies actual-style observations, including child counts/allocations, life
readbacks, peer state, phase, and shared incoming RNG seed.
"""
from .opening_product import require,node,document,rand
from .opening_negative import load,_bank,_set
from .opening_tail import tail_tick,f32
from .expressions import Expr,evaluate
from copy import deepcopy
import math

PHASE_STATES=(5900,190,191,192,193)
ROOT_KEYS={'pal','side','state','time','animation','air','phase','life','vars'}
PREFIX_KEYS=ROOT_KEYS|{'counts','allocations','lifeReadbacks'}
IDS={'78412','40000','7600','99999'}

class OpeningPass:
    def __init__(self,prefix,pp,opening,op,tail,tp):
        self.prefix=load(prefix,pp);self.opening=load(opening,op);self.tail=tail;self.tp=tp
        t=load(tail,tp)
        require(self.prefix['opening']==op and t['opening']==op and t['prefix']==pp and
                self.prefix['archive']==self.opening['archive']==t['archive'],'foreign opening authority')
        self.bodies={b['state']:b for b in self.opening['positive']}
        self.actions=self.opening['actions'];self.life_max=self.opening['lifeMax']
        for n in (-3,-2):
            p,=[b for b in self.prefix['negative']if b['state']==n]
            o,=[b for b in self.opening['negative']if b['state']==n]
            require(p['rows']==o['rows'][:15 if n==-3 else 18],'changed prefix source')
        require(t['negative'][0]['rows']==next(b['rows'][18:] for b in self.opening['negative']if b['state']==-2)
                and t['negative'][1]['rows']==next(b['rows'] for b in self.opening['negative']if b['state']==-1),'changed tail source')
    def _clock(self,state,time,animation,air):
        require(type(state)==type(time)==type(animation)==type(air)==int and state in PHASE_STATES and 0<=time<=600 and 0<=air<=600,'unproved opening clock')
        require(animation in ((0,1) if state==5900 else (0,) if state==190 else (state,)) and str(animation) in self.actions,'foreign opening AIR')
        if state==5900:require(time==0 and air==0,'noninitial 5900')
        if state==190:require(time in (0,1) and air==time,'unproved state190 time')
        if state>=191 and state<=193:
            require(air==(0 if time==0 else max(1,time-48)),'unproved intro AIR clock')
    def _air_facts(self,animation,air):
        ds=self.actions[str(animation)];total=-1 if ds[-1]==-1 else sum(ds)
        require(total<0 or air<=total,'unproved finite AIR clock')
        out={'animtime':air-total}
        for i in range(1,max(12,len(ds))+1):
            out[f'animelemtime({i})']=air-sum(max(0,t) for t in ds[:i-1]) if i<=len(ds) else min(air-total,0)
        return out
    def prefix_tick(self,facts):
        require(set(facts)==PREFIX_KEYS,'unproved prefix facts')
        state,time,animation,air,phase=(facts[k]for k in ('state','time','animation','air','phase'))
        self._clock(state,time,animation,air)
        require(type(facts['pal'])==type(facts['side'])==type(phase)==int and 1<=facts['pal']<=12 and facts['side'] in (1,2) and phase in (0,1),'unproved first round')
        life=facts['life'];require(type(life)==int and 0<life<=self.life_max,'unproved living root')
        v=_bank(facts['vars']);require(v[59] in (0,-1) and v[39] in (0,1),'unproved human bank')
        counts=facts['counts'];alloc=facts['allocations'];pending=facts['lifeReadbacks']
        require(type(counts)==type(alloc)==dict and set(counts)==IDS and set(alloc)<=IDS and all(type(x)==int and x in (0,1)for x in counts.values()) and all(type(x)==bool for x in alloc.values()) and type(pending)==list,'unproved object/life observation')
        counts=dict(counts);alloc=dict(alloc);pending=list(pending);out=[];visits=[]
        base=dict(alive=1,ishelper=0,numtarget=0,numenemy=1,inguarddist=0,roundstate=phase,roundno=1,roundsexisted=0,
                  stateno=state,statetype='S',movecontact=0,movereversed=0,p2name='Clone Zero',p4name='',teammode='single',turns='turns',single='single',
                  palno=facts['pal'],lifemax=self.life_max,**self._air_facts(animation,air))
        def num(x):return Expr('number',str(x))
        def ev(expr):
            def rewrite(e):
                if e.kind=='redirect':
                    require(e.args[0]==Expr('symbol','enemy'),'unlinked prefix redirect')
                    q=e.args[1]
                    if q==Expr('symbol','authorname'):return Expr('string','ikaruga')
                    if q in (Expr('symbol','backedgedist'),Expr('symbol','frontedgedist')):return num(100)
                    require(q==Expr('call','numexplod',(num(78441),)),'unproved peer marker');return num(0)
                if e.kind=='call' and e.value in ('numtarget','numexplod','numhelper'):
                    require(len(e.args)==1 and e.args[0].kind=='number','unlinked object query')
                    i=e.args[0].value
                    require((e.value=='numtarget' and i=='10') or (e.value=='numexplod' and i=='78412') or (e.value=='numhelper' and i in ('40000','7600','99999')),'foreign object query')
                    return num(0 if e.value=='numtarget' else counts[i])
                return Expr(e.kind,e.value,tuple(rewrite(z)for z in e.args))
            return evaluate(rewrite(node(expr)),{**base,'life':life,**{f'var({i})':x for i,x in enumerate(v)}})
        for b in self.prefix['negative']:
            for r in b['rows']:
                fired=all(ev(x)for x in r['all']) and any(all(ev(x)for x in group)for group in r['groups'])
                visits.append([b['state'],r['site'],bool(fired)])
                if not fired:continue
                k=r['kind'];p=dict(r['params']);require(len(p)==len(r['params']),'duplicate prefix parameter')
                e=dict(state=b['state'],site=r['site'],kind=k)
                if k=='varset':e['slot'],e['value']=_set(p,ev,v)
                elif k=='null':continue
                elif k=='lifeset':
                    target=int(ev(document(p['value'])))
                    require(pending and type(pending[0])==int and pending[0]==target and 0<target<=self.life_max,'unproved intro LifeSet readback')
                    life=pending.pop(0);e.update(value=target,observed=life)
                elif k in ('explod','helper'):
                    i=p['id'];require(i in counts and counts[i]==0 and i in alloc,'missing/foreign allocation observation')
                    ok=alloc.pop(i);counts[i]=int(ok);e.update(id=int(i),params=p,allocated=ok)
                    if k=='explod':
                        require(i=='78412' and int(p['anim'])==self.prefix['marker']['animation'],'foreign marker')
                        e['spritePresent']=self.prefix['marker']['spritePresent']
                    else:require(i==p['stateno'],'foreign helper')
                else:raise ValueError('unlinked reached prefix controller '+k)
                out.append(e)
        require(not alloc and not pending,'unused prefix observations')
        return dict(vars=v,life=life,counts=counts,visits=visits,requests=out)
    def positive_chain(self,f):
        require(set(f)==ROOT_KEYS|{'seed','power','fvars','peerName','peerAuthor','helper7600','explod78000','enemy24','positiveLifeReadbacks'},'unproved positive observation')
        state,time,animation,air=(f[k]for k in ('state','time','animation','air'))
        self._clock(state,time,animation,air);require(f['phase'] in (0,1) and f['peerName']=='Clone Zero' and f['peerAuthor']=='ikaruga' and f['enemy24']==0 and f['explod78000']==0 and f['helper7600'] in (0,1),'unproved first-round peer')
        v=_bank(f['vars']);fv=f['fvars'];require(type(fv)==list and len(fv)==40 and all(type(x)in (int,float) and math.isfinite(x) and f32(x)==x for x in fv),'unproved float bank')
        fv=list(fv);seed=f['seed'];life=f['life'];pending=f['positiveLifeReadbacks']
        require(type(seed)==int and 0<seed<2147483647 and type(life)==int and life==self.life_max and type(pending)==list,'unproved positive life/seed')
        pending=list(pending);bodies=[];draws=[];terminal=False
        def num(x):return Expr('number',str(x))
        def ev(raw):
            def rewrite(e):
                if e.kind=='redirect':
                    require(e.args[0]==Expr('symbol','enemy'),'unlinked positive redirect')
                    if e.args[1]==Expr('symbol','authorname'):return Expr('string',f['peerAuthor'])
                    require(e.args[1]==Expr('call','var',(num(24),)),'unproved peer observation');return num(f['enemy24'])
                if e.kind=='call' and e.value in ('numexplod','numhelper'):
                    require(e.args==((num(78000),)if e.value=='numexplod' else (num(7600),)),'unlinked positive object')
                    return num(f['explod78000' if e.value=='numexplod' else 'helper7600'])
                return Expr(e.kind,e.value,tuple(rewrite(x)for x in e.args))
            ctx={'roundno':1,'roundsexisted':0,'time':time,'anim':animation,'life':life,'lifemax':self.life_max,'p2name':f['peerName'],'p4name':'','teammode':'Single','turns':'Turns',**self._air_facts(animation,air),**{f'var({i})':x for i,x in enumerate(v)}}
            return evaluate(rewrite(node(raw)),ctx)
        for _ in range(3):
            b=self.bodies[state];out=[];visits=[];bodies.append(dict(state=state,time=time,visits=visits,requests=out));target=None
            for r in b['rows']:
                fired=all(ev(x)for x in r['all']) and any(all(ev(x)for x in g)for g in r['groups'])
                visits.append([r['site'],bool(fired)])
                if not fired:continue
                k=r['kind'];e=deepcopy(r['effect']);require(e is not None,'unlinked positive controller')
                if k=='varrangeset':
                    if e['bank']=='int':v=[0]*60
                    else:fv=[0.]*40
                elif k=='lifeset':
                    n=int(ev(e['value']))
                    require(pending and type(pending[0])==int and pending[0]==n and n in (0,self.life_max),'unproved first round root LifeSet readback')
                    life=pending.pop(0);e=dict(value=n,observed=life)
                elif k=='varset':v[e['slot']]=int(ev(e['value']))
                elif k=='varrandom':
                    seed,n=rand(seed,e['lo'],e['hi']);v[e['slot']]=n;draws.append(dict(state=state,site=r['site'],seed=seed,value=n));e['sample']=n
                elif k=='changeanim':animation=e['animation'];air=0
                elif k=='changestate':
                    target=int(ev(e['value']));require(target in self.bodies or target==0,'foreign positive successor')
                    e=dict(value=target)
                elif k not in ('assertspecial','playsnd'):raise ValueError('unlinked positive body '+k)
                out.append(dict(site=r['site'],kind=k,effect=e))
                if target is not None:break
            if target is None:
                time+=1;air+=1
                break
            state=target;time=air=0;animation=0 if target==0 else int(self.bodies[target]['header'].get('anim',animation))
            if state==0:
                terminal=True;break # Source state0 body not yet linked; no Ctrl claim.
        else:raise ValueError('unproved immediate positive chain')
        require(not pending,'unused LifeSet readbacks')
        after={k:f[k] for k in ROOT_KEYS|{'power'}};after.update(state=state,time=time,animation=animation,air=air,vars=v,fvars=fv,life=life,seed=seed)
        return dict(after=after,bodies=bodies,draws=draws,terminal=terminal)
    def root_pass(self,f):
        require(set(f)==PREFIX_KEYS|{'seed','power','fvars','gameTime','peerState','peerTime','peerName','peerAuthor','peerYaccel','config',
                'reserveLive','modeLive','aiHelperLive','aiHelperAfter','aiHelperVar59','peerMarkerCount','peerHide','bodyDistance','explod78000','enemy24','positiveLifeReadbacks'},'unproved composed root facts')
        p=self.prefix_tick({k:f[k]for k in PREFIX_KEYS})
        require(p['life']==self.life_max and p['counts']['40000']==1,'unlinked prefix life or Config helper')
        t={k:f[k]for k in ('seed','state','phase','time','gameTime','peerState','peerTime','peerName','peerAuthor','peerYaccel','power','fvars','config','reserveLive','modeLive','aiHelperLive','aiHelperAfter','aiHelperVar59','peerMarkerCount','peerHide','bodyDistance')}
        t.update(vars=p['vars'],menuLive=bool(p['counts']['7600']),markerCount=p['counts']['78412'])
        if f['counts']['40000']==0:require(t['config']==[0]*60,'new Config cannot have executed in same root pass')
        tail=tail_tick(self.tail,self.tp,t,allow_human_detector=True,allow_reserve_flags=t['fvars'][38:40]==[1.,1.],allow_opening_choice=True)
        q={k:f[k]for k in ROOT_KEYS|{'power','peerName','peerAuthor','explod78000','enemy24','positiveLifeReadbacks'}}
        q.update(vars=tail['vars'],fvars=tail['fvars'],seed=tail['seed'],life=p['life'],helper7600=p['counts']['7600'])
        if tail['powerRequest'] is not None:q['power']=tail['powerRequest']
        pos=self.positive_chain(q)
        return dict(prefix=p,tail=tail,positive=pos,after=pos['after'])
