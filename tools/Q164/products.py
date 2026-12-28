"""Private source definitions for the next grounded receiver slide.
No original assets or compiled source products are emitted in the repository.
This product is a compiler input for a later runtime, not a replay trajectory.
"""
from pathlib import Path
from zipfile import ZipFile
import re,sys,json
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,PINS

def compile(archive,engine,contact):
    old=contact.read_bytes()
    assert digest(old)=='1ff6238c97972895456b1cfd58598eb722c64b1c067614ac7bf55d4e375d5627'
    prior=json.loads(old)
    s,a,err,p=archive_inputs(archive,act_request='1')
    assert not err and p['zipSha256']==prior['archive']
    for name,pin in PINS.items():assert digest((engine/name).read_bytes())==pin
    ir=build_ir(s,a); selected,_=select_archive_positive_states(ir)
    state,=[b for b in selected['states'] if b['number']==5001]
    assert state['file']==prior['receiver']['owner'] and ir['sourceFiles'][state['file']]==prior['receiver']['ownerSha256']
    h=dict(state['entries']); assert h==dict(type='S',movetype='H',physics='S')
    r=rows(state)
    assert [x['kind'] for x in r]==['hitvelset','explod','changeanim','velmul','velset','defencemulset','nothitby','changestate']
    actions={}
    for n in (5000,5005):
        ac,=[x for x in ir['actions'] if x['action']==n]
        actions[str(n)]=[x['time'] for x in ac['frames']]
    assert actions['5000']==[1,4]
    with ZipFile(archive) as z:
        name,=[x for x in z.namelist() if x.endswith('/Constants.cns')]
        raw=z.read(name);text=raw.decode('latin1')
        friction=re.search(r'^\s*stand\.friction\s*=\s*([.\d]+)',text,re.M|re.I).group(1)
        threshold=re.search(r'^\s*stand\.friction\.threshold\s*=\s*([.\d]+)',text,re.M|re.I)
        assert float(friction)==.85
        native=(engine/'src/char.go').read_text()
        assert 'cm.stand.friction_threshold = 2.0' in native
        pos=native[native.index('func (c *Char) posUpdate() {'):native.index('func (c *Char) addTarget(')]
        assert 'originLs := c.localscl * (320 / float32(sys.gameWidth))' in pos
        assert 'if Abs(c.vel[0]) < 1/originLs' in pos and 'c.vel[0] *= friction' in pos
        assert 'c.oldPos[0]+c.vel[0]*c.facing+pushDist' in pos
    return wire(dict(format=1,archive=p['zipSha256'],contact=digest(old),native=PINS,
        constants=dict(ownerSha256=digest(raw),friction=float(friction),threshold=float(threshold.group(1)) if threshold else 2.0,thresholdSource='authored' if threshold else 'engineDefault',runtimeCutoffNumerator=1,runtimeCutoffAtUnitOriginScale=1),
        receiver=dict(state=5001,ownerSha256=ir['sourceFiles'][state['file']],line=state['line'],header=h,rows=r,air=actions),
        dependencyClosed=False,finalLinked=False))

if __name__=='__main__':
    a,e,c,o=map(Path,sys.argv[1:]);v=compile(a,e,c);assert v==compile(a,e,c)
    assert not o.exists() and not o.resolve().is_relative_to(ROOT);o.write_bytes(v);o.chmod(0o600);print(digest(v))
