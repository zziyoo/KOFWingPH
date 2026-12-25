"""Generate three independently sourced combat cases; never read existing authored moves."""
import argparse,hashlib,json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.action_profile import compile_action_profile,load_adapter_inputs
from mugen_importer.combat import archive_inputs
from mugen_importer.action_assets import source_sounds
from mugen_importer.source_ir import build_ir,selected_state
import re

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--archive',type=Path,required=True)
    p.add_argument('--output',type=Path,required=True);p.add_argument('--refresh-test-fixtures',action='store_true');a=p.parse_args()
    if a.output.exists():
        if not a.refresh_test_fixtures or a.output.resolve()!=ROOT/'tests/fixtures/combat-import/generated':p.error('output must be new')
    common=json.loads((ROOT/'tools/R19D/native-combat-policy.json').read_text())
    common.pop('note')
    profile=json.loads((ROOT/'tools/R19D/human-normal-attack.json').read_text())
    cases=[('real',200,'RealAttack','x'),('owned-a',73,'OwnedAttackA','jab'),('owned-b',819,'OwnedAttackB','strike'),
        ('owned-c',88,'OwnedAttackC','double'),('owned-d',77,'OwnedMovementD','run')]
    inputs={'baselineFighter':Path('data/characters/terry98-mvp-d-mode1/mode1.fighter.json'),
            'baselineBinding':Path('data/characters/terry98-mvp-d-mode2/binding.json')}
    def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
    a.output.mkdir(parents=True,exist_ok=a.refresh_test_fixtures)
    for name,state,fighter,entry in cases:
        folder=a.output/name
        if folder.exists():
            old=json.loads((folder/'import-report.json').read_text(encoding='utf-8'))
            if old.get('fighterId')!=fighter or old.get('entryState')!=state or old.get('releaseAccepted') is not False:
                raise ValueError('refuse to replace an unrelated generated test fixture')
        folder.mkdir(exist_ok=a.refresh_test_fixtures);current=json.loads(json.dumps(profile));current['nativeCombatPolicy']=common
        if name!='real':
            current.update(name=name,entryCommand=entry,entryContext={'command':entry,'ctrl':1,'statetype':'S','stateno':0},stableContext={},
                initialVariables={'var(0)':0,'var(1)':0},externalConstants={},domain='Owned source, isolated human/neutral entry; no globals or AI.')
        if name=='owned-d':
            # R19-E1 movement action: the loop budget is declared, never inferred from a fixed duration.
            current.update(maximumFrames=60,initialVariables={})
        if name=='real':sources,air,missing,provenance=archive_inputs(a.archive,'Terry-KOF98.def')
        else:
            source=Path('tests/fixtures/combat-import')/(name+'.cns');air_path=source.with_suffix('.air')
            sources={source.as_posix():source.read_text()};air=air_path.read_text();missing=[]
            provenance={'ownedSourceFiles':{source.as_posix():sha(source),air_path.as_posix():sha(air_path)}}
        if name=='real':
            native=source_sounds(a.archive,provenance['definition'])
            base=json.loads(inputs['baselineBinding'].read_text(encoding='utf-8-sig'))
            existing={s['original'] for sounds in base.get('moveSounds',{}).values() for s in sounds if 'original' in s}
            audio_root=Path('data/imported-characters')/('r19d-source-audio-'+provenance['zipSha256'][:12])
            for c in selected_state(build_ir(sources,air),state)['controllers']:
                if c['type']!='playsnd':continue
                value=dict(c['entries'])['value'];match=re.fullmatch(r'[sS]?(\d+)\s*,\s*(\d+)',value)
                if not match:continue
                identity=f'{match[1]},{match[2]}'
                if identity in existing:continue
                payload=native[identity];audio_root.mkdir(parents=True,exist_ok=True)
                path=audio_root/(identity.replace(',','-')+'.wav')
                if path.exists() and path.read_bytes()!=payload:raise ValueError('existing derived audio differs from source; do not overwrite')
                if not path.exists():path.write_bytes(payload)
                current.setdefault('additionalSoundResources',{})[identity]='res://'+path.as_posix()
        (folder/'profile.json').write_text(json.dumps(current,indent=2)+'\n')
        paths={**inputs,'profile':folder/'profile.json'}
        policy,current=load_adapter_inputs(*(paths[k] for k in ('baselineFighter','baselineBinding','profile')))
        f,b,r=compile_action_profile(sources,air,policy,current,state,fighter,'terry98-mvp-d-mode2')
        r.update(provenance,entryState=state,adapterInputs={k:str(v) for k,v in paths.items()},
            inputFingerprints={str(v):sha(v) for v in paths.values()},
            generatorInputs={n:sha(ROOT/n) for n in ('tools/R19D/native-combat-policy.json','tools/R19D/human-normal-attack.json')})
        if missing or r['gaps']:raise ValueError((name,missing,r['gaps']))
        for filename,value in [('fighter.json',f),('binding.json',b),('import-report.json',r)]:
            (folder/filename).write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
        print(name,len(f['moves']),'attacking action; pending runtime acceptance')

if __name__=='__main__':main()
