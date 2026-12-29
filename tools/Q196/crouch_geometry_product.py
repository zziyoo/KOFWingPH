"""Compile scoped original Terry AIR rectangles to a private authenticated product."""
import sys,re,zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.state200 import collision_boxes
from mugen_importer.opening_product import wire,digest
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
ATTACK=(400,410,430,440)
PEER=(0,10,11,21,120,121,130,131,140,141,150,151,5002,5007,5010,5015,5070)
def compile(path):
    s,a,e,p=archive_inputs(path,act_request='1')
    if e or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source')
    constants=s[p['dependencies']['cns']]
    for key in ('xscale','yscale'):
        values=re.findall(r'^\s*'+key+r'\s*=\s*([\d.]+)\s*(?:;|$)',constants,re.M|re.I)
        if len(values)!=1 or float(values[0])!=1:raise ValueError('Unreviewed source scale')
    with zipfile.ZipFile(path)as z:
        definition=z.read(p['definition']).decode('cp932',errors='replace')
    coord=re.findall(r'^\s*localcoord\s*=\s*(\d+)\s*(?:;|$)',definition,re.M|re.I)
    if coord!=['320']:raise ValueError('Foreign local coordinate')
    ir=build_ir(s,a);out={}
    for ident in sorted(set(ATTACK+PEER)):
        x,=[a for a in ir['actions']if a['action']==ident]
        times=[f['time']for f in x['frames']]
        b1,b2=(collision_boxes(x,g,normalize_edges=True)for g in (1,2))
        if not times or any(t<=0 and not (i==len(times)-1 and t==-1)for i,t in enumerate(times)) or x['loop_start']is not None:raise ValueError('Unreviewed displayed AIR')
        out[str(ident)]=dict(times=times,attack=b1,hurt=b2)
    return wire(dict(format=1,archive=ARCHIVE,air=p['memberSha256'][p['dependencies']['anim']],definition=p['definitionSha256'],
        localcoord=320,scale=[1,1],actions=out,attackActions=list(ATTACK),receiverActions=list(PEER),geometryOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p,q=map(Path,sys.argv[1:]);v=compile(p)
    if v!=compile(p) or q.exists()or q.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic product required')
    q.write_bytes(v);q.chmod(0o600);print(digest(v))
