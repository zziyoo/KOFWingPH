"""Compile and verify MOW Power Charge source metadata from the user's pinned archive.

Never adds player commands. Event rows/pose boxes are staging data for a future
conditional-route importer, not a playable or runtime-verified move.
"""
import argparse
from fractions import Fraction
import hashlib
import json
from pathlib import Path
import sys
import zipfile

sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_charges import ROOT,ZIP_SHA,collision_boxes,move_scope,normalized,parse_air,read_terry_archive,require,script_sections,source_action,unique

CHAIN={1550:(1551,8,10,'a'),1560:(1561,8,10,'b'),1551:(1552,6,8,'a'),1561:(1552,6,8,'b')}
STATES=(1550,1551,1560,1561,1552)

def compile_archive(path):
    hashed,members,base=read_terry_archive(path)
    require(hashed==ZIP_SHA,'unreviewed ZIP')
    with zipfile.ZipFile(path) as arc:
        def grab(name):
            return arc.read(unique((p for p in arc.namelist() if Path(p).name.lower()==name.lower()),name))
        special=grab('Terry-S.cns')
    cs=script_sections(special); com=script_sections(base['stcommon']); cmd=script_sections(base['cmd'])
    _,routes=move_scope(cmd,-1);acts,_=parse_air(base['anim'].decode('latin1'))
    result={'zipSha256':hashed,'sources':{'command':members['cmd']['sha256'],'air':members['anim']['sha256'],'special':hashlib.sha256(special).hexdigest(),'common':members['stcommon']['sha256']},'states':{}}
    for state in STATES:
        definition,ctl=move_scope(cs,state); anim=int(definition.one('anim')); act,ds=source_action(acts,anim)
        def only(t):return unique((c for c in ctl if normalized(c.one('type'))==t),str(state)+' '+t)
        hit=unique((c for c in ctl if normalized(c.one('type'))=='hitdef' and c.one('attr','')!=''),'live HitDef')
        require(normalized(hit.one('attr'))=='s,sa' and normalized(hit.one('guardflag'))=='m' and normalized(hit.one('hitflag'))=='maf','HitDef')
        def at(e):return sum(ds[:e-1])
        state_data={'state':state,'sourceLine':definition.line,'action':anim,'elementTicks':ds,
                    'sounds':[],'hitDefLine':hit.line,'pushboxAttackElements':[i+1 for i,b in enumerate(collision_boxes(act,1,normalize_edges=True)) if b],
                    'positionStepsQ16':[],'foeForcedState':int(hit.one('p2stateno')) if hit.values('p2stateno') else None}
        if state in [1550,1560]:
            button=CHAIN[state][3]
            rt=unique((r for r in routes if r.one('value','')==str(state) and {'var(59)!=1','var(10)=2'}<=set(map(normalized,r.values('triggerall')))),'mode2 human')
            macro=unique((c for c in cmd if c.title=='command' and normalized(c.one('command',''))==f'~b,db,d,df,f,{button}'),'root command')
            require(any(macro.one('name') in s for s in rt.values('triggerall')),'root name')
            state_data.update(entry={'notation':'41236'+('B' if button=='a' else 'D'),'cmdTicks':int(macro.one('time')),'humanRouteLine':rt.line})
        if state in CHAIN:
            target,begin,stop,button=CHAIN[state]
            capture=unique((c for c in ctl if c.one('var(16)','')=='1'),'capture')
            dispatch=unique((c for c in ctl if normalized(c.one('type'))=='changestate' and c.one('value','')==str(target)),'branch')
            require(capture.values('triggerall') and list(map(normalized,capture.values('triggerall')))==[f'animelemtime(2)>=0&&animelemtime({stop})<0'],'capture order')
            require(capture.one('ignorehitpause')=='1' and 'var(59)!=1' in map(normalized,capture.values('trigger1')),'human freeze')
            macro=unique((c for c in cmd if c.title=='command' and normalized(c.one('command',''))==f'~f,f,{button}'),'follow command')
            require(macro.one('name') in ' '.join(capture.values('trigger1')),'wrong strength')
            require(normalized(dispatch.one('triggerall'))==f'animelemtime({begin})>0&&animelemtime({stop})<0' and normalized(dispatch.one('trigger1'))=='var(16)=1','dispatch order')
            ai=list(map(normalized,dispatch.values('trigger2')))
            rival='enemynear(var(58)),'
            stance=[rival+'statetype!=a',rival+'statetype!=l'] if state in (1550,1560) else [rival+'statetype=a']
            confirm='movecontact' if state==1561 else 'movehit'
            require(ai==['var(59)=1',*stance,rival+'movetype=h',confirm],'unexpected AI-only automatic branch')
            state_data.update(follow={'target':target,'command':'66'+('B' if button=='a' else 'D'),'cmdTicks':int(macro.one('time')),
                                      'capture':[at(2),at(stop)-1],'execute':[at(begin)+1,at(stop)-1],
                                      'acceptsFrozenInput':True,'requiresPlayerPress':True,'aiRequires':'contact' if 'movecontact' in ai else 'hit',
                                      'aiNeedsAirborne':state in (1551,1561),'captureLine':capture.line,'executeLine':dispatch.line})
        for snd in [c for c in ctl if normalized(c.one('type'))=='playsnd']:
            e=int(normalized(snd.one('trigger1')).removeprefix('animelem='));state_data['sounds'].append({'tick':at(e),'cue':snd.one('value').removeprefix('s')})
        setvel=[c for c in ctl if normalized(c.one('type'))=='velset']; start=unique((c for c in setvel if Fraction(c.one('x'))),'start');stop=unique((c for c in setvel if not Fraction(c.one('x'))),'stop')
        val=lambda c:int(normalized(c.one('trigger1')).removeprefix('animelem='))
        init,stopat=at(val(start)),at(val(stop)); mul=only('velmul'); keep=Fraction(mul.one('x'))
        gate=(lambda i:i>=at(8)) if state in (1550,1560) else (lambda i:i>=at(6)) if state in (1551,1561) else (lambda i:i<at(5) or i>=at(7))
        require(keep==Fraction(85,100),'unsupported damping')
        v=Fraction(0)
        for i in range(sum(ds)):
            if i==init:v=Fraction(start.one('x'))
            if gate(i):v*=keep
            if i==stopat:v=Fraction(0)
            state_data['positionStepsQ16'].append(int(v*65536))
        state_data['hurtboxElements']=len(collision_boxes(act,2,normalize_edges=True))
        result['states'][state]=state_data
    # Check the *actual target states*, not a guessed wall-bounce based on opponent state number.
    d0,c0=move_scope(com,5620);d1,c1=move_scope(com,5621);d2,c2=move_scope(com,5622)
    def read(controls,ty,clause=None):
        return unique((c for c in controls if normalized(c.one('type'))==ty and (not clause or clause(c))),ty)
    require(read(c0,'changestate').one('value')=='5621' and normalized(read(c0,'changestate').one('trigger1'))=='hitshakeover=1','shake')
    require(normalized(read(c1,'velset').one('x'))=='ifelse(gethitvar(xvel)<=0,-1,1)*facing*6.5' and Fraction(read(c1,'velset').one('y'))==Fraction('-4.5'),'flight')
    require(Fraction(read(c1,'veladd').one('y'))==Fraction('.5') and normalized(read(c1,'changestate').one('trigger1'))=='vely>0&&posy>=0','landing')
    require(read(c1,'changestate').one('value')=='5622' and normalized(d2.one('velset'))=='ifelse(velx<0,-1,1)*6.5,0','slide entry')
    require(Fraction(read(c2,'velmul').one('x'))==Fraction('.85') and read(c2,'velset').one('x')=='0' and normalized(read(c2,'velset').one('trigger1'))=='time=20','slide stop')
    require(normalized(read(c2,'selfstate').one('trigger1'))=='time=32' and normalized(read(c2,'selfstate').one('value'))=='ifelse(!alive,5150,5120)','wake')
    result['forcedTarget']={'states':[5620,5621,5622],'sourceLines':[x.line for x in (d0,d1,d2)],
          'shakeProtectAll':normalized(read(c0,'nothitby').one('value'))=='sca','flightProtectAll':normalized(read(c1,'nothitby').one('value'))=='sca',
          'slideProtectAll':any(normalized(c.one('type'))=='nothitby' for c in c2),
          'speedX':'6.5','speedUp':'4.5','gravity':'0.5','gravityOnFirstTick':True,'landX':'6.5','slideRetention':'0.85',
          'stopTick':20,'selfStateTick':32,'aliveExit':5120,'deadExit':5150,'wallRebound':False}
    return result

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True);a=p.parse_args();
    doc=compile_archive(ROOT/'local-mugen/terry.zip');a.out.parent.mkdir(parents=True,exist_ok=True);a.out.write_text(json.dumps(doc,indent=2)+'\n')
    print('5 source states + 3 forced defender states compiled. No playable command added.')
