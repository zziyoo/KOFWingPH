"""Private authored opening motion and grounded push authority."""
import sys,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs,read_sections
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.state200 import collision_boxes
from mugen_importer.opening_product import rows,wire,digest,document,PINS
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
def compile(path,engine):
    s,a,e,p=archive_inputs(path,act_request='1')
    if e or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source')
    for f in ('src/char.go','src/bytecode.go','src/anim.go','src/system.go'):
        if digest((engine/f).read_bytes())!=PINS[f]:raise ValueError('Unreviewed native source '+f)
    ip=(engine/'src/input.go').read_bytes()
    input_pin='8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'
    if digest(ip)!=input_pin:raise ValueError('Unreviewed physical input enum')
    if not re.search(r'IB_PU InputBits = 1 << iota\s+IB_PD\s+IB_PL\s+IB_PR',ip.decode()):raise ValueError('Foreign physical input bit order')
    ir=build_ir(s,a);sel,_=select_archive_positive_states(ir);bodies=[]
    for n in (0,10,11,20):
        b,=[x for x in sel['states']if x['number']==n]
        if b['file']!=p['dependencies']['stcommon']:raise ValueError('Foreign motion source owner')
        table=rows(b)
        for r in table:
            v=dict(r['params'])
            if r['kind'] in ('changestate','changeanim'):r['effect']=document(v['value'])
            if r['kind']=='velset':r['effect']={k:document(v[k]) for k in ('x','y') if k in v}
        bodies.append(dict(state=n,header=dict(b['entries']),rows=table))
    actions={};hurt={}
    for n in (0,10,11,20,21):
        v,=[x for x in ir['actions']if x['action']==n];actions[str(n)]=[f['time']for f in v['frames']]
        if v['loop_start']is not None:raise ValueError('Unreviewed AIR loop')
        hurt[str(n)]=collision_boxes(v,2,normalize_edges=True)
    constants={}
    wanted={('size','ground.front'),('size','ground.back'),('size','height'),('size','attack.dist'),('size','xscale'),('size','yscale'),('velocity','walk.back'),('velocity','walk.fwd'),('movement','stand.friction'),('movement','crouch.friction')}
    forbidden={'stand.sizebox','crouch.sizebox','weight','pushfactor'}
    for sec in read_sections(s[p['dependencies']['cns']]):
        for k,v in sec.entries:
            if (sec.title,k) in wanted:constants[k]=float(v)
            if sec.title=='size' and k in forbidden:raise ValueError('Unlinked size/push override')
    if constants.get('xscale')!=1 or constants.get('yscale')!=1:raise ValueError('Unreviewed local scale')
    native=(engine/'src/char.go').read_text()
    weight=re.search(r'cs\.weight\s*=\s*(\d+)',native);factor=re.search(r'cs\.pushfactor\s*=\s*(\d+)',native)
    if not weight or not factor:raise ValueError('missing native size defaults')
    constants['weight']=int(weight.group(1));constants['pushfactor']=int(factor.group(1))
    return wire(dict(format=1,archive=ARCHIVE,ownerSha=ir['sourceFiles'][p['dependencies']['stcommon']],constantsSha=p['memberSha256'][p['dependencies']['cns']],definition=p['definitionSha256'],states=bodies,actions=actions,hurt=hurt,constants=constants,engine={**{k:PINS[k]for k in ('src/char.go','src/bytecode.go','src/anim.go','src/system.go')},'src/input.go':input_pin},physicalBits={'up':1,'down':2,'left':4,'right':8},sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    p,e,q=map(Path,sys.argv[1:]);v=compile(p,e)
    if v!=compile(p,e)or q.exists()or q.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    q.write_bytes(v);q.chmod(0o600);print(digest(v))
