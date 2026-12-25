"""Original visible Helpers with explicit literal independent palette at every root creator."""
import json,os,re,subprocess,sys,zipfile
from pathlib import Path
from root_identity_acceptance import generate as identity
from root_palette_source_acceptance import FIRST,SECOND
from component_acceptance import ROOT,FIX

def generate(out,case='amber'):
    out.mkdir(parents=True)
    actor= 'cobalt' if case=='cobalt' else 'amber'
    base=out/'base';orig=identity(base,actor)
    domain=json.loads((base/'domain.json').read_text());domain['sourceObjects']['rootPaletteFxRuntime']=True
    archive=out/'own.zip';dest=out/'generated'
    first=FIRST.replace('time=2','time=24')
    second=SECOND.replace('time=1','time=20')
    if case=='cobalt':first=first.replace('var(20)=7','name="Cobalt Actor"').replace('20,-30,40','-10,15,25').replace('128,256,64','256,128,128')
    if case=='unused-opt-in':first=second=''
    with zipfile.ZipFile(base/'original.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in old.namelist():
            b=old.read(name)
            if name.endswith('/lantern.cns'):
                text=b.decode().replace('[Statedef -1]',first+second+'[Statedef -1]')
                values=iter(('1','1','1'))
                if case=='shared-birth':values=iter(('1','0','1'))
                if case=='implicit-birth':values=iter(('1',None,'1'))
                if case=='dynamic-birth':values=iter(('1','var(4)','1'))
                def palette(match):
                    value=next(values)
                    return match[0] if value is None else 'ownpal='+value+'\n'+match[0]
                text,n=re.subn(r'^id=76$',palette,text,flags=re.M);assert n==3
                if case=='local-writer':
                    text=text.replace('[State 701, source acceleration]',FIRST.replace('[State -2','[State 701')+'[State 701, source acceleration]')
                b=text.encode()
            new.writestr(name,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    fid=json.loads((orig/'fighter.json').read_text())['fighterId'];vid=json.loads((orig/'visual/binding.json').read_text())['visualId']
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--source-domain',str(dp),
        '--policy',str(FIX/'policy.json'),'--fighter-id',fid,'--visual-id',vid,'--load-resources','--output',str(dest)],
        cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
