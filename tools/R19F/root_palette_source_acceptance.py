"""Original ordinary root-only PalFX source archive through the unified importer."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from root_palette_visual_acceptance import generate as root_only
from root_identity_acceptance import generate as visible
from component_acceptance import ROOT,FIX

CLOCK_BANK='''[State -2, original clock bank reset]
type=VarSet
trigger1=1
var(23)=0
[State -2, original host clock predicate]
type=VarSet
trigger1=GameTime=0
var(23)=9
'''
FIRST='''[State -2, authored local color]
type=PalFX
triggerall=var(20)=7
trigger1=GameTime=0
time=2
add=20,-30,40
mul=128,256,64
'''
SECOND='''[State -2, authored replacement clears old lanes]
type=PalFX
triggerall=name="Amber Actor"
trigger1=GameTime=1
time=1
add=0,40,0
'''
def generate(out,case='amber'):
    out.mkdir(parents=True)
    actor='cobalt' if case=='cobalt' else 'amber'
    base=out/'base';orig=(visible(base,actor) if case=='visible' else root_only(base,actor))
    source_base=base if case=='visible' else base/'base'
    domain=json.loads((source_base/'domain.json').read_text())
    if case!='disabled':domain['sourceObjects']['rootPaletteFxRuntime']=True
    archive=out/'own.zip';dest=out/'generated'
    first=FIRST;second=SECOND
    if case=='cobalt':first=first.replace('var(20)=7','name="Cobalt Actor"').replace('20,-30,40','-10,15,25').replace('128,256,64','256,128,128')
    if case=='global':first=first.replace('PalFX','AllPalFX')
    if case=='redirect':first+='redirectid=id\n'
    if case=='sin':first+='sinadd=1,2,3,4\n'
    if case=='float':first=first.replace('time=2','time=2.0')
    if case=='negative':first=first.replace('time=2','time=-2')
    if case=='mul':first=first.replace('128,256,64','128,300,64')
    if case=='dynamic':first=first.replace('20,-30,40','var(20),-30,40')
    if case=='duplicate':first+='mul=256,256,256\n'
    if case=='over-budget':first*=129
    if case=='unknown-guard':first=first.replace('GameTime=0','NumHelper(76)>0')
    if case=='effect':
        first_effect='[State 410, unsupported visual alias]\ntype=Explod\ntrigger1=Time=0\nanim=9001\nid=600\nownpal=0\n'
    else:first_effect=''
    src=base/'original.zip' if case=='visible' else base/'own.zip'
    with zipfile.ZipFile(src) as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in old.namelist():
            b=old.read(name)
            if name.endswith('/lantern.cns'):
                text=b.decode()
                marker='[Statedef -1]'
                if case=='wrong-scope':
                    text=text.replace('[State 410, actual action exit]',first.replace('[State -2','[State 410')+'[State 410, actual action exit]')
                else:text=text.replace(marker,CLOCK_BANK+first+second+marker)
                if first_effect:text=text.replace('[State 410, actual action exit]',first_effect+'[State 410, actual action exit]')
                b=text.encode()
            if name.endswith('/lantern.air') and case=='blend':
                b=b.replace(b'1800,0,0,0,4',b'1800,0,0,0,4,,AS20D255',1)
            if name.endswith('/lantern.air') and case=='resource-gap':
                b+=b'\n[Begin Action 80987]\n49132,2,0,0,3\n'
            if name.endswith('/lantern.def') and case=='mugen11':
                b=b.replace(b'mugenversion=1.0',b'mugenversion=1.1')
            new.writestr(name,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    fid=json.loads((orig/'fighter.json').read_text())['fighterId']
    vid=json.loads((orig/'visual/binding.json').read_text())['visualId']
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--source-domain',str(dp),
        '--policy',str(FIX/'policy.json'),'--fighter-id',fid,'--visual-id',vid,'--load-resources','--output',str(dest)],
        cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
