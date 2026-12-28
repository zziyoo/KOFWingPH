"""Extend the reviewed Q145 private product with actual Q139 mode rows."""
from pathlib import Path
import sys,json
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q145'))
from products import build,compile_body
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_tail import compile_tail
from mugen_importer.opening_modes import compile_modes
from mugen_importer.opening_product import digest,wire,document
def compile_mode(r):
    p=dict(r['params']);k=r['kind'];q=compile_body(r)
    if k in ('explod','modifyexplod'):
        e=q['effect'] if k=='explod' else dict(id=document(p['id']))
        e['scale']=[document(x) for x in p.get('scale','1,1').split(',')]
        assert len(e['scale'])==2
        if k=='explod':
            e['position']=[document(x) for x in p['pos'].split(',')]
            assert len(e['position'])==2 and p['postype'].lower() in ('left','right')
        q['effect']=e
    elif k=='removeexplod':
        q['effect']={'id':document(p.get('id','-1'))}
    return q
def extend(archive,engine):
    b,parts=build(archive,engine)
    assert digest(b)=='88164c1cdf22a956d2d18a2fac5c5069d63d207279c008a30e219174adafecef'
    s,a,g,p=archive_inputs(archive,act_request='1');assert not g
    ir=build_ir(s,a);tail=compile_tail(ir,parts['opening'],parts['prefix'],engine)
    mode=compile_modes(ir,tail,digest(tail),engine,p['zipSha256'])
    assert digest(mode)=='1ed909ac1b48ca9d8421c56fdefc8e8bfd4038554b3241754a70492b7d2544a1'
    base=json.loads(b);m=json.loads(mode)
    assert m['creators']==base['creators'][-2:]
    base['format']=2;base['base']=digest(b);base['mode']=digest(mode)
    base['bodies'] += [dict(state=x['state'],ownerSha256=x['ownerSha256'],header=x['header'],rows=[compile_mode(r)for r in x['rows']])for x in m['bodies']]
    return wire(base)
if __name__=='__main__':
    archive,engine,out=map(Path,sys.argv[1:])
    out=out.resolve();assert not out.exists() and not any(out.is_relative_to(x.resolve())for x in (HERE.parents[1],archive.parent,engine))
    b=extend(archive,engine);assert b==extend(archive,engine)
    out.write_bytes(b);out.chmod(0o600);print(digest(b))
