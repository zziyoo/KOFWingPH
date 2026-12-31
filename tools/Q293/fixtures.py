"""Synthetic controls and private source-role selector products."""
from pathlib import Path
from hashlib import sha256
import json
import sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import SourceInputs,archive_inputs
from mugen_importer.command_bank import ENGINE,INPUT_PIN,COMPILER_PIN,compile_steps,compile_bank
from mugen_importer.ordered_selection import compile_selection

def wire(data):
    return json.dumps(data,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode()

def fixture(out):
    out.mkdir(parents=True,exist_ok=True)
    initial='[Statedef -1]\n'
    rows='''[State -1, gated unsupported]
type = ChangeState
triggerall = 0
trigger1 = random
value = 999
[State -1, near]
type = ChangeState
triggerall = command = "a"
triggerall = !var(59)
triggerall = statetype = S
trigger1 = ctrl
trigger1 = p2bodydist x < 20
trigger2 = stateno = 999
value = 205
[State -1, far]
type = ChangeState
triggerall = command = "a"
triggerall = !var(59)
trigger1 = ctrl
value = 200
'''
    source=initial+rows
    steps,order=compile_steps('a',{})
    bank=dict(schema='source-command-bank-v1',engine=ENGINE,inputSource=INPUT_PIN,compilerSource=COMPILER_PIN,
              archive='0'*64,commandSource=sha256(source.encode()).hexdigest(),legacy=True,remap={},commonSource=None,
              commands=[dict(name='a',line=1,origin='character',raw='a',time=15,stepTime=15,autoGreater=True,
                             rawBuffer=1,buffer=1,hitpause=True,pauseEnd=True,shared=True,steps=steps,order=order)])
    b=wire(bank);(out/'bank.json').write_bytes(b)
    d=compile_selection(SourceInputs({'x.cmd':source},info={'commandMember':'x.cmd'}),'',b,bank['archive'])
    (out/'selection.json').write_bytes(wire(d))
    # Mutate the compiled synthetic first condition: native evaluates the RHS
    # of a boolean expression inside a controller even when LHS is false.
    from mugen_importer.expressions import parse_expression
    d['controllers'][0]['all']=[parse_expression('0 && random').document()]
    (out/'eager.json').write_bytes(wire(d))
    d['controllers'][0]['all']=[parse_expression('facing != enemynear,facing').document()]
    d['controllers'][0]['groups']=[[parse_expression('1').document()]]
    d['controllers'][0]['effect']={'kind':'varset','index':parse_expression('58').document(),'value':parse_expression('3').document()}
    d['controllers'][1]['all'].append(parse_expression('var(58)=3').document())
    (out/'redirect.json').write_bytes(wire(d))

def products(archives,engine,out):
    out.mkdir(parents=True,exist_ok=True)
    for f in sorted(archives.glob('*.zip')):
        if f.name.startswith('NewKOF'):continue
        src,air,_,prov=archive_inputs(f)
        b=wire(compile_bank(f,engine,True))
        d=compile_selection(src,air,b,prov['zipSha256'])
        (out/(f.name+'.bank.json')).write_bytes(b)
        (out/(f.name+'.selection.json')).write_bytes(wire(d))
        print(f.name,len(d['controllers']),sum(bool(r['gap']) for r in d['controllers']))

if __name__=='__main__':
    if len(sys.argv)==2:fixture(Path(sys.argv[1]))
    else:products(*map(Path,sys.argv[1:]))
