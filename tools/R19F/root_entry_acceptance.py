"""Owned controlled full positive-state entry, separate from playables or private assets."""
import argparse,json,os,re,subprocess,sys,zipfile
from pathlib import Path
from root_round_host_acceptance import generate as predecessor
from component_acceptance import ROOT

def generate(out,case='valid'):
    out.mkdir(parents=True)
    shell=predecessor(out/'source')
    home=shell.parent
    domain=json.loads((home/'domain.json').read_text());domain['nativeRoundEntry']=True
    policy=json.loads((home/'integers/clock/base/policy.json').read_text());policy['binding']['clips']['idle']['action']=0
    body='''[Statedef 5900]
type=S
[State 5900, round-one owned integer range]
type=VarRangeSet
trigger1=RoundsExisted=0
first=30
last=31
value=42
[State 5900, second ordered store]
type=VarRangeSet
trigger1=1
first=30
last=30
value=12
[State 5900, own float lane]
type=VarRangeSet
trigger1=RoundsExisted=0
first=19
last=19
fvalue=23
[State 5900, return the own checked standing state]
type=ChangeState
trigger1=1
value=17
ctrl=1
'''
    if case=='effect':body=body.replace('[State 5900, second', '[State 5900, unresolved effect]\ntype=LifeSet\ntrigger1=1\nvalue=1\n[State 5900, second')
    if case=='bad-target':body=body.replace('value=17\nctrl=1','value=100\nctrl=1')
    if case=='unbound-slot':body=body.replace('last=31','last=32')
    if case=='tail':body+='[State 5900, unexpected tail]\ntype=VarSet\ntrigger1=1\nvar(31)=0\n'
    if case=='wrong-fallback':policy['binding']['clips']['idle']['action']=9000
    archive=out/'original.zip'
    with zipfile.ZipFile(home/'original.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for member in old.namelist():
            b=old.read(member)
            if member=='Neutral/lantern.cns':
                b=b.decode().replace('Anim=9000','Anim=0').rstrip()+'\n'+body
                if case!='match-clock':b=re.sub(r'GameTime>=\d+', 'Var(20)=1',b,flags=re.I)
                if case=='ungated':b=b.replace('ctrl && command=', 'command=')
                b=b.encode()
            if member=='Neutral/lantern.air':
                if case=='negative-fallback':b+=b'\n[Begin Action -2]\n1800,0,0,0,2\n'
                elif case.startswith('copy-body-'):
                    copy={'copy-body-missing':b'CoPy AcTiOn 47285', 'copy-body-self':b'COPY ACTION 0','copy-body-known':b'Copy Action 1810'}[case]
                    b+=b'\n[Begin Action 0]\n'+copy+b'  ; does not fall through to the next sprite\n1800,0,0,0,2\n'
                elif case=='copy-air':b+=b'\n[Copy Action 0,1810]\n'
                else:b+=b'\n[Begin Action 0]\n1800,0,0,0,2\n'
            new.writestr(member,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));pp=out/'policy.json';pp.write_text(json.dumps(policy));target=out/'generated'
    p=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def','--source-domain',str(dp),'--policy',str(pp),'--fighter-id','KiteOwner','--visual-id','owned-entry','--load-resources','--output',str(target)],cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if p.returncode:raise ValueError(p.stderr or p.stdout)
    return target
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--case',default='valid');a=p.parse_args();print(generate(a.out,a.case))
