"""Verify the recovered RB2+426 source against public defaults and installed data."""
import argparse
import hashlib
import json
import mmap
from pathlib import Path
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools'))
from check_windows_super_sparks import read_directory


def load(path):return json.loads(path.read_text(encoding='utf-8-sig'))


def audit(baseline,installed):
    result={'baseline':subprocess.check_output(['git','rev-parse',baseline],cwd=ROOT,text=True).strip(),'profiles':{}}
    source_files=[]
    for directory,suffixes in [('core',{'.cs','.csproj'}),('scripts',{'.cs'}),('scenes',{'.tscn'}),('data',{'.json'})]:
        source_files.extend(p for p in (ROOT/directory).rglob('*') if p.is_file() and p.suffix in suffixes and
                            not any(part in ('bin','obj') for part in p.relative_to(ROOT).parts))
    source_files.extend(ROOT/name for name in ('NewKOF.csproj','project.godot','export_presets.cfg'))
    result['sourceFilesSha256']={p.relative_to(ROOT).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(source_files)}
    for mode,count in [('default',53),('mode2',55)]:
        name=f'data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json'
        old=json.loads(subprocess.check_output(['git','show',baseline+':'+name],cwd=ROOT).decode('utf-8-sig'))
        new=load(ROOT/name)
        if len(old['moves'])!=count:raise ValueError('public baseline moved; review before changing expectations')
        added={}
        for field,key in [('moves','moveId'),('commands','commandId')]:
            a={x[key]:x for x in old[field]};b={x[key]:x for x in new[field]}
            if any(k not in b or b[k]!=v for k,v in a.items()):raise ValueError(f'{mode}: existing {field} modified')
            added[field]=sorted(b.keys()-a.keys())
        if added['moves']!=['TerryTaunt160']:raise ValueError('unexpected existing-mode move change')
        if len(added['commands'])!=7:raise ValueError('expected one taunt and six explicit 426 aliases')
        for key,value in old.items():
            if key not in ('moves','commands') and new[key]!=value:raise ValueError(f'{mode}: root contract changed {key}')
        result['profiles'][mode]={'previousMoves':count,'currentMoves':len(new['moves']),'added':added,'existingDefinitions':'identical'}
    roster=load(ROOT/'data/roster.json')['characters']
    if sum(not e['hidden'] for e in roster)!=3 or sum(e['hidden'] for e in roster)!=4:raise ValueError('unexpected roster visibility')
    with (installed/'NewKOF.pck').open('rb') as stream,mmap.mmap(stream.fileno(),0,access=mmap.ACCESS_READ) as pack:
        rows=read_directory(pack)
        for mode in ('default','mode1','mode2'):
            name=f'data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json'
            pos,size,_,_=rows[name];data=pack[pos:pos+size];published=json.loads(data.decode('utf-8-sig'))
            if published!=load(ROOT/name):raise ValueError(f'{mode}: source differs from installed configuration')
            result['profiles'].setdefault(mode,{'currentMoves':len(published['moves'])})['installedSemanticMatch']=True
            result['profiles'][mode]['installedJsonSha256']=hashlib.sha256(data).hexdigest()
    return result


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--baseline-ref',default='origin/main')
    p.add_argument('--installed-dir',type=Path,required=True);p.add_argument('--output',type=Path,required=True)
    a=p.parse_args();result=audit(a.baseline_ref,a.installed_dir.resolve());a.output.parent.mkdir(parents=True,exist_ok=True)
    a.output.write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print('Existing 108 moves preserved; RB2+426 matches installed data.')
