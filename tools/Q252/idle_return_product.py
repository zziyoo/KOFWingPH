"""Compile original neutral state zero for the scoped landing return.
The resulting private source product must not be committed.
"""
import sys
from pathlib import Path
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
def compile(path):
    s,a,missing,p=archive_inputs(path,act_request='1')
    if missing or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source archive')
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir)
    b,=[x for x in selected['states'] if x['number']==0]
    table=rows(b)
    if len(table)!=6:raise ValueError('Unreviewed state0')
    for r in table:
        ps=dict(r['params']);r['operands']={}
        if r['kind'] in ('changeanim','changestate'):r['operands']['value']=document(ps['value'])
        if r['kind']=='velset':
            r['operands']={k:document(ps[k]) for k in ('x','y') if k in ps}
    actions={}
    for n in (0,1,5,47,48):
        a,=[x for x in ir['actions'] if x['action']==n]
        actions[str(n)]=dict(times=[f['time'] for f in a['frames']],loopStart=a['loop_start'])
    return wire(dict(format=1,archive=ARCHIVE,definition=p['definitionSha256'],header=dict(b['entries']),ownerSha256=ir['sourceFiles'][b['file']],rows=table,actions=actions,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,b=map(Path,sys.argv[1:]);data=compile(a);assert data==compile(a) and not b.exists();b.write_bytes(data);b.chmod(0o600);print(digest(data))
