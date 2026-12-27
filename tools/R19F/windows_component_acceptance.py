"""Execute the unified original component in the Windows Vulkan duel renderer."""
import argparse,json,os,re,subprocess,uuid
from pathlib import Path
from component_acceptance import ROOT,generate
from windows_object_acceptance import OwnedLeaves,read,write,rows,sha


def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',required=True,type=Path);p.add_argument('--out',required=True,type=Path)
    a=p.parse_args()
    if os.name!='nt':p.error('this acceptance is Windows Vulkan only')
    out=a.out.resolve();vid='r19f6-component'+uuid.uuid4().hex[:10]
    generated=generate(out,vid)
    subprocess.run(['dotnet','run','--project',str(ROOT/'tools/R19F/ComponentReplay'),'--',str(generated)],cwd=ROOT,check=True)
    subprocess.run(['dotnet','build',str(ROOT/'NewKOF.csproj'),'-v','quiet'],cwd=ROOT,check=True)
    env={**os.environ,'APPDATA':str(out/'roaming'),'LOCALAPPDATA':str(out/'local')}
    mini=out/'texture-import';mini.mkdir();(mini/'project.godot').write_text('config_version=5\n[application]\nconfig/name="LanternPilotComponent"\n')
    relative=Path('data/imported-characters')/vid;assets=mini/relative;assets.mkdir(parents=True)
    for item in (generated/'visual').glob('*'):
        if item.suffix in ('.json','.png'):(assets/item.name).write_bytes(item.read_bytes())
    subprocess.run([str(a.godot),'--headless','--editor','--path',str(mini),'--import','--log-file',str(out/'texture-import.log')],env=env,stdout=subprocess.DEVNULL,check=True,timeout=60)
    imports=re.findall(r'^path(?:\.[a-z0-9_]+)?="res://([^"\n]+)"',(assets/'atlas-000.png.import').read_text(encoding='utf-8-sig'),re.M)
    assert imports and all(re.fullmatch(r'\.godot/imported/atlas-000\.png-[0-9a-f]{32}\.ctex',x) for x in imports)
    owned=OwnedLeaves(ROOT,vid);cases=[]
    try:
        owned.create_preview();owned.mkdir(owned.cache_dir)
        for item in assets.iterdir():
            if item.suffix in ('.json','.png','.import'):owned.copy(item,owned.preview/item.name,owned.preview)
        for path in imports:owned.copy(mini/path,ROOT/path,owned.cache_dir)
        for seat in (0,1):
            folder=out/f'p{seat+1}';folder.mkdir();log=folder/'game.log'
            keys=['1:down:Key1','2:up:Key1','5:down:J','6:up:J','7:down:Comma','8:up:Comma','9:down:Enter','10:up:Enter']
            for t,key in [(24,('J','Comma')[seat]),(52,('K','Period')[seat]),(82,('J','Comma')[seat])]:
                keys.extend([f'{t}:down:{key}',f'{t+1}:up:{key}'])
            cmd=[str(a.godot),'--rendering-method','forward_plus','--rendering-driver','vulkan','--path',str(ROOT),
                 '--audio-driver','Dummy','--disable-vsync','--fixed-fps','60','--resolution','960x540','--log-file',str(log),
                 '--','--frozen-default-bindings','--capture-input-only','--move-audit','--sprite-frame-audit','--sprite-load-audit',
                 '--source-object-audit','--duel=120',f'--shot={folder/"final.png"}','--shotframes=142',
                 f'--capture-dir={folder/"frames"}','--capture-start=28','--capture-end=82']
            for owner in (1,2):cmd.extend([f'--p{owner}-fighter-file={generated/"fighter.json"}',f'--p{owner}-object-plan={generated/"source-object-plan.json"}',f'--p{owner}-visual={vid}'])
            cmd.extend('--renderkey='+key for key in keys)
            write(folder/'args.json',cmd)
            with (folder/'console.log').open('w',encoding='utf-8') as stream:
                process=subprocess.run(cmd,cwd=ROOT,env=env,stdout=stream,stderr=subprocess.STDOUT,timeout=90)
            text=log.read_text(encoding='utf-8-sig');poses=rows(text,'SourceObjectRender');objects=rows(text,'SourceObjectAudit');loads=rows(text,'SpriteLoadAudit')
            moves=rows(text,'MoveAudit');frames=list((folder/'frames').glob('*.png'))
            errors=[line for line in text.splitlines() if line.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in line]
            checks={'process':process.returncode==0 and not errors,'vulkan':'Vulkan ' in text and 'Forward+' in text,
                'actualRootActions':{'LanternPilotState410','LanternPilotState411'}<={r['move'] for r in moves if r.get('fighter')==str(seat)},
                'allObjectStates':{701,702,703}<={int(r['programState']) for r in objects if r['owner']==str(seat)},
                'actualSourceFrames':bool(poses) and all(r['owner']==str(seat) and r['visible']=='True' and r['sprite'] in ('1800,2','1800,3') for r in poses),
                'bothAnimations':{2201,2202}<={int(r['action']) for r in poses},
                'loadedActualAtlas':any(r.get('path')==f'res://data/imported-characters/{vid}/atlas-000.png' for r in loads),
                'lifecycleEnd':any(int(r['count'])==0 and int(r['next'])>1 for r in rows(text,'SourceObjectSet')[-5:]),
                'capturedPixels':len(frames)==55 and all(f.stat().st_size>1000 for f in frames)}
            item={'seat':seat,'checks':checks,'passed':all(checks.values()),'errors':errors[:12],'renderedObjectFrames':len(poses),
                  'capturedFrames':len(frames),'loadedPages':sorted({r['page'] for r in loads if r.get('path')==f'res://data/imported-characters/{vid}/atlas-000.png'}),
                  'atlasSha256':sha(generated/'visual/atlas-000.png')}
            cases.append(item);write(out/'windows-execution.json',{'platform':'Windows-Vulkan','cases':cases});print(item,flush=True)
    finally:owned.cleanup()
    assert all(case['passed'] for case in cases),cases

if __name__=='__main__':main()
