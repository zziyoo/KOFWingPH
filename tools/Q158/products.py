"""Private exact selected Terry normal body and no-overlap geometry product."""
from pathlib import Path
from zipfile import ZipFile
import re,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document,PINS
from mugen_importer.combat_profile import split_values

def compile(archive,engine,opening):
    s,a,err,p=archive_inputs(archive,act_request='1')
    assert not err and p['zipSha256']=='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
    for name,pin in PINS.items():assert digest((engine/name).read_bytes())==pin
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir);b,=[x for x in selected['states'] if x['number']==200]
    assert b['file'].endswith('/Terry-N.cns') and b['line']==15
    header=dict(b['entries']);assert header==dict(type='S',movetype='A',physics='N',juggle='0',velset='0,0',ctrl='0',anim='200',poweradd='0',sprpriority='2',facep2='1')
    table=rows(b);assert [r['kind'] for r in table]==['playsnd','playsnd','hitdef','hitdef','varadd','varadd','statetypeset','changestate']
    names=('damage','getpower','givepower','pausetime','guard.pausetime','ground.slidetime','ground.hittime','ground.velocity','air.velocity','id','yaccel')
    hp=dict(table[2]['params']);payload={k:[document(x) for x in split_values(hp[k])] for k in names}
    actions={}
    for n in (0,1,200):
        ac,=[x for x in ir['actions'] if x['action']==n];assert ac['loop_start'] is None
        actions[str(n)]={'times':[f['time'] for f in ac['frames']], 'geometry':ac['collisions']}
    with ZipFile(archive) as z:
        name,=[n for n in z.namelist() if n.endswith('/Constants.cns')];raw=z.read(name);text=raw.decode('latin1');dist=int(re.search(r'^\s*attack\.dist\s*=\s*(\d+)',text,re.M|re.I).group(1))
    assert dist==230
    import json
    o=json.loads(opening.read_bytes());r=next(x for x in o['negative'] if x['state']==-1)['rows'];assert r[66]['kind']==r[67]['kind']=='changestate' and dict(r[66]['params'])['value']=='205' and dict(r[67]['params'])['value']=='200'
    # Negative-one rows are already in the exact opening pin; do not duplicate them.
    return wire(dict(format=1,archive=p['zipSha256'],definition=p['definitionSha256'],owner=b['file'],ownerSha256=ir['sourceFiles'][b['file']],line=b['line'],header=header,rows=table,payload=payload,actions=actions,guardDist=dist,constantSha256=digest(raw),engine=PINS,opening=digest(opening.read_bytes()),selectSite=67,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,e,p,o=map(Path,sys.argv[1:]);data=compile(a,e,p);assert data==compile(a,e,p);assert not o.exists() and not o.resolve().is_relative_to(ROOT);o.write_bytes(data);o.chmod(0o600);print(digest(data))
