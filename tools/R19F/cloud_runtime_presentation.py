"""Linux Godot: use the unchanged full generated configuration in a disposable project copy."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from runtime_acceptance import ROOT,generate
from windows_object_acceptance import rows,sha,write

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    p.add_argument("--object-filter",action="store_true")
    p.add_argument("--object-hitdef",action="store_true")
    p.add_argument("--root-edge",action="store_true")
    p.add_argument("--root-clock",action="store_true")
    p.add_argument("--root-cmd",action="store_true")
    a=p.parse_args()
    if not sys.platform.startswith('linux'):p.error('cloud Linux headless probe only')
    out=a.out.resolve()
    if out.is_relative_to(ROOT):p.error('use an evidence directory outside the source checkout')
    out.mkdir(parents=True,exist_ok=False)
    generated=generate(out/'original',phase_exit=True,full_combat=True,object_hitdef=a.object_hitdef,root_cmd=a.root_cmd,root_edge=a.root_edge,root_clock=a.root_clock,object_filter=a.object_filter)
    leaves=['fighter.json','source-object-plan.json','binding.json','visual/binding.json','visual/manifest.json','visual/atlas-000.png']
    before={leaf:sha(generated/leaf) for leaf in leaves}
    project=out/'project'
    shutil.copytree(ROOT,project,ignore=shutil.ignore_patterns('.git','.godot','build','bin','obj','TestResults','__pycache__'))
    assembly=ROOT/'.godot/mono/temp/bin/Debug'
    assert (assembly/'NewKOF.dll').is_file(),'build the exact Godot SDK project first'
    shutil.copytree(assembly,project/'.godot/mono/temp/bin/Debug')
    package=project/'data/characters/owned-runtime'
    shutil.copytree(generated/'visual',package)
    env={**os.environ,'GODOT_SILENCE_ROOT_WARNING':'1'}
    for key,leaf in [('XDG_DATA_HOME','xdg-data'),('XDG_CONFIG_HOME','xdg-config'),('XDG_CACHE_HOME','xdg-cache')]:
        folder=out/leaf;folder.mkdir();env[key]=str(folder)
    if env.get('DOTNET_ROOT'):env['PATH']=env['DOTNET_ROOT']+os.pathsep+env.get('PATH','')
    godot=str(a.godot.resolve(strict=True));version=subprocess.check_output([godot,'--version'],env=env,text=True).strip()
    assert version.startswith('4.7.2.stable.mono.'),version
    subprocess.run([godot,'--headless','--editor','--import','--path',str(project),'--log-file',str(out/'import.log')],env=env,check=True,stdout=subprocess.DEVNULL,timeout=120)
    assert sha(package/'binding.json')==before['visual/binding.json'],'presentation binding was altered'
    cases=[]
    menu=['1:down:Key1','2:up:Key1','5:down:J','6:up:J','7:down:Comma','8:up:Comma','9:down:Enter','10:up:Enter']
    def run(seat,kind,extra=()):
        folder=out/f'p{seat+1}-{kind}';folder.mkdir();log=folder/'game.log'
        punch=('J','Comma')[seat];kick=('U','Slash')[seat];heavy=('I','Semicolon')[seat];forward=('D','Left')[seat]
        key=list(menu)
        if kind in ('calibrate','hold','edge'):key.extend([f'24:down:{punch}',f'25:up:{punch}'])
        elif kind=='normal':key.extend([f'28:down:{punch}',f'29:up:{punch}'])
        elif kind.startswith('object'):key.extend([f'28:down:{heavy}',f'29:up:{heavy}'])
        elif kind=='dynamic':key.extend([f'30:down:{kick}',f'31:up:{kick}',f'30:down:{forward}',f'31:up:{forward}'])
        if kind=='object-focus':
            focus=('U','Slash')[seat];key.extend([f'29:down:{focus}',f'{30 if a.root_edge or a.root_clock else 32}:up:{focus}'])
        key.extend(extra)
        battle=kind.startswith('object') or kind in ('normal','dynamic')
        # --duel is a half-distance. This authored roster has a 60-unit minimum
        # separation; smaller requests silently fall back to the normal 120-unit spawn.
        distance=40 if kind.startswith('object') else 32
        cmd=[godot,'--headless','--rendering-method','gl_compatibility','--audio-driver','Dummy','--fixed-fps','60','--quit-after','150',
             '--path',str(project),'--log-file',str(log),'--','--frozen-default-bindings','--capture-input-only','--move-audit',
             '--sprite-frame-audit','--sprite-load-audit','--source-object-audit',f'--duel={distance}',
             f'--hp={1000 if battle else 4}',f'--shot={folder/"unused.png"}','--shotframes=9999']
        for owner in (1,2):cmd += [f'--p{owner}-fighter-file={generated/"fighter.json"}',f'--p{owner}-object-plan={generated/"source-object-plan.json"}',f'--p{owner}-visual=owned-runtime']
        cmd += ['--renderkey='+v for v in key]
        with (folder/'console.log').open('w') as console:subprocess.run(cmd,env=env,cwd=project,check=True,stdout=console,stderr=subprocess.STDOUT,timeout=60)
        text=log.read_text()
        errors=[s for s in text.splitlines() if s.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in s or 'geometric fallback' in s]
        assert not errors,errors
        assert rows(text,'SpriteLoadAudit') and rows(text,'SpriteRenderAudit'),'authored sprites were not actually loaded/applied'
        opening={int(row['fighter']):int(row['x']) for row in rows(text,'MoveAudit') if row['logic']=='0'}
        assert opening=={0:-distance*65536,1:distance*65536},(kind,'unexpected initial world positions',opening)
        return text
    for seat in (0,1):
        calibration=run(seat,'calibrate');roots=rows(calibration,'SourceWinnerRootRender');assert roots,'missing calibration root pose'
        # The existing scene's host input is eight ticks ahead of committed source input.
        # Calibrate the actual root entry instead of assuming a helper wait duration.
        first=int(roots[0]['logic']);edge_host=first+7
        for kind,want in [('hold','left'),('edge','right')]:
            punch=('J','Comma')[seat];kick=('U','Slash')[seat]
            extra=[f'26:down:{punch}',f'100:up:{punch}'] if kind=='hold' else [f'{edge_host}:down:{kick}',f'{edge_host+1}:up:{kick}']
            text=run(seat,kind,extra);root=rows(text,'SourceWinnerRootRender');effects=rows(text,'SourceExplodRender')
            sounds=rows(text,'SourceObjectSound');fade=rows(text,'SourceRoundExit');objects=rows(text,'SourceObjectAudit')
            assert root and all(r['seat']==str(seat) and r['branch']==want for r in root),(kind,first,root[:2])
            assert effects and {e['owner'] for e in effects}=={'0','1'} and all(e['action']=='3300' and e['visible']=='True' for e in effects)
            assert len(sounds)==2 and {s['owner'] for s in sounds}=={'0','1'}
            assert [float(f['alpha']) for f in fade if f['fade']!='-']==[.25,.5,.75,1.0]
            for owner in ('0','1'):
                carried=[o for o in objects if o['source']=='94' and o['owner']==owner]
                assert carried and len({o['id'] for o in carried})==1 and any(o['programState']=='761' for o in carried)
                assert all(e['creator']==carried[0]['id'] for e in effects if e['owner']==owner)
            sets=rows(text,'SourceObjectSet');assert sets[-1]['count']=='0'
            cases.append(dict(seat=seat,kind=kind,branch=want,rootFrames=len(root),effectFrames=len(effects),sounds=len(sounds),fadeFrames=4))
        for kind,loss in [('normal',11),('object',22 if a.object_hitdef else 18),('dynamic',16)]+([('object-focus',23)] if a.root_cmd or a.root_edge or a.root_clock else []):
            text=run(seat,kind);audit=rows(text,'MoveAudit');foe=[r for r in audit if r['fighter']==str(1-seat)]
            expected={'normal':'LanternPilotState410','object':'LanternPilotState181','object-focus':'LanternPilotState181','dynamic':'LanternPilotState188'}[kind]
            assert any(r['fighter']==str(seat) and r['move']==expected for r in audit),(seat,kind,'move was not entered',expected)
            assert foe and int(foe[0]['health'])-int(foe[-1]['health'])==loss,(seat,kind,foe[-3:])
            if kind.startswith('object'):assert any(r['owner']==str(seat) and r['action']=='1804' and r['visible']=='True' for r in rows(text,'SourceObjectRender'))
            if kind=='dynamic':assert any(r['owner']==str(seat) and r['source']=='88' and r['visible']=='True' for r in rows(text,'SourceExplodRender'))
            cases.append(dict(seat=seat,kind=kind,actualLoss=loss))
        if a.object_filter:
            # Same source action and opposing light punch; one tick changes whether the last
            # active hitbox is still overlapping when the object's fourth local tick expires.
            foe=('J','Comma')[1-seat]
            for name,at,damages in [('object-filter-denied',25,[]),('object-filter-expires',26,[11])]:
                text=run(seat,name,[f'{at}:down:{foe}',f'{at+1}:up:{foe}'])
                contacts=rows(text,'SourceObjectContact')
                incoming=[int(c['damage']) for c in contacts if c['incoming']=='True' and int(c['attacker'])==1-seat]
                outgoing=[int(c['damage']) for c in contacts if c['incoming']=='False' and int(c['attacker'])==seat]
                assert incoming==damages and outgoing==[22],(seat,name,contacts)
                assert any(r['fighter']==str(1-seat) and r['move']=='LanternPilotState410' for r in rows(text,'MoveAudit'))
                cases.append(dict(seat=seat,kind=name,incoming=incoming,outgoing=outgoing))
    assert before=={leaf:sha(generated/leaf) for leaf in leaves},'generated configuration was modified'
    write(out/'headless-runtime-receipt.json',dict(version=version,cases=cases,generatedSha256=before,assemblySha256=sha(assembly/'NewKOF.dll'),screenPixelsVerified=False,windowsVerified=False))
    print(f'{len(cases)}/{len(cases)} Linux Godot Mono headless original combat/phase presentations; unchanged generated configurations; no GPU/Windows claim.')

if __name__=='__main__':main()
