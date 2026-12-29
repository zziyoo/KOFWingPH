"""Original complete native neutral fixture with a bounded AfterImage attempt."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_entry_palette_acceptance import generate as palette
from component_acceptance import ROOT

ROW='''[State 17, exact original default trail at neutral entry]
type=AfterImage
trigger1=Time=0
time=1
'''

def generate(out,case='valid'):
    palette(out/'base','amber')
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text())
    row=ROW
    if case=='duration2':row=row.replace('time=1','time=2')
    if case=='timegap':row+='timegap=2\n'
    if case=='framegap':row+='framegap=2\n'
    if case=='redirect':row+='redirectid=id\n'
    if case=='pause':row+='ignorehitpause=1\n'
    if case=='late':row=row.replace('Time=0','Time>0')
    if case=='implicit-time':row=row.replace('time=1\n','')
    if case=='duplicate':row+='time=1\n'
    if case=='another-root':row+=ROW
    if case=='retime':row+='[State 17, previously unproved trail retiming]\ntype=AfterImageTime\ntrigger1=Time=1\ntime=20\n'
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in src.namelist():
            b=src.read(name)
            if name=='Neutral/lantern.cns' and case!='control':
                text=b.decode();mark='[State 17, unreachable for actual root]\ntype=DestroySelf\ntrigger1=IsHelper\n';assert text.count(mark)==1
                text=text.replace(mark,mark+row)
                if case=='prior-trail':
                    m='[State 410, actual action exit]';assert text.count(m)==1
                    text=text.replace(m,ROW.replace('State 17','State 410').replace('time=1','time=20')+m)
                if case=='object-trail':
                    m='[State 410, first release]\ntype=Helper\n';assert text.count(m)==1
                    text=text.replace(m,m+'afterimage.time=20\n')
                b=text.encode()
            if case=='resource-gap' and name=='Neutral/lantern.air':
                b+=b'\n[Begin Action 80987]\n49132,2,0,0,3\n'
            if case=='shadowed-history' and name.endswith('/lantern.def'):
                text=b.decode();marker='[Files]';assert text.count(marker)==1;b=text.replace(marker,marker+'\nstcommon=other-history.cns').encode()
            new.writestr(name,b)
        if case=='shadowed-history':
            new.writestr('Neutral/other-history.cns','[Statedef 410]\ntype=S\nmovetype=I\nphysics=N\nanim=1810\n[State 410, shadowed alternate trail]\ntype=AfterImage\ntrigger1=Time=0\ntime=20\n')
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/base/window/prelude/policy.json'),
        '--fighter-id','NativeNeutralTrail','--visual-id','native-neutral-trail','--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
