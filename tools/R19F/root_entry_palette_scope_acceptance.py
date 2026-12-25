"""Original scoped opening Explod birth with separate local/global palette controls."""
import os,subprocess,sys,zipfile
from pathlib import Path
from root_effect_entry_acceptance import generate as screen
from component_acceptance import ROOT

def generate(out,case='local'):
    out.mkdir(parents=True);screen(out/'base','late')
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    with zipfile.ZipFile(home/'own.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in old.namelist():
            b=old.read(name)
            if name=='Neutral/lantern.cns':
                text=b.decode()
                marker='[State 410, actual action exit]'
                local='[State 410, original local tint]\ntype=PalFX\ntrigger1=Time=0\ntime=2\nadd=20,30,40\n'
                if case=='global':local=local.replace('PalFX','AllPalFX')
                if case=='remap':local='[State 410, independent palette index]\ntype=RemapPal\ntrigger1=Time=0\nsource=1,1\ndest=1,2\n'
                if case=='early':
                    text=text.replace('[Statedef -1]',local.replace('[State 410','[State -2')+'[Statedef -1]')
                elif case!='control':
                    assert text.count(marker)==1
                    text=text.replace(marker,local+marker)
                if case=='shared':text=text.replace('ownpal=1\nbindtime=-1','ownpal=0\nbindtime=-1')
                if case=='helper':
                    mark='[State 410, first release]\ntype=Helper\n'
                    assert text.count(mark)==1
                    text=text.replace(mark,mark+'ownpal=1\n')
                b=text.encode()
            new.writestr(name,b)
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
       '--source-domain',str(home/'base/base/window/domain.json'),'--policy',str(home/'base/base/window/prelude/policy.json'),
       '--fighter-id','OwnEntryPalette','--visual-id','own-entry-palette','--load-resources','--output',str(dest)],cwd=ROOT,
       env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr or cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
