"""Private synthetic controls and authorized negative source products."""
from pathlib import Path
from hashlib import sha256
import json,runpy,sys,zipfile
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import SourceInputs,archive_inputs
from mugen_importer.ordered_selection import compile_negative
Q293=runpy.run_path(str(ROOT/'tools/Q293/fixtures.py'))
wire=Q293['wire']

def fixture(out):
    Q293['fixture'](out)
    bank=json.loads((out/'bank.json').read_bytes())
    cmd='[Statedef -1]\n[State -1,x]\ntype=Null\ntrigger1=1\n'
    bank['commandSource']=sha256(cmd.encode()).hexdigest()
    b=wire(bank);(out/'negative-bank.json').write_bytes(b)
    negative='[Statedef -2]\n[State -2,b]\ntype=VarAdd\ntrigger1=1\nv=1\nvalue=var(0)\n[Statedef -3]\n[State -3,a]\ntype=VarSet\ntrigger1=1\npersistent=0\nv=0\nvalue=3\n'
    sources=SourceInputs({'x.cmd':cmd,'x.cns':negative},info={'definitionMember':'x.def','commandMember':'x.cmd','stateCompilerMembers':['x.cmd','x.cns']})
    (out/'negative.json').write_bytes(wire(compile_negative(sources,'',b,bank['archive'])))

def products(archives,engine,prior,out):
    out.mkdir(parents=True,exist_ok=True)
    with zipfile.ZipFile(prior) as z:
        for f in sorted(archives.glob('*.zip')):
            sources,air,gaps,prov=archive_inputs(f)
            if gaps:sources,air,gaps,prov=archive_inputs(f,ikemen_root=engine)
            assert not gaps
            b=z.read('products/'+f.name+'.bank.json')
            plan=compile_negative(sources,air,b,prov['zipSha256'])
            (out/(f.name+'.negative.json')).write_bytes(wire(plan))
            (out/(f.name+'.bank.json')).write_bytes(b)
            print(f.name,[(p['state'],len(p['controllers'])) for p in plan['phases']])

if __name__=='__main__':
    if len(sys.argv)==2:fixture(Path(sys.argv[1]))
    else:products(*map(Path,sys.argv[1:]))
