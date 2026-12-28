"""Bridge original Q122 source body into the existing mixed ground host.

Only stationary, noncontact multi-HitDef bodies whose effects have no Width,
HitBy or custom-state writes are admitted. Raw Q122 request data is not a trace.
"""
import sys,json,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q92'))
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from normals import archive_inputs,build_ir,_controller,_role,read_sff,_track,Counter,require,sha256
from mugen_importer.ground_body_product import compile_bank
def generate(archive,engine,const,old):
    s,a,g,pr=archive_inputs(archive,ikemen_root=engine);require(not g,'missing original')
    ir=build_ir(s,a)
    bank=compile_bank(ir,pr['zipSha256'],[210,231,240,440],engine,const)
    require(sha256(bank).hexdigest()=='9c7ad3c08dab83ac0fa0938d1af56054ef44266b8253fbad945bebdd7521365c','Q122 exact source')
    require(sha256(old).hexdigest()=='0e96fc4ac9b730f6c6b04b4d9a5fddd7d11a202c356c98781b5d874b489756e2','Q92 normal library')
    b=json.loads(bank);base=json.loads(old);moves=[]
    # Admit only far 240. The other pure two-hit body 231 needs real close
    # contact; 210/440 require actual width, and 440 has a trip receiver.
    for source in b['bodies']:
        n=source['state']
        if n!=240:continue
        body,=[r for r in ir['states'] if r['number']==n]
        h=dict(body['entries']);sounds=set();sparks=set()
        controllers=[_controller(c,sounds,sparks,False) for c in body['controllers']]
        require([r['kind'] for r in controllers]==[r['kind'] for r in source['controllers']] and len(controllers)==4,'source order')
        require(all(r['kind'] in ('hitdef','changestate') for r in controllers),'unlinked side effect')
        entry,=[r for r in ir['states'] if r['number']==-1]
        route,=[c for c in entry['controllers'] if c['type']=='changestate' and dict(c['entries']).get('value')==str(n) and any(k=='triggerall' and v=='command = "b"' for k,v in c['entries'])]
        # Q92 validates actual SFF source ownership, element and sprite inventory.
        sprites=Counter((x.group,x.image) for x in read_sff(s.sprite_source[1]))
        track=_track(ir,sprites,n)
        target,=[a for a in base['owned']['animations'] if a['action']==0]
        minimum=max(x[2] for f in track['attack'] for x in f)+max(x[2] for f in target['hurt'] for x in f)+1
        require(minimum==138,'exact directional conservative clearance')
        old_sparks={s['action'] for s in base['peer']['sparks']}
        require(sparks<=old_sparks,'spark source dependency')
        moves.append(dict(state=n,header=h,entryLine=route['line'],controllers=controllers,track=track,minGap=minimum))
    return json.dumps(dict(format=1,archive=pr['zipSha256'],sourceDigest=sha256(bank).hexdigest(),baseDigest=sha256(old).hexdigest(),moves=moves),sort_keys=True,separators=(',',':')).encode()
if __name__=='__main__':
    a,e,c,o,p=map(Path,sys.argv[1:]);b=generate(a,e,c,o.read_bytes());p.write_bytes(b);print(sha256(b).hexdigest(),len(b))
