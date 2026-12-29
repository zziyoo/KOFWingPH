"""Private original-source AIR clocks for standing Hard high-hit reaction and spark clock."""
from pathlib import Path
import sys,json
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest
def compile(archive,recovery):
    old=recovery.read_bytes()
    assert digest(old)=='d281d3e6414cd3c91f87e8a642a1f9c0f2c7dca039d9425d6a10ee32e35dcb63'
    prior=json.loads(old)
    s,a,err,p=archive_inputs(archive,act_request='1')
    assert not err and p['zipSha256']==prior['archive']
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir)
    state,=[b for b in selected['states'] if b['number']==5001]
    assert ir['sourceFiles'][state['file']]==prior['receiver']['ownerSha256'] and rows(state)==prior['receiver']['rows']
    actions={}
    for n in (5002,5007,6001):
        action,=[x for x in ir['actions'] if x['action']==n]
        actions[str(n)]=[f['time'] for f in action['frames']]
    assert actions['5002']==[1,2] and actions['5007']==[4,5,-1] and sum(actions['6001'])==15
    return wire(dict(format=1,archive=p['zipSha256'],recovery=digest(old),air=actions,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,r,o=map(Path,sys.argv[1:])
    result=compile(a,r);assert result==compile(a,r)
    assert not o.exists() and not o.resolve().is_relative_to(ROOT)
    o.write_bytes(result);o.chmod(0o600);print(digest(result))
