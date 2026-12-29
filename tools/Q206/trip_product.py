"""Private authenticated authored 5071 flight and original trip HitDef inputs."""
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document
from mugen_importer.combat_profile import split_values
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
def compile(path):
    s,a,e,p=archive_inputs(path,act_request='1')
    if e or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source')
    ir=build_ir(s,a);sel,_=select_archive_positive_states(ir);b,=[x for x in sel['states']if x['number']==5071]
    if b['file']!=p['dependencies']['stcommon']:raise ValueError('Foreign receiver owner')
    table=rows(b)
    for r in table:
        if r['kind']=='veladd':r['effect']=document(dict(r['params'])['y'])
    v,=[x for x in sel['states']if x['number']==440];h=rows(v)[2];params=dict(h['params'])
    if h['kind']!='hitdef' or params['ground.type'].lower()!='trip' or params.get('fall')!='1':raise ValueError('Foreign trip source')
    ground=[document(x)for x in split_values(params['ground.velocity'])];air=[document(x)for x in split_values(params['air.velocity'])]
    if ground!=air or len(ground)!=2:raise ValueError('Foreign trip vector')
    action,=[x for x in ir['actions']if x['action']==5070]
    return wire(dict(format=1,archive=ARCHIVE,ownerSha=ir['sourceFiles'][p['dependencies']['stcommon']],definition=p['definitionSha256'],state=5071,header=dict(b['entries']),rows=table,action=[f['time']for f in action['frames']],hit=dict(state=440,velocity=ground,airHitTime=int(params['air.hittime']),yaccel=float(params['yaccel'])),sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p,q=map(Path,sys.argv[1:]);v=compile(p)
    if v!=compile(p)or q.exists()or q.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    q.write_bytes(v);q.chmod(0o600);print(digest(v))
