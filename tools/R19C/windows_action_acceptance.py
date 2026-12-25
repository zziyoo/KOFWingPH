"""Run a real compiled non-attacking action on Vulkan without a package export."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.air import parse_air
from mugen_importer.action_assets import verify_action_assets


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot',type=Path,required=True);parser.add_argument('--archive',type=Path,required=True)
    parser.add_argument('--def-file',required=True);parser.add_argument('--output',type=Path,required=True)
    parser.add_argument('--generated',type=Path,default=ROOT/'tests/fixtures/real-action/generated')
    a=parser.parse_args();out=a.output.resolve();out.mkdir(parents=True,exist_ok=False)
    generated=a.generated.resolve()
    def read(path):return json.loads(path.read_text(encoding='utf-8-sig'))
    def sha(path):
        with path.open('rb') as stream:return hashlib.file_digest(stream,'sha256').hexdigest()
    binding=read(generated/'binding.json');source_report=read(generated/'import-report.json')
    fighter=read(generated/'fighter.json');move,=fighter['moves']
    _,air,missing,provenance=archive_inputs(a.archive.resolve(),a.def_file)
    if missing:raise ValueError('authorized source has missing dependencies')
    action=next(x for x in parse_air(air)[0] if x['action']==source_report['sourceAnimation'])
    visual=ROOT/'data/characters'/binding['visualId']
    assets=verify_action_assets(generated,visual,ROOT,action,provenance,archive_path=a.archive.resolve())
    (out/'asset-verification.json').write_text(json.dumps(assets,indent=2)+'\n',encoding='utf-8')
    preview_id='r19c-action-'+hashlib.sha256(str(out).encode()).hexdigest()[:8]
    preview=ROOT/'data/imported-characters'/preview_id;preview.mkdir(parents=True,exist_ok=False)
    for path in visual.iterdir():
        if path.is_file() and (path.name=='manifest.json' or path.suffix=='.png' or path.name.endswith('.png.import')):
            os.link(path,preview/path.name)
    native_binding={**binding,'visualId':preview_id}
    (preview/'binding.json').write_text(json.dumps(native_binding),encoding='utf-8')
    (out/'preview-provenance.json').write_text(json.dumps({'previewId':preview_id,
        'onlyBindingDifference':'visualId changed to a private isolated asset namespace',
        'originalBindingSha256':sha(generated/'binding.json'),'nativeBindingSha256':sha(preview/'binding.json'),
        'runtimeDllSha256':sha(ROOT/'.godot/mono/temp/bin/Debug/NewKOF.dll'),
        'coreDllSha256':sha(ROOT/'core/BattleCore/bin/Debug/net8.0/NewKOF.BattleCore.dll')},indent=2)+'\n',encoding='utf-8')
    def rows(text,prefix):
        return [dict(re.findall(r'(\w+)=([^\s]*)',line)) for line in text.splitlines() if line.startswith('['+prefix+'] ')]
    results=[]
    for seat in (0,1):
        for interrupt in (False,True):
            name=f'p{seat+1}-'+('control-return' if interrupt else 'full-animation')
            folder=out/name;folder.mkdir();log=folder/'game.log'
            profile=folder/'profile';settings=profile/'roaming/Godot/app_userdata/NewKOF';settings.mkdir(parents=True)
            (settings/'settings.json').write_text('{"schemaVersion":1,"language":"zh_CN"}',encoding='utf-8')
            env={**os.environ,'APPDATA':str(profile/'roaming'),'LOCALAPPDATA':str(profile/'local')}
            key='T' if seat==0 else 'Y';forward='D' if seat==0 else 'Left'
            keys=['1:down:Key1','5:down:J','7:down:Comma','9:down:Enter','11:up:J','11:up:Comma','11:up:Enter',
                  f'28:down:{key}',f'30:up:{key}']
            if interrupt:keys.extend([f'60:down:{forward}',f'86:up:{forward}'])
            command=[str(a.godot.resolve()),'--path',str(ROOT),'--rendering-method','forward_plus',
                '--rendering-driver','vulkan','--audio-driver','Dummy','--disable-vsync','--fixed-fps','60',
                '--resolution','960x540','--log-file',str(log),'--','--frozen-default-bindings',
                '--capture-input-only','--visual-audit','--move-audit','--sprite-frame-audit','--audio-audit',
                '--duel=120',f'--p1-fighter-file={generated/"fighter.json"}',f'--p2-fighter-file={generated/"fighter.json"}',
                f'--p1-visual={preview_id}',f'--p2-visual={preview_id}',f'--shot={folder/"end.png"}','--shotframes=118',
                f'--capture-dir={folder/"frames"}','--capture-start=40','--capture-end=42',
                *['--renderkey='+k for k in keys]]
            (folder/'args.json').write_text(json.dumps(command,indent=2)+'\n',encoding='utf-8')
            info=subprocess.STARTUPINFO();info.dwFlags|=subprocess.STARTF_USESHOWWINDOW;info.wShowWindow=subprocess.SW_HIDE
            with (folder/'console.log').open('w',encoding='utf-8') as console:
                proc=subprocess.run(command,cwd=ROOT,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=60,startupinfo=info)
            text=log.read_text(encoding='utf-8-sig') if log.exists() else ''
            actor=[r for r in rows(text,'MoveAudit') if r.get('fighter')==str(seat)]
            active=[r for r in actor if r.get('move')==move['moveId']]
            poses=[r for r in rows(text,'SpriteFrameAudit') if r.get('fighter')==str(seat) and r.get('move')==move['moveId']]
            renders=[r for r in rows(text,'SpriteRenderAudit') if r.get('fighter')==str(seat) and r.get('action')==str(action['action'])]
            sounds=[r for r in rows(text,'AudioAudit') if r.get('move')==move['moveId'] and r.get('seat')==str(seat)]
            expected=source_report['controlReturnsAt'] if interrupt else source_report['animationFrames']
            ticks=[int(r['elapsed']) for r in active]
            errors=[line for line in text.splitlines() if line.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in line or 'geometric fallback' in line]
            ok=proc.returncode==0 and 'Vulkan ' in text and 'Forward+' in text and not errors and ticks==list(range(expected))
            clip=next(iter(binding['moves'][move['moveId']].values()));layer=binding['clips'][clip].get('layer',0)
            flat=[i for i,frame in enumerate(action['frames']) for _ in range(frame['time'])]
            expected_poses=[(str(tick),str(flat[tick]),f'{action["frames"][flat[tick]]["group"]},{action["frames"][flat[tick]]["image"]}',str(action['frames'][flat[tick]]['time'])) for tick in range(expected)]
            actual_poses=[(r.get('tick'),r.get('frame'),r.get('sprite'),r.get('duration')) for r in poses]
            ok=ok and actual_poses==expected_poses and bool(renders) and all(r.get('layer','0')==str(layer) and r.get('sprite_selected')=='True' for r in renders)
            wanted_audio=[(str(s['tick']),'snd('+s['original']+')',str(s['channel']),s['path']) for s in assets['soundReferences'] if s['tick']<expected]
            actual_audio=[(s.get('tick'),s.get('original'),s.get('channel'),s.get('sound')) for s in sounds]
            ok=ok and actual_audio==wanted_audio
            ok=ok and bool(actor) and actor[-1].get('move') in ('','-') and all(r.get('health')=='1000' for r in actor)
            results.append({'name':name,'ok':bool(ok),'exitCode':proc.returncode,'logicTicks':ticks,
                'sourceExpectedTicks':expected,'spriteFrames':len(poses),'renderedSpriteSamples':len(renders),
                'audioCues':sounds,'errors':errors,'endScreenshot':str(folder/'end.png')})
            print(name,'passed' if ok else 'FAILED',flush=True)
    (out/'summary.json').write_text(json.dumps(results,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    return 0 if all(r['ok'] for r in results) else 1


if __name__=='__main__':raise SystemExit(main())
