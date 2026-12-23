"""Original native entry root palette and independent opening screen effects."""
import json,os,re,subprocess,sys,zipfile
from pathlib import Path
from root_effect_entry_acceptance import generate as screen
from component_acceptance import ROOT

FIRST='''[State -2, original pre-entry bank and host clock]
type=PalFX
triggerall=var(30)=9
triggerall=fvar(59)=59
trigger1=GameTime=0
time=2
add=20,-30,40
mul=128,256,64
'''
SECOND='''[State -2, original next-frame replacement]
type=PalFX
triggerall=fvar(59)=59
trigger1=GameTime=1
time=1
add=0,40,0
'''

def generate(out,case='amber'):
    out.mkdir(parents=True);actor='cobalt' if case=='cobalt' else 'amber'
    home=out/'base';screen(home,'late' if actor=='cobalt' else 'first')
    archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'base/base/window/domain.json').read_text())
    if case!='wire-control':domain['sourceObjects']['rootPaletteFxRuntime']=True
    first=FIRST;second=SECOND
    if actor=='cobalt':
        first=first.replace('20,-30,40','-10,15,25').replace('128,256,64','256,128,128')
        second=second.replace('0,40,0','-30,0,0')
    if case=='wrong-scope':first=first.replace('[State -2','[State 410')
    if case=='dynamic-color':first=first.replace('20,-30,40','var(30),-30,40')
    if case=='global-color':first=first.replace('PalFX','AllPalFX')
    if case=='identity-guard':first=first.replace('triggerall=var(30)=9','triggerall=name="Original Another Root"')
    if case=='unsafe-bank':
        first='[State -2, unproved native global clock writer]\ntype=VarSet\ntrigger1=GameTime=0\nvar(11)=7\n'+first
    values=('1',None,'1') if case=='implicit-helper' else ('1','1','1')
    with zipfile.ZipFile(home/'own.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in old.namelist():
            b=old.read(name)
            if name=='Neutral/lantern.cns':
                text=b.decode();it=iter(values)
                def ownpal(match):
                    val=next(it);return match[0] if val is None else 'ownpal='+val+'\n'+match[0]
                text,n=re.subn(r'^id=76$',ownpal,text,flags=re.M);assert n==3
                if case=='shared-effect':text=text.replace('ownpal=1\nbindtime=-1','ownpal=0\nbindtime=-1')
                marker='[Statedef -1]';assert text.count(marker)==1
                if case=='wrong-scope':
                    text=text.replace(marker,second+marker).replace('[State 410, actual action exit]',first+'[State 410, actual action exit]')
                elif case!='wire-control':text=text.replace(marker,first+second+marker)
                b=text.encode()
            if case=='blend' and name=='Neutral/lantern.air':
                marker=b'[Begin Action 8637]\n1800,0,0,0,2\n';assert b.count(marker)==1
                b=b.replace(marker,b'[Begin Action 8637]\n1800,0,0,0,2,,AS20D255\n')
            new.writestr(name,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    ident='NativePaletteCobalt' if actor=='cobalt' else 'NativePaletteAmber'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/window/prelude/policy.json'),'--fighter-id',ident,'--visual-id',ident.lower(),
        '--load-resources','--output',str(dest)],cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
