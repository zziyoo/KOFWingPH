"""Private source program for neutral, backward walk and guard admission."""
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]; sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs,read_sections
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document,PINS
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
def compile(path,engine):
    s,a,e,p=archive_inputs(path,act_request='1')
    if e or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source')
    for f in ('src/char.go','src/bytecode.go','src/anim.go'):
        if digest((engine/f).read_bytes())!=PINS[f]:raise ValueError('Unreviewed native source '+f)
    ir=build_ir(s,a);sel,_=select_archive_positive_states(ir);bodies=[]
    for n in (0,10,20,120,130,131):
        b,=[x for x in sel['states'] if x['number']==n]
        if b['file']!=p['dependencies']['stcommon']:raise ValueError('Foreign guard owner')
        table=rows(b)
        for r in table:
            v=dict(r['params'])
            if r['kind'] in ('changestate','changeanim'):r['effect']=document(v['value'])
            if r['kind']=='velset':r['effect']={k:document(v[k]) for k in ('x','y') if k in v}
        bodies.append(dict(state=n,header=dict(b['entries']),rows=table))
    actions={}
    for n in (0,10,11,21,120,121,130,131):
        v,=[x for x in ir['actions']if x['action']==n];actions[str(n)]=[f['time']for f in v['frames']]
    constants={}
    for sec in read_sections(s[p['dependencies']['cns']]):
        for k,v in sec.entries:
            if (sec.title,k) in {('size','attack.dist'),('velocity','walk.back'),('velocity','walk.fwd'),('movement','stand.friction'),('movement','crouch.friction')}:
                constants[k]=float(v)
    # No explicit guard-distance change in these four authored normal bodies.
    for n in (400,410,430,440):
        b,=[x for x in sel['states']if x['number']==n]
        for r in rows(b):
            if r['kind']=='attackdist' or (r['kind']=='hitdef' and any(k.startswith('guard.dist') for k,v in r['params'])):raise ValueError('Unlinked guard-distance override')
    return wire(dict(format=1,archive=ARCHIVE,ownerSha=ir['sourceFiles'][p['dependencies']['stcommon']],constantsSha=p['memberSha256'][p['dependencies']['cns']],definition=p['definitionSha256'],states=bodies,actions=actions,constants=constants,engine={k:PINS[k] for k in ('src/char.go','src/bytecode.go','src/anim.go')},sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p,e,q=map(Path,sys.argv[1:]);v=compile(p,e)
    if v!=compile(p,e)or q.exists()or q.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    q.write_bytes(v);q.chmod(0o600);print(digest(v))
