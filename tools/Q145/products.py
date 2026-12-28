"""Private reviewed opening Helper body/creator source bundle."""
from pathlib import Path
import sys,json,re
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parents[1]/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,rows,document,wire,digest
from mugen_importer.opening_negative import compile_prefix
from mugen_importer.opening_menu import compile_menu
from mugen_importer.opening_actor import compile_actor
from mugen_importer.opening_command import compile_command
from mugen_importer.opening_reserve import compile_reserve

def compile_body(r):
    p=dict(r['params']);assert len(p)==len(r['params'])
    kind=r['kind'];effect=None
    if kind in ('varset','varadd','parentvarset','parentvaradd'):
        fields={k:v for k,v in p.items() if k not in ('persistent','ignorehitpause')}
        assert len(fields)==1
        key,raw=next(iter(fields.items()));m=re.fullmatch(r'(f?var)\((\d+)\)',key);assert m
        effect={'slot':int(m[2]),'float':m[1]=='fvar','value':document(raw)}
    elif kind in ('posset','posadd'):effect={k:document(p[k])for k in ('x','y') if k in p}
    elif kind in ('explod','removeexplod') and ('id'in p) and (kind=='removeexplod' or 'anim'in p):
        effect={'id':document(p['id'])}
        if kind=='explod':effect['animation']=document(p['anim'])
    elif kind in ('assertspecial','nothitby','playsnd','turn','ctrlset','destroyself'):
        effect={}
    return {**r,'effect':effect}

def build(archive,engine):
    s,a,g,p=archive_inputs(archive,act_request='1');assert not g
    ir=build_ir(s,a);opening=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
    prefix=compile_prefix(ir,opening,engine,s.sprite_source);menu=compile_menu(ir,prefix,opening,engine)
    actor=compile_actor(ir,opening,prefix,menu,engine);cmd=compile_command(ir,prefix,opening,actor,engine)
    reserve=compile_reserve(ir,actor,engine,p['zipSha256'])
    pr=json.loads(prefix);m=json.loads(menu);c=json.loads(cmd);rv=json.loads(reserve)
    selected={b['state']:b for b in pr['helpers']}
    assert selected[7600]==m['body'] and selected[99999]['rows']==c['commandBody']['rows'] and selected[9900]['rows']==rv['body']['rows']
    b2=next(x for x in json.loads(opening)['negative'] if x['state']==-2)
    creators=[b2['rows'][i] for i in (14,15,16,18,19,20)]
    assert creators[1]==m['creator'] and creators[2]==c['creators'][0] and creators[3]==rv['creator']
    for r,n in zip(creators,(40000,7600,99999,9900,7500,7510)):
        p2=dict(r['params']);assert r['kind']=='helper' and int(p2['id'])==int(p2['stateno'])==n
    bodies=[]
    for n in (40000,7600,99999,9900):
        b=selected[n];bodies.append({'state':n,'ownerSha256':b['ownerSha256'],'header':b['header'],'rows':[compile_body(r)for r in b['rows']]})
    bundle=wire(dict(format=1,archive=pr['archive'],opening=digest(opening),prefix=digest(prefix),menu=digest(menu),
        command=digest(cmd),reserve=digest(reserve),native=json.loads(opening)['native'],creators=creators,bodies=bodies,
        menuCommands=m['commands'],commandNames=sorted({x['name']for x in c['definitions']}),dependencyClosed=False,finalLinked=False))
    return bundle,dict(opening=opening,prefix=prefix,menu=menu,actor=actor,command=cmd,reserve=reserve)

if __name__=='__main__':
    archive,engine,out=map(Path,sys.argv[1:]);out=out.resolve()
    assert not out.exists() and not any(out.is_relative_to(x.resolve())for x in (HERE.parents[1],archive.parent,engine))
    b,parts=build(archive,engine);assert b==build(archive,engine)[0]
    out.mkdir(mode=0o700)
    for n,raw in {**parts,'bodies':b}.items():
        p=out/(n+'.json');p.write_bytes(raw);p.chmod(0o600);print(n,digest(raw))
