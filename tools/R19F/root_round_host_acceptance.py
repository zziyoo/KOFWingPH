"""Original, non-installable two-bank round bootstrap corpus; drives the whole CLI."""
import argparse,json,os,subprocess,sys,zipfile
from pathlib import Path
from root_integer_acceptance import generate as make_owned
from component_acceptance import ROOT

def generate(out,case='persistent'):
    out.mkdir(parents=True)
    base=make_owned(out/'integers','persistent').parent
    archive=out/'original.zip'
    float_policy={'default':'','zero':'floatpersistindex=0','empty':'floatpersistindex=','duplicate':'floatpersistindex=6\nfloatpersistindex=10',
                  'invalid':'floatpersistindex=mode','negative':'floatpersistindex=-1','max':'floatpersistindex=2147483647'}.get(case,'floatpersistindex=19')
    with zipfile.ZipFile(base/'original.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for member in old.namelist():
            b=old.read(member)
            if member=='Neutral/lantern.cns':
                t=b.decode().replace('intpersistindex=31','intpersistindex=31\n'+float_policy).replace('[Statedef -1]','''[State -2, own transient typed scratch]
type=VarSet
trigger1=GameTime>=4
fvar(18)=13
[State -2, own retained typed slot]
type=VarSet
trigger1=GameTime>=5
fvar(19)=17
[Statedef -1]''')
                if case=='alias':
                    t=t.replace('[State 410, source offset bank]','[State 410, noncanonical alias]\ntype=VarSet\ntrigger1=Time=0\nfvar(019)=9\n[State 410, source offset bank]')
                b=t.encode()
            new.writestr(member,b)
    domain=json.loads((base/'domain.json').read_text());domain['rootFloatSlots']=[18,19]+([24] if case=='unused' else [])
    domainpath=out/'domain.json';domainpath.write_text(json.dumps(domain));target=out/'generated'
    p=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(domainpath),'--policy',str(base/'clock'/'base'/'policy.json'),'--fighter-id','RangePilot','--visual-id','owned-round-host',
        '--load-resources','--output',str(target)],cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if p.returncode:raise ValueError(p.stderr or p.stdout)
    return target
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--out',type=Path,required=True);parser.add_argument('--case',default='persistent')
    a=parser.parse_args();print(generate(a.out,a.case))
