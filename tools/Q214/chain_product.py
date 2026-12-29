"""Private source HitDef guard velocity authority for receiver chain linking."""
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
    ir=build_ir(s,a);sel,_=select_archive_positive_states(ir);attacks=[]
    for n in (400,410,430,440):
        b,=[x for x in sel['states']if x['number']==n];h=rows(b)[2]
        if h['kind']!='hitdef':raise ValueError('Foreign source')
        v=dict(h['params']);g=[document(x)for x in split_values(v['ground.velocity'])];guard=None if 'guard.velocity'not in v else document(split_values(v['guard.velocity'])[0]);attacks.append(dict(state=n,owner=b['file'],ground=g,guard=guard))
    return wire(dict(format=1,archive=ARCHIVE,definition=p['definitionSha256'],attacks=attacks,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p,q=map(Path,sys.argv[1:]);v=compile(p)
    if v!=compile(p)or q.exists()or q.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    q.write_bytes(v);q.chmod(0o600);print(digest(v))
