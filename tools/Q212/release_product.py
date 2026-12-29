"""Private authored guard hold/release bodies and AIR slots."""
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
def compile(path):
    s,a,e,p=archive_inputs(path,act_request='1')
    if e or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source')
    ir=build_ir(s,a);sel,_=select_archive_positive_states(ir);bodies=[]
    for n in (130,131,140):
        b,=[x for x in sel['states']if x['number']==n]
        if b['file']!=p['dependencies']['stcommon']:raise ValueError('Foreign guard owner')
        table=rows(b)
        for r in table:
            if r['kind']in ('changestate','changeanim'):r['effect']=document(dict(r['params'])['value'])
        bodies.append(dict(state=n,header=dict(b['entries']),rows=table))
    actions={}
    for n in (130,131,140,141,150,151):
        v,=[x for x in ir['actions']if x['action']==n];actions[str(n)]=[f['time']for f in v['frames']]
    return wire(dict(format=1,archive=ARCHIVE,ownerSha=ir['sourceFiles'][p['dependencies']['stcommon']],definition=p['definitionSha256'],states=bodies,actions=actions,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p,q=map(Path,sys.argv[1:]);v=compile(p)
    if v!=compile(p)or q.exists()or q.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    q.write_bytes(v);q.chmod(0o600);print(digest(v))
