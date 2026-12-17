"""Generate both audited Power Dunk variants per mode; only reads the pinned private archive."""
from __future__ import annotations
import argparse
from copy import deepcopy
from fractions import Fraction
import json
from pathlib import Path
import re
import sys
import zipfile

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/R18C'))
from build_charges import (ZIP_SHA, collision_boxes, fraction, hurtboxes, keep_runtime_order, launch_reaction, move_scope,
                            normalized, parse_air, read_json, read_terry_archive, require, sample,
                            script_sections, sha, source_action, unique)

MODES={'default':(1400,1410),'mode2':(1450,1460)}
LOOKUP={1400:(1401,1405,4,3),1410:(1411,1415,4,3),1450:(1451,1405,5,4),1460:(1461,1415,5,4)}
def mid(n):return f'TerryPowerDunk{n}'
def nh(vals):return set(map(normalized,vals))
def cue(code):return code.split(',')[:2]

def inspect(path):
    digest,members,contents=read_terry_archive(path);require(digest==ZIP_SHA,'unreviewed Terry ZIP')
    with zipfile.ZipFile(path) as z:
        def grab(n):return z.read(unique((p for p in z.namelist() if Path(p).name.lower()==n.lower()),n))
        special,snd=grab('Terry-S.cns'),grab('Terry.snd')
    sc=script_sections(special);cm=script_sections(contents['stcommon']);cc=script_sections(contents['cmd'])
    _,routes=move_scope(cc,-1)
    actions,_=parse_air(contents['anim'].decode('latin1'))
    by_id={k.get('action',k.get('number')):k for k in actions}
    lookup=lambda i:by_id[i]
    selected={s:source_action(actions,s) for s in (1400,1405,1410,1415,1450,1460,1455,5100,5101,5120,5035,5170)}
    record={'zipSha256':digest,'routes':{},'motion':{},'sourceFiles':{**{k:v['sha256'] for k,v in members.items()},'Terry-S.cns':sha(special)}}
    for strong in (False,True):
        k='b' if strong else 'a'
        command=unique((x for x in cc if x.title=='command' and normalized(x.one('command',''))==f'~f,d,df,{k}'),'Power Dunk command')
        expr=f'{1410 if strong else 1400}+((var(10)=2)*50)'
        route=unique((x for x in routes if normalized(x.one('value',''))==expr and 'var(59)!=1' in nh(x.values('triggerall'))),'human Power Dunk')
        require({'var(10)=0||var(10)=2','statetype!=a'}<=nh(route.values('triggerall')) and command.one('name') in ' '.join(route.values('triggerall')),'entry filter')
        require(command.one('time')=='14','original input window')
        record['routes']['D' if strong else 'B']={'notation':f"623{'D' if strong else 'B'}",'cmdTicks':14,'routeLine':route.line,'commandLine':command.line}
    def kind(cs,t):
        return [c for c in cs if normalized(c.one('type'))==t]
    def first(cs,t):
        return unique(kind(cs,t),t)
    def frames(a):return [x['time'] for x in a['frames']]
    for n,(descent,land,air_elem,move_elem) in LOOKUP.items():
        root,ct=move_scope(sc,n);droot,dt=move_scope(sc,descent);lroot,lt=move_scope(sc,land)
        require([int(a.one('anim')) for a in (root,droot,lroot)]==[n,descent,land],'actor AIR selection')
        ar,ds=selected[n]; down=lookup(descent); land_ar,land_ds=selected[land]
        require(frames(down)[-1]==-1 and all(d>0 for d in frames(down)[:-1]),'drop must have a terminal AIR hold')
        at=lambda el:sum(ds[:el-1])
        check_named=lambda ctr,expr:require(normalized(ctr.one('trigger1'))==expr,'unexpected timing controller')
        takeoff=at(air_elem)
        v=unique((x for x in kind(ct,'velset') if x.values('y')),'actor takeoff')
        check_named(v,f'animelem={air_elem}')
        vx,up=Fraction(v.one('x')),-Fraction(v.one('y'))
        g=Fraction(first(ct,'veladd').one('y'));check_named(first(ct,'veladd'),f'animelem={air_elem},>0')
        require(Fraction(first(dt,'veladd').one('y'))==g and normalized(first(dt,'veladd').one('trigger1'))=='1','single airborne trajectory')
        require(normalized(first(ct,'statetypeset').one('statetype'))=='a','actor airborne type')
        change=unique((x for x in kind(ct,'changestate') if x.one('value')==str(descent)),'drop transition')
        check_named(change,'animtime=0');check_named(first(dt,'changestate'),'vely>0&&posy>=0')
        require(first(dt,'changestate').one('value')==str(land),'landing transition')
        t,y,vy=takeoff,Fraction(0),up
        while True:
            if vy<0 and y<=0:break
            y+=vy;vy-=g;t+=1
        landing=t
        require(landing>sum(ds),'drop starts while airborne')
        # The tick that crosses zero is still AIR; its state change follows on the next controller tick.
        air_count=landing-sum(ds)
        expanded=deepcopy(down); total=0; kept=[]
        for e in expanded['frames']:
            d=e['time']
            if total>=air_count:break
            nd=air_count-total if d==-1 else min(air_count-total,d);e['time']=nd;kept.append(e);total+=nd
        expanded['frames']=kept
        require(total==air_count,'drop AIR coverage')
        first_drop=sum(ds)+sum(frames(down)[:5])
        step={}
        if n<1450:
            pos=first(ct,'posadd');check_named(pos,'animelem=3');step[at(3)]=Fraction(pos.one('x'))
        else:
            stepv=unique((x for x in kind(ct,'velset') if not x.values('y')),'preflight run')
            check_named(stepv,'animelem=3')
            step.update({i:Fraction(stepv.one('x')) for i in range(at(3),takeoff)})
        inv=kind(ct,'nothitby')
        inv_end=at(4)-1 if n<1450 else (takeoff-1 if n==1460 else -1)
        require(len(inv)==int(inv_end>=0),'unexpected invulnerability')
        if inv:
            require(normalized(inv[0].one('value'))=='sca','source invulnerability is all types')
            require(normalized(inv[0].one('trigger1'))==f'animelemtime(1)>=0&&animelemtime({4 if n<1450 else 5})<0','invulnerability window')
        if n==1450:
            latch=unique((x for x in kind(ct,'varset') if x.one('var(16)','')=='1'),'AB latch')
            dispatch=unique((x for x in kind(ct,'changestate') if x.one('value')=='1455'),'AB dispatch')
            require(latch.one('ignorehitpause')=='1' and nh(latch.values('trigger1'))=={'var(59)!=1','command="x"&&command="a"'}
                and nh(latch.values('trigger2'))=={'var(59)=1'},'AB human and automatic CPU input')
            require(nh(latch.values('triggerall'))=={'animelemtime(4)>=0&&animelemtime(5)<0'} and
                    nh(dispatch.values('triggerall'))=={'animelemtime(4)>=1&&animelemtime(5)<0'},'AB ticks')
            for button in ('a','x'):
                c=unique((x for x in cc if x.title=='command' and x.one('name','')==f'"{button}"'),'one tick button')
                require(c.one('time')=='1' and c.one('command')==button,'AB command timing')
        live=lambda x:[c for c in kind(x,'hitdef') if c.one('attr','')]
        assert len(live(ct))==(1 if n<1450 else 2)
        grounded,airborne=live(dt)
        require('p2statetype!=a' in nh(grounded.values('trigger1')) and 'p2statetype=a' in nh(airborne.values('trigger1'))
            and airborne.one('p2stateno')=='5610' and not grounded.values('p2stateno'),'spike only airborne')
        require(grounded.one('air.velocity').endswith('20') and airborne.one('air.velocity')==grounded.one('air.velocity'),'source down strike')
        hits=[]
        actor_rows=[(0,ar,ct),(sum(ds),expanded,dt)]
        for off,a,c in actor_rows:
            boxrows=collision_boxes(a,1,normalize_edges=True)
            for idx,box in enumerate(boxrows,1):
                if not box:continue
                if c is dt:
                    hit=airborne; group=3
                else:
                    group=1 if n<1450 or idx<air_elem else 2
                    hit=live(c)[group-1]
                target_launch=c is not dt
                gvel=normalized(hit.one('ground.velocity'));av=normalized(hit.one('air.velocity'))
                vxs=re.match(r'-([\d.]+)-ifelse',av)
                vys=re.search(r'\),-([\d.]+)-ifelse',av) if target_launch else None
                gys=re.search(r'\),-([\d.]+)-ifelse',gvel) if target_launch else None
                require(vxs and (not target_launch or vys and gys),'source velocity expression')
                timing={'start':off+sum(frames(a)[:idx-1]),'length':frames(a)[idx-1],'boxes':box}
                damage_expr=normalized(hit.one('damage'))
                dam=re.search(r'ifelse\(var\(6\),(\d+),(\d+)\)',damage_expr)
                half=re.search(r'\(\((\d+)-var\(21\)\)/var\(23\)\)',damage_expr)
                require(dam or half,'source dynamic damage')
                normal=int(dam[2] if dam else half[1]);counter=int(dam[1] if dam else half[1])
                pair=lambda name:tuple(map(int,re.fullmatch(r'(\d+)\+\(helper\(40000\),var\(0\)\),(\d+)',normalized(hit.one(name))).groups()))
                hits.append(dict(timing=timing,group=group,damage=normal,counter=counter,divisor=bool(half),
                    launch=target_launch,diveSlam=not target_launch,lvx=vxs[1],lvy=vys[1] if vys else '12',groundY=gys[1] if gys else None,
                    gravity=hit.one('yaccel'),guardGround=normalized(hit.one('guardflag'))=='m',
                    rejectsFalling=normalized(hit.one('hitflag'))=='ma',hitstop=pair('pausetime'),guardStop=pair('guard.pausetime'),
                    reaction=launch_reaction(contents['stcommon'],selected,hit) if target_launch else None,line=hit.line))
        fx=first(dt,'explod'); require(normalized(fx.one('trigger1'))=='animelem=6' and fx.one('anim')=='1402' and
            normalized(fx.one('postype'))=='p1' and fx.one('bindtime')=='9','explod formula')
        root_cues=[(at(int(normalized(sound.one('trigger1')).split('=')[1])),normalized(sound.one('value')).removeprefix('s')) for sound in kind(ct,'playsnd')]
        root_cues=[(t,('10,42' if n>=1450 else '10,25') if v.startswith('10,25+') else v) for t,v in root_cues]
        if n<1450:root_cues.append((sum(ds)+sum(frames(down)[:4]),'10,26'))
        root_cues.extend([(first_drop,normalized(unique((s for s in kind(dt,'playsnd') if s.one('value')=='s12,7'),'drop sound').one('value')).removeprefix('s')),
                          (landing,normalized(first(lt,'playsnd').one('value')).removeprefix('s'))])
        record['motion'][n]={'rootLine':root.line,'descentLine':droot.line,'landLine':lroot.line,
            'first':min(h['timing']['start'] for h in hits),'takeoff':takeoff,'descent':sum(ds),'drop':first_drop,'landing':landing,
            'total':landing+sum(land_ds),'vx':str(vx),'up':str(up),'gravity':str(g),'clampAtGround':y<0,'sounds':root_cues,
            'invEnd':inv_end,'startSteps':[(t,str(v)) for t,v in step.items()],
            'hits':hits,'hurtboxes':hurtboxes(ar)+hurtboxes(expanded)+hurtboxes(land_ar),
            'transitions':[n,descent,land]}
    def control(s,t):return first(move_scope(cm,s)[1],t)
    require(control(5610,'nothitby').one('value').lower()=='sca' and control(5613,'nothitby').one('value').lower()=='sca'
            and control(5614,'nothitby').one('value').lower()=='sca','protected slam')
    require(control(5613,'velset').one('y')=='12' and normalized(control(5613,'velset').one('x')).endswith('*facing*6'),'constant descent')
    require(control(5615,'velset').one('y')=='-5' and normalized(control(5615,'velset').one('x')).endswith('*facing*2')
        and Fraction(control(5615,'veladd').one('y'))==Fraction('.5'),'bounce trajectory')
    cb=control(5692,'changestate')
    require('prevstateno=5615' in nh(cb.values('trigger3')) and 'time=18' in nh(cb.values('trigger3')),'ground wait')
    require(control(5693,'selfstate').one('value')=='0','ground stand')
    record['forcedDefender']={'states':[5610,5613,5614,5615,5692,5693],'downSpeed':12,'sideSpeed':6,'impact':sum(frames(lookup(5613))),
        'bounceX':2,'bounceUp':5,'bounceGravity':'0.5','groundWait':18,'lieImpact':sum(frames(lookup(5170))),'wakeup':sum(frames(lookup(5120))),
        'visuals':{'launch_dive_flight':5070,'launch_dive_impact':5613,'launch_dive_bounce':5614}}
    brake,bt=move_scope(sc,1455); bv=kind(bt,'velset')
    require(sorted(Fraction(c.one('x')) for c in bv)==[0,8] and Fraction(first(bt,'velmul').one('x'))==Fraction('.9'),'brake movement')
    require(normalized(unique([c for c in bv if c.one('x')=='0'],'brake stop').one('trigger1'))=='animelem=7','brake end')
    brake_at=sum(selected[1455][1][:6]);record['brake']={'state':1455,'line':brake.line,'capture':[6,9],'execute':[7,9],'cue':None,
            'duration':sum(selected[1455][1]),'steps':[(i,str(Fraction(8)*Fraction('.9')**(i+1))) for i in range(brake_at)],
            'hurtboxes':hurtboxes(selected[1455][0])}
    record['explod']={'action':1402,'bindTicks':9,'duration':sum(frames(lookup(1402)))}
    return record,lookup,snd

def build(fighter,binding,mode,source):
    f,b=deepcopy((fighter,binding));slots=MODES[mode]; ids={mid(n) for n in (*slots,1455)}
    f['commands']=[c for c in f['commands'] if c['commandId'] not in ids]
    f['moves']=[m for m in f['moves'] if m['moveId'] not in ids]
    wave=unique((m for m in f['moves'] if m['moveId']==('TerryPowerWave1000' if mode=='default' else 'TerryPowerWave1050')),'existing wave')
    ref=unique((c for c in f['commands'] if c['commandId']==wave['commandId']),'existing special policy')
    template=unique((m for m in f['moves'] if m['moveId']=='TerryCrackShoot1300'),'existing air launch')
    tech=template['attacks'][0]['launchReaction']['groundTech']
    for m in f['moves']:
        for key,target,source_id in [('cancels','targetMoveId',wave['moveId']),('reservedCancels','commandId',wave['commandId'])]:
            if m.get(key) is None:continue
            prior=[rule for rule in m[key] if rule[target] not in ids]
            m[key]=prior+[{**rule,target:mid(n)} for rule in prior if rule[target]==source_id for n in slots]
    fx=source['explod'];defender=source['forcedDefender']
    for clip,num in defender['visuals'].items():b['clips'][clip]={'action':num,'clock':'phase','loop':False}
    b['clips']['dunk_impact_effect']={'action':fx['action'],'clock':'phase','loop':False}
    for i,n in enumerate(slots):
        id=mid(n); r=source['motion'][n]; st=r['first']; end=r['landing']
        f['commands'].append({**deepcopy(ref),'commandId':id,'directions':['Forward','Down','DownForward'],
              'buttons':['HeavyKick' if i else 'LightKick'],'exactButtons':True,'maxSequenceFrames':source['routes']['D' if i else 'B']['cmdTicks']})
        attack=[]
        for h in r['hits']:
            timing=h['timing'];f0=timing['start']-st;last=f0+timing['length']-1
            react=deepcopy(h['reaction'])
            if h['diveSlam']:
                react={'impactFrames':defender['impact'],'lieImpactFrames':defender['lieImpact'],'lieDownFrames':defender['groundWait'],
                       'wakeupFrames':defender['wakeup'],'riseFrames':1,'transitionGravitySteps':1,'startInFall':True,
                       'diveSlamBounceSpeedX':fraction(defender['bounceX']),'bounceHorizontalRetention':fraction(0),
                       'bounceVerticalVelocity':fraction(defender['bounceUp']),'bounceGravity':fraction(Fraction(defender['bounceGravity']))}
            else:react['groundTech']=deepcopy(tech)
            for x0,y0,x1,y1 in timing['boxes']:
                row={'offsetForward':fraction(Fraction(x0+x1,2)),'offsetUp':fraction(Fraction(-y0-y1,2)),
                     'halfWidth':fraction(Fraction(x1-x0,2)),'halfHeight':fraction(Fraction(y1-y0,2)),
                     'firstActiveFrame':f0,'lastActiveFrame':last,'contactGroup':h['group'],'height':'Mid','damage':0,
                     'dynamicDamage':{'normalBase':h['damage'],'counterBase':h['counter'],'useContactDivisor':h['divisor'],'useVariance':True},
                     'dynamicGuardDamage':{'normalBase':1,'counterBase':1,'useContactDivisor':False,'useVariance':False},
                     'hitstunFrames':19,'blockstunFrames':18,'groundHitReaction':'HeavyLow' if h['diveSlam'] else 'Heavy',
                     'groundKnockback':fraction(Fraction('10.5') if h['diveSlam'] else 0),
                     'groundKnockbackFriction':fraction(Fraction('1.575')),'blockKnockback':fraction(Fraction('10.5')),
                     'launchVelocityX':fraction(Fraction(defender['sideSpeed'] if h['diveSlam'] else h['lvx'])),
                     'launchVelocityY':fraction(Fraction(defender['downSpeed'] if h['diveSlam'] else h['lvy'])),
                     'launchGravity':fraction(Fraction(h['gravity'])),'launchReaction':react,'launchOnAirborneOnly':h['diveSlam'],
                     'knockdownFrames':react['impactFrames']+react['lieDownFrames'],'wakeupFrames':react['wakeupFrames'],
                     'groundGuardOnly':h['guardGround'],'rejectsLyingTargets':True,'rejectsFallingTargets':h['rejectsFalling'],
                     'forceKnockdown':h['diveSlam'],'maxModeImpactSpeedBonus':fraction(Fraction('.5')),
                     'hitstopFrames':h['hitstop'][1],
                     'hitstopByOutcome':{'hit':dict(zip(['attackerFrames','defenderFrames'],h['hitstop'])),
                                         'block':dict(zip(['attackerFrames','defenderFrames'],h['guardStop']))},
                     'getPowerHit':62,'getPowerGuard':62,'givePowerHit':15,'givePowerGuard':15}
                if h['groundY'] is not None and h['groundY']!=h['lvy']:row['groundLaunchSpeedY']=fraction(Fraction(h['groundY']))
                attack.append(row)
        move={'moveId':id,'commandId':id,'displayName':('强' if i else '弱')+'能量灌篮','allowedFrom':'GroundIdle',
              'faceOpponentOnStart':True,'actionBufferFrames':5,'powerGainOnStart':62,'startupFrames':st,'activeFrames':end-st,
              'recoveryFrames':r['total']-end,'guardThreatFrames':end,'hurtboxTimeline':r['hurtboxes'],
              'positionSteps':[{'frame':t,'x':fraction(Fraction(v))} for t,v in r['startSteps']],
              'attacks':attack,'cancels':[],'throws':[],'projectiles':[],
              'airMotion':{'takeoffFrame':r['takeoff'],'landingFrame':r['landing'],'forwardVelocity':fraction(Fraction(r['vx'])),
                           'upwardVelocity':fraction(Fraction(r['up'])),'gravity':fraction(Fraction(r['gravity'])),
                           'horizontalRetention':fraction(1),'clampAtGround':r['clampAtGround']}}
        if r['invEnd']>=0:move['invulnerabilityWindows']=[{'firstFrame':0,'lastFrame':r['invEnd'],'immunity':'All'}]
        if n==1450:
            c=source['brake'];move['inputFollowUp']={'target':mid(1455),'chord':['LightPunch','LightKick'],'motionTicks':1,
                'captureFirst':c['capture'][0],'executeFirst':c['execute'][0],'last':c['execute'][1],'ai':'Always'}
        f['moves'].append(move)
        clips=[f'state{s}' for s in r['transitions']]
        for c,s in zip(clips,r['transitions']):b['clips'][c]={'action':s,'clock':'move','loop':False}
        b['moves'][id]={ph:clips[0] for ph in ('Startup','Active','Recovery')}
        b.setdefault('moveTimelines',{})[id]=[{'startTick':t,'clip':c} for t,c in zip([0,r['descent'],r['landing']],clips)]
        b.setdefault('effects',{})[id]=[{'tick':r['drop'],'clip':'dunk_impact_effect','layer':30,'duration':fx['duration'],
            'followOwner':True,'bindTicks':fx['bindTicks']}]
        b['moveSounds'][id]=[{'tick':t,'original':v,
            'sound':f"res://data/characters/terry98-mvp-d-{mode}/sounds/r18d-dunk-{v.replace(',','-')}.wav"} for t,v in r['sounds']]
    if mode=='mode2':
        r=source['brake'];id=mid(1455)
        f['moves'].append({'moveId':id,'commandId':mid(1450),'displayName':'能量灌篮·刹车','isFollowUp':True,
             'allowedFrom':'GroundIdle','actionBufferFrames':0,'startupFrames':0,'activeFrames':0,'recoveryFrames':r['duration'],
             'positionSteps':[{'frame':t,'x':fraction(Fraction(int(Fraction(v)*65536),65536))} for t,v in r['steps']],
             'hurtboxTimeline':r['hurtboxes'],'attacks':[],'cancels':[],'throws':[],'projectiles':[]})
        b['clips']['state1455']={'action':1455,'clock':'move','loop':False}
        b['moves'][id]={ph:'state1455' for ph in ('Startup','Active','Recovery')}
    keep_runtime_order(f,fighter)
    return f,b

def migrate(root=ROOT,write=False):
    r,lookup,snd=inspect(root/'local-mugen/terry.zip');out=[]
    for mode,slots in MODES.items():
        d=root/'data/characters'/f'terry98-mvp-d-{mode}'
        m=read_json(d/'manifest.json'); require(m['sources']['zip_sha256']==ZIP_SHA,'profile manifest mismatch')
        indexes={(s['group'],s['image']):s['region']['page'] for s in m['sprites']}
        asset_actions=[*r['forcedDefender']['visuals'].values(),r['explod']['action']]
        for n in slots:asset_actions.extend(r['motion'][n]['transitions'])
        if mode=='mode2':asset_actions.append(1455)
        available={a['action'] for a in m['actions']}
        for n in set(asset_actions):
            require(n in available,f'action {n} missing from existing manifest')
            for frame in lookup(n)['frames']:
                require((d/f"atlas-{indexes[frame['group'],frame['image']]:03d}.png").is_file(),'required atlas missing')
        fp,bp=d/f'{mode}.fighter.json',d/'binding.json'
        f,b=build(read_json(fp),read_json(bp),mode,r)
        out.extend((p,(json.dumps(obj,ensure_ascii=False,indent=2)+'\n').encode('utf-8-sig')) for p,obj in [(fp,f),(bp,b)])
        for cue in sorted({cue for s in slots for _,cue in r['motion'][s]['sounds']}):
            out.append((d/'sounds'/('r18d-dunk-'+cue.replace(',','-')+'.wav'),sample(snd,*map(int,cue.split(',')))))
    if write:
        for p,data in out:p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
    r['generated']={str(p.relative_to(root)):sha(data) for p,data in out}
    return r

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--report',type=Path,required=True);p.add_argument('--write',action='store_true')
    args=p.parse_args();result=migrate(write=args.write);args.report.parent.mkdir(parents=True,exist_ok=True)
    args.report.write_text(json.dumps(result,indent=2)+'\n')
