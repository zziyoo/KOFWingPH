"""Compile the authorized original jump body product privately.
The output includes exact source controller values and must not be published.
It is a source product, not a validated execution or full-character claim.
"""
import re,sys,struct,zipfile
from pathlib import Path
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document

ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
STATES=(50,55,52,53)
ACTIONS=(42,49,47,48,5)
def bits(value):return struct.unpack('<I',struct.pack('<f',float(value)))[0]
def compile(path):
    s,a,missing,p=archive_inputs(path,act_request='1')
    if missing or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed source archive')
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir);out=[]
    for n in STATES:
        b,=[x for x in selected['states'] if x['number']==n];table=rows(b);header=dict(b['entries'])
        if len(table)!={50:6,55:6,52:3,53:9}[n]:raise ValueError('Unreviewed state body')
        for r in table:
            ps=dict(r['params']);r['operands']={}
            k=r['kind']
            if k=='varset':
                keys=[x for x in ps if re.fullmatch(r'(?:sys)?var\(\d+\)',x)]
                if len(keys)!=1:raise ValueError('Unreviewed bank write')
                r['operands'][keys[0]]=document(ps[keys[0]])
            if k in ('velset','posset'):
                for x in ('x','y'):
                    if x in ps:r['operands'][x]=document(ps[x])
            if k in ('changestate','changeanim'):r['operands']['value']=document(ps['value'])
        out.append(dict(state=n,header=header,ownerSha256=ir['sourceFiles'][b['file']],rows=table))
    actions={}
    for n in ACTIONS:
        a,=[x for x in ir['actions'] if x['action']==n]
        actions[str(n)]=dict(times=[f['time'] for f in a['frames']],loopStart=a['loop_start'])
    with zipfile.ZipFile(path) as z:
        c=z.read(p['dependencies']['cns']).decode('latin1')
    values={}
    for k in ('jump.neu','jump.fwd','jump.back','yaccel'):
        v=re.findall(r'^\s*'+re.escape(k)+r'\s*=([^;\r\n]+)',c,re.I|re.M)
        if len(v)!=1:raise ValueError('Unreviewed motion constant')
        values[k]=[bits(x.strip()) for x in v[0].split(',')]
    return wire(dict(format=1,archive=ARCHIVE,definition=p['definitionSha256'],states=out,actions=actions,availableActions=sorted(set(r['action'] for r in ir['actions'])),constants=values,sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,b=map(Path,sys.argv[1:]);data=compile(a);assert data==compile(a) and not b.exists();b.write_bytes(data);b.chmod(0o600);print(digest(data))
