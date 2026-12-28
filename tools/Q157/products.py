"""Private authored walk state, source constants and pinned engine boundary map."""
from pathlib import Path
from zipfile import ZipFile
import hashlib,re,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest
def compile(archive,engine):
    s,a,err,p=archive_inputs(archive,act_request='1')
    assert not err and p['zipSha256']=='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir);body,=[x for x in selected['states']if x['number']==20]
    assert body['file'].endswith('/common_kof.cns') and body['line']==116
    header=dict(body['entries']);assert header==dict(type='S',physics='S',sprpriority='0')
    table=rows(body);assert [x['kind']for x in table]==['changestate','velset','velset','changeanim','changeanim','changestate']
    actions={}
    for n in (20,21):
        ai,=[x for x in ir['actions']if x['action']==n];assert ai['loop_start'] is None
        actions[str(n)]=[f['time'] for f in ai['frames']]
    with ZipFile(archive) as z:
        name,=[n for n in z.namelist() if n.endswith('/Constants.cns')]
        raw=z.read(name);t=raw.decode('latin1')
        values={k:float(re.search(r'^\s*'+re.escape(k)+r'\s*=\s*([^;\r\n]+)',t,re.M|re.I).group(1))for k in ('walk.fwd','walk.back','stand.friction')}
    assert values=={'walk.fwd':3.16796875,'walk.back':-3.16796875,'stand.friction':.85}
    char=(engine/'src/char.go').read_bytes();text=char.decode();assert 'c.changeState(20, -1, -1, "") // Walk' in text and 'Braking is special in that it does not require ctrl' in text
    assert 'c.setPosX(c.oldPos[0]+c.vel[0]*c.facing+pushDist, false)' in text and 'c.vel[0] *= friction' in text
    action=(engine/'data/common1.cns.zss').read_bytes();assert '[StateDef 20;' in action.decode()
    return wire(dict(format=1,archive=p['zipSha256'],definition=p['definitionSha256'],owner=body['file'],ownerSha256=ir['sourceFiles'][body['file']],line=body['line'],header=header,rows=table,actions=actions,constants=values,constantSha256=digest(raw),engineChar=digest(char),publicShadow=digest(action.replace(b'\r\n',b'\n')),dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,e,o=map(Path,sys.argv[1:]);data=compile(a,e);assert data==compile(a,e);assert not o.exists() and not o.resolve().is_relative_to(ROOT);o.write_bytes(data);o.chmod(0o600);print(digest(data))
