"""Private authored standing product, preserving native CNS winner."""
from pathlib import Path
import sys,json,hashlib
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,document
from mugen_importer.common_states import PIN,FILE
def sha(b):return hashlib.sha256(b).hexdigest()
def compile(archive,engine):
    sources,air,errors,prov=archive_inputs(archive,act_request='1')
    assert not errors and prov['zipSha256']=='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
    for name,pin in PIN.items():assert sha((engine/name).read_bytes().replace(b'\r\n',b'\n'))==pin
    ir=build_ir(sources,air);selected,_=select_archive_positive_states(ir)
    body,=[x for x in selected['states']if x['number']==0]
    assert body['file'].endswith('/common_kof.cns') and body['line']==30
    assert '[StateDef 0;' in (engine/FILE).read_text()  # authored declaration shadows public candidate
    assert dict(body['entries'])==dict(type='S',physics='S',sprpriority='0')
    table=[]
    for row in rows(body):
        k=row['kind'];p=dict(row['params']);eff=None
        if k in ('changeanim','changestate'):eff=dict(value=document(p['value']))
        elif k=='velset':eff={axis:document(p[axis]) for axis in ('x','y')}
        elif k=='afterimage':eff=dict(time=document(p['time']))
        table.append({**row,'effect':eff})
    assert [r['kind']for r in table]==['changeanim','velset','changestate','destroyself','afterimage','turn']
    actions={}
    for id in (0,1,5):
        action,=[x for x in ir['actions']if x['action']==id]
        assert action['loop_start'] is None
        actions[str(id)]=[f['time']for f in action['frames']]
    return json.dumps(dict(format=1,archive=prov['zipSha256'],definition=prov['definitionSha256'],owner=body['file'],ownerSha256=ir['sourceFiles'][body['file']],line=body['line'],header=dict(body['entries']),publicShadow=PIN[FILE],actions=actions,rows=table,dependencyClosed=False,finalLinked=False),ensure_ascii=False,separators=(',',':')).encode()
if __name__=='__main__':
    archive,engine,out=map(Path,sys.argv[1:]);data=compile(archive,engine);assert data==compile(archive,engine)
    assert not out.exists()and not out.resolve().is_relative_to(ROOT)
    out.write_bytes(data);out.chmod(0o600);print(sha(data))
