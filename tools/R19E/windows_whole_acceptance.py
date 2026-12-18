"""Windows Forward+/Vulkan behavior matrix for the repository-owned, four-action fighter.

Links ONLY the existing, authorized test texture pages into a fresh preview namespace.
It never exports or installs a package and never alters existing settings or the roster.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.air import parse_air
from mugen_importer.combat import compile_character

FIX=ROOT/'tests/fixtures/whole-import'
STATES=(73,88,77,164)
KEYS={73:('J','Comma'),88:('K','Period'),77:('U','Slash'),164:('I','Semicolon')}
EXPECTED={73:([29],[3]),88:([11,13],[1,1])}
# Art only: the owned AIR is not a Terry source extract. This is the one approved
# alias for display on the existing atlas; no other missing content is guessed.
PREVIEW_SPRITE_ALIASES={(200,2):(200,1)}

def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def write(p,obj):p.write_text(json.dumps(obj,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def records(text,kind):
    return [dict(re.findall(r'(\w+)=([^\s]*)',s)) for s in text.splitlines() if s.startswith('['+kind+'] ')]

def project_owned_actions(actions,sprites):
    """Return owned AIR actions with sprite_index bound to authorized preview art."""
    indices={(s['group'],s['image']):i for i,s in enumerate(sprites)}
    required=sorted({(f['group'],f['image']) for a in actions for f in a['frames']})
    mapping={}
    for authored in required:
        artwork=authored if authored in indices else PREVIEW_SPRITE_ALIASES.get(authored)
        if artwork not in indices:
            raise ValueError(f'no approved preview artwork for authored sprite {authored}; alias: {artwork}')
        index=indices[artwork]
        region=sprites[index].get('region')
        if not isinstance(region,dict) or not isinstance(region.get('page'),int) or region['page']<0 or any(
            not isinstance(region.get(k),int) or region[k]<=0 for k in ('w','h')):
            raise ValueError(f'preview artwork sprite {artwork} has no usable atlas region')
        mapping[authored]={'authored':list(authored),'previewArtwork':list(artwork),'spriteIndex':index,'reused':authored!=artwork}
    # The renderer uses sprite_index for pixels. Keep every logical AIR identity and
    # field (order, loop point, time, offsets, flips and collision) from owned source.
    actions_out=[{**a,'frames':[{**f,'sprite_index':mapping[f['group'],f['image']]['spriteIndex']}
                                for f in a['frames']]} for a in actions]
    return actions_out,list(mapping.values())

def prepare(out,visual):
    # Regenerate from SOURCE before running; old golden/hand-authored substitutes fail closed.
    source=(FIX/'owned.cns').read_text(encoding='utf-8');air=(FIX/'owned.air').read_text(encoding='utf-8')
    f,b,r=compile_character({'owned.cns':source},air,read(ROOT/'tests/fixtures/generic-import/policy.json'),
                             'OwnedMulti','owned-multi',source_domain=read(FIX/'domain.json'))
    if r['gaps'] or sorted(STATES)!=r['coverage']['dependencyClosed']:
        raise ValueError('registered fixture did not close all four states: '+str(r['gaps']))
    if f!=read(FIX/'generated/fighter.json') or b!=read(FIX/'generated/binding.json'):
        raise ValueError('generated fixture differs from golden; regenerate and audit the differences first')
    write(out/'fighter.json',f)
    profile=read(visual/'binding.json')
    manifest=read(visual/'manifest.json')
    actions,errors=parse_air(air)
    if errors:raise ValueError(errors)
    owned_preview,sprite_map=project_owned_actions(actions,manifest['sprites'])
    replace={a['action'] for a in actions}
    manifest['actions']=[a for a in manifest['actions'] if a['action'] not in replace]+owned_preview
    preview_id='r19e5-'+hashlib.sha256(str(out).encode()).hexdigest()[:12]
    preview=ROOT/'data/imported-characters'/preview_id;preview.mkdir(parents=True,exist_ok=False)
    # Only background/neutral visual clips are inherited. The four move clips, combat rules,
    # inputs, hits, and source expression clocks all come from the generated owned fixture.
    new_binding={**profile,**b,'states':profile['states'],'clips':{**profile['clips'],**b['clips']},'visualId':preview_id}
    write(preview/'binding.json',new_binding);write(preview/'manifest.json',manifest)
    pages={manifest['sprites'][frame['sprite_index']]['region']['page'] for a in manifest['actions'] for frame in a['frames'] if isinstance(frame.get('sprite_index'),int)}
    for page in pages:
        texture=visual/f'atlas-{page:03}.png'
        for p in [texture,texture.with_suffix('.png.import')]:os.link(p,preview/p.name)
    write(out/'provenance.json',{'fighterSha256':digest(out/'fighter.json'),'ownedSourceSha256':digest(FIX/'owned.cns'),
        'ownedAirSha256':digest(FIX/'owned.air'),'originalManifest':digest(visual/'manifest.json'),
        'previewManifest':digest(preview/'manifest.json'),'previewId':preview_id,
        'previewArtworkOnly':True,'authoredToPreviewSprites':sprite_map,'assemblies':{
        str(p.relative_to(ROOT)):digest(p) for p in [ROOT/'.godot/mono/temp/bin/Debug/NewKOF.dll',
                                                    ROOT/'core/BattleCore/bin/Debug/net8.0/NewKOF.BattleCore.dll']}})
    return preview_id

def evaluate(text,code,n,seat,outcome):
    actors=[row for row in records(text,'MoveAudit') if row.get('fighter')==str(seat)]
    targets=[row for row in records(text,'MoveAudit') if row.get('fighter')==str(1-seat)]
    mid=f'OwnedMultiState{n}';active=[row for row in actors if row.get('move')==mid]
    poses=[row for row in records(text,'SpriteFrameAudit') if row.get('fighter')==str(seat) and row.get('move')==mid]
    errors=[s for s in text.splitlines() if s.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in s or 'geometric fallback' in s]
    health=[1000]+[int(row['health']) for row in targets]
    lost=[x-y for x,y in zip(health,health[1:]) if x!=y]
    expected=(EXPECTED[n][0 if outcome=='hit' else 1] if n in EXPECTED and outcome!='whiff' else [])
    ticks=[int(row['elapsed']) for row in active];clock=sorted(set(ticks))
    motion=True
    if n==77 and active:
        travel=(int(active[-1]['x'])-int(active[0]['x']))*(1 if seat==0 else -1)
        # action remains active while held; source release succeeds before its budget
        motion=travel>0 and (12<=len(clock)<=19 if outcome=='early-release' else 28<=len(clock)<=36)
    want_finite={73:9,88:12,164:12}.get(n)
    correct_clock=bool(clock) and clock==list(range(clock[-1]+1)) and (not want_finite or len(clock)==want_finite)
    contact_stops=any(int(row['stop'])>0 for row in active)
    checks={'vulkan':code==0 and 'Vulkan ' in text and 'Forward+' in text,'noErrors':not errors,
        'selectedGeneratedMove':bool(active) and bool(poses),'sourceClock':correct_clock,'displacementAndRelease':motion,
        'exactContactSequence':lost==expected,'contactStops':not expected or contact_stops,
        'returnedToNeutral':bool(actors) and actors[-1]['move']=='-' and actors[-1]['state']=='Standing',
        'defenderReturned':bool(targets) and targets[-1]['move']=='-'}
    return {'ok':all(checks.values()),'checks':checks,'healthChanges':lost,'expectedHealthChanges':expected,
            'ticks':ticks,'errors':errors,'sourcePoses':len(poses)}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',type=Path,required=True)
    p.add_argument('--output',type=Path,required=True)
    p.add_argument('--visual',type=Path,default=ROOT/'data/characters/terry98-mvp-d-mode2')
    a=p.parse_args()
    if sys.platform!='win32':p.error('requires an authorized Windows Vulkan environment')
    out=a.output.resolve();out.mkdir(parents=True,exist_ok=False)
    preview=prepare(out,a.visual)
    results=[]
    for n in STATES:
        for seat in (0,1):
            for outcome in (('hit','guard','whiff') if n in EXPECTED else ('early-release','late-release') if n==77 else ('full',)):
                name=f'{n}-p{seat+1}-{outcome}';folder=out/name;folder.mkdir();log=folder/'game.log'
                settings=folder/'roaming/Godot/app_userdata/NewKOF';settings.mkdir(parents=True)
                write(settings/'settings.json',{'schemaVersion':1,'language':'zh_CN'})
                env={**os.environ,'APPDATA':str(folder/'roaming'),'LOCALAPPDATA':str(folder/'local')}
                key=KEYS[n][seat]
                keys=['1:down:Key1','2:up:Key1','5:down:J','6:up:J','7:down:Comma','8:up:Comma','9:down:Enter','10:up:Enter',
                      f'28:down:{key}',f'30:up:{key}']
                if n==77:
                    d=('D','Left')[seat];release=43 if outcome=='early-release' else 59
                    keys.extend([f'28:down:{d}',f'{release}:up:{d}'])
                if outcome=='guard':
                    back=('Right','A')[seat];keys.extend([f'29:down:{back}',f'85:up:{back}'])
                dist=120 if outcome in ('whiff','early-release','late-release') else 30
                cmd=[str(a.godot.resolve()),'--path',str(ROOT),'--rendering-method','forward_plus','--rendering-driver','vulkan',
                     '--audio-driver','Dummy','--disable-vsync','--fixed-fps','60','--resolution','960x540','--log-file',str(log),'--',
                     '--frozen-default-bindings','--capture-input-only','--move-audit','--sprite-frame-audit',f'--duel={dist}',
                     f'--p1-fighter-file={out/"fighter.json"}',f'--p2-fighter-file={out/"fighter.json"}',
                     f'--p1-visual={preview}',f'--p2-visual={preview}',f'--shot={folder/"end.png"}','--shotframes=118',
                     *['--renderkey='+event for event in keys]]
                info=subprocess.STARTUPINFO();info.dwFlags|=subprocess.STARTF_USESHOWWINDOW;info.wShowWindow=subprocess.SW_HIDE
                write(folder/'args.json',cmd)
                with (folder/'console.log').open('w',encoding='utf-8') as console:
                    proc=subprocess.run(cmd,cwd=ROOT,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=90,startupinfo=info)
                result=evaluate(log.read_text(encoding='utf-8-sig') if log.is_file() else '',proc.returncode,n,seat,outcome)
                results.append({'name':name,'state':n,'seat':seat,'outcome':outcome,**result})
                write(out/'summary.json',results);print(name,'pass' if result['ok'] else 'FAIL',flush=True)
    return 0 if len(results)==18 and all(r['ok'] for r in results) else 1

if __name__=='__main__':raise SystemExit(main())
