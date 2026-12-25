"""Owned opening screen effects: actual round/count guards and two ordered creators."""
import os,subprocess,sys,zipfile
from pathlib import Path
from root_life_acceptance import generate as life
from component_acceptance import ROOT

def generate(out,case='late'):
    out.mkdir(parents=True);life(out/'base')
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    effect='''[State 5900, own opening screen pass]
type=Explod
trigger1=RoundNo!=1
trigger1=Time=0
trigger1=NumExplod(71329)=0
anim=8637
id=71329
ontop=1
postype=left
scale=500.0,10.0
ownpal=1
bindtime=-1
ignorehitpause=1
'''
    if case=='world':effect=effect.replace('postype=left','postype=p1').replace('ontop=1\n','').replace('scale=500.0,10.0\n','')
    if case=='first':effect=effect.replace('RoundNo!=1','RoundNo=1')
    selectors={'barecount':'NumExplod','explicitwildcard':'NumExplod(-1)','emptycount':'NumExplod()',
               'belowwildcard':'NumExplod(-2)','computedwildcard':'NumExplod(0-1)'}
    if case in selectors:effect=effect.replace('NumExplod(71329)',selectors[case])
    if case=='varcount':effect=effect.replace('NumExplod(71329)','NumExplod(var(1))')
    if case=='twocount':effect=effect.replace('NumExplod(71329)','NumExplod(1,2)')
    if case=='redirect':effect=effect.replace('NumExplod(71329)','enemy,NumExplod(71329)')
    if case=='random':effect=effect.replace('RoundNo!=1','Random=0')
    if case=='randomparam':effect+='random=0,0\n'
    if case=='scale':effect=effect.replace('500.0,10.0','2049,10')
    if case=='field':effect+='removeongethit=1\n'
    if case=='palette':effect=effect.replace('ownpal=1','ownpal=0')
    if case=='missing':effect=effect.replace('anim=8637','anim=938474')
    if case=='persistent':effect+='persistent=2\n'
    with zipfile.ZipFile(home/'own.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in old.namelist():
            b=old.read(name)
            if name=='Neutral/lantern.cns':
                marker='[State 5900, actual temporary zero]';text=b.decode();assert text.count(marker)==1
                b=text.replace(marker,effect+effect+marker).encode()
            if name=='Neutral/lantern.air':
                b+=b'\n[Begin Action 8637]\n1800,0,0,0,2\n'
                if case=='copy':b+=b'Copy Action 0\n'
            new.writestr(name,b)
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(home/'base/window/domain.json'),'--policy',str(home/'base/window/prelude/policy.json'),
        '--fighter-id','OwnEntryEffect','--visual-id','owned-entry-effect','--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr or cp.stdout)
    return dest

if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
