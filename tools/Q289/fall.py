"""Lower the original receiver-owned nonrecoverable fall after a bound strike."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q288'))
from capture_schedule import canonical,check_engine,load,state,section,need,compile_capture
from mugen_importer.ground_body_product import split_values

def values(row,kind,trigger=None):
    candidates=[]
    for c in row['controllers']:
        if c['type']!=kind:continue
        pairs=c['entries']
        if trigger is not None and ('trigger1',trigger) not in pairs:continue
        fields={k:v for k,v in pairs if not k.startswith('trigger') and k not in ('type','persistent','ignorehitpause')}
        candidates.append(fields)
    return candidates

def field(row,kind,key,trigger=None):
    rows=values(row,kind,trigger)
    need(len(rows)==1 and key in rows[0],'ambiguous source fall effect '+kind+':'+key)
    return rows[0][key]

def compile_fall(issuer,receiver,engine,entry,owner,borrowed):
    capture=compile_capture(issuer,receiver,entry,owner,borrowed)
    root=state(issuer,owner)
    hit=values(root,'hitdef')[0]
    need(hit['fall']=='1' and hit['fall.recover']=='0' and hit['pausetime']=='0,0' and hit['ground.velocity']==hit['air.velocity'] and
         not any(k.startswith(('fall.','down.')) and k!='fall.recover' for k in hit),'unproved captured hit policy')
    bound=values(root,'targetbind','AnimElemtime(3) = 1')
    need(len(bound)==1,'unproved final capture rebind')
    pause=next(c for c in root['controllers'] if c['type']=='pause')
    bounds=re.fullmatch(r'time = \[(\d+),(\d+)\]',[v for k,v in pause['entries'] if k=='trigger1'][0])
    modulus=re.fullmatch(r'Timemod = (\d+),(\d+)',[v for k,v in pause['entries'] if k=='trigger1'][1])
    need(bounds and modulus,'unproved source global pause divider')
    pstart,pend=map(int,bounds.groups());mod,rem=map(int,modulus.groups())
    pause_ticks=[t for t in range(pstart,pend+1) if t%mod==rem]
    states={i:state(receiver,i) for i in (5020,5030,5035,5050,5100,5101,5110,5120)}
    # Each finite state has a restricted, source-pinned controller sequence.
    # This compiler does not silently admit variants with extra controllers.
    proof={}
    for n,row in states.items():
        proof[str(n)]=sha256(canonical([(c['type'],c['entries']) for c in row['controllers']])).hexdigest()
    # The proof set covers the actual authored branches only, not arbitrary CNS.
    need(proof==PROVED,'unproved receiver fall controller sequence')
    tracks={}
    for n in (5030,5035,5050,5100,5160,5170,5110,5120):
        action,=receiver.actions[n]
        times=[f['time'] for f in action['frames']]
        need(action['loop_start'] is None and all(t>0 for t in times[:-1]) and (times[-1]>0 or times[-1]==-1),'unsupported fall AIR')
        tracks[str(n)]=times
    native=(engine/'src/char.go').read_text().splitlines()
    field_default=re.fullmatch(r'fall_yvelocity:\s+([-0-9.]+) / originLs,',native[844].strip())
    need(field_default and 'math.NaN()' in native[843] and 'ghv.hittime += 1' in native[11749],'unproved engine fall defaults')
    return dict(schema='source-bound-fall-v1',issuer=issuer.archive,receiver=receiver.archive,capture=sha256(canonical(capture)).hexdigest(),
        sources=proof,tracks=tracks,velocity=[float(v) for v in split_values(hit['air.velocity'])],gravity=float(hit['yaccel']),hitTime=int(hit['air.hittime']),
        bind=[int(v) for v in split_values(bound[0]['pos'])],pauseTicks=pause_ticks,pause=int(field(root,'pause','time')),
        down=int(section(receiver,'data')['liedown.time']),fallY=float(field_default[1]),
        impactX=float(field(states[5100],'velmul','x','Time = 0')),bounceY=float(field(states[5101],'posset','y','Time = 0')),
        bounceAccel=float(field(states[5101],'veladd','y')),friction=float(field(states[5110],'velmul','x')),
        landHeight=25,bounceGround=12,rootAlive=True,canRecover=False,
        scope='bound capture ordinary-hit interruption through receiver-owned living common fall and return; fixed stage, no new inputs')
PROVED={'5020': '8ea7a44bb9697fb3f42257b1c77ec2a971b6c8f01b5b2f4b0486a9ddec3ec284', '5030': '3379c97064b1b551fd8029f016819965f736b211235d17513686d4c3c1aa8cff', '5035': '684e83feafcaef4868d8e19da2f1dee14ff1eb4fb8e92b441de1020a56a57704', '5050': 'ea0080d74b746c7e4eb96a36dbb3d3affda6a14782ef0287a5829cac4c9aabd0', '5100': 'f19178d6300f6a98b49ff0169fb7f0ec32cdcce0a5536225acb9c87ddec0e812', '5101': '598bbd204144f2608fb172dca936a8b804c41812a0d3401100cff1f22c1d4a65', '5110': 'a62de616f2de36a3b7024b72905e02971188705063152f5283f6abe317a7c2e2', '5120': '21b7875f026e97f9fee5dbafd4f19addfcbabebfb28c2d0819f2cf4136c1da73'}

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for k in ('issuer','receiver','engine','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();check_engine(a.engine)
    need(not a.out.resolve().is_relative_to(ROOT),'private product required')
    wire=canonical(compile_fall(load(a.issuer,a.engine),load(a.receiver,a.engine),a.engine,1410,1415,1420))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
