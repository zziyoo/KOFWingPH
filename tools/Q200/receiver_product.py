"""Private owner-authored hitshake states and narrow source normal reaction metadata."""
import sys,re,zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
STATES=(150,152,5000,5070)
def compile(path):
    s,a,e,p=archive_inputs(path,act_request='1')
    if e or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source')
    with zipfile.ZipFile(path)as z:definition=z.read(p['definition']).decode('cp932',errors='replace')
    if re.findall(r'^\s*mugenversion\s*=\s*([\d.]+)\s*(?:;|$)',definition,re.M|re.I)!=['1.0']:raise ValueError('Foreign Mugen version')
    ir=build_ir(s,a);sel,_=select_archive_positive_states(ir);bodies=[]
    for n in STATES:
        b,=[x for x in sel['states']if x['number']==n];table=rows(b)
        if b['file']!=p['dependencies']['stcommon']:raise ValueError('Foreign receiver state owner')
        for r in table:
            v=dict(r['params'])
            if r['kind']in('changeanim','changestate'):r['effect']=document(v['value'])
        bodies.append(dict(state=n,header=dict(b['entries']),rows=table))
    hit=[]
    for n in (400,410,430,440):
        b,=[x for x in sel['states']if x['number']==n];r=rows(b)[2];h=dict(r['params'])
        if r['kind']!='hitdef'or 'guard.hittime'in h or 'forcestand'in h or 'forcecrouch'in h or 'fall.animtype'in h:raise ValueError('Foreign HitDef reaction defaults')
        hit.append(dict(state=n,ground=h['ground.type'].lower(),anim=h['animtype'].lower(),airAnim=h['air.animtype'].lower(),airHitTime=int(h['air.hittime']),fall=int(h.get('fall','0'))==1))
    actions={}
    for n in (150,151,5000,5002,5010,5070):
        b,=[x for x in ir['actions']if x['action']==n]
        actions[str(n)]=[f['time']for f in b['frames']]
    return wire(dict(format=1,archive=ARCHIVE,ownerSha=ir['sourceFiles'][p['dependencies']['stcommon']],definition=p['definitionSha256'],states=bodies,attacks=hit,actions=actions,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p,q=map(Path,sys.argv[1:]);v=compile(p)
    if v!=compile(p)or q.exists()or q.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    q.write_bytes(v);q.chmod(0o600);print(digest(v))
