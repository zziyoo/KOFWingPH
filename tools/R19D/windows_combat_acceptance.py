"""Actual Vulkan source runs; separate generated roster, no install/export or FPS claims."""
import argparse,hashlib,json,os,re,subprocess,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.action_assets import verify_action_assets
from mugen_importer.combat import archive_inputs
from mugen_importer.air import parse_air

def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def rows(text,prefix):return [dict(re.findall(r'(\w+)=([^\s]*)',s)) for s in text.splitlines() if s.startswith('['+prefix+'] ')]

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',type=Path,required=True)
    p.add_argument('--archive',type=Path,required=True);p.add_argument('--output',type=Path,required=True)
    p.add_argument('--generated-root',type=Path,default=ROOT/'tests/fixtures/combat-import/generated')
    p.add_argument('--cases',nargs='+',default=['real','owned-a','owned-b']);a=p.parse_args()
    out=a.output.resolve();out.mkdir(parents=True,exist_ok=False)
    _,real_air,missing,provenance=archive_inputs(a.archive,'Terry-KOF98.def')
    if missing:raise ValueError(missing)
    results=[];asset_records={}
    for case in a.cases:
        if case not in ('real','owned-a','owned-b'):raise ValueError('unknown acceptance case')
        generated=a.generated_root.resolve()/case
        fighter=read(generated/'fighter.json');binding=read(generated/'binding.json');report=read(generated/'import-report.json')
        move,=fighter['moves'];visual=ROOT/'data/characters'/binding['visualId'];manifest=read(visual/'manifest.json')
        if case=='real':
            action=next(x for x in parse_air(real_air)[0] if x['action']==report['sourceAnimation'])
            asset_records[case]=verify_action_assets(generated,visual,ROOT,action,provenance,archive_path=a.archive)
        else:
            for name,fingerprint in report['ownedSourceFiles'].items():
                if sha(ROOT/name)!=fingerprint:raise ValueError('owned source changed')
            action,=parse_air((ROOT/'tests/fixtures/combat-import'/(case+'.air')).read_text())[0]
            sprite_index={(s['group'],s['image']):i for i,s in enumerate(manifest['sprites'])}
            projected={**action,'frames':[{**f,'sprite_index':sprite_index[(f['group'],f['image'])]} for f in action['frames']]}
            manifest['actions']=[x for x in manifest['actions'] if x['action']!=action['action']]+[projected]
            manifest['sources']['owned_air_sha256']=sha(ROOT/'tests/fixtures/combat-import'/(case+'.air'))
            asset_records[case]={'status':'passed','sourceFrames':len(action['frames']),'ownedSourceFiles':report['ownedSourceFiles'],
                'sharedAuthorizedManifestSha256':sha(visual/'manifest.json'),'sharedSpriteArchiveSha256':manifest['sources']['zip_sha256']}
        preview_id='r19d-'+case+'-'+hashlib.sha256(str(out).encode()).hexdigest()[:8]
        preview=ROOT/'data/imported-characters'/preview_id;preview.mkdir(parents=True,exist_ok=False)
        pages={manifest['sprites'][f['sprite_index']]['region']['page'] for item in manifest['actions'] for f in item['frames'] if isinstance(f.get('sprite_index'),int)}
        payloads={}
        for page in pages:
            texture=visual/f'atlas-{page:03}.png'
            if texture.read_bytes()[:8]!=b'\x89PNG\r\n\x1a\n' or not texture.with_suffix('.png.import').exists():raise ValueError('missing texture/native import')
            for path in (texture,texture.with_suffix('.png.import')):os.link(path,preview/path.name)
            payloads[texture.name]=sha(texture)
        (preview/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False),encoding='utf-8')
        (preview/'binding.json').write_text(json.dumps({**binding,'visualId':preview_id}),encoding='utf-8')
        asset_records[case].update(previewId=preview_id,textureSha256=payloads,manifestSha256=sha(preview/'manifest.json'))
        for seat in (0,1):
            for outcome in ('hit','guard','whiff'):
                name=f'{case}-p{seat+1}-{outcome}';folder=out/name;folder.mkdir();log=folder/'game.log'
                settings=folder/'roaming/Godot/app_userdata/NewKOF';settings.mkdir(parents=True)
                (settings/'settings.json').write_text('{"schemaVersion":1,"language":"zh_CN"}')
                env={**os.environ,'APPDATA':str(folder/'roaming'),'LOCALAPPDATA':str(folder/'local')}
                key=('K' if seat==0 else 'Period') if case=='owned-b' else ('J' if seat==0 else 'Comma')
                keys=['1:down:Key1','2:up:Key1','5:down:J','6:up:J','7:down:Comma','8:up:Comma','9:down:Enter','10:up:Enter',f'28:down:{key}',f'30:up:{key}']
                if outcome=='guard':
                    back='Right' if seat==0 else 'A';keys.extend([f'29:down:{back}',f'85:up:{back}'])
                cmd=[str(a.godot.resolve()),'--path',str(ROOT),'--rendering-method','forward_plus','--rendering-driver','vulkan',
                    '--audio-driver','Dummy','--disable-vsync','--fixed-fps','60','--resolution','960x540','--log-file',str(log),'--',
                    '--frozen-default-bindings','--capture-input-only','--visual-audit','--move-audit','--sprite-frame-audit','--audio-audit',
                    '--duel='+('120' if outcome=='whiff' else '30'),f'--p1-fighter-file={generated/"fighter.json"}',f'--p2-fighter-file={generated/"fighter.json"}',
                    f'--p1-visual={preview_id}',f'--p2-visual={preview_id}',f'--shot={folder/"end.png"}','--shotframes=118',*['--renderkey='+k for k in keys]]
                (folder/'args.json').write_text(json.dumps(cmd,indent=2),encoding='utf-8')
                info=subprocess.STARTUPINFO();info.dwFlags|=subprocess.STARTF_USESHOWWINDOW;info.wShowWindow=subprocess.SW_HIDE
                with (folder/'console.log').open('w',encoding='utf-8') as console:r=subprocess.run(cmd,cwd=ROOT,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=60,startupinfo=info)
                text=log.read_text(encoding='utf-8-sig');actors=[x for x in rows(text,'MoveAudit') if x.get('fighter')==str(seat)]
                targets=[x for x in rows(text,'MoveAudit') if x.get('fighter')==str(1-seat)]
                active=[x for x in actors if x.get('move')==move['moveId']]
                poses=[x for x in rows(text,'SpriteFrameAudit') if x.get('fighter')==str(seat) and x.get('move')==move['moveId']]
                flat=[i for i,f in enumerate(action['frames']) for _ in range(f['time'])]
                correct_poses=bool(poses) and all(int(x.get('tick','-1')) in range(len(flat)) and
                    (x.get('frame'),x.get('sprite'),x.get('duration'))==(str(flat[int(x['tick'])]),
                     f'{action["frames"][flat[int(x["tick"])]]["group"]},{action["frames"][flat[int(x["tick"])]]["image"]}',str(action['frames'][flat[int(x['tick'])]]['time'])) for x in poses)
                damage={'real':7,'owned-a':29,'owned-b':37}[case];chip={'real':0,'owned-a':3,'owned-b':2}[case]
                expected_health=1000-(damage if outcome=='hit' else chip if outcome=='guard' else 0)
                health=[int(x['health']) for x in targets];changes=sum(x!=y for x,y in zip(health,health[1:]))
                errors=[s for s in text.splitlines() if s.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in s]
                source=[x for x in rows(text,'SourceProgramAudit') if x.get('fighter')==str(seat)]
                audio=[x for x in rows(text,'AudioAudit') if x.get('seat')==str(seat) and x.get('move')==move['moveId']]
                wanted=[]
                if source:
                    fired=[int(x) for x in source[-1]['fired'].split(',')]
                    for cue in binding.get('moveSounds',{}).get(move['moveId'],[]):
                        tick=fired[cue['sourceController']]
                        if tick>=0:wanted.append((str(tick),'snd('+cue['original']+')',cue['sound']))
                actual=[(x.get('tick'),x.get('original'),x.get('sound')) for x in audio]
                ok=r.returncode==0 and not errors and 'Vulkan ' in text and 'Forward+' in text and bool(active) and correct_poses and \
                    sorted({int(x['elapsed']) for x in active})==list(range(len(flat))) and bool(health) and health[-1]==expected_health and \
                    changes==(1 if expected_health<1000 else 0) and actors[-1]['move']=='-' and targets[-1]['move']=='-' and actual==wanted
                if case=='real' and source:
                    values=json.loads(source[-1]['vars']);ok=ok and values['fvar(13)']==(4 if outcome=='hit' else 0) and values['fvar(10)']==(8 if outcome=='guard' else 0)
                results.append({'name':name,'ok':bool(ok),'exitCode':r.returncode,'errors':errors,'actualHealth':health[-1] if health else None,
                    'expectedHealth':expected_health,'healthChanges':changes,'logicTicks':[int(x['elapsed']) for x in active],'correctSourcePoses':correct_poses,
                    'audioActual':actual,'audioExpected':wanted,'sourceFinal':source[-1] if source else None,'endScreenshot':str(folder/'end.png')})
                print(name,'passed' if ok else 'FAILED',flush=True)
    (out/'assets.json').write_text(json.dumps(asset_records,ensure_ascii=False,indent=2),encoding='utf-8')
    (out/'summary.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
    (out/'assemblies.json').write_text(json.dumps({name:sha(ROOT/name) for name in ('.godot/mono/temp/bin/Debug/NewKOF.dll','core/BattleCore/bin/Debug/net8.0/NewKOF.BattleCore.dll')},indent=2))
    print(sum(r['ok'] for r in results),'/',len(results),'passed')
    return 0 if all(r['ok'] for r in results) else 1

if __name__=='__main__':raise SystemExit(main())
