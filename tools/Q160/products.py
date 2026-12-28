"""Private original reserve observer successor definitions; no assets emitted."""
from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/MugenImporter'),str(ROOT/'tools/Q145')]
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest
import importlib.util
spec=importlib.util.spec_from_file_location("q145products",ROOT/'tools/Q145/products.py')
mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)
def compile(archive):
    s,a,errors,p=archive_inputs(archive,act_request='1');assert not errors
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir)
    states=[]
    for n in (9901,9902):
        b,=[x for x in selected['states']if x['number']==n]
        assert b['file'].endswith('/Member.cns') and not b['entries']
        r=[mod.compile_body(x) for x in rows(b)]
        assert len(r)==15
        states.append(dict(state=n,ownerSha256=ir['sourceFiles'][b['file']],line=b['line'],rows=r))
    return wire(dict(format=1,archive=p['zipSha256'],states=states,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,o=map(Path,sys.argv[1:]);v=compile(a);assert v==compile(a) and not o.exists() and not o.resolve().is_relative_to(ROOT);o.write_bytes(v);o.chmod(0o600);print(digest(v))
