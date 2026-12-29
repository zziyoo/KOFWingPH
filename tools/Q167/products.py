"""Compile selected original Terry grounded normal definitions into a private
source-only product. Runtime support must be demonstrated separately. The
product itself (including original source expressions and AIR geometry) is
not committed.
"""
from pathlib import Path
import json,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,document
from mugen_importer.combat_profile import split_values

STATES=(200,205,210,215,230,235,240,245,400,410,430,440)
SELECT={205:66,200:67,215:68,210:69,235:70,230:71,245:72,240:73,400:74,410:75,430:76,440:77}
PAYLOAD=('damage','getpower','givepower','pausetime','guard.pausetime','ground.slidetime','ground.hittime','ground.velocity','air.velocity','id','yaccel','fall','fall.recover','fall.yvelocity','p2stateno','air.hittime')

def compile(archive,opening,prior):
    old=prior.read_bytes()
    assert digest(old)=='7a0b4082070866b4a07091e390c1423e163e60b9433f666e65943cf0704665d6'
    old=json.loads(old)
    assert digest(opening.read_bytes())==old['opening']
    source,air,errors,pin=archive_inputs(archive,act_request='1')
    assert not errors and pin['zipSha256']==old['archive']
    ir=build_ir(source,air);selected,_=select_archive_positive_states(ir)
    opened=json.loads(opening.read_bytes())
    commands=next(x for x in opened['negative'] if x['state']==-1)['rows']
    bodies=[];action_ids={0,1,10,11,12}
    for n in STATES:
        b,=[x for x in selected['states'] if x['number']==n]
        assert b['file']==old['owner'] and ir['sourceFiles'][b['file']]==old['ownerSha256']
        table=rows(b);header=dict(b['entries'])
        assert header['anim']==str(n)
        selector=commands[SELECT[n]]
        assert selector['kind']=='changestate' and dict(selector['params'])['value']==str(n)
        action_ids.add(n);hitdefs=[]
        for r in table:
            params=dict(r['params'])
            if r['kind']=='changeanim':
                value=params.get('value','')
                if value.isdecimal():action_ids.add(int(value))
            elif r['kind']=='hitdef':
                hitdefs.append(dict(site=r['site'],payload={k:[document(v) for v in split_values(params[k])] for k in PAYLOAD if k in params}))
        bodies.append(dict(state=n,line=b['line'],header=header,rows=table,hitdefs=hitdefs,selectSite=SELECT[n]))
    actions={}
    for n in sorted(action_ids):
        found=[x for x in ir['actions'] if x['action']==n]
        if not found:
            assert n in (10,11,12),n
            continue
        a,=found
        actions[str(n)]=dict(times=[f['time'] for f in a['frames']],loopStart=a['loop_start'],geometry=a['collisions'])
    return wire(dict(format=1,archive=old['archive'],definition=pin['definitionSha256'],owner=old['owner'],ownerSha256=old['ownerSha256'],
        opening=old['opening'],prior=digest(prior.read_bytes()),guardDist=old['guardDist'],constantSha256=old['constantSha256'],
        states=bodies,actions=actions,sourceOnly=True,dependencyClosed=False,finalLinked=False))

if __name__=='__main__':
    a,o,p,d=map(Path,sys.argv[1:])
    data=compile(a,o,p);assert data==compile(a,o,p)
    assert not d.exists() and not d.resolve().is_relative_to(ROOT)
    d.write_bytes(data);d.chmod(0o600);print(digest(data))
