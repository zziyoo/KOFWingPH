"""Owned, full-CLI source entry where moving the same ChangeAnim by one writer changes the result."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from root_window_acceptance import generate as window
from component_acceptance import ROOT
def generate(out,case='before'):
    out.mkdir(parents=True)
    home=window(out/'window').parent
    archive=out/'own.zip';dest=out/'generated'
    with zipfile.ZipFile(home/'own.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        for key in old.namelist():
            b=old.read(key)
            if key=='Neutral/lantern.cns':
                row='[State 5900, mode-specific AIR before the clear]\ntype=ChangeAnim\ntriggerall=var(23)=7\ntrigger1=anim!=9901\nvalue=9901\n'
                if case in ('unresolved','new','missing-image','duplicate','copy','interpolate','blend','scale','numeric'):row=row.replace('9901','9183')
                if case=='stack':
                    row+=row.replace('9901','9183')
                if case=='redirect':row+='redirectid=id\n'
                if case=='external':row=row.replace('value=9901','value=F9901')
                if case=='emptyguard':row=row.replace('var(23)=7','var(23)=7 || 1')
                text=b.decode();marker='[State 5900, '+('return the own checked' if case=='after' else 'default own integer')
                assert text.count(marker)==1;text=text.replace(marker,row+marker)
                if case=='reset':text=text.replace('[Statedef 17]\n','[Statedef 17]\nanim=0\n')
                if case=='clock':text=text.replace('[State 17, initially enter source AIR]',
                    '[State 17, consume inherited clock before any advance]\ntype=ChangeAnim\ntriggerall=Anim=9901\ntrigger1=AnimTime=-4\nvalue=9902\n[State 17, initially enter source AIR]')
                b=text.encode()
            if key=='Neutral/lantern.air' and case in ('new','stack','missing-image','duplicate','copy','interpolate','blend','scale','numeric'):
                a='\n[Begin Action 9183]\nClsn2Default:1\nClsn2[0]=-15,-49,14,0\n1800,2,0,0,2\n1800,3,0,0,2\n'
                if case=='missing-image':a=a.replace('1800,3','39000,73')
                if case=='copy':a=a.replace('Clsn2Default','Copy Action 9183\nClsn2Default')
                if case=='duplicate':a+=a
                if case=='interpolate':a=a.replace('1800,3,0,0,2','Interpolate Offset\n1800,3,20,0,2')
                if case=='blend':a=a.replace('1800,2,0,0,2','1800,2,0,0,2,,AS96D160')
                if case=='scale':a=a.replace('1800,2,0,0,2','1800,2,0,0,2,,,1.5,1.25')
                if case=='numeric':a=a.replace('1800,2','+1800,2')
                b+=a.encode()
            z.writestr(key,b)
    env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')}
    p=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def','--source-domain',str(home/'domain.json'),'--policy',str(home/'prelude/policy.json'),'--fighter-id','AuthoredAir','--visual-id','own-source-animation','--load-resources','--output',str(dest)],cwd=ROOT,env=env,capture_output=True,text=True)
    if p.returncode:raise ValueError(p.stderr or p.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
