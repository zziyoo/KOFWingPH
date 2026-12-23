"""Original State 0 native entry pair; not reference-character source."""
import json,os,re,subprocess,sys,zipfile
from pathlib import Path
from native_palette_identity_acceptance import generate as identity
from native_neutral_afterimage_acceptance import ROW
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case in ('cobalt','legacy-cobalt') else 'amber'
    identity(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());root=17 if case=='nonzero' else 0
    domain['rootNeutralState']=root;domain['nativeTerminals']={str(root):'Standing'}
    opening=case not in ('legacy-amber','legacy-cobalt','unmarked-ctrl0')
    if opening:domain['nativeOpeningHost']=True
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for member in src.namelist():
            b=src.read(member)
            if member=='Neutral/lantern.cns':
                text=b.decode();mark='[State 17, unreachable for actual root]\ntype=DestroySelf\ntrigger1=IsHelper\n';assert text.count(mark)==1
                text=text.replace(mark,mark+ROW)
                if root==0:
                    text=text.replace('[Statedef 17]','[Statedef 0]').replace('[State 17,','[State 0,')
                    text,n=re.subn(r'^value=17$', 'value=0',text,flags=re.M);assert n==3
                if case not in ('legacy-amber','legacy-cobalt','marked-ctrl1'):
                    marker=f'[State 5900, return the own checked standing state]\ntype=ChangeState\ntrigger1=1\nvalue={root}\nctrl=1';assert text.count(marker)==1
                    text=text.replace(marker,marker.replace('ctrl=1','ctrl=0'))
                b=text.encode()
            new.writestr(member,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));fid='NativeOpeningCobalt' if actor=='cobalt' else 'NativeOpeningAmber'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/base/base/window/prelude/policy.json'),
        '--fighter-id',fid,'--visual-id',fid.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
