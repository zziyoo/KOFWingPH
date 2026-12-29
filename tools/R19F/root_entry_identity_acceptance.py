"""Original controlled native source entry pair, never reference-character metadata."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from root_life_acceptance import generate as life
from component_acceptance import ROOT

ROWS='''[State 5900, authored entry identity then actual local store]
type=VarSet
triggerall=!var(30)
triggerall=Time=0
triggerall=RoundsExisted=0
trigger1=Life=137
trigger1=p2name="COBALT ENTRY"
trigger1=enemy,authorname="Red Studio"
trigger2=Life=1
trigger2=p2name="Pale Entry"
trigger2=enemy(0),authorname="White Studio"
var(30)=42
[State 5900, later reads current local store]
type=VarSet
triggerall=name="AMBER ENTRY"
trigger1=var(30)=42
v=31
value=19
'''

def generate(out,case='amber'):
    out.mkdir(parents=True)
    life(out/'base','full')
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'base/window/domain.json').read_text())
    if case!='disabled':domain["sourceObjects"]["rootIdentityPredicates"]=True
    name,author=('Cobalt Entry','Red Studio') if case in ('cobalt','wrong-peer') else ('Amber Entry','Blue Studio')
    if case=='wrong-peer':author='Different Studio'
    rows=ROWS
    if case=='self-only':rows=rows.replace('p2name="COBALT ENTRY"','name="Amber Entry"').replace('enemy,authorname="Red Studio"','authorname="Blue Studio"').replace('p2name="Pale Entry"','name="Pale Entry"').replace('enemy(0),authorname="White Studio"','authorname="White Studio"')
    if case=='near':rows=rows.replace('p2name="COBALT ENTRY"','enemynear,name="Cobalt Entry"')
    if case=='dynamic':rows=rows.replace('var(30)=42','var(30)=var(31)+42',1)
    if case=='float':rows=rows.replace('var(30)=42','fvar(30)=42',1)
    if case=='unowned':rows=rows.replace('var(30)=42','var(60)=42',1)
    if case=='duplicate':rows=rows.replace('var(30)=42','var(30)=42\nvar(30)=7',1)
    if case=='redirect':rows=rows.replace('var(30)=42','var(30)=42\nredirectid=id',1)
    if case=='no-predicate':rows=rows.replace('name="AMBER ENTRY"','Time=0')
    if case=='bad-literal':rows=rows.replace('p2name="COBALT ENTRY"','p2name=A')
    if case=='global':rows='' # writer below placed into the earlier, unproved -2 path
    if case in ('cobalt','wrong-peer'):rows=''
    with zipfile.ZipFile(home/'own.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        for key in old.namelist():
            data=old.read(key)
            if key.endswith('/lantern.def'):
                text=data.decode()
                lines=text.splitlines()
                lines=[('name="'+name+'"') if l.lower().startswith('name=') else ('author="'+author+'"') if l.lower().startswith('author=') else l for l in lines]
                if case=='missing':lines=[l for l in lines if not l.lower().startswith('author=')]
                data=('\n'.join(lines)+'\n').encode()
            if key=='Neutral/lantern.cns':
                text=data.decode()
                marker='[State 5900, return the own checked'
                assert text.count(marker)==1
                text=text.replace(marker,rows+marker)
                if case=='global':text=text.replace('[Statedef -1]','[State -2, forbidden early P2]\ntype=VarSet\ntrigger1=p2name="COBALT ENTRY"\nvar(30)=42\n[Statedef -1]')
                data=text.encode()
            if key=='Neutral/lantern.air' and case=='resource-gap':data+=b'\n[Begin Action 80219]\n48842,17,0,0,3\n'
            z.writestr(key,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    fid='CobaltEntrySource' if case in ('cobalt','wrong-peer') else 'AmberEntrySource'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
      '--source-domain',str(dp),'--policy',str(home/'base/window/prelude/policy.json'),'--fighter-id',fid,'--visual-id',fid.lower(),
      '--load-resources','--output',str(dest)],cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr or cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
