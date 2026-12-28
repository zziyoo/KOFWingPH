"""Extend the pinned receiver product with exact source effect lifetimes.
The generated product stays private; no original artwork is produced."""
from pathlib import Path
import sys,json,re
from zipfile import ZipFile
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import wire,digest

def compile(archive,receiver):
    original=receiver.read_bytes()
    assert digest(original)=='d281d3e6414cd3c91f87e8a642a1f9c0f2c7dca039d9425d6a10ee32e35dcb63'
    data=json.loads(original)
    s,a,err,p=archive_inputs(archive,act_request='1')
    assert not err and p['zipSha256']==data['archive']
    with ZipFile(archive) as z:
        name,=[x for x in z.namelist() if x.endswith('/Constants.cns')]
        constants=z.read(name)
        assert digest(constants)==data['constants']['ownerSha256']
        text=constants.decode('latin1')
        assert int(re.search(r'^\s*ground\.back\s*=\s*(\d+)',text,re.M|re.I).group(1))==16
        assert int(re.search(r'^\s*ground\.front\s*=\s*(\d+)',text,re.M|re.I).group(1))==15
    ir=build_ir(s,a)
    effects={}
    for n in (6000,6051):
        ac,=[x for x in ir['actions'] if x['action']==n]
        effects[str(n)]=[x['time'] for x in ac['frames']]
    assert sum(effects['6000'])==15 and sum(effects['6051'])==21 and all(x>0 for f in effects.values() for x in f)
    return wire(dict(receiverSha256=digest(original),archive=data['archive'],effects=effects))

if __name__=='__main__':
    a,r,o=map(Path,sys.argv[1:])
    v=compile(a,r);assert v==compile(a,r)
    assert not o.exists() and not o.resolve().is_relative_to(ROOT)
    o.write_bytes(v);o.chmod(0o600);print(digest(v))
