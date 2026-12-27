"""Owned E2 source physics replays: Windows Vulkan, isolated inputs and preview art."""
import argparse
import hashlib
import os
from pathlib import Path
import subprocess
import sys

from windows_whole_acceptance import ROOT, read, write, digest, records, project_owned_actions
from windows_supplemental_acceptance import MENU, KEYS
from mugen_importer.air import parse_air
from mugen_importer.whole_registry import compile_registered_character

FIX = ROOT/'tests/fixtures/r19-e2'
HIT, STOP, SLIDE = ('FlightPilotState'+str(n) for n in (813,827,73))
SCALE=65536
CASES=('inherit','explicit-zero','hit','guard','whiff','interrupted','friction')


def prepare(out, visual):
    policy=read(ROOT/'tests/fixtures/generic-import/policy.json')
    policy['sourceStandFriction']={'retention':'0.5','stopBelow':'1'}
    source=(FIX/'pilot.cns').read_text(encoding='utf-8')
    air=(FIX/'pilot.air').read_text(encoding='utf-8')
    fighter,binding,report=compile_registered_character({'pilot.cns':source},air,policy,
        dict(schemaVersion=1,entryPostures=['S','A'],nativeTerminals={'57':'Landing','0':'Standing'},
             maximumLoopFrames=60),'FlightPilot','flight-pilot')
    if report['gaps'] or report['coverage']['dependencyClosed']!=[73,813,827] or fighter!=read(FIX/'fighter.json'):
        raise ValueError('Owned E2 source did not regenerate the committed isolated fighter: '+str(report['gaps']))
    write(out/'fighter.json',fighter)
    visual_binding=read(visual/'binding.json')
    manifest=read(visual/'manifest.json')
    actions,errors=parse_air(air)
    if errors:
        raise ValueError(errors)
    preview_actions,sprite_map=project_owned_actions(actions,manifest['sprites'])
    ids={a['action'] for a in actions}
    manifest['actions']=[a for a in manifest['actions'] if a['action'] not in ids]+preview_actions
    preview_id='r19e2-'+hashlib.sha256(str(out).encode()).hexdigest()[:12]
    preview=ROOT/'data/imported-characters'/preview_id
    preview.mkdir(parents=True,exist_ok=False)
    write(preview/'binding.json',{**visual_binding,**binding,'states':visual_binding['states'],
        'clips':{**visual_binding['clips'],**binding['clips']},'visualId':preview_id})
    write(preview/'manifest.json',manifest)
    pages={manifest['sprites'][f['sprite_index']]['region']['page']
           for a in manifest['actions'] for f in a['frames'] if isinstance(f.get('sprite_index'),int)}
    for n in pages:
        png=visual/f'atlas-{n:03}.png'
        for path in (png,png.with_suffix('.png.import')):
            os.link(path,preview/path.name)
    write(out/'provenance.json',{'preview':preview_id,'artworkOnly':True,'spriteMap':sprite_map,
        'cns':digest(FIX/'pilot.cns'),'air':digest(FIX/'pilot.air'),'fighter':digest(out/'fighter.json'),
        'manifest':digest(preview/'manifest.json'),
        'client':digest(ROOT/'.godot/mono/temp/bin/Debug/NewKOF.dll'),
        'core':digest(ROOT/'core/BattleCore/bin/Debug/net8.0/NewKOF.BattleCore.dll')})
    return preview_id


def inputs(name, seat):
    yield from MENU
    def tap(button,owner,frame,until=None):
        k=KEYS[button][owner]
        return (f'{frame}:down:{k}', f'{until or frame+2}:up:{k}')
    if name=='friction':
        yield from tap('LightKick',seat,28)
        return
    yield from tap('Up',seat,28,34)
    if name in ('inherit','explicit-zero'):
        yield from tap('InitialForward',seat,28,39)
    if name=='guard':
        yield from tap('NewForward',1-seat,32,83)  # its physical back toward the edge
    if name=='interrupted':
        yield from tap('Up',1-seat,28,34)
        yield from tap('LightPunch',1-seat,34)
    yield from tap('HeavyPunch' if name in ('explicit-zero','interrupted') else 'LightPunch',
                   seat,35 if name=='interrupted' else 34)


def evaluate(name, seat, text, code):
    rows=records(text,'MoveAudit')
    actor=[row for row in rows if row.get('fighter')==str(seat)]
    target=[row for row in rows if row.get('fighter')==str(1-seat)]
    mid=SLIDE if name=='friction' else STOP if name in ('explicit-zero','interrupted') else HIT
    active=[row for row in actor if row.get('move')==mid]
    poses=[row for row in records(text,'SpriteFrameAudit') if row.get('fighter')==str(seat) and row.get('move')==mid]
    bad=[s for s in text.splitlines() if s.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in s or 'geometric fallback' in s]
    checks={'vulkan':code==0 and 'Vulkan ' in text and 'Forward+' in text,'noErrors':not bad,
            'sourceMoveAndPose':bool(active and poses),
            'neutral':bool(actor) and actor[-1]['state']=='Standing' and actor[-1]['move']=='-'}
    def lost(seq):
        health=[1000]+[int(row['health']) for row in seq]
        return [a-b for a,b in zip(health,health[1:]) if a!=b]
    checks['opponentSettlement']=lost(target)==({'hit':[17],'guard':[2]}.get(name,[]))
    if name=='friction':
        checks['groundFriction']=(len(active)==4 and [
            abs(int(a['x'])-int(b['x'])) for a,b in zip(active,active[1:])]==[3*SCALE,3*SCALE//2,0])
    elif name=='interrupted':
        checks['airHitInterruptsSource']=lost(actor)==[17] and any(r['state']=='AirHitstun' and r['move']=='-' for r in actor)
    else:
        land=[r for r in actor if r['state']=='Landing']
        checks['nativeLanding']=len(land)==5 and all(r['y']=='0' and r['vy']=='0' and r['move']=='-' for r in land)
        if name in ('explicit-zero','inherit') and active:
            enter=active[0]
            idx=actor.index(enter)
            prev=actor[idx-1] if idx else {}
            checks['startedFromNativeJump']=prev.get('state')=='Airborne' and int(prev['vx'])!=0
            if name=='explicit-zero':
                second=next((x for x in active if x['elapsed']=='1'),{})
                checks['zeroAndAbsoluteHeight']=(enter['vx']=='0' and int(enter['vy'])==-SCALE//2
                    and second.get('y')==str(51*SCALE//2))
            else:
                checks['inheritedWorldVelocity']=enter['vx']==prev.get('vx') and (
                    int(enter['y'])==int(prev['y'])+int(prev['vy']))
        if name in ('hit','guard'):
            checks['contactStop']=any(r['stop']!='0' for r in active)
    return {'ok':all(checks.values()),'checks':checks,'opponentDamage':lost(target),
            'selfDamage':lost(actor),'sourcePoses':len(poses),'errors':bad}


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--godot',type=Path,required=True)
    p.add_argument('--visual',type=Path,required=True)
    p.add_argument('--output',type=Path,required=True)
    p.add_argument('--case',action='append',choices=CASES)
    a=p.parse_args()
    if sys.platform!='win32':
        p.error('requires authorized Windows Vulkan runtime')
    out=a.output.resolve()
    out.mkdir(parents=True,exist_ok=False)
    preview=prepare(out,a.visual.resolve())
    results=[]
    for name in a.case or CASES:
        for seat in (0,1):
            folder=out/f'{name}-p{seat+1}'
            folder.mkdir()
            log=folder/'game.log'
            settings=folder/'roaming/Godot/app_userdata/NewKOF'
            settings.mkdir(parents=True)
            write(settings/'settings.json',{'schemaVersion':1,'language':'zh_CN'})
            env={**os.environ,'APPDATA':str(folder/'roaming'),'LOCALAPPDATA':str(folder/'local')}
            d=30 if name in ('hit','guard','interrupted') else 120
            cmd=[str(a.godot.resolve()),'--path',str(ROOT),'--rendering-method','forward_plus','--rendering-driver','vulkan',
                 '--audio-driver','Dummy','--disable-vsync','--fixed-fps','60','--resolution','960x540','--log-file',str(log),'--',
                 '--frozen-default-bindings','--capture-input-only','--move-audit','--sprite-frame-audit',f'--duel={d}',
                 f'--p1-fighter-file={out/"fighter.json"}',f'--p2-fighter-file={out/"fighter.json"}',
                 f'--p1-visual={preview}',f'--p2-visual={preview}',f'--shot={folder/"end.png"}','--shotframes=118',
                 *['--renderkey='+event for event in inputs(name,seat)]]
            info=subprocess.STARTUPINFO();info.dwFlags|=subprocess.STARTF_USESHOWWINDOW;info.wShowWindow=subprocess.SW_HIDE
            write(folder/'args.json',cmd)
            with (folder/'console.log').open('w',encoding='utf-8') as console:
                proc=subprocess.run(cmd,cwd=ROOT,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=90,startupinfo=info)
            result=evaluate(name,seat,log.read_text(encoding='utf-8-sig') if log.is_file() else '',proc.returncode)
            results.append({'case':name,'seat':seat,**result})
            write(out/'summary.json',results)
            print(folder.name,'PASS' if result['ok'] else 'FAIL',flush=True)
    return 0 if all(r['ok'] for r in results) else 1


if __name__=='__main__':
    raise SystemExit(main())
