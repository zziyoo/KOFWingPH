from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools'/n) for n in ('Q272','Q273','Q275')]
from corpus import load,check_engine,canonical
from compile_body import compile_body
from contact_binding import contact_binding
from mugen_importer.state200 import collision_boxes

def insist(ok,msg):
    if not ok:raise ValueError(msg)

def product(bank,engine,origin,entry,idle,modevar,mode,idle_action):
    bank.check_snapshot()
    check_engine(engine)
    source=(engine/'src/char.go').read_text()
    compiler_bytes=(engine/'src/anim.go').read_bytes().replace(b'\r\n',b'\n')
    insist(sha256(compiler_bytes).hexdigest()=='6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2','unproved native AIR compiler')
    compiler=compiler_bytes.decode('utf-8')
    insist('cs.weight = 100' in source and 'cs.pushfactor = 1' in source and
           'ClsnFinal{rect: r}' in source and 'af.Clsn2 = clsn2' in compiler,
           'unproved native geometry')
    binding=contact_binding(bank,bank,origin,entry)
    body=compile_body(bank,bank,entry)
    insist(binding['bodySha256']==sha256(canonical(body)).hexdigest(),'body/source identity')
    [sec]=[s for s in bank.ir['otherSections'] if s['title']=='size']
    size=dict(sec['entries'])
    insist(size.get('xscale')=='1' and size.get('yscale')=='1' and not any(k in size for k in ('weight','pushfactor','stand.sizebox','crouch.sizebox','air.sizebox','down.sizebox')),'unsupported push size')
    height=int(size['height'])
    sizes={}
    tracks={}
    def state(n):
        [s]=bank.states[n];h=dict(s['entries'])
        insist(h['type'] in ('S','C','A','L') and not any(c['type'] in ('width','height','playerpush','posfreeze','clsntransform','clsnset','posadd') for c in s['controllers']),'unsupported push state')
        p='air' if h['type']=='A' else 'ground'
        sizes[n]=[-int(size[p+'.back']),-height,int(size[p+'.front']),0]
        return s
    def track(n,owner):
        [a]=bank.actions[n]
        insist(bank.animation_ref(n,owner,bank,'receiver')['status']=='resolved','unproved AIR')
        insist(a['loop_start'] is None and all(not f.get('flip') for f in a['frames']),'unsupported AIR loop/flip')
        durations=[f['time'] for f in a['frames']]
        insist(all(t>0 for t in durations[:-1]) and (durations[-1]>0 or durations[-1]==-1),'unsupported AIR duration')
        # Native collision boxes are copied directly from AIR declarations; sprite
        # drawing offset does not add a translation to the collision rectangles.
        tracks[(owner,n)]=dict(owner=owner,action=n,durations=durations,hurt=collision_boxes(a,2,normalize_edges=True,allow_degenerate=True))
    for s in body['states']:state(s['state'])
    for t in body['tracks']:track(t['action'],t['owner'])
    peer=[]
    for n in (origin,idle):
        s=state(n);h=dict(s['entries'])
        selected=[c for c in s['controllers'] if c['type'] in ('velset','velmul','veladd','changeanim','changestate')]
        insist(all(c['semantics']=={'persistent':'1','ignorehitpause':'0'} for c in selected),'unsupported peer controller clock')
        controllers=[dict(kind=c['type'],condition=c['condition'],expressions=c['expressions']) for c in selected]
        for c in s['controllers']:
            insist(c['type'] not in ('bindtoparent','bindtoroot','bindtotarget','targetbind','targetvelset','targetstate','targetlifeadd','posset','posfreeze'),'unsupported externally modified motion')
        peer.append(dict(state=n,animation=int(h['anim']) if 'anim' in h else None,controllers=controllers))
    track(peer[0]['animation'],'issuer')
    track(idle_action,'issuer')
    return dict(schema='source-borrowed-pair-v1',issuer=bank.archive,receiver=bank.archive,bodySha256=binding['bodySha256'],
        contactSha256=sha256(canonical(binding)).hexdigest(),identity=bank.identity(),origin=origin,entry=entry,idle=idle,
        modeVar=modevar,mode=mode,idleAction=idle_action,states=sizes,tracks=[tracks[k] for k in sorted(tracks)],peer=peer)

if __name__=='__main__':
    p=ArgumentParser()
    for n in ('archive','engine','out'):p.add_argument('--'+n,type=Path,required=True)
    for n in ('origin','entry','idle','mode-var','mode','idle-action'):p.add_argument('--'+n,type=int,required=True)
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):p.error('private output only')
    wire=canonical(product(load(a.archive,a.engine),a.engine,a.origin,a.entry,a.idle,a.mode_var,a.mode,a.idle_action))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
