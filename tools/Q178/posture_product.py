"""Compile private owner-authored posture CNS/AIR evidence; never publish output."""
from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest

def compile(archive):
    s,a,errors,p=archive_inputs(archive,act_request='1')
    assert not errors and p['zipSha256']=='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir)
    states=[]
    for n in (10,11,12):
        b,=[x for x in selected['states'] if x['number']==n]
        assert b['file']==p['dependencies']['stcommon']
        assert ir['sourceFiles'][b['file']]=='ef7c9e4dc32b4e44e1d11dd40ae6881449380305daa28de07251f45f892fe933'
        states.append(dict(state=n,line=b['line'],header=dict(b['entries']),rows=rows(b)))
    actions={}
    for n in (6,10,11,12):
        x,=[x for x in ir['actions'] if x['action']==n]
        times=[f['time'] for f in x['frames']]
        assert x['loop_start'] is None and all(t>0 for t in times)
        actions[str(n)]=dict(times=times,loopStart=x['loop_start'])
    return wire(dict(format=1,archive=p['zipSha256'],definition=p['definitionSha256'],
        owner='Terry-KOF98',source=ir['sourceFiles'][p['dependencies']['stcommon']],
        air=p['memberSha256'][p['dependencies']['anim']],states=states,actions=actions,
        sourceOnly=True,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,d=map(Path,sys.argv[1:]);v=compile(a);assert v==compile(a)
    assert not d.exists() and not d.resolve().is_relative_to(ROOT)
    d.write_bytes(v);d.chmod(0o600);print(digest(v))
