"""Privately compile the authenticated source's four ordered crouch selectors.
This is deliberately not a public copy of the original command scripts."""
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import rows,wire,digest
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
def compile(path):
    s,a,e,p=archive_inputs(path,act_request='1')
    if e or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed archive')
    ir=build_ir(s,a)
    b,=[x for x in ir['states']if x['number']==-1]
    table=rows(b)
    chosen=table[74:78]
    if len(table)!=236 or [r['kind']for r in chosen]!=['changestate']*4 or [int(dict(r['params'])['value'])for r in chosen]!=[400,410,430,440]:raise ValueError('Unreviewed selector order')
    return wire(dict(format=1,archive=ARCHIVE,definition=p['definitionSha256'],owner=b['file'],ownerSha256=ir['sourceFiles'][b['file']],sites=chosen,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    src,dest=map(Path,sys.argv[1:]);data=compile(src)
    if data!=compile(src) or dest.exists() or dest.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic product required')
    dest.write_bytes(data);dest.chmod(0o600);print(digest(data))
