"""Private source-linked 8100 product; no source bytes are published."""
from pathlib import Path
import sys,json,hashlib
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document
def compile(archive,root):
    source,air,errors,prov=archive_inputs(archive,act_request='1')
    assert not errors and prov['zipSha256']=='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
    ir=build_ir(source,air);selected,_=select_archive_positive_states(ir)
    body,=[x for x in selected['states'] if x['number']==8100]
    assert body['file'].endswith('/Helper.cns') and body['line']==1736
    header=dict(body['entries']);assert header==dict(type='A',movetype='I',physics='N',anim='9999',velset='0,0',poweradd='0',ctrl='0',sprpriority='-2')
    table=rows(body);assert len(table)==3 and [r['kind'] for r in table]==['assertspecial','bindtoroot','changestate']
    action,=[x for x in ir['actions'] if x['action']==9999];assert action['loop_start'] is None and len(action['frames'])==1 and action['frames'][0]['time']==1
    r=root.read_bytes();assert digest(r)=='e90ccaa2e1e3672a757b90efddb78544a00834da477cddacecd723abf0f3f83e'
    creator=json.loads(r)['rows'][135];assert creator['kind']=='helper' and dict(creator['params'])['stateno']=='8100'
    hud,=[x for x in selected['states'] if x['number']==7530]
    assert hud['file']==body['file']
    hud_header=dict(hud['entries'])
    assert hud_header==dict(type='A',ctrl='0',anim='9999',velset='0,0',movetype='I',physics='N',sprpriority='10')
    hud_rows=[]
    for row in rows(hud):
        k=row['kind'];p=dict(row['params']);effect=None
        if k=='varset':
            assert row['site']==0 and p=={'var(1)':'Root,var(40)'}
            effect=dict(slot=1,**{"float":False},value=document(p['var(1)']))
        elif k=='removeexplod':effect=dict(id=document(p.get('id','-1')))
        hud_rows.append({**row,'effect':effect})
    hud_creator=json.loads(r)['rows'][26]
    assert hud_creator['kind']=='helper' and dict(hud_creator['params'])['stateno']=='7530'
    return wire(dict(format=1,archive=prov['zipSha256'],definition=prov['definitionSha256'],owner=body['file'],ownerSha256=ir['sourceFiles'][body['file']],line=body['line'],header=header,rows=table,air=[f['time'] for f in action['frames']],creator=creator,hud=dict(state=7530,line=hud["line"],header=hud_header,rows=hud_rows,creator=hud_creator),root=digest(r),dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    archive,root,out=map(Path,sys.argv[1:]);data=compile(archive,root);assert data==compile(archive,root)
    assert not out.exists() and not out.resolve().is_relative_to(ROOT)
    out.write_bytes(data);out.chmod(0o600);print(digest(data))
