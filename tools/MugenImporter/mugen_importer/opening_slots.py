"""Source-ordered quiet root allocation with marked vs released helper slots.

A product-bound logical receipt over an existing Q131 actor observation.
The caller explicitly signals the physical-prune boundary; this does not
run a native CharList, positive root body, or handle cross-round state.
"""
from .opening_product import require,digest,wire
from .opening_negative import load
from .opening_tail import tail_tick
from .opening_command import ai_helper_tick
from copy import deepcopy
import json

class RootSlots:
    def __init__(self,tail,tp,command,cp,opening,capacity):
        self.tail=tail;self.tp=tp;self.command=command;self.cp=cp
        d=load(tail,tp);c=load(command,cp)
        require(d['archive']==c['archive']==opening.source['archive'] and d['prefix']==c['prefix']==opening.source['prefix']
                and c['actor']==opening.pin,'foreign root/helper authority')
        require(type(capacity)==int and 3<=capacity<=6,'unproved helper slot limit')
        self.capacity=capacity;self.opening=digest(opening.snapshot())
        self.owners={};self.next=opening.next
        for side,r in sorted(opening.roots.items()):
            a=opening._actor(side,40000)
            require(a['configured'] and r['bank'][59]==0 and r['bank'][9] in (0,1),'unproved opening observations')
            actors=[x for x in opening.actors if x['owner']==side]
            require(len(actors)<=capacity and all(x['sourceId']in (40000,7600,99999,9900) for x in actors),'unproved initial slots')
            slots=[dict(sourceId=x['sourceId'],token=x['token'],status='marked' if x['destroyed'] else 'live',ai59=0)for x in actors]
            self.owners[side]=dict(side=side,mode=7500+10*r['bank'][9],config=deepcopy(a['bank']),slots=slots,lastRoot59=0,lastPhase=None,lastGameTime=None,aiTicked=True)
        require(self.owners,'no observed roots')
        self.initial=deepcopy(self.owners)
    def _owner(self,side):
        require(type(side)==int and side in self.owners,'foreign observed owner')
        return self.owners[side]
    def _live(self,side,source_id):
        return [x for x in self._owner(side)['slots'] if x['status']=='live' and x['sourceId']==source_id]
    def count(self,side,source_id):
        return len(self._live(side,source_id))
    def root_pass(self,side,facts):
        old=self._owner(side)
        require(old['aiTicked'],'missing previous logical detector pass')
        require(set(facts)=={'seed','state','phase','time','gameTime','peerState','peerTime','peerName','peerAuthor','peerYaccel','power','vars','fvars',
                 'markerCount','peerMarkerCount','peerHide','bodyDistance'},'unproved root pass observations')
        require(type(facts['gameTime'])==int and facts['gameTime']>=0 and (old['lastGameTime'] is None or facts['gameTime']>old['lastGameTime'] and facts['phase']>=old['lastPhase']),'stale root pass clock')
        require(facts['vars'][59]==old['lastRoot59'] and 7500+10*facts['vars'][9]==old['mode'],'foreign root detector/mode bank')
        live=self._live(side,30000);require(len(live)<=1,'ambiguous detector')
        q={**facts,'config':old['config'],'menuLive':bool(self.count(side,7600)),
           'reserveLive':bool(self.count(side,9900)),'modeLive':bool(self.count(side,old['mode'])),
           'aiHelperLive':bool(live),'aiHelperAfter':bool(live),'aiHelperVar59':live[0]['ai59'] if live else 0}
        flags=q['fvars'][38:40]==[1.,1.]
        preview=tail_tick(self.tail,self.tp,q,allow_human_detector=True,allow_reserve_flags=flags)
        slots=deepcopy(old['slots']);next_token=self.next;allocation=[]
        for e in preview['requests']:
            if e['kind']!='helper':continue
            i=e['id'];require(i in (9900,old['mode'],30000) and not any(x['sourceId']==i and x['status']=='live'for x in slots),'unproved duplicate/helper request')
            place=next((j for j,x in enumerate(slots)if x['status']=='free'),len(slots))
            admitted=place<self.capacity
            result=dict(site=e['site'],sourceId=i,allocated=admitted,slot=place+1 if admitted else None,token=next_token if admitted else None)
            if admitted:
                a=dict(sourceId=i,token=next_token,status='live',ai59=0)
                if place==len(slots):slots.append(a)
                else:slots[place]=a
                next_token+=1
                if i==30000:q['aiHelperAfter']=True
            allocation.append(result)
        run=tail_tick(self.tail,self.tp,q,allow_human_detector=True,allow_reserve_flags=flags)
        require([(e['site'],e['id'])for e in run['requests']if e['kind']=='helper']==[(e['site'],e['sourceId'])for e in allocation],'allocation readback changed source request order')
        old['slots']=slots;self.next=next_token
        old['lastRoot59']=run['vars'][59];old['lastPhase']=facts['phase'];old['lastGameTime']=facts['gameTime']
        old['aiTicked']=not any(x['status']=='live' and x['sourceId']==30000 for x in slots)
        return dict(source=run,allocations=allocation)
    def detector_pass(self,side,commands,phase):
        o=self._owner(side);a=self._live(side,30000)
        require(len(a)==1 and not o['aiTicked'] and phase==o['lastPhase'],'unproved detector dispatch')
        a=a[0]
        q=ai_helper_tick(self.command,self.cp,commands,phase,a['ai59'],o['lastRoot59'])
        require(q['var59'] in (0,-1),'AI behavior not admitted')
        a['ai59']=q['var59'];o['aiTicked']=True
        if q['destroyRequested']:a['status']='marked'
        return q
    def release(self,side,source_id,token):
        # This operation is an explicit *later physical-prune observation*;
        # numHelper already ignores marked entries, newHelper cannot use them.
        require(type(token)==type(source_id)==int and source_id in (7600,30000),'unproved physical release')
        a=[x for x in self._owner(side)['slots']if x['sourceId']==source_id and x['token']==token and x['status']=='marked']
        require(len(a)==1,'foreign or unmarked physical release');a[0]['status']='free'
    def snapshot(self):
        return wire(dict(tail=self.tp,command=self.cp,opening=self.opening,capacity=self.capacity,next=self.next,owners=[self.owners[k]for k in sorted(self.owners)]))
    def restore(self,data):
        d=json.loads(data)
        require(set(d)=={'tail','command','opening','capacity','next','owners'} and (d['tail'],d['command'],d['opening'],d['capacity'])==(self.tp,self.cp,self.opening,self.capacity)
                and type(d['owners'])==list and type(d['next'])==int,'foreign slot checkpoint')
        owners={};tokens=set()
        for o in d['owners']:
            side=o['side'];initial=self.initial.get(side)
            require(set(o)=={'side','mode','config','slots','lastRoot59','lastPhase','lastGameTime','aiTicked'} and type(side)==int and initial is not None and side not in owners
                    and o['mode']==initial['mode'] and o['config']==initial['config'] and o['lastRoot59'] in (0,-1)
                    and o['lastPhase'] in (None,0,1) and ((o['lastPhase'] is None and o['lastGameTime'] is None) or (o['lastPhase'] in (0,1) and type(o['lastGameTime'])==int and o['lastGameTime']>=0)) and type(o['aiTicked'])==bool and type(o['slots'])==list
                    and len(initial['slots'])<=len(o['slots'])<=self.capacity,'foreign owner cursor')
            ids=set();ai=0
            for a in o['slots']:
                require(set(a)=={'sourceId','token','status','ai59'} and type(a['sourceId'])==type(a['token'])==type(a['ai59'])==int
                    and a['sourceId'] in (40000,7600,99999,9900,30000,o['mode']) and a['token']>0 and a['token'] not in tokens
                    and a['status'] in ('free','marked','live') and a['ai59'] in ((0,-1) if a['sourceId']==30000 else (0,)),'foreign helper slot')
                require(a['status']=='live' or a['sourceId'] in (7600,30000),'unproved retired slot')
                if a['status']!='free':
                    require(a['sourceId'] not in ids,'ambiguous live/marked helper')
                    ids.add(a['sourceId'])
                if a['sourceId']==30000 and a['status']=='live':ai+=1
                tokens.add(a['token'])
            require(o['aiTicked'] or ai==1,'detector dispatch cursor')
            if o['lastPhase'] is None:require(o==initial,'unproved unstarted root cursor')
            for j,a in enumerate(initial['slots']):
                if a['sourceId'] in (40000,99999,9900):
                    require(a==o['slots'][j],'changed original mandatory slot')
            owners[side]=deepcopy(o)
        require(set(owners)==set(self.initial) and d['next']==max(tokens)+1,'slot token cursor')
        self.owners=owners;self.next=d['next']
