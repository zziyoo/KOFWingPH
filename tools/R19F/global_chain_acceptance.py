"""Generate only from the owned F9 CNS/AIR, then exercise actual MatchSessions. No scene/Windows claims."""
import argparse,json,subprocess,sys,tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import compile_character

def generate(out, *, object_clock=False):
    fix=ROOT/'tests/fixtures/r19-f9';src=(fix/'chain.cns').read_text();air=(fix/'global.air').read_text()
    policy=json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())
    domain=json.loads((fix/'domain.json').read_text())
    if object_clock:
        # An alternate owned source fixture; never patch an emitted sidecar.
        marker='stateno=801\nkeyctrl=1'
        assert src.count(marker)==1
        src=src.replace(marker,marker+'\npausemovetime=2\nsupermovetime=1')
    # This variant applies a second source-authored payload in the same action
    # and resets the contact epoch once. Never manipulate live hit/HP state.
    first=src.split('[State 188, dynamic attack]',1)[1].split('[State 188, return control]',1)[0]
    second=first.replace('trigger1=time=1','trigger1=time=4').replace('7+var(8)+var(7)+(helper(61),var(2))','4+var(8)').replace('(helper(61),var(2)),var(8)+var(7)-2','1,2')
    multi=src.replace('[State 188, return control]','[State 188, next contact]\ntype=MoveHitReset\ntrigger1=time=4\n[State 188, second activation]'+second+'[State 188, return control]')
    for tag,code in {
        'canonical':src, 'multi':multi,
        'missing':src.replace('trigger1=numhelper(61)=0','trigger1=gametime>=80 && numhelper(61)=0'),
        'ambiguous':src.replace('trigger1=numhelper(61)=0','trigger1=numhelper(61)<2'),
        'closed':src.replace('triggerall=var(8)=5','triggerall=var(8)=4'),
    }.items():
        f,b,r=compile_character({'owned-chain.cns':code},air,policy,'F6Owned','f6-owned',source_domain=domain)
        assert not r['gaps'] and r['coverage']['linked']==[181,188] and r['coverage']['objectDependencyClosed']==[801,802],r['gaps']
        folder=out/tag;folder.mkdir(parents=True,exist_ok=False)
        for name,body in [('fighter.json',f),('binding.json',b),('source-object-plan.json',r['sourceObjectPlan'])]:
            (folder/name).write_text(json.dumps(body,separators=(',',':')),encoding='utf-8')

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--dotnet',default='dotnet');parser.add_argument('--out',type=Path)
    parser.add_argument('--object-clock',action='store_true',help='exercise the F10 source-authored Helper budgets')
    args=parser.parse_args()
    out=args.out if args.out else Path(tempfile.mkdtemp(prefix='newkof-f9-authored-'))
    generate(out,object_clock=args.object_clock)
    subprocess.run([args.dotnet,'run','--project',str(ROOT/'tools/R19F/CombatObjectReplay'),'--',str(out/'canonical'),'--f10' if args.object_clock else '--f9'],check=True)
if __name__=='__main__':main()
