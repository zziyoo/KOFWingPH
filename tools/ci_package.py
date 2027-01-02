"""Stage approved converted assets and inspect the Windows *candidate* export.
Never downloads original role packs or replaces tracked gameplay inputs.
The separate strict release checker remains authoritative for formal releases.
"""
import argparse
import hashlib
import json
import mmap
from pathlib import Path
import re
import shutil
from check_windows_super_sparks import read_directory
from check_windows_package import verify as verify_release, TARGET
from verify_tournament import REQUIRED, MARKER, DATA

ROLE = r'(?:terry98-mvp-d-(?:default|mode1|mode2)|clone-zero-2000|krizalid|kyo-orochi|rugal-2002)'
ASSET = re.compile(r'data/characters/'+ROLE+r'/(?:(?:manifest\.json|atlas-\d{3}\.png|portrait\.png|full-body\.png)|(?:audio|sounds)/[A-Za-z0-9_.-]+\.wav)\Z')
SPARK = re.compile(r'data/effects/kofxi-super-sparks/(?:blue-violet|red|gold)\.png\Z')
DENIED_PREFIX = ('wingph-imports/','mods/', 'tools/', 'tests/', 'docs/', 'build/', 'core/', 'local-mugen/', 'data/imported-characters/')
def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f,'sha256').hexdigest()

def stage_assets(assets, source):
    assets, source = Path(assets).resolve(), Path(source).resolve()
    candidates = []
    seen = set()
    for p in sorted(assets.rglob('*')):
        rel=p.relative_to(assets).as_posix()
        if rel=='.git' or rel.startswith('.git/'): continue
        if p.is_symlink(): raise ValueError(f'Unexpected asset link: {rel}')
        if p.is_dir(): continue
        if rel == '.gitattributes':
            if p.read_text(encoding='utf-8').strip() != 'wingph-imports/** -text':
                raise ValueError('Unexpected asset attributes')
            continue
        # External imports have their own exact digest validation; never copy into res://.
        if rel.startswith('wingph-imports/'): continue
        if not p.is_file() or not (ASSET.fullmatch(rel) or SPARK.fullmatch(rel)) or rel.casefold() in seen:
            raise ValueError(f'Unexpected asset: {rel}')
        seen.add(rel.casefold())
        target=source/rel
        if not target.resolve().is_relative_to(source):
            raise ValueError(f'Asset escapes source: {rel}')
        if target.exists() and (not target.is_file() or digest(target)!=digest(p)):
            raise ValueError(f'Asset collision with current source: {rel}')
        candidates.append((p,target,rel))
    if not candidates: raise ValueError('No converted assets found')
    for p,target,rel in candidates:
        if not target.exists():
            target.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(p,target)
    return [rel for _,_,rel in candidates]

def stage_imports(assets, package):
    """Verify the six converted source banks and all atlases; copy only outside PCK."""
    root=Path(assets).resolve()/'wingph-imports'
    package=Path(package).resolve()
    target=package/'wingph-imports'
    if target.exists(): raise ValueError('External import directory already exists')
    if root.is_symlink() or not root.is_dir(): raise ValueError('Missing external import catalog')
    actual={}
    for p in sorted(root.rglob('*')):
        if p.is_symlink(): raise ValueError(f'Unexpected external import link: {p.name}')
        if p.is_file(): actual[p.relative_to(root).as_posix()]=p
        elif not p.is_dir(): raise ValueError('Unexpected external import entry')
    if sum(p.stat().st_size for p in actual.values())>64*1024*1024:
        raise ValueError('External import pack exceeds byte budget')
    expected={'imported-roster.json'}
    def read(rel,d=None):
        if rel not in actual: raise ValueError(f'Missing external import: {rel}')
        p=actual[rel]
        if d is not None and (not re.fullmatch('[0-9a-f]{64}',d) or digest(p)!=d):
            raise ValueError(f'External import digest mismatch: {rel}')
        expected.add(rel)
        return p
    catalog=json.loads(read('imported-roster.json').read_bytes())
    roles=catalog['characters']
    if catalog['schema']!='wingph-imported-roster-v1' or [role['id'] for role in roles]!=list(map(str,range(6))):
        raise ValueError('Unexpected imported roster scope')
    products={'source-command-bank.json','source-ordered-selection.json','source-ordered-negative.json','source-action-bank.json'}
    for role in roles:
        id=role['id'];bank=f'banks/{id}/';art=f'art/{id}/'
        manifest=json.loads(read(bank+'source-unified-root.json',role['bankManifestSha256']).read_bytes())
        if manifest['archive']!=role['archive'] or manifest['definitionSource']!=role['definitionSource'] or set(manifest['products'])!=products:
            raise ValueError('Source bank ownership mismatch')
        for name,d in manifest['products'].items():read(bank+name,d)
        visual=json.loads(read(art+'manifest.json',role['artManifestSha256']).read_bytes())
        if visual['sources']['zip_sha256']!=role['archive'] or visual['sources']['def_sha256']!=role['definitionSource']:
            raise ValueError('Atlas ownership mismatch')
        if not role['atlases']:raise ValueError('Missing atlas pages')
        for name,d in role['atlases'].items():
            if not re.fullmatch(r'atlas-[0-9]{3}\.png',name):raise ValueError('Unexpected atlas name')
            read(art+name,d)
    if set(actual)!=expected:raise ValueError('Unexpected external import files')
    for rel,p in actual.items():
        dest=target/rel;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(p,dest)
        if digest(dest)!=digest(p):raise ValueError(f'Copied external import mismatch: {rel}')
    print(f'Staged {len(roles)} external roles, {len(actual)} files outside PCK')
    return len(roles)

def verify_pck(data, resources):
    rows=read_directory(data)
    seen=set()
    def read(name):
        if name not in rows: raise ValueError(f'missing packaged resource: {name}')
        pos,size,md5,flags=rows[name]
        payload=data[pos:pos+size]
        if flags or hashlib.md5(payload,usedforsecurity=False).digest()!=md5:
            raise ValueError(f'corrupt packaged resource: {name}')
        return payload
    for name in rows:
        norm=name.casefold()
        if norm in seen or norm.startswith(DENIED_PREFIX) or norm.endswith('/pack.json'):
            raise ValueError(f'Unexpected packaged entry: {name}')
        seen.add(norm);read(name)
    for name in ('project.binary','data/roster.json'): read(name)
    for name in resources:
        if name in rows: read(name);continue
        remap=next((n for n in (name+'.import',name+'.remap') if n in rows),None)
        if not remap: raise ValueError(f'missing packaged resource: {name}')
        targets=TARGET.findall(read(remap))
        if not targets: raise ValueError(f'missing imported target for {name}')
        for target in targets: read(target.decode('utf-8'))
    return len(rows)

def verify_candidate(source, package, staged, source_sha, asset_sha, output):
    source,package=Path(source),Path(package)
    for name in REQUIRED:
        if not (package/name).is_file() or not (package/name).stat().st_size:
            raise ValueError(f'Missing Windows runtime: {name}')
    if MARKER in (package/DATA/'NewKOF.dll').read_bytes():
        raise ValueError('Ordinary candidate unexpectedly tournament-locked')
    bgm=sorted(p.relative_to(source).as_posix() for p in (source/'data/audio/bgm').glob('*')
               if p.is_file() and p.suffix in ('.mp3','.wav'))
    if not bgm or any(f'data/audio/bgm/{slot}.mp3' not in bgm for slot in ('menu','select','battle-dawn')):
        raise ValueError('Built-in music sources missing')
    with (package/'NewKOF.pck').open('rb') as f,mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as data:
        count=verify_pck(data,[*bgm,*staged])
        try:
            strict=verify_release(data,source)
            release={'passed':True,'details':strict}
        except (ValueError,KeyError,OSError,TypeError) as exc:
            # Public candidate is distinct from a verified formal release.
            release={'passed':False,'reason':str(exc)}
    info={'schemaVersion':1,'kind':'Windows candidate (not formal release)','sourceCommit':source_sha,
          'assetCommit':asset_sha,'pckEntries':count,'preservedBuiltInBgm':bgm,
          'convertedAssets':len(staged),'externalImportedRoster':6 if (package/'wingph-imports/imported-roster.json').is_file() else 0,'strictOfficialVerification':release,
          'files':{p.relative_to(package).as_posix():digest(p) for p in sorted(package.rglob('*')) if p.is_file()}}
    output.write_text(json.dumps(info,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(f"Candidate integrity checked: {count} PCK entries, {len(bgm)} built-in BGM, {len(staged)} converted assets.")
    print('Strict official verification:',release)
    return info

def main():
    p=argparse.ArgumentParser(description=__doc__)
    sub=p.add_subparsers(dest='command',required=True)
    st=sub.add_parser('stage');st.add_argument('assets',type=Path);st.add_argument('source',type=Path);st.add_argument('manifest',type=Path)
    im=sub.add_parser('imports');im.add_argument('assets',type=Path);im.add_argument('package',type=Path)
    v=sub.add_parser('verify');v.add_argument('source',type=Path);v.add_argument('package',type=Path);v.add_argument('manifest',type=Path);v.add_argument('source_sha');v.add_argument('asset_sha');v.add_argument('report',type=Path)
    a=p.parse_args()
    if a.command=='stage':
        rel=stage_assets(a.assets,a.source)
        a.manifest.write_text(json.dumps(rel,indent=2)+'\n',encoding='utf-8')
        print(f'Staged {len(rel)} approved converted asset files')
    elif a.command=='imports':
        stage_imports(a.assets,a.package)
    else:
        verify_candidate(a.source,a.package,json.loads(a.manifest.read_text(encoding='utf-8')),a.source_sha,a.asset_sha,a.report)
if __name__=='__main__':main()
