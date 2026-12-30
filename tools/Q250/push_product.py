"""Source-only, private fixed-unit aerial/ground push product.
Actual original constants and static AIR Clsn2. Never publish the output.
"""
import re,sys,zipfile
from pathlib import Path
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import wire,digest
from flight_product import ARCHIVE
def compile(path):
    s,a,missing,p=archive_inputs(path,act_request='1')
    if missing or p['zipSha256']!=ARCHIVE:raise ValueError('Unreviewed original archive')
    ir=build_ir(s,a)
    with zipfile.ZipFile(path) as z:
        c=z.read(p['dependencies']['cns']).decode('latin1')
    constants={}
    for k in ('xscale','yscale','ground.back','ground.front','air.back','air.front','height','draw.offset'):
        v=re.findall(r'^\s*'+re.escape(k)+r'\s*=([^;\r\n]+)',c,re.I|re.M)
        if len(v)!=1:raise ValueError('Unreviewed original size constant '+k)
        constants[k]=[float(x.strip()) for x in v[0].split(',')]
    for k in ('stand.sizebox','crouch.sizebox','air.sizebox','pushfactor','weight'):
        if re.search(r'^\s*'+re.escape(k)+r'\s*=',c,re.I|re.M):raise ValueError('Unreviewed override '+k)
    actions={}
    for n in (6,11,42,49):
        a,=[x for x in ir['actions'] if x['action']==n]
        r=a['collisions']
        if len(r)!=2 or r[0]['before_frame']!=0 or r[1]['before_frame']!=0 or not re.fullmatch(r'Clsn2(?:Default)?:1',r[0]['source'],re.I):raise ValueError('Unreviewed AIR geometry')
        m=re.fullmatch(r'Clsn2\[0\]\s*=\s*(-?\d+),(-?\d+),(-?\d+),(-?\d+)',r[1]['source'],re.I)
        if not m or len(a['frames'])>1 and 'default' not in r[0]['source'].lower():raise ValueError('Unreviewed AIR static box')
        actions[str(n)]=dict(box=[int(x) for x in m.groups()],times=[f['time'] for f in a['frames']])
    return wire(dict(format=1,sourceOnly=True,dependencyClosed=False,archive=ARCHIVE,definition=p['definitionSha256'],constants=constants,actions=actions))
if __name__=='__main__':
    a,b=map(Path,sys.argv[1:]);data=compile(a);assert data==compile(a) and not b.exists();b.write_bytes(data);b.chmod(0o600);print(digest(data))
