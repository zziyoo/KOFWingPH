"""Owned E3 source routes replays: Windows Vulkan, isolated inputs and preview art."""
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

FIX=ROOT/'tests/fixtures/r19-e3'
CASES=('near','far','directional','hit','guard','outside','late','route-only','loop')


def prepare(out, visual):
    policy=read(ROOT/'tests/fixtures/generic-import/policy.json')
    policy['fighter'].update(read(FIX/'native-policy.json'))
    source=(FIX/'routes.cns').read_text(encoding='utf-8')
    air=(FIX/'routes.air').read_text(encoding='utf-8')
    fighter,binding,report=compile_registered_character({'routes.cns':source},air,policy,
        read(FIX/'domain.json'),
        'RoutePilot','route-pilot')
    if report['gaps'] or report['coverage']['dependencyClosed']!=[108,219,317,401,702,770] or fighter!=read(FIX/'fighter.json'):
        raise ValueError('Owned E3 source did not regenerate the committed fighter: '+str(report['gaps']))
    write(out/'fighter.json',fighter)
    visual_binding=read(visual/'binding.json')
    manifest=read(visual/'manifest.json')
    actions,errors=parse_air(air)
    if errors:
        raise ValueError(errors)
    preview_actions,sprite_map=project_owned_actions(actions,manifest['sprites'])
    ids={a['action'] for a in actions}
    manifest['actions']=[a for a in manifest['actions'] if a['action'] not in ids]+preview_actions
    preview_id='r19e3-'+hashlib.sha256(str(out).encode()).hexdigest()[:12]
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
        'cns':digest(FIX/'routes.cns'),'air':digest(FIX/'routes.air'),'fighter':digest(out/'fighter.json'),
        'manifest':digest(preview/'manifest.json'),
        'client':digest(ROOT/'.godot/mono/temp/bin/Debug/NewKOF.dll'),
        'core':digest(ROOT/'core/BattleCore/bin/Debug/net8.0/NewKOF.BattleCore.dll')})
    return preview_id


def inputs(name,seat):
    yield from MENU
    def tap(button,owner,frame,end=None):
        k=KEYS[button][owner]
        return (f'{frame}:down:{k}',f'{end or frame+2}:up:{k}')
    if name=='loop':
        yield from tap('LightKick',seat,28)
        return
    if name=='route-only':
        yield from tap('HeavyPunch',seat,28)
        return
    if name=='directional':
        yield from tap('InitialForward',seat,28,30)
    if name=='guard':
        yield from tap('NewForward',1-seat,29,85)
    yield from tap('LightPunch',seat,28)
    if name in ('hit','guard','outside','late'):
        yield from tap('HeavyPunch',seat,37 if name=='late' else 33)


def evaluate(name,seat,text,code):
    rows=records(text,'MoveAudit')
    actor=[x for x in rows if x.get('fighter')==str(seat)]
    target=[x for x in rows if x.get('fighter')==str(1-seat)]
    errors=[s for s in text.splitlines() if s.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in s]
    expected={'near':[219],'far':[108],'directional':[702],'hit':[219,317,401],
              'guard':[219,317,401],'outside':[108],'late':[219],'route-only':[],'loop':[770]}[name]
    mids=['RoutePilotState'+str(n) for n in expected]
    actual=list(dict.fromkeys(r['move'] for r in actor if r['move']!='-'))
    health=[1000]+[int(x['health']) for x in target]
    lost=[a-b for a,b in zip(health,health[1:]) if a!=b]
    damage={'near':[17],'far':[9],'directional':[31],'hit':[17,19,23],'guard':[2,2,2],
            'outside':[],'late':[17],'route-only':[],'loop':[]}[name]
    poses=[x for x in records(text,'SpriteFrameAudit') if x.get('fighter')==str(seat)]
    checks={'vulkan':code==0 and 'Vulkan ' in text and 'Forward+' in text,'noErrors':not errors,
        'exactRoute':actual==mids,'exactDamage':lost==damage,
        'realVisuals':all(any(x.get('move')==m for x in poses) for m in mids),
        'retired':bool(actor) and actor[-1]['move']=='-' and actor[-1]['state']=='Standing'}
    if name=='loop':
        run=[r for r in actor if r['move']==mids[0]]
        expected_elapsed=list(range(8))
        sign=1 if seat==0 else -1
        checks['sourcedVelocity']=bool(run) and all(
            int(after['x'])-int(before['x'])==sign*163840 for before,after in zip(run,run[1:]))
        exit_frame=int(run[-1]['logic'])+1 if run else -1
        retired_at=next((r for r in actor if int(r['logic'])==exit_frame),None)
        checks['sourceReleaseAtEight']=[int(r['elapsed']) for r in run]==expected_elapsed and (
            retired_at is not None and retired_at['state']=='Standing' and retired_at['move']=='-' and
            int(retired_at['x'])-int(run[-1]['x'])==sign*163840)
        checks['authoredTerminalActuallyFired']=any(
            r.get('fighter')==str(seat) and r.get('logic')==str(exit_frame) and r.get('move')=='-' and r.get('fired')=='8'
            for r in records(text,'SourceProgramAudit'))
    if name in ('hit','guard'):
        checks['nativeFreezeAndTimings']=any(r['stop']!='0' for r in actor) and all(
            any(r['move']==m and r['elapsed']=='0' for r in actor) for m in mids) and any(
            r['move']==mids[-1] and r['elapsed']=='7' for r in actor)
    return dict(ok=all(checks.values()),checks=checks,route=actual,healthChanges=lost,errors=errors)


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
            d={'far':'26','near':'25.5','outside':'75'}.get(name,'24')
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
