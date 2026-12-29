"""Compile the authorized Terry crouching normal source product privately.
All original controller parameters remain in the private product and must not
be published; this compiler does not link combat execution or assets.
"""
from pathlib import Path
import sys,re
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document
from mugen_importer.combat_profile import split_values
STATES=(400,410,430,440)
PAYLOAD=('damage','getpower','givepower','pausetime','guard.pausetime','ground.slidetime','ground.hittime','ground.velocity','air.velocity','id','yaccel','fall','fall.recover','fall.yvelocity','fall.recovertime','air.hittime','guard.velocity','airguard.velocity','ground.cornerpush.veloff','air.cornerpush.veloff')
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'

def compile(path):
    s,a,errors,p=archive_inputs(path,act_request='1')
    if errors or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source archive')
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir)
    bodies=[];actions={}
    for n in STATES:
        b,=[x for x in selected['states'] if x['number']==n];header=dict(b['entries']);table=rows(b)
        if header.get('anim')!=str(n) or header.get('type')!='C' or len(table)!=8:raise ValueError('Unreviewed source body')
        hitdefs=[]
        for r in table:
            params=dict(r['params']);r['operands']={}
            if r['kind']=='varadd':
                keys=[k for k in params if re.fullmatch(r'f?var\(\d+\)',k)]
                if len(keys)!=1:raise ValueError('Unreviewed bank operand')
                key=keys[0];r['operands'][key]=document(params[key])
            elif r['kind']=='changestate':r['operands']['value']=document(params['value'])
            if r['kind']!='hitdef':continue
            hitdefs.append(dict(site=r['site'],payload={k:[document(v)for v in split_values(params[k])] for k in PAYLOAD if k in params}))
        if [x['site']for x in hitdefs]!=[2,3]:raise ValueError('Unreviewed HitDef sites')
        bodies.append(dict(state=n,line=b['line'],owner=b['file'],ownerSha256=ir['sourceFiles'][b['file']],header=header,rows=table,hitdefs=hitdefs))
        x,=[x for x in ir['actions'] if x['action']==n]
        t=[f['time'] for f in x['frames']]
        if not t or any(v<=0 for v in t) or x['loop_start'] is not None:raise ValueError('Unreviewed finite source AIR')
        actions[str(n)]=dict(times=t,loopStart=x['loop_start'])
    return wire(dict(format=1,archive=ARCHIVE,definition=p['definitionSha256'],states=bodies,actions=actions,
        posture='C',sourceOnly=True,dependencyClosed=False,finalLinked=False))

if __name__=='__main__':
    archive,out=map(Path,sys.argv[1:]);data=compile(archive)
    if data!=compile(archive) or out.exists() or out.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    out.write_bytes(data);out.chmod(0o600);print(digest(data))
