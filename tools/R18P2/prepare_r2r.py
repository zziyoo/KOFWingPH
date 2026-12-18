"""Build self-contained, isolated A/B from the user's exact release. NO updates/downloads."""
from pathlib import Path
import argparse, hashlib, json, os, re, shutil, struct, subprocess, sys

def read_pe(path):
    # Parse only the PE/CLI header. No target DLL is loaded or executed.
    with path.open('rb') as f:
        def at(offset,n):
            f.seek(offset); return f.read(n)
        if at(0,2)!=b'MZ':return None
        h=struct.unpack('<I',at(60,4))[0]
        if at(h,4)!=b'PE\0\0':return None
        machine,ns,_,_,_,oh,_=struct.unpack('<HHIIIHH',at(h+4,20))
        off=h+24;magic=struct.unpack('<H',at(off,2))[0]; dd={0x10b:96,0x20b:112}.get(magic)
        if not dd or oh<dd+15*8:return None
        cli,size=struct.unpack('<II',at(off+dd+14*8,8))
        if cli==0 or size<72:return None
        sections=[struct.unpack('<IIII',at(off+oh+40*i+8,16)) for i in range(ns)]
        def rv(a):
            for virtual,ll,raw_len,raw in sections:
                if ll<=a<ll+raw_len:return raw+a-ll
            raise ValueError(f'{path.name}: invalid section address')
        nr,nsiz=struct.unpack('<II',at(rv(cli)+64,8))
        return {'machine':machine,'r2r':bool(nr and nsiz>=16 and at(rv(nr),4)==b'RTR\0')}
def sha(path):
    d=hashlib.sha256()
    with path.open('rb') as f:
        for b in iter(lambda:f.read(1024*1024),b''): d.update(b)
    return d.hexdigest()
def allfiles(root):
    files={}
    for p in root.rglob('*'):
        if p.is_symlink() or (hasattr(p,'is_junction') and p.is_junction()) or (getattr(p.lstat(),'st_file_attributes',0)&0x400):
            raise ValueError('refusing links/reparse points: '+str(p))
        if p.is_file():files[p.relative_to(root).as_posix()]=p
    return files
def target_version(dep):
    rid=dep['runtimeTarget']['name'].rsplit('/',1)[-1]
    if rid not in ['linux-x64','win-x64']:raise ValueError('only x64 Windows/Linux self-contained exports supported')
    prefix=f'runtimepack.Microsoft.NETCore.App.Runtime.{rid}/'
    vs=[k.removeprefix(prefix) for k in dep['libraries'] if k.startswith(prefix)]
    if len(vs)!=1 or not re.fullmatch(r'8\.\d+\.\d+',vs[0]):raise ValueError('cannot verify exact .NET 8 runtime pack')
    return ('windows' if rid=='win-x64' else 'linux'),vs[0]
def run(argv=None):
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',required=True,type=Path);p.add_argument('--out',required=True,type=Path);p.add_argument('--crossgen2',required=True,type=Path)
    p.add_argument('--include-godotsharp',action='store_true',help='optional additional experiment; primary candidate uses game DLLs only')
    a=p.parse_args(argv); source=a.source.resolve(strict=True);out=a.out.resolve();cg=a.crossgen2.resolve(strict=True)
    if out.exists() or out.is_relative_to(source) or source.is_relative_to(out):p.error('output must be a new independent folder outside the source package')
    if source.is_symlink() or not source.is_dir():p.error('expected a real source package directory')
    data=list(source.glob('data_NewKOF_*_x86_64'))
    if len(data)!=1 or not data[0].is_dir():p.error('expected one self-contained Godot x64 export')
    rt=data[0];platform,version=target_version(json.loads((rt/'NewKOF.deps.json').read_text(encoding='utf-8-sig')))
    if (platform=='windows')!=(os.name=='nt'):p.error('run the exact target-OS compiler on its native Windows/Linux host')
    exe='NewKOF.exe' if platform=='windows' else 'NewKOF'
    if {p.name for p in source.iterdir()}!={exe,'NewKOF.pck',rt.name}:p.error('extra top-level files; do not clone general project folders or settings')
    names=['NewKOF.BattleCore.dll','NewKOF.dll']+(['GodotSharp.dll'] if a.include_godotsharp else [])
    for n in names:
        hdr=read_pe(rt/n)
        if hdr is None or hdr['r2r']:p.error('source must be the original managed IL: '+n)
    check=subprocess.run([str(cg),'--version'],capture_output=True,text=True,check=True,timeout=20).stdout.strip()
    if check.split('+')[0].strip()!=version:p.error(f'Crossgen2 {check!r} does not match runtime {version}')
    files=allfiles(source);digests={n:sha(f) for n,f in files.items()};size=sum(f.stat().st_size for f in files.values())
    if not out.parent.exists() or shutil.disk_usage(out.parent).free<size*2+(128<<20):p.error('need two isolated copies plus 128 MiB free space')
    out.mkdir();ba=out/'base';ca=out/'candidate'
    for bucket in (ba,ca):shutil.copytree(source,bucket)
    native=out/'intermediate';native.mkdir()
    refs=[f for f in sorted(rt.glob('*.dll')) if read_pe(f) is not None]
    cmds={}
    for n in names:
        dest=native/n
        # The response file avoids Windows command-line length limits. One argument per line.
        flags=['--targetos',platform,'--targetarch','x64','-O','--parallelism','2']+[f'-r:"{path}"' for path in refs]+[f'-o:"{dest}"',f'"{rt/n}"']
        rsp=native/(n+'.rsp');rsp.write_text('\n'.join(flags)+'\n',encoding='utf-8')
        with (native/(n+'.log')).open('wb') as f:
            subprocess.run([str(cg),'@'+str(rsp)],stdout=f,stderr=subprocess.STDOUT,check=True,timeout=300)
        hdr=read_pe(dest)
        # .NET uses a target-OS-specific machine XOR for non-Windows native images.
        if not hdr or not hdr['r2r'] or (platform=='windows' and hdr['machine']!=0x8664):raise ValueError(n+': missing or invalid target R2R header')
        shutil.copyfile(dest,ca/rt.name/n)
    def inventory(p):return {n:sha(f) for n,f in allfiles(p).items()}
    a1,a2,b1=inventory(source),inventory(ba),inventory(ca)
    if a1!=digests or a2!=digests or b1.keys()!=a1.keys() or {k for k in a1 if a1[k]!=b1[k]}!={rt.name+'/'+n for n in names}:raise ValueError('mismatched file set or source changed')
    metadata={'runtime':version,'platform':platform,'compiler':check,'sourceFiles':len(files),'hashes':{'base':a1,'candidate':b1},'changed':{n:{'before':digests[rt.name+'/'+n],'after':b1[rt.name+'/'+n]} for n in names}}
    (out/'build.json').write_text(json.dumps(metadata,indent=2));print(f'{len(files)} source files verified; only {len(names)} assemblies differ; player files untouched.')
if __name__=='__main__':run()
