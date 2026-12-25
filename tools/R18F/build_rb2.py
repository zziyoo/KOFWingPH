"""Generate Terry RB2 from the pinned original, retaining the previous two selectable modes."""
from __future__ import annotations

import argparse
from copy import deepcopy
from fractions import Fraction as Q
from pathlib import Path
import json
import re
import sys
import zipfile

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/R18C'))
from build_charges import (ZIP_SHA, collision_boxes, fraction, hurtboxes, launch_reaction, move_scope,
                            normalized, parse_air, read_json, read_terry_archive, require, sample,
                            script_sections, sha, source_action, unique, wing426_aliases)

ID='TerryStrongRisingTackleMode1'
VIS='terry98-mvp-d-mode2'
PROFILE='terry98-mvp-d-mode1'
PUNCH=('LightPunch','HeavyPunch')
KICK=('LightKick','HeavyKick')
PHASES=('Startup','Active','Recovery')

def kinds(cs,name):
    return [c for c in cs if normalized(c.one('type'))==name]

def fmt(v):
    # Decimal products can be longer than JSON Int64 ratios. Preserve the core's exact Q16.16 truncation.
    n=Q(v)
    return fraction(n if n.denominator < 65536 else Q(int(n*65536),65536))

def emit(p, bytes_):
    p.parent.mkdir(parents=True,exist_ok=True)
    tmp=p.with_name(p.name+'.rb2-tmp')
    tmp.write_bytes(bytes_)
    tmp.replace(p)  # write local copy, not a prior candidate file reached through a symlink

def source(root):
    file=root/'local-mugen/terry.zip'
    digest,members,data=read_terry_archive(file)
    require(digest==ZIP_SHA,'Unreviewed original archive')
    with zipfile.ZipFile(file) as z:
        raw=lambda n:z.read(unique((v for v in z.namelist() if Path(v).name==n),n))
        data.update({n:raw(n) for n in ('Terry-S.cns','Terry-H.cns','Terry-N.cns','Terry.cns','Helper.cns','Terry.snd','Config.cns')})
    return data, {n:sha(v) for n,v in data.items() if isinstance(v,bytes)}

def build(root=ROOT):
    src,source_hashes=source(root)
    raw_actions,_=parse_air(src['anim'].decode('latin1'))
    act={a['action']:a for a in raw_actions}
    durs=lambda n:[row['time'] for row in act[n]['frames']]
    time=lambda n,e:sum(durs(n)[:e-1])
    total=lambda n:sum(durs(n))
    secs={n:script_sections(src[n]) for n in ('cmd','Terry-S.cns','Terry-H.cns','Terry.cns','Helper.cns')}
    mode2=root/'data/characters'/VIS
    p=read_json(mode2/'mode2.fighter.json')
    b=read_json(mode2/'binding.json')
    dr=root/'data/characters/terry98-mvp-d-default'
    f0,b0=read_json(dr/'default.fighter.json'),read_json(dr/'binding.json')
    for profile in (f0,p):
        profile['moves']=[m for m in profile['moves'] if m['moveId']!='TerryTaunt160']
        profile['commands']=[c for c in profile['commands'] if c['commandId']!='TerryTaunt160' ]
    _, routes=move_scope(secs['cmd'],-1)
    choose=lambda state:[r for r in routes if normalized(r.one('type',''))=='changestate'
            and normalized(r.one('value',''))==str(state)
            and 'var(59)!=1' in set(map(normalized,r.values('triggerall')))]
    candidate=deepcopy(p)
    candidate.update(fighterId=ID,displayName='特瑞 · RB2')
    moves=candidate['moves']
    commands=candidate['commands']
    omit={'TerryPowerHighAngleGeyser3100','TerryPowerHighAngleGeyser3110',
          'TerryMaxHighAngleGeyser3150','TerryPowerBusterWolf3200','TerryPowerBusterWolf3205',
          'TerryMaxBusterWolf3250','TerryMaxBusterWolf3255'}
    omit |= {v['moveId'] for v in moves if 'MowCharge' in v['moveId'] or 'PowerDunk' in v['moveId']}
    replace_targets={}
    obsolete_cmd={v['commandId'] for v in moves if v['moveId'] in omit}
    supers={'HighAngleGeyserB':'TerryDunkGeyser3300B','HighAngleGeyserD':'TerryDunkGeyser3300D',
            'MaxHighAngleGeyser':'TerryMaxDunkGeyser3350'}
    replace_cmd=dict(supers)
    commands[:]=[v for v in commands if v['commandId'] not in obsolete_cmd and v.get('aliasOf') not in obsolete_cmd and v['commandId'] not in {'BusterWolfC'}]
    moves[:]=[v for v in moves if v['moveId'] not in omit]
    wave=next(v for v in moves if v['moveId']=='TerryPowerWave1050')
    old_geyser=deepcopy([v for v in moves if 'PowerGeyser' in v['moveId']])
    rise=[deepcopy(v) for v in f0['moves'] if re.fullmatch(r'TerryRisingTackle12[01]0',v['moveId'])]
    special_template=next(x for x in commands if x['commandId']==wave['commandId'])
    template_hit=next(v for v in moves if v['moveId']=='TerryBurnKnuckle1100')['attacks'][0]
    ground_tech=deepcopy(template_hit['launchReaction']['groundTech'])
    cues=set()
    evidence={}
    used_actions=set()

    def bind(move,act_id, sounds=(), chain=()):
        clip=f'rb2-air{act_id}'
        b['clips'][clip]=dict(action=act_id,clock='move',loop=False)
        b['moves'][move]={phase:clip for phase in PHASES}
        used_actions.add(act_id)
        if chain:
            rows=[]
            for tick,n in chain:
                c=f'rb2-air{n}'
                b['clips'][c]=dict(action=n,clock='move',loop=False)
                rows.append(dict(startTick=tick,clip=c))
                used_actions.add(n)
            b.setdefault('moveTimelines',{})[move]=rows
        if sounds:
            rows=[]
            for tick,code in sounds:
                cues.add(code)
                rows.append(dict(tick=tick,original=code,sound=f'res://data/characters/{PROFILE}/sounds/{code.replace(",","-")}.wav'))
            b.setdefault('moveSounds',{})[move]=rows

    def effect(move,tick,num,x=0,y=0,layer=5,bind_ticks=None):
        clip=f'rb2-effect-{num}'
        b['clips'][clip]=dict(action=num,clock='phase',loop=False)
        row=dict(tick=tick,clip=clip,duration=total(num),offsetX=x,offsetY=y,layer=layer)
        if bind_ticks is not None:
            row.update(followOwner=True,bindTicks=bind_ticks)
        b.setdefault('effects',{}).setdefault(move,[])[:]=[old for old in b.get('effects',{}).get(move,[]) if old['clip']!=clip]+[row]
        used_actions.add(num)

    def action(state,name,s,a,last,air=None,**props):
        clip=act[s]
        body=hurtboxes(clip)
        moves.append(dict(moveId=state,commandId=name,allowedFrom='GroundIdle',startupFrames=a,
                          activeFrames=last-a, recoveryFrames=sum(row['frames'] for row in body)-last,
                          hurtboxTimeline=body,**{**dict(attacks=[],throws=[],projectiles=[],cancels=[]),**props}))
        return moves[-1]

    def source_reaction(h,fall='fall',tech=True):
        base={n:source_action(raw_actions,n) for n in (5100,5101,5120,5035,5170)}
        r=launch_reaction(src['stcommon'],base,h,fall_field=fall)
        if tech:r['groundTech']=deepcopy(ground_tech)
        return r

    def hit(h,n,element,first,last,group,offset=0,air_only=False,capture=False):
        d=normalized(h.one('damage')); speed=normalized(h.one('air.velocity'))
        m=re.search(r'ifelse\(var\(6\),(\d+),(\d+)\)',d)
        nbase=int(m[2] if m else re.search(r'\(\(\((\d+)-var',d)[1])
        counter=int(m[1]) if m else nbase
        air_tuple=re.fullmatch(r'-([\d.]+)-ifelse\(var\(40\),0\.5,0\),-([\d.]+)-ifelse\(var\(40\),0\.5,0\)',speed)
        require(air_tuple is not None,f'Unknown velocity definition at {h.line}')
        ground=h.one('ground.velocity')
        stop=lambda k:tuple(map(int,re.fullmatch(r'(\d+)\+\(helper\(40000\),var\(0\)\),(\d+)',normalized(h.one(k))).groups()))
        hitstop,blockstop=stop('pausetime'),stop('guard.pausetime')
        guard=normalized(h.one('guardflag')); base=deepcopy(template_hit)
        # Borrow reaction policy and documented engine conventions, never a prior move's hit dimensions.
        base.update(groundKnockback=fmt('10.5' if ground.startswith('-10.5') else 0),
            blockKnockback=fmt('10.5') if h.values('guard.velocity') else fmt(0),
            groundKnockbackFriction=fmt(1), dynamicDamage=dict(normalBase=nbase,counterBase=counter,
                useContactDivisor=not bool(m),useVariance=True),
            getPowerHit=0 if normalized(h.one('getpower'))=='0' else 46,
            getPowerGuard=0 if normalized(h.one('getpower'))=='0' else 46,
            givePowerHit=15,givePowerGuard=15, height={'l':'Low','h':'High','m':'Mid','ma':'Mid'}[guard],
            groundGuardOnly='a' not in guard, launchOnAirborneOnly=air_only, rejectsLyingTargets=True,
            rejectsFallingTargets='f' not in normalized(h.one('hitflag')),
            contactGroup=max(1,group), damage=0, launchVelocityX=fmt(air_tuple[1]),launchVelocityY=fmt(air_tuple[2]),
            launchGravity=fmt(h.one('yaccel')),hitstunFrames=int(h.one('ground.hittime')),
            blockstunFrames=int(h.one('ground.slidetime')), hitstopByOutcome={
                'hit':dict(attackerFrames=hitstop[0],defenderFrames=hitstop[1]),
                'block':dict(attackerFrames=blockstop[0],defenderFrames=blockstop[1])},
            launchReaction=source_reaction(h,'air.fall' if air_only else 'fall') if not capture else None)
        base.pop('groundLaunchSpeedY',None)
        base.pop("counterDamage",None)
        if capture:
            base.update(forceKnockdown=True,launchOnAirborneOnly=True,launchVelocityX=fmt(6),
                launchVelocityY=fmt(12),launchReaction=dict(impactFrames=4,lieImpactFrames=3,lieDownFrames=18,
                    wakeupFrames=25,riseFrames=1,transitionGravitySteps=1,startInFall=True,
                    bounceHorizontalRetention=fmt(1),bounceVerticalVelocity=fmt(5),bounceGravity=fmt('.5'),
                    diveSlamBounceSpeedX=fmt(2)))
        hits=[]
        boxes=collision_boxes(act[n],1,normalize_edges=True)[element-1]
        require(len(boxes)>0,f'Source HitDef at {h.line} has no collision')
        for x0,y0,x1,y1 in boxes:
            hits.append(dict(base, firstActiveFrame=first,lastActiveFrame=last,offsetForward=fmt(Q(x0+x1,2)),
                  offsetUp=fmt(Q(-y1-y0,2)),halfWidth=fmt(Q(x1-x0,2)),halfHeight=fmt(Q(y1-y0,2))))
        return hits

    def fresh_command(name,buttons,dirs=(),template=None,**overrides):
        fields={} if template is None else deepcopy(template)
        for field in ('aliasOf','reserveGroundInput','groundReservationTarget','reserveOnEdgeDirection'):
            fields.pop(field,None)
        fields.update(commandId=name,directions=list(dirs),buttons=list(buttons),**overrides)
        commands.append(fields)
        return fields

    def special_cmd(name,buttons,dirs,window):
        return fresh_command(name,buttons,dirs,special_template,maxSequenceFrames=window,exactButtons=True)

    def source_cmd(expr):
        return unique((c for c in secs['cmd'] if c.title=='command' and normalized(c.one('command',''))==expr),expr)

    def state(name,n):
        return move_scope(secs[name],n)

    for i,n in enumerate((1600,1610)):
        name=f'TerryFireKick{n}'
        derived=f'TerryFireKick{n+1}'
        r,cs=state('Terry-S.cns',n)
        r2,cs2=state('Terry-S.cns',n+1)
        h=unique(kinds(cs,'hitdef'),f'{n} HitDef')
        h2=unique(kinds(cs2,'hitdef'),f'{n+1} HitDef')
        cmd=source_cmd('~b,db,d,df,f,'+('b' if i else 'a'))
        route=unique(choose(n),f'{n} root CMD')
        require('var(10)=1' in set(map(normalized,route.values('triggerall'))),'wrong Fire Kick source mode')
        changes=kinds(cs,'changestate')
        require(normalized(changes[0].one('trigger1'))=='movecontact' and changes[0].one('value')==str(n+1),'Fire Kick transition')
        require(r2.one('anim')=='1601','Fire Kick common action')
        fire_command=special_cmd(name,(KICK[i],),('Back','DownBack','Down','DownForward','Forward'),int(cmd.one('time')))
        commands.extend(wing426_aliases(fire_command))
        first,end=time(n,5),time(n,6)
        a2,e2=time(1601,6),time(1601,7)
        speed,retention=Q(12 if i else 10),Q('.96' if i else '.94')
        start=time(n,4)+i
        steps=[dict(frame=t,x=fmt(speed*retention**(t-start))) for t in range(start,end)]
        action(name,name,n,first,end,displayName=('强' if i else '弱')+'火焰踢',
            actionBufferFrames=5,faceOpponentOnStart=True, powerGainOnStart=62,
            positionSteps=steps,guardThreatFrames=end,
            attacks=hit(h,n,5,0,end-first-1,0,air_only=True),
            contactTransition=dict(targetMoveId=derived,earliestTick=first,latestTick=end,retainContactDivisor=True),
            throws=[], cancels=[])
        action(derived,name,1601,a2,e2,displayName='火焰踢·第二段',isFollowUp=True,
            actionBufferFrames=0,positionSteps=[dict(frame=time(1601,e),x=fmt(8)) for e in range(1,7)],
            attacks=hit(h2,1601,6,0,e2-a2-1,0),throws=[],
            cancels=[dict(targetMoveId=t['moveId'],windowFirstFrame=a2+1,windowLastFrame=e2-1,
                         phases='Active',allowWhiff=True,requiresHitConfirm=False,requiresBlockConfirm=False)
                    for t in rise])
        bind(name,n,[(time(n,4),'6,2')])
        bind(derived,1601,[(time(1601,3),'10,13'),(time(1601,5),'0,1')])
        evidence[name]=dict(cmd=route.line,input=cmd.line,body=r.line,secondBody=r2.line,
                             hitDefs=[h.line,h2.line],air=[n,1601],cancelTicks=[a2+1,e2-1])

    double='TerryDoubleKong1700'
    d,ct=state('Terry-S.cns',1700)
    dh=[h for h in kinds(ct,'hitdef') if h.one('attr','')]
    require(len(dh)==2 and [normalized(h.one('guardflag')) for h in dh]==['m','h'],'Double Kong two distinct attacks')
    ds,de=time(1700,2),time(1700,7)
    for i,button in enumerate(PUNCH):
        expr='~f,d,df,'+('y' if i else 'x')
        cm=source_cmd(expr)
        special_cmd(double+('C' if i else 'A'),(button,),('Forward','Down','DownForward'),int(cm.one('time')))
    action(double,double+'A',1700,ds,de,displayName='双重重击',
        actionBufferFrames=5,faceOpponentOnStart=True,powerGainOnStart=46,guardThreatFrames=de,
        attacks=hit(dh[0],1700,2,0,time(1700,3)-ds-1,1,air_only=True)+
                hit(dh[1],1700,6,time(1700,6)-ds,de-ds-1,2,air_only=True),
        contactResetTicks=[time(1700,6)],throws=[],cancels=[])
    # Separate command alias, same move instance. Alias resolution keeps the correct generated table entry.
    # Source ~f,d,df starts on release rather than entry of a held forward.
    # Use the same held/finished motion recognition as the other modes' 623 routes.
    commands[-2].update(matchHeldMotion=True,matchInitialCardinalRelease=True,matchCompletedMotion=True)
    commands[-1].update(aliasOf=double+'A',matchHeldMotion=True,matchInitialCardinalRelease=True,matchCompletedMotion=True)
    bind(double,1700,[(ds,'0,2'),(time(1700,5),'10,13'),(time(1700,5),'0,2')])
    effect(double,0,1701,layer=5,bind_ticks=total(1701))
    evidence[double]=dict(cmd=[r.line for r in choose(1700)],body=d.line,hitDefs=[h.line for h in dh],air=[1700,1701])

    for i,m in enumerate(rise):
        name=m['moveId']
        cmd=source_cmd('~30$d,u,'+('y' if i else 'x'))
        route=unique((r for r in choose(1200+i*10) if 'var(10)=1' in map(normalized,r.values('triggerall'))),name)
        require('animelemtime(6)>0' in normalized(' '.join(route.values('trigger4'))),'Fire Kick cancel gate')
        commands.append(dict(commandId=name,directions=['Down','Up'],buttons=[PUNCH[i]],
            maxSequenceFrames=int(cmd.one('time')),buttonToleranceFrames=int(cmd.one('time'))-1,
            chargeHoldFrames=30,chargeReleaseToleranceFrames=int(cmd.one('time'))-1,
            chargeDownDiagonals=True,priority=12,bufferLifetimeFrames=0,exactButtons=True,
            bufferPolicy=dict(helperTicks=12,helperHeldDecay=1,helperReleasedDecay=4,preserveDuringHitPause=True)))
        m['displayName']=('强' if i else '弱')+'倒跃踢（蓄力）'
        m['actionBufferFrames']=5
        moves.append(m)
        for field in ('moves','moveTimelines','moveSounds','effects'):
            if name in b0.get(field,{}):
                b.setdefault(field,{})[name]=deepcopy(b0[field][name])
        for k in set(b0['moves'][name].values())|{v['clip'] for v in b0.get('moveTimelines',{}).get(name,[])}:
            b['clips'][k]=b0['clips'][k]
        start,controls=state('Terry-S.cns',1200+i*10)
        end,landing_controls=state('Terry-S.cns',1205+i*10)
        source_sound=[(time(1200+i*10,int(normalized(c.one('trigger1')).split('=')[1])),
                       normalized(c.one('value')).removeprefix('s')) for c in kinds(controls,'playsnd')]
        source_sound += [(m['airMotion']['landingFrame'],
                    normalized(c.one('value')).removeprefix('s')) for c in kinds(landing_controls,'playsnd')]
        b['moveSounds'][name]=[]
        for tick,code in source_sound:
            cues.add(code)
            b['moveSounds'][name].append(dict(tick=tick,original=code,
                sound=f'res://data/characters/{PROFILE}/sounds/{code.replace(",","-")}.wav'))
        evidence[name]=dict(cmd=route.line,input=cmd.line,charge=30,commandTicks=int(cmd.one('time')),
                            body=[start.line,end.line],audio=source_sound)

    # Reuse the exact original geyser projectile lifecycle, but RB2 selects its own AIR 3021
    # and hit spans 3..7. Different names prevent any changes to the existing two profiles' visuals.
    require(3021 in act,'RB2 alternate geyser action missing')
    p3021=act[3021]
    proj_end=total(3021)
    def projectile(obj,name,when=None,where=None,helper=None):
        o=deepcopy(obj)
        o['projectileTypeId']=name
        if when is not None:o['spawnAtActiveFrame']=when
        if where is not None:o['hit']['offsetForward']=fmt(where)
        timeline=o['timeline']
        seed=deepcopy(timeline['hitSpans'][0])
        spans=[]
        for i,boxes in enumerate(collision_boxes(p3021,1,normalize_edges=True),1):
            if not 3<=i<8:continue
            for x0,y0,x1,y1 in boxes:
                span=deepcopy(seed)
                span.update(firstFrame=time(3021,i),lastFrame=time(3021,i+1)-1,
                    localHitbox=dict(minX=fmt(x0),maxX=fmt(x1),minY=fmt(-y1),maxY=fmt(-y0)))
                if helper:
                    span['hit'].update(hitstopByOutcome=dict(hit=dict(attackerFrames=0,defenderFrames=helper[2]),
                        block=dict(attackerFrames=0,defenderFrames=helper[3])),rejectsLyingTargets=False)
                    span['dynamicDamage'].update(normalBase=helper[0],counterBase=helper[1])
                spans.append(span)
        timeline.update(movementFrames=proj_end,hitSpans=spans)
        o['lifetimeFrames']=proj_end
        if helper:o['hit']['rejectsLyingTargets']=False
        b['clips']['projectile_'+name]=dict(action=3021,loop=False)
        used_actions.add(3021)
        return o

    for m in old_geyser:
        old=m['moveId']
        new=old.replace('Terry','TerryArranged',1)
        replace_targets[old]=new
        i=moves.index(next(v for v in moves if v['moveId']==old))
        m['moveId']=new
        m['projectiles']=[projectile(v,f"Arranged{v['projectileTypeId']}") for v in m.get('projectiles',[])]
        moves[i]=m
        for k in ('moves','moveTimelines','moveSounds','effects'):
            if old in b.get(k,{}):b[k][new]=deepcopy(b[k][old])

    for maxed in (False,True):
        num=3350 if maxed else 3300
        name=('TerryMaxDunkGeyser' if maxed else 'TerryDunkGeyser')+str(num)
        landing_name=name+'Landing'
        # The same six-direction gesture has distinct neutral and MAX-activation paths.
        src_routes=choose(num)
        require(len(src_routes)==(3 if maxed else 2),'Dunk command gates')
        dirs=('Down','DownForward','Forward','Down','DownForward','Forward')
        blows=[]
        if maxed:
            command=deepcopy(next(c for c in p['commands'] if c['commandId']=='MaxHighAngleGeyser'))
            command.update(commandId=name,exactButtons=True)
            commands.append(command); blows=[name]
        else:
            for key,other in zip(KICK,('B','D'),strict=True):
                ref=deepcopy(next(c for c in p['commands'] if c['commandId']=='HighAngleGeyser'+other))
                ref.update(commandId=name+other,exactButtons=True)
                if other=='D':ref.update(aliasOf=name+'B',matchHeldMotion=False,matchHeldDirection=False,reserveGroundInput=False,matchCompletedMotion=False,matchInitialCardinalRelease=False)
                commands.append(ref); blows.append(ref['commandId'])

        launch,ls=state('Terry-H.cns',num)
        descent,ds2=state('Terry-H.cns',num+1)
        cap,cs=state('Terry-H.cns',num+5)
        land,zs=state('Terry-H.cns',num+6)
        r=unique(kinds(ls,'hitdef'),f'{num} launch hit')
        drop=unique(kinds(ds2,'hitdef'),f'{num} descent hit')
        require(normalized(kinds(ds2,'changestate')[0].one('value'))==str(num+5) and
                'movehit=1' in map(normalized,kinds(ds2,'changestate')[0].values('trigger1')),'Dunk hit-only bind')
        require(normalized(kinds(cs,'targetbind')[0].one('pos'))=='42,-40' and
            normalized(kinds(zs,'targetbind')[0].one('pos'))=='64,0','Dunk target placement')
        vel=unique(kinds(ls,'velset'),'Dunk ascent')
        first=time(3300,5)
        velocity=Q(vel.one('x'));up=-Q(vel.one('y'))
        gravity=Q(unique(kinds(ls,'veladd'),'Dunk gravity').one('y'))
        y=t=0
        while y>0 or t==0:
            y+=up-gravity*t
            t+=1
        landing=first+t
        descent_tick=total(3300)
        dive_start=descent_tick+time(1411,6)
        require(dive_start<landing,'Source ends before the active dive')
        down=deepcopy(act[1411])
        left=landing-descent_tick
        frames=[]
        for e in down['frames']:
            if left<=0:break
            length=left if e['time']==-1 else min(left,e['time'])
            frames.append(dict(e,time=length));left-=length
        require(left==0,'AIR1411 fall truncation')
        down['frames']=frames
        arr=hit(r,3300,5,0,total(3300)-first-1,1)
        for ei in range(6,8):
            ft=descent_tick+time(1411,ei)
            if ft>=landing:break
            end=landing if durs(1411)[ei-1]<0 else min(landing,ft+durs(1411)[ei-1])
            arr+=hit(drop,1411,ei,ft-first,end-first-1,2,air_only=True,capture=True)
        finisher=tuple(helpers for helpers in kinds(zs,'helper'))
        require([a.one('stateno') for a in finisher]==(['3160']*5 if maxed else ['3120']),'Dunk landing helpers')
        house=next(v for v in p['moves'] if v['moveId']==('TerryMaxHighAngleGeyser3150' if maxed else 'TerryPowerHighAngleGeyser3100'))
        payload=(8,16,5,3) if maxed else (13,23,13,11)
        spawn=[time(num+6,idx+1) for idx in range(len(finisher))]
        rows=[projectile(pr,f'{name}Wave{idx+1}',when=spawn[idx],
                  where=Q(finisher[idx].one('pos').split(',')[0]),helper=payload)
              for idx,pr in enumerate(house['projectiles'])]
        move=dict(moveId=name,commandId=blows[0],displayName='MAX 能量灌篮喷泉' if maxed else '能量灌篮喷泉',
            allowedFrom='GroundIdle',startupFrames=first,activeFrames=landing-first,recoveryFrames=total(1415),
            superTier='Max' if maxed else 'Normal',powerCost=3000 if maxed else 1000,powerCostFrame=0,
            clearsMaxMode=True,actionBufferFrames=0,faceOpponentOnStart=True,
            superPause=dict(time=28,movetime=28),
            invulnerabilityWindows=[dict(firstFrame=0,lastFrame=descent_tick-1,immunity='All')],
            contactResetTicks=[dive_start],
            positionSteps=[dict(frame=time(3300,4),x=fmt(16))],
            airMotion=dict(takeoffFrame=first,landingFrame=landing,forwardVelocity=fmt(velocity),
                    upwardVelocity=fmt(up),gravity=fmt(gravity),horizontalRetention=fmt(1),clampAtGround=True),
            hurtboxTimeline=hurtboxes(act[3300])+hurtboxes(down)+hurtboxes(act[1415]),
            attacks=arr, throws=[], cancels=[],projectiles=[], guardThreatFrames=landing,
            contactTransition=dict(targetMoveId=landing_name, earliestTick=landing,latestTick=landing,requiresHit=True),
            strikeCapture=dict(firstHitTick=dive_start,airOffsetX=fmt(42),airOffsetY=fmt(40),
                groundOffsetX=fmt(64),groundTicks=time(3311,2)+12,attackerClip='rb2-dunk-hold',
                targetClip='rb2-dunk-caught',targetGroundClip='rb2-dunk-ground'))
        move.update(requiresNoMaxMode=True)
        moves.append(move)
        if maxed:
            buffed=deepcopy(move)
            buffed.pop('requiresNoMaxMode')
            buffed.update(moveId=name+'Buffed',commandId='TerryDunkGeyser3300B',requiresMaxMode=True,powerCost=1000)
            moves.append(buffed)
        last=max(spawn)+1
        action(landing_name,blows[0],num+6,0,last,displayName='能量灌篮喷泉·落地',
            isFollowUp=True,actionBufferFrames=0,invulnerabilityWindows=[dict(firstFrame=0,lastFrame=total(num+6)-1,immunity='All')],
            attacks=[],projectiles=rows,throws=[])
        bind(name,3300,[(0,'10,32'),(first,'3,0'),(dive_start,'12,7'),(landing,'4,0')],
            [(0,3300),(descent_tick,1411),(landing,1415)])
        b['effects'][name]=deepcopy(b.get('effects',{}).get(house['moveId'],[]))
        effect(name,dive_start,1402,layer=10,bind_ticks=9)
        if maxed:
            for field in ('moves','moveTimelines','moveSounds','effects'):
                b[field][name+'Buffed']=deepcopy(b[field][name])
        bind(landing_name,num+6,[(0,c) for c in ('4,0','10,31','6,1','12,8')])
        effect(landing_name,0,6040,x=55,layer=-1)
        evidence[name]=dict(cmd=[x.line for x in src_routes],states=[launch.line,descent.line,cap.line,land.line],
                hitDefs=[r.line,drop.line],helper=[x.line for x in finisher],first=first,descent=descent_tick,
                dive=dive_start,landing=landing,projectileTick=spawn,air=[3300,1411,3305,num+6,3310,3311,3021])
    for key,num in [('rb2-dunk-hold',3305),('rb2-dunk-caught',3310),('rb2-dunk-ground',3311)]:
        b['clips'][key]=dict(action=num,clock='phase',loop=False);used_actions.add(num)
        if num!=3305: b0['clips'][key]=deepcopy(b['clips'][key])

    taunt='TerryTaunt160'
    root_taunt,taunt_ctl=state('Terry.cns',160)
    require(root_taunt.one('anim')=='160' and 'time>=33' in
        set(map(normalized,kinds(taunt_ctl,'ctrlset')[0].values('triggerall'))),'Taunt early control')
    fresh_command(taunt,['Taunt'],maxSequenceFrames=0,buttonToleranceFrames=0,priority=0,
        bufferLifetimeFrames=0,chargeHoldFrames=0,chargeReleaseToleranceFrames=0)
    action(taunt,taunt,160,0,0,displayName='挑衅',faceOpponentOnStart=True,actionBufferFrames=0,
        controlReturnsAt=33,attacks=[],throws=[],cancels=[])
    bind(taunt,160,[(time(160,3),'10,9')])
    for profile in (f0,p):
        profile['moves'].append(deepcopy(moves[-1]))
        profile['commands'].append(deepcopy(commands[-1]))
        if profile.get('ai',{}).get('moves'):
            profile['ai']['moves'][taunt]={'weight':fmt(0),'allowActive':False}
    b0['clips']['rb2-air160']=deepcopy(b['clips']['rb2-air160'])
    b0['moves'][taunt]=deepcopy(b['moves'][taunt])
    b0.setdefault('moveSounds',{})[taunt]=deepcopy(b['moveSounds'][taunt])
    evidence[taunt]=dict(cmd=[x.line for x in choose(160)],body=root_taunt.line,air=[160],unlock=33)

    # Clone existing source-compatible cancel origins and remove only unavailable paths from RB2.
    new_specials=['TerryFireKick1600','TerryFireKick1610','TerryDoubleKong1700',*[v['moveId'] for v in rise]]
    for m in moves:
        if 'cancels' in m:
            original=m['cancels']
            kept=[]
            for row in original:
                target=row['targetMoveId']
                replacement=replace_targets.get(target)
                if target in ('TerryPowerHighAngleGeyser3100','TerryPowerHighAngleGeyser3110'):
                    replacement='TerryDunkGeyser3300'
                elif target=='TerryMaxHighAngleGeyser3150':
                    replacement='TerryMaxDunkGeyser3350'
                    buffed=dict(row,targetMoveId='TerryMaxDunkGeyser3350Buffed')
                    if buffed not in kept: kept.append(buffed)
                if replacement: row=dict(row,targetMoveId=replacement)
                elif target in omit:continue
                if row not in kept:kept.append(row)
                if target==wave['moveId']:
                    kept += [dict(row,targetMoveId=t) for t in new_specials if m['moveId']!=t]
            m['cancels']=kept
        if 'reservedCancels' in m:
            m['reservedCancels']=[dict(row,commandId=replace_cmd.get(row['commandId'],row['commandId']))
                for row in (m['reservedCancels'] or []) if row['commandId'] not in obsolete_cmd or row['commandId'] in replace_cmd]
    orig_ai=candidate.get('ai',{}).get('moves',{})
    if orig_ai:
        candidate['ai']['moves']={replace_targets.get(k,k):v for k,v in orig_ai.items() if k not in omit}
        candidate['ai']['moves'][taunt]={'weight':fmt(0),'allowActive':False}

    assert_assets(mode2,used_actions,act)
    fp=root/'data/characters'/PROFILE
    files=[(fp/'mode1.fighter.json',as_json(candidate)),(mode2/'binding.json',as_json(b)),(dr/'binding.json',as_json(b0)),
           (mode2/'mode2.fighter.json',as_json(p)),(dr/'default.fighter.json',as_json(f0))]
    files += [(fp/'sounds'/(key.replace(',','-')+'.wav'),sample(src['Terry.snd'],*map(int,key.split(',')))) for key in sorted(cues)]
    return files, dict(sourceSha=ZIP_SHA, sourceFiles=source_hashes,authoring=evidence,
         mode1Absent=['EX step 110','EX stationary evade 720','EX meter charge 760'],
         availableIds=[m['moveId'] for m in moves],effectsAIR=sorted(used_actions))

def assert_assets(directory,needed,actions):
    m=read_json(directory/'manifest.json')
    require(m['sources']['zip_sha256']==ZIP_SHA,'wrong original atlas')
    ids={a['action'] for a in m['actions']}
    sprites={(s['group'],s['image']):s['region']['page'] for s in m['sprites']}
    for n in sorted(needed):
        require(n in ids,f'AIR{n} missing from atlas manifest')
        for f in actions[n]['frames']:
            k=(f['group'],f['image'])
            if k==(-1,-1):continue
            require(k in sprites and (directory/f'atlas-{sprites[k]:03}.png').is_file(),f'AIR{n} missing sprite {k}')

def as_json(obj):
    return (json.dumps(obj,ensure_ascii=False,indent=2)+'\n').encode('utf-8-sig')

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--write',action='store_true');p.add_argument('--report',type=Path,required=True)
    args=p.parse_args()
    files,report=build()
    if args.write:
        for path,contents in files:emit(path,contents)
    report['generated']={str(path.relative_to(ROOT)):sha(body) for path,body in files}
    args.report.parent.mkdir(parents=True,exist_ok=True)
    args.report.write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
