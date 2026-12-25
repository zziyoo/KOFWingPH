"""Import default-mode Terry 41236B/D from the pinned private source (dry-run default)."""
from __future__ import annotations
import argparse
from copy import deepcopy
from fractions import Fraction
import json
from pathlib import Path
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/R18B'))
from build_specials import (ZIP_SHA, collision_boxes, fraction, hurtboxes, launch_reaction, move_scope,
                            normalized, parse_air, read_json, read_terry_archive, require, sample, script_sections,
                            sha, source_action, unique)

def wing426_aliases(command):
    # Wing records ordered cardinal key-down edges, not mandatory diagonals.
    # Preserve the source motion; grant only these aliases a bounded 28f / 4f gap / 5f button window without making
    # ordinary 26, another direction, or an additional kick equivalent.
    from copy import deepcopy
    for suffix, directions in (
        ('426', ('Back', 'Down', 'Forward')),
        ('4126', ('Back', 'DownBack', 'Down', 'Forward')),
        ('4236', ('Back', 'Down', 'DownForward', 'Forward')),
    ):
        result = deepcopy(command)
        for key in ('reserveGroundInput', 'groundReservationTarget', 'reserveOnEdgeDirection',
                    'transitionGapFrames', 'transitionGapEntries', 'matchHeldMotion',
                    'matchInitialCardinalRelease', 'matchCompletedMotion'):
            result.pop(key, None)
        result.update(commandId=command['commandId'] + 'Wing' + suffix,
                      aliasOf=command['commandId'], directions=list(directions),
                      keyboardOverlapDirections=True, keyboardNeutralGapFrames=4, exactButtons=True,
                      maxSequenceFrames=max(28, command['maxSequenceFrames']),
                      buttonToleranceFrames=max(5, command.get('buttonToleranceFrames', 0)))
        if suffix == "426":
            result["keyboardWing426"] = True
        yield result


def keep_runtime_order(updated, original):
    """Re-running a generator must not reorder current commands or unrelated cancellations."""
    for field,key in [('moves','moveId'),('commands','commandId')]:
        new={row[key]:row for row in updated[field]}
        rows=[new.pop(row[key]) for row in original[field] if row[key] in new]
        updated[field]=rows+list(new.values())
    old={row['moveId']:row for row in original['moves']}
    for resulting in updated['moves']:
        if resulting['moveId'] not in old:
            continue
        for k in ('cancels','reservedCancels'):
            prior=old[resulting['moveId']].get(k) or []
            pending=list(resulting.get(k) or [])
            if not pending:
                continue
            kept=[]
            for row in prior:
                if row in pending:kept.append(pending.pop(pending.index(row)))
            resulting[k]=kept+pending

def mid(s): return f'TerryPowerCharge{s}'

def inspect(path):
    digest,members,base=read_terry_archive(path)
    require(digest==ZIP_SHA,'unreviewed archive')
    with zipfile.ZipFile(path) as archive:
        read=lambda name: archive.read(unique((n for n in archive.namelist() if Path(n).name.lower()==name.lower()),name))
        special,helper,config,snd=map(read,['Terry-S.cns','Helper.cns','Config.cns','Terry.snd'])
    sections=script_sections(special);cmd=script_sections(base['cmd']);_,routes=move_scope(cmd,-1)
    acts,_=parse_air(base['anim'].decode('latin-1'))
    selected={s:source_action(acts,s) for s in (1500,1510,5100,5101,5120,5035,5170)}
    require('var(0)=(2**9=4096)' in normalized(config.decode('latin-1')), 'compat pause bonus changed')
    report={}
    for state,button,latch in [(1500,'a',22),(1510,'b',23)]:
        stem,ctrl=move_scope(sections,state)
        action,dur=selected[state]
        first=sum(dur[:5]); finish=first+dur[5]
        command=unique((s for s in cmd if s.title=='command' and normalized(s.one('command',''))==f'~b,db,d,df,f,{button}'),'physical half circle')
        route=unique((r for r in routes if r.one('value','')==str(state) and 'var(59)!=1' in map(normalized,r.values('triggerall'))),'human')
        mode_and_command=set(map(normalized,route.values('triggerall')))
        require('var(10)=0' in mode_and_command and normalized(f'command={command.one("name")}||helper(99999),var({latch})>0') in mode_and_command,'mode/command route')
        for n in [1200,1210]:
            cancel=unique((r for r in routes if r.one('value','')==str(n) and {'var(10)=0','var(59)!=1'} <= set(map(normalized,r.values('triggerall')))),'cancel route')
            require(f'stateno={state}&&animelemtime(6)>0&&animelemtime(7)<0' in map(normalized,cancel.values('trigger4')+cancel.values('trigger5')),'strict cancel')
        require(stem.one('anim')==str(state) and normalized(stem.one('poweradd'))=='floor(4*fvar(8))','root')
        h=unique((s for s in ctrl if normalized(s.one('type'))=='hitdef'),'hitdef')
        fields={k:normalized(h.one(k)) for k in ['damage','hitflag','guardflag','ground.velocity','air.velocity','guard.velocity','yaccel','fall','getpower','givepower','pausetime','guard.pausetime','id','ground.hittime','air.hittime','ground.slidetime']}
        expected={'damage':'floor((ifelse(var(6),13,9)-var(21))*fvar(7)),floor(1*fvar(7))','hitflag':'ma','guardflag':'m','ground.velocity':'-2-ifelse(var(40),0.5,0),-12-ifelse(var(40),0.5,0)','air.velocity':'-2-ifelse(var(40),0.5,0),-12-ifelse(var(40),0.5,0)','guard.velocity':'-10.5-ifelse(var(40),0.5,0)','yaccel':'.55','fall':'1','getpower':'floor(3*fvar(8)),floor(3*fvar(8))','givepower':'floor(1*fvar(8)),floor(1*fvar(8))','pausetime':'11+(helper(40000),var(0)),13','guard.pausetime':'11+(helper(40000),var(0)),11','id':'60','ground.hittime':'17','air.hittime':'12','ground.slidetime':'17'}
        require(fields==expected and normalized(h.one('trigger1'))=='animelemtime(6)>=0&&animelemtime(7)<0','HitDef changed')
        velocity=unique((x for x in ctrl if normalized(x.one('type'))=='velset' and x.one('x')!='0'),'velocity')
        stop=unique((x for x in ctrl if normalized(x.one('type'))=='velset' and x.one('x')=='0'),'stop')
        mul=unique((x for x in ctrl if normalized(x.one('type'))=='velmul'),'friction')
        add=unique((x for x in ctrl if normalized(x.one('type'))=='posadd'),'step')
        require([normalized(x.one('trigger1')) for x in (velocity,stop,mul,add)]==['animelem=2','animelem=7','animelemtime(2)>0','animelem=2'],'motion schedule')
        f=Fraction(velocity.one('x')); retention=Fraction(mul.one('x'))
        steps=[]
        for tick in range(dur[0],finish):
            speed=f+(Fraction(add.one('x')) if tick==dur[0] else 0)
            # Quantize once in the target core's Q16.16. Keep JSON values in Int64 range.
            steps.append({'frame':tick,'x':fraction(Fraction(int(speed*65536),65536))}); f*=retention
        boxes=collision_boxes(action,1,normalize_edges=True)
        require([i for i,x in enumerate(boxes) if x]==[5], 'unexpected active element')
        sounds=[(sum(dur[:int(normalized(s.one('trigger1')).split('=')[-1])-1]),s.one('value').lower().removeprefix('s')) for s in ctrl if normalized(s.one('type'))=='playsnd']
        require([v for _,v in sounds]==['10,27','0,2'],'sound variation')
        report[state]={'stateLine':stem.line,'cmdLine':route.line,'inputLine':command.line,'hitLine':h.line,
                       'inputTime':int(command.one('time')),'entry':first,'end':finish,'steps':steps,'sounds':sounds,
                       'reaction':launch_reaction(base['stcommon'],selected,h),'durations':dur,'boxes':boxes[5]}
    return report,selected,snd,members

def build(fighter,binding,report,selected):
    f,b=deepcopy((fighter,binding)); ids={mid(s) for s in report}
    f['commands']=[c for c in f['commands'] if c['commandId'] not in ids and c.get('aliasOf') not in ids];f['moves']=[m for m in f['moves'] if m['moveId'] not in ids]
    wave=unique((m for m in f['moves'] if m['moveId']=='TerryPowerWave1000'),'existing default wave')
    ref=unique((c for c in f['commands'] if c['commandId']==wave['commandId']),'existing authored special input')
    for m in f['moves']:
        for key,target,source in (('cancels','targetMoveId',wave['moveId']),('reservedCancels','commandId',wave['commandId'])):
            if m.get(key) is None:continue
            old=[r for r in m[key] if r[target] not in ids]
            m[key]=old+[{**r,target:mid(s)} for r in old if r[target]==source for s in report]
    for s,r in report.items():
        id=mid(s);d=r['durations'];start=r['entry'];end=r['end'];react=deepcopy(r['reaction'])
        # Standard ground-tech rule, independently authored on prior default projectile launch.
        launch=next(a for m in f['moves'] if m['moveId']=='TerryBurnKnuckle1100' for a in m['attacks'])
        react['groundTech']=deepcopy(launch['launchReaction']['groundTech'])
        cmd={**deepcopy(ref),'commandId':id,'directions':['Back','DownBack','Down','DownForward','Forward'],
             'buttons':['LightKick' if s==1500 else 'HeavyKick'],'maxSequenceFrames':r['inputTime']}
        f['commands'].append(cmd)
        f['commands'].extend(wing426_aliases(cmd))
        hits=[]
        for x0,y0,x1,y1 in r['boxes']:
            a=deepcopy(launch)
            a.update(offsetForward=fraction(Fraction(x0+x1,2)),offsetUp=fraction(Fraction(-y1-y0,2)),
                     halfWidth=fraction(Fraction(x1-x0,2)),halfHeight=fraction(Fraction(y1-y0,2)),
                     firstActiveFrame=0,lastActiveFrame=end-start-1,dynamicDamage={'normalBase':9,'counterBase':13,'useContactDivisor':False,'useVariance':True},
                     launchReaction=react,launchVelocityX=fraction(2),launchVelocityY=fraction(12),launchGravity=fraction('.55'),
                     rejectsFallingTargets=True,rejectsLyingTargets=True,groundGuardOnly=True,maxModeImpactSpeedBonus=fraction('.5'),getPowerHit=46,getPowerGuard=46)
            hits.append(a)
        f['moves'].append({'moveId':id,'commandId':id,'displayName':('弱' if s==1500 else '强')+'能量冲撞',
                          'allowedFrom':'GroundIdle','actionBufferFrames':5,'startupFrames':start,'activeFrames':end-start,
                          'recoveryFrames':sum(d)-end,'powerGainOnStart':62,'faceOpponentOnStart':True,'guardThreatFrames':end,
                          'positionSteps':r['steps'],'hurtboxTimeline':hurtboxes(selected[s][0]),'attacks':hits,'throws':[],'projectiles':[],
                          'cancels':[{'targetMoveId':f'TerryRisingTackle{n}','windowFirstFrame':start+1,'windowLastFrame':end-1,
                                      'phases':'Active','allowWhiff':True,'requiresHitConfirm':False,'requiresBlockConfirm':False} for n in [1200,1210]]})
        clip=f'state{s}';b['clips'][clip]={'action':s,'clock':'move','loop':False}
        b['moves'][id]={ph:clip for ph in ['Startup','Active','Recovery']}
        b['moveSounds'][id]=[{'tick':t,'sound':'res://data/characters/terry98-mvp-d-default/sounds/r18c-'+v.replace(',','-')+'.wav','original':v} for t,v in r['sounds']]
    keep_runtime_order(f,fighter)
    return f,b

def migrate(root=ROOT,write=False):
    archive=root/'local-mugen/terry.zip';r,selected,snd,members=inspect(archive)
    directory=root/'data/characters/terry98-mvp-d-default';manifest=read_json(directory/'manifest.json')
    require(manifest['sources']['zip_sha256']==ZIP_SHA,'manifest archive')
    keys={(s['group'],s['image']):s['region']['page'] for s in manifest['sprites']}
    pages={keys[(frame['group'],frame['image'])] for state in r for frame in selected[state][0]['frames']}
    require(all((directory/f'atlas-{p:03}.png').is_file() for p in pages),'Missing source action atlas; generate the original atlas first')
    fp,bp=directory/'default.fighter.json',directory/'binding.json'
    f,b=build(read_json(fp),read_json(bp),r,selected)
    out=[(p,(json.dumps(obj,ensure_ascii=False,indent=2)+'\n').encode('utf-8-sig')) for p,obj in [(fp,f),(bp,b)]]
    for v in ['10,27','0,2']:
        out.append((directory/'sounds'/('r18c-'+v.replace(',','-')+'.wav'),sample(snd,*map(int,v.split(',')))))
    if write:
        for p,data in out:p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
    return {'zipSha256':ZIP_SHA,'mode':'default','states':r,'outputs':{str(p.relative_to(root)):sha(data) for p,data in out}}

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--write',action='store_true');parser.add_argument('--report',type=Path,required=True)
    opts=parser.parse_args();result=migrate(write=opts.write);opts.report.parent.mkdir(parents=True,exist_ok=True);opts.report.write_text(json.dumps(result,indent=2)+'\n')
    print('Verified two default-mode slots.'+(' Wrote profiles.' if opts.write else ' Dry-run.'))
