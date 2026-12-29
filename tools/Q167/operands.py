"""Add compiled effect operands to a pinned, private normal-source inventory.
No observations, traces or external material are used in the runtime product.
"""
import json,re,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.opening_product import document,digest,wire
PIN='ad32524de97d7731e55d750b83b49409df57d253fdb07ef30fade30e7f2e3745'
def compile(data):
    if digest(data)!=PIN: raise ValueError('unreviewed source inventory')
    obj=json.loads(data)
    for b in obj['states']:
        for row in b['rows']:
            ps=dict(row['params'])
            row['operands']={}
            if row['kind'] in ('varset','varadd'):
                keys=[k for k in ps if re.fullmatch(r'f?var\(\d+\)',k)]
                assert len(keys)==1
                key=keys[0];row['operands'][key]=document(ps[key])
            elif row['kind'] in ('changeanim','changestate','posadd'):
                for k in ('value','x'):
                    if k in ps:row['operands'][k]=document(ps[k])
    return wire(obj)
if __name__=='__main__':
    source,out=map(Path,sys.argv[1:]);data=compile(source.read_bytes())
    assert data==compile(source.read_bytes()) and not out.exists() and not out.resolve().is_relative_to(ROOT)
    out.write_bytes(data);out.chmod(0o600);print(digest(data))
