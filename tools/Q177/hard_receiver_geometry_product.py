"""Compile source-owned late grounded reaction geometry from user-supplied original ZIP."""
from pathlib import Path
import json,runpy,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest
boxes=runpy.run_path(str(ROOT/'tools/Q159/products.py'))['boxes']
def compile(archive,hard,recovery):
    hb=hard.read_bytes();rb=recovery.read_bytes()
    assert digest(hb)=='7e71d98fa7a568c560bccdfdaadfd8476212de77ec517ced740a28404d52dcc7'
    assert digest(rb)=='d281d3e6414cd3c91f87e8a642a1f9c0f2c7dca039d9425d6a10ee32e35dcb63'
    h=json.loads(hb);r=json.loads(rb)
    s,a,err,p=archive_inputs(archive,act_request='1')
    assert not err and p['zipSha256']==r['archive']==h['archive']
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir)
    receiver,=[b for b in selected['states'] if b['number']==5001]
    assert ir['sourceFiles'][receiver['file']]==r['receiver']['ownerSha256'] and rows(receiver)==r['receiver']['rows']
    geo={}
    for n in (5002,5007):
        act,=[x for x in ir['actions'] if x['action']==n]
        times=[f['time'] for f in act['frames']]
        assert times==h['air'][str(n)] and all(f['x']==0 and f['y']==0 and not f['flip'] for f in act['frames'])
        geo[str(n)]=boxes(dict(geometry=act['collisions'],times=times))
        assert all(not f['attack'] and len(f['hurt'])==2 for f in geo[str(n)])
    assert geo['5002'][0]['hurt']==[[-20,-72,19,-1],[-56,-100,-1,-53]]
    return wire(dict(format=1,archive=p['zipSha256'],recovery=digest(rb),hardReceiver=digest(hb),geometry=geo,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,h,r,o=map(Path,sys.argv[1:]);v=compile(a,h,r);assert v==compile(a,h,r)
    assert not o.exists() and not o.resolve().is_relative_to(ROOT)
    o.write_bytes(v);o.chmod(0o600);print(digest(v))
