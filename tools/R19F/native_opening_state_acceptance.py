"""Original separate authored, stationary opening-state host corpus."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_host_acceptance import generate as opening
from component_acceptance import ROOT

INTRO='''[Statedef {number}]
type=S
movetype=I
physics=N
anim=9901

[State {number}, stationary entry]
type=VelSet
trigger1=Time=0
x=0
y=0

[State {number}, owned bank and time]
type=ChangeAnim
triggerall=var(31)=1
trigger1=Time=2
value=9902

'''
def generate(out,case='amber'):
    actor='cobalt' if case in ('cobalt','explicit-standing') else 'amber';number=701 if case=='helper-alias' else 1719 if actor=='cobalt' else 1701
    opening(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());domain['nativeOpeningState']=number
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns':
                text=data.decode();mark='[State 5900, return the own checked standing state]\ntype=ChangeState\ntrigger1=1\nvalue=0\nctrl=0';assert text.count(mark)==1
                if case!='wrong-target':text=text.replace(mark,mark.replace('value=0',f'value={number}'))
                intro=INTRO.format(number=number)
                if case=='ctrl':intro=intro.replace('anim=9901','anim=9901\nctrl=1')
                if case=='motion':intro=intro.replace('x=0','x=3')
                if case=='early-transfer':intro+=f'[State {number}, unproved early exit]\ntype=ChangeState\ntrigger1=Time=2\nvalue=0\nctrl=0\n'
                if case=='explicit-standing':text=text.replace('[Statedef 0]'+chr(10),'[Statedef 0]'+chr(10)+'anim=0'+chr(10),1)
                if case!='missing':text=text.replace('[Statedef 0]',intro+'[Statedef 0]',1)
                data=text.encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    fid='NativeIntroCobalt' if actor=='cobalt' else 'NativeIntroAmber'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/base/base/base/window/prelude/policy.json'),
        '--fighter-id',fid,'--visual-id',fid.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    # The nested policy path is the same explicit original test fixture already
    # used by the direct State 0 opening generator.
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
