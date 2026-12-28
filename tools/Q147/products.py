"""Compile privately the complete original CMD definitions used by the opening owner."""
from pathlib import Path
import sys,json
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import digest,wire,PINS
def build(archive,engine,command,opening):
    for p,h in PINS.items():assert digest((engine/p).read_bytes())==h
    cmd=command.read_bytes();body=opening.read_bytes();c=json.loads(cmd);b=json.loads(body)
    assert digest(cmd)=='16bd6ada2851c79eb8434b4196d2926f6e91c604de602cab3f96b567cf8385c5'
    assert digest(body)=='c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab'
    s,a,g,p=archive_inputs(archive,act_request='1');assert not g and p['zipSha256']==c['archive']
    ir=build_ir(s,a);defs=[]
    for x in ir['commands']:
        assert x['file']==ir['sourceInfo']['commandMember']
        v=dict(x['entries']);assert len(v)==len(x['entries'])==3 and set(v)=={'name','command','time'}
        n=v['name'];assert n[0]==n[-1]=='"'
        defs.append(dict(name=n[1:-1],entries=x['entries'],line=x['line'],ownerSha256=ir['sourceFiles'][x['file']]))
    assert len(defs)==88
    selected={x['name'] for x in c['definitions']}
    assert wire([x for x in defs if x['name'] in selected])==wire(c['definitions'])
    for m in b['menuCommands']:
        x,=[x for x in defs if x['name']==m['name']]
        v=dict(x['entries'])
        assert x['line']==m['line'] and x['ownerSha256']==m['ownerSha256'] and v['command']==m['command'] and int(v['time'])==m['time']
    native=digest((engine/'src/input.go').read_bytes());assert native==c['inputNative']
    # Keep the full declaring file order: extra declarations are not
    # synthesized from controller names or from observed output histories.
    return wire(dict(format=1,archive=p['zipSha256'],command=digest(cmd),opening=digest(body),inputNative=native,
        defaults=c['defaults'],remap=c['remap'],definitions=defs,dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    archive,engine,cmd,opening,out=map(Path,sys.argv[1:])
    raw=build(archive,engine,cmd,opening);assert raw==build(archive,engine,cmd,opening)
    assert not out.exists() and not out.resolve().is_relative_to(ROOT)
    out.write_bytes(raw);out.chmod(0o600);print(digest(raw))
