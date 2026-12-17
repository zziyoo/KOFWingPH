"""Materialize only the source-pinned mode 2 MOW Power Charge roots and three internal moves."""
import argparse
from copy import deepcopy
from fractions import Fraction
import json
from pathlib import Path
import zipfile

from build_charges import (ROOT, ZIP_SHA, collision_boxes, fraction, hurtboxes, keep_runtime_order, launch_reaction, move_scope,
                           normalized, parse_air, read_json, read_terry_archive, require, sample, script_sections,
                           sha, source_action, unique)
from mow_source import CHAIN, compile_archive

mode_path = Path('data/characters/terry98-mvp-d-mode2')
roots = (1550, 1560)
def mid(n): return f'TerryMowCharge{n}'

def read_source(path):
    audit = compile_archive(path)
    _, _, member = read_terry_archive(path)
    with zipfile.ZipFile(path) as archive:
        def grab(n):return archive.read(unique((p for p in archive.namelist() if Path(p).name.lower()==n.lower()),n))
        special,snd=grab('Terry-S.cns'),grab('Terry.snd')
    sections=script_sections(special)
    air,_=parse_air(member['anim'].decode('latin1'))
    selected={a:source_action(air,a) for a in [1550,1560,1551,1552,5100,5101,5120,5035,5170]}
    audit['defenderActions']={name:num for name,num in [('launch_slide_flight',5620),('launch_slide_contact',5621),('launch_slide_rest',5110)]}
    require(all(any(x.get('action',x.get('number'))==n for x in air) for n in audit['defenderActions'].values()),'missing defender AIR')
    for n,row in audit['states'].items():
        _, controllers=move_scope(sections,n)
        hit=unique((x for x in controllers if normalized(x.one('type'))=='hitdef' and x.one('attr','')),'source HitDef')
        first,last=(8,10) if n in roots else (6,8)
        clause=f'animelemtime({first})>=0&&animelemtime({last})<0'
        require(list(map(normalized,hit.values('trigger1')))==[clause,'var(28):=1'],'HitDef window')
        ds=row['elementTicks'];row['first']=sum(ds[:first-1]);row['end']=sum(ds[:last-1])
        literal={'getpower':'floor(3*fvar(8)),floor(3*fvar(8))','givepower':'floor(1*fvar(8)),floor(1*fvar(8))',
            'air.velocity':'-4.5-ifelse(var(40),0.5,0),-6.5-ifelse(var(40),0.5,0)',
            'guard.pausetime':'11+(helper(40000),var(0)),11','pausetime':'11+(helper(40000),var(0)),13',
            'yaccel':'.5','ground.slidetime':'17','ground.hittime':'17','air.hittime':'12'}
        require(all(normalized(hit.one(k))==v for k,v in literal.items()),'MOW HitDef changed')
        row['normal'],row['counter']=(10,16) if n==1552 else (8,12)
        require(normalized(hit.one('damage'))==f"floor((ifelse(var(6),{row['counter']},{row['normal']})-var(21))*fvar(7)),floor(1*fvar(7))",'MOW damage')
        row['launchOnAirOnly']=n in roots
        if n in roots:
            require(normalized(hit.one('ground.velocity'))=='-10.5-ifelse(var(40),0.5,0)' and hit.one('air.fall')=='1','root launch')
        else:
            require(normalized(hit.one('ground.velocity'))==literal['air.velocity'] and hit.one('fall')=='1','follow launch')
        require(hit.one('guard.velocity',hit.one('ground.velocity'))=='-10.5-ifelse(var(40),0.5,0)','guard speed')
        row['reaction']=launch_reaction(member['stcommon'],selected,hit,fall_field='air.fall' if n in roots else 'fall')
        row['boxes']=collision_boxes(selected[row['action']][0],1,normalize_edges=True)
    return audit,selected,snd

def build(fighter,binding,audit,selected):
    f,b=deepcopy((fighter,binding));states=audit['states'];ids={mid(n) for n in states}
    f['commands']=[c for c in f['commands'] if c['commandId'] not in ids];f['moves']=[m for m in f['moves'] if m['moveId'] not in ids]
    wave=unique((m for m in f['moves'] if m['moveId']=='TerryPowerWave1050'),'mode2 wave')
    ref=unique((c for c in f['commands'] if c['commandId']==wave['commandId']),'mode2 special input')
    template=unique((m for m in f['moves'] if m['moveId']=='TerryCrackShoot1300'),'existing air launch')
    policy=template['attacks'][0]['launchReaction']['groundTech']
    for m in f['moves']:
        for key,target,source in (('cancels','targetMoveId',wave['moveId']),('reservedCancels','commandId',wave['commandId'])):
            if m.get(key) is None:continue
            prior=[rule for rule in m[key] if rule[target] not in ids]
            m[key]=prior+[{**rule,target:mid(n)} for rule in prior if rule[target]==source for n in roots]
    for n in roots:
        f['commands'].append({**deepcopy(ref),'commandId':mid(n),
            'directions':['Back','DownBack','Down','DownForward','Forward'],
            'buttons':['LightKick' if n==1550 else 'HeavyKick'],'maxSequenceFrames':states[n]['entry']['cmdTicks']})
    for n,row in states.items():
        id=mid(n);d=row['elementTicks'];start=row['first'];end=row['end'];reaction=deepcopy(row['reaction'])
        if n==1552:
            v=audit['forcedTarget'];reaction['startInFall']=True
            reaction['slide']={'speed':fraction(Fraction(v['landX'])),'retention':fraction(Fraction(v['slideRetention'])),
                               'stopTick':v['stopTick'],'duration':v['selfStateTick'],'protectsFlight':True,'protectsSlide':v['slideProtectAll']}
        else:
            reaction['groundTech']=deepcopy(policy)
        attack=[];tick=0
        for duration,boxes in zip(d,row['boxes'],strict=True):
            for x0,y0,x1,y1 in boxes:
                require(start<=tick and tick+duration<=end,'AIR boxes must coincide with source HitDef')
                s={'offsetForward':fraction(Fraction(x0+x1,2)),'offsetUp':fraction(Fraction(-y0-y1,2)),
                   'halfWidth':fraction(Fraction(x1-x0,2)),'halfHeight':fraction(Fraction(y1-y0,2)),
                   'firstActiveFrame':tick-start,'lastActiveFrame':tick+duration-start-1,
                   'height':'Mid','damage':0,'hitstunFrames':19,'blockstunFrames':18,'groundHitReaction':'Heavy',
                   'dynamicDamage':{'normalBase':row['normal'],'counterBase':row['counter'],'useContactDivisor':False,'useVariance':True},
                   'dynamicGuardDamage':{'normalBase':1,'counterBase':1,'useContactDivisor':False,'useVariance':False},
                   'groundKnockback':fraction(Fraction('10.5') if n in roots else 0),
                   'groundKnockbackFriction':fraction(Fraction('1.575')),'blockKnockback':fraction(Fraction('10.5')),
                   'launchVelocityX':fraction(Fraction('6.5') if n==1552 else Fraction('4.5')),
                   'launchVelocityY':fraction(Fraction('4.5') if n==1552 else Fraction('6.5')),
                   'launchGravity':fraction(Fraction('.5')),'launchReaction':reaction,
                   'launchOnAirborneOnly':row['launchOnAirOnly'],'rejectsLyingTargets':True,'groundGuardOnly':True,
                   'forceKnockdown':n==1552,
                   'maxModeImpactSpeedBonus':fraction(Fraction('.5')),'knockdownFrames':17,'wakeupFrames':reaction['wakeupFrames'],
                   'hitstopFrames':13,'hitstopByOutcome':{'hit':{'attackerFrames':11,'defenderFrames':13},'block':{'attackerFrames':11,'defenderFrames':11}},
                   'getPowerHit':46,'getPowerGuard':46,'givePowerHit':15,'givePowerGuard':15}
                attack.append(s)
            tick+=duration
        names={1550:'弱MOW能量冲撞',1560:'强MOW能量冲撞',1551:'弱MOW能量冲撞·第二段',1561:'强MOW能量冲撞·第二段',1552:'MOW能量冲撞·第三段'}
        mv={'moveId':id,'commandId':mid(1560 if n in (1560,1561) else 1550),'displayName':names[n],
            'allowedFrom':'GroundIdle','faceOpponentOnStart':n in roots,'actionBufferFrames':5 if n in roots else 0,
            'startupFrames':start,'activeFrames':end-start,'recoveryFrames':sum(d)-end,'isFollowUp':n not in roots,
            'guardThreatFrames':end,'powerGainOnStart':46 if n in roots else 0,
            'positionSteps':[{'frame':t,'x':fraction(Fraction(v,65536))} for t,v in enumerate(row['positionStepsQ16']) if v],
            'hurtboxTimeline':hurtboxes(selected[row['action']][0]),'attacks':attack,'cancels':[],'throws':[],'projectiles':[]}
        if fw:=row.get('follow'):
            mv['inputFollowUp']={'target':mid(fw['target']),'button':'LightKick' if fw['command']=='66B' else 'HeavyKick',
                'motionTicks':fw['cmdTicks'],'captureFirst':fw['capture'][0],'executeFirst':fw['execute'][0],'last':fw['execute'][1],
                'ai':('AirborneContact' if fw['aiRequires']=='contact' else 'AirborneHit') if fw['aiNeedsAirborne'] else 'GroundedHit'}
            if fw['target']==1552:
                mv['inputFollowUp'].update(carryTicks=sum(states[1552]['elementTicks'][:4]),carryRetention=fraction(Fraction('.85')))
        f['moves'].append(mv)
        clip=f"state{row['action']}";b['clips'][clip]={'action':row['action'],'clock':'move','loop':False}
        b['moves'][id]={ph:clip for ph in ('Startup','Active','Recovery')}
        b['moveSounds'][id]=[{'tick':item['tick'],'original':item['cue'],
                              'sound':f"res://{mode_path.as_posix()}/sounds/r18c-mow-{item['cue'].replace(',','-')}.wav"} for item in row['sounds']]
    keep_runtime_order(f,fighter)
    return f,b

def migrate(root=ROOT,write=False):
    audit,selected,snd=read_source(root/'local-mugen/terry.zip')
    d=root/mode_path; fp=d/'mode2.fighter.json'; bp=d/'binding.json'
    manifest=read_json(d/'manifest.json');require(manifest['sources']['zip_sha256']==ZIP_SHA,'unauthorized source atlas')
    indexes={(sprite['group'],sprite['image']):sprite['region']['page'] for sprite in manifest['sprites']}
    for n in audit['states'].values():
        for spec in selected[n['action']][0]['frames']:
            page=indexes[spec['group'],spec['image']]
            require((d/f'atlas-{page:03d}.png').is_file(),'missing selected original atlas')
    f,b=build(read_json(fp),read_json(bp),audit,selected)
    for name,num in audit['defenderActions'].items():
        b['clips'][name]={'action':num,'clock':'phase','loop':False}
    default_binding = root/'data/characters/terry98-mvp-d-default/binding.json'
    binding_other=read_json(default_binding)
    require(read_json(default_binding.with_name('manifest.json'))['sources']['zip_sha256']==ZIP_SHA,'default defender atlas')
    for name,num in audit['defenderActions'].items():
        binding_other['clips'][name]={'action':num,'clock':'phase','loop':False}
    out=[(p,(json.dumps(o,ensure_ascii=False,indent=2)+'\n').encode('utf-8-sig')) for p,o in [(fp,f),(bp,b),(default_binding,binding_other)]]
    cues={item['cue'] for state in audit['states'].values() for item in state['sounds']}
    for cue in sorted(cues):out.append((d/'sounds'/('r18c-mow-'+cue.replace(',','-')+'.wav'),sample(snd,*map(int,cue.split(',')))))
    if write:
        for p,data in out:p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
    audit['outputs']={str(p.relative_to(root)):sha(data) for p,data in out}
    return audit

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--report',type=Path,required=True);p.add_argument('--write',action='store_true')
    args=p.parse_args();out=migrate(write=args.write);args.report.parent.mkdir(parents=True,exist_ok=True)
    args.report.write_text(json.dumps(out,indent=2)+'\n')
