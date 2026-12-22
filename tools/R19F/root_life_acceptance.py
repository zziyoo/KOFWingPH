"""Owned unified ZIP: ordered LifeSet and actual intervening Life/Alive reads."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from root_animation_acceptance import generate as animation
from component_acceptance import ROOT

def generate(out,case='full'):
    out.mkdir(parents=True)
    animation(out/'base','before')
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    with zipfile.ZipFile(home/'own.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for key in old.namelist():
            data=old.read(key)
            if key=='Neutral/lantern.cns':
                guard='trigger1=RoundsExisted=0\ntrigger1=Time=0\n'
                zero='[State 5900, actual temporary zero]\ntype=LifeSet\n'+guard+'value=0\n'
                restore='[State 5900, actual configured maximum]\ntype=LifeSet\n'+guard+'value=LifeMax\n'
                middle='[State 5900, observe life before restoring]\ntype=ChangeAnim\ntriggerall=var(23)=7\ntriggerall=Life=0\ntriggerall=Alive\ntrigger1=Anim!=9902\nvalue=9902\n'
                if case=='dead':middle=middle.replace('triggerall=Alive','triggerall=!Alive')
                if case=='one':middle=middle.replace('Life=0','Life=1')
                if case=='or':zero=zero.replace(guard,'trigger1=RoundsExisted=0 || Time=0\n')
                if case=='time':zero=zero.replace('Time=0','Time=1')
                if case=='duplicate':zero+='value=LifeMax\n'
                if case=='dynamic':zero=zero.replace('value=0','value=Life-1')
                if case=='redirect':zero+='redirectid=id\n'
                if case=='pause':zero+='ignorehitpause=1\n'
                if case=='persistent':zero+='persistent=0\n'
                if case=='float':zero=zero.replace('value=0','value=0.0')
                if case=='identity':middle+='triggerall=Name="an unproved identity"\n'
                text=data.decode();marker='[State 5900, default own integer range]'
                assert text.count(marker)==1;text=text.replace(marker,zero+middle+restore+marker)
                data=text.encode()
            new.writestr(key,data)
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(home/'window/domain.json'),'--policy',str(home/'window/prelude/policy.json'),
        '--fighter-id','OwnLife','--visual-id','owned-life','--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr or cp.stdout)
    return dest

if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
