"""Bounded original ground-body controller product; not a battle or payment.

A scheduler supplies observed MoveContact/MoveHit and opponent posture. This
module does not infer those observations, run negative state scheduling, or
issue damage, push, protection, or state changes on a live actor.
"""
from dataclasses import dataclass, asdict, replace
from hashlib import sha256
from fractions import Fraction
import json, math, re, struct
from copy import deepcopy
from .expressions import Expr, parse_expression, evaluate
from .combat_profile import split_values

PINS={'src/char.go':'57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed',
      'src/anim.go':'6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2',
      'src/bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8'}
CONST='bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081'
def require(ok, message):
    if not ok:raise ValueError(message)
def digest(b):return sha256(b).hexdigest()
def f32(n):return struct.unpack('<f',struct.pack('<f',float(n)))[0]
def expr(v):return parse_expression(v).document()
def node(d):return Expr(d['kind'],d['value'],tuple(node(x) for x in d['args']))
def encode(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def fields(site):
    p={}; all_=[]; groups={}
    for k,v in site['entries']:
        if k=='triggerall':all_.append(expr(v))
        elif k.startswith('trigger'):
            require(re.fullmatch(r'trigger[1-9][0-9]*',k),'trigger index')
            groups.setdefault(int(k[7:]),[]).append(expr(v))
        elif k!='type':
            require(k not in p,'duplicate parameter');p[k]=v
    require(groups and sorted(groups)==list(range(1,len(groups)+1)),'trigger groups')
    return p,all_,[groups[i] for i in sorted(groups)]
def const_value(raw,name):
    hit=re.findall(r'^'+re.escape(name)+r'\s*=\s*([\d.]+)\s*(?:;[^\n]*)?$',raw,re.I|re.M)
    require(len(hit)==1,'unproved native constant');return f32(hit[0])
def literal(text):
    result=evaluate(parse_expression(text),{})
    require(isinstance(result,(int,Fraction)),'literal number')
    return int(result) if isinstance(result,int) else float(result)
def pair(v):return [literal(x) for x in split_values(v)]
def hit_payload(p,mul):
    # All admitted fields must either be explicitly typed here or refused.
    text={'attr','animtype','hitflag','guardflag','ground.type','sparkno','guard.sparkno','hitsound','guardsound'}
    nums={'damage','ground.slidetime','ground.hittime','air.hittime','fall','fall.recover','fall.recovertime','yaccel'}
    pairs={'pausetime','sparkxy','ground.velocity','air.velocity','guard.velocity'}
    required={'attr','guardflag','ground.type','sparkno','guard.sparkno','hitsound','guardsound','damage','ground.slidetime','ground.hittime','pausetime','sparkxy','ground.velocity','air.velocity'}
    require(required<=p.keys()<=text|nums|pairs,f'unlinked HitDef fields {required-p.keys()} {p.keys()-(text|nums|pairs)}')
    require(p['attr'].replace(' ','').upper() in ('S,NA','C,NA'),'ground ordinary attribute')
    require(p.get('hitflag','MAF').upper()=='MAF' and p['guardflag'].upper() in ('M','MA','L','H'),'hit/guard flags')
    # Pin literal source damage and genuinely defaulted energy; explicit
    # getpower/givepower are not silently replaced by this restricted product.
    out={k:(literal(v) if k in nums else pair(v) if k in pairs else v) for k,v in p.items()}
    out['hitflag']=p.get('hitflag','MAF')
    damage=out['damage'];require(type(damage)==int and damage>=0,'literal damage')
    out['hitgetpower']=int(f32(mul[0]*damage))
    out['hitgivepower']=int(f32(mul[1]*damage))
    out['guardgetpower']=int(f32(out['hitgetpower']*.5))
    out['guardgivepower']=int(f32(out['hitgivepower']*.5))
    return out
def compile_bank(ir,archive,states,engine,const_file):
    require(re.fullmatch('[0-9a-f]{64}',archive) and states and len(set(states))==len(states),'source identity')
    for file,h in PINS.items():require(digest((engine/file).read_bytes())==h,'native source mismatch')
    raw=const_file.read_bytes();require(digest(raw)==CONST,'native constants mismatch')
    mul=[const_value(raw.decode('utf8'),name) for name in ('Default.Attack.LifeToPowerMul','Default.GetHit.LifeToPowerMul')]
    source={row['number']:row for row in ir['states']}
    routes=[]
    for i,c in enumerate(source[-1]['controllers']):
        if c['type']!='changestate':continue
        rawfields=dict(c['entries']); target=rawfields.get('value','')
        if not target.isdecimal() or not 200<=int(target)<500:continue
        if not any(k=='triggerall' and re.fullmatch(r'command\s*=\s*"[abxy]"',v,re.I) for k,v in c['entries']):continue
        p,all_,groups=fields(c)
        require(set(p)=={'value'},'nonliteral ground route')
        routes.append(dict(site=i,target=int(target),all=all_,groups=groups))
    commands={}
    for c in ir['commands']:
        d=dict(c['entries']);name=d.get('name','').strip('"')
        if name in ('x','y','a','b','holddown'):
            require(name not in commands and d['command']==('/$D' if name=='holddown' else name) and d.get('time')=='1' and d.get('buffer.time','1')=='1','one-pulse command')
            commands[name]=d['command']
    require(len(commands)==5 and set(states)<={r['target'] for r in routes},'physical routes')
    bodies=[]
    for n in states:
        r=source[n];h=dict(r['entries'])
        require(h['type'] in ('S','C') and h['physics']==h['type'] and h['movetype']=='A' and h['ctrl']=='0' and h.get('velset','0,0')=='0,0' and h.get('poweradd','0')=='0','stationary body header')
        require(set(h)<={'type','physics','movetype','ctrl','velset','poweradd','anim','juggle','sprpriority'},'unsupported body header')
        a,=[a for a in ir['actions'] if a['action']==int(h['anim'])]
        require(a['loop_start'] is None and all(f['time']>0 and f['x']==f['y']==0 and not f['flip'] for f in a['frames']),'finite untransformed AIR')
        rows=[]
        for i,c in enumerate(r['controllers']):
            p,all_,groups=fields(c);kind=c['type']
            if kind=='hitdef':payload=hit_payload(p,mul)
            elif kind=='width':
                require(set(p)=={'value'},'unlinked width fields');payload=dict(value=pair(p['value']))
                require(len(payload['value'])==2,'width pair')
            elif kind=='hitby':
                require(set(p)=={'value','time'} and p['value']=='SCA' and p['time']=='1','unlinked HitBy');payload=dict(value=p['value'],time=1)
            elif kind=='changestate':
                require(set(p)=={'value','ctrl'} and p['value']==('11' if h['type']=='C' else '0') and p['ctrl']=='1','unlinked destination');payload=dict(value=int(p['value']),ctrl=1)
            else:raise ValueError('unlinked positive controller: '+kind)
            rows.append(dict(site=i,kind=kind,all=all_,groups=groups,payload=payload))
        require(rows[-1]['kind']=='changestate' and sum(x['kind']=='changestate' for x in rows)==1,'one terminal transfer')
        bodies.append(dict(state=n,header=h,durations=[f['time'] for f in a['frames']],collisionRows=a['collisions'],geometryAdmitted=False,controllers=rows))
    return encode(dict(format=1,archive=archive,native=PINS,constants=CONST,routes=routes,commands=commands,bodies=bodies,dependencyClosed=False,finalLinked=False))

@dataclass(frozen=True)
class BodyCursor:
    product:str
    button:str
    gap:float
    down:bool
    facing:int
    state:int
    time:int=0
    returned:bool=False
    destination:int=-1

@dataclass(frozen=True)
class BodyStep:
    after:BodyCursor
    requests:tuple
    visits:int

def fires(row,ctx,commands=()):
    # Source command comparison means membership, not equality to one
    # selected button string; /$D and button can both be true.
    def rewrite(e):
        if e.kind=='binary' and e.value in ('=','!=') and e.args[0]==Expr('symbol','command'):
            require(e.args[1].kind=='string','literal command')
            return Expr('number',str(int((e.args[1].value in commands)==(e.value=='='))))
        return Expr(e.kind,e.value,tuple(rewrite(x) for x in e.args))
    def ev(e):return bool(evaluate(rewrite(node(e)),ctx))
    return all(ev(e) for e in row['all']) and any(all(ev(e) for e in g) for g in row['groups'])

class BodyBank:
    """Digest-bound local positive-body cursor, no shared host authority."""
    def __init__(self,wire,expected_digest):
        actual=digest(wire);require(actual==expected_digest,'changed product')
        self.product=actual;d=json.loads(wire)
        require(d['format']==1 and d['dependencyClosed'] is False and d['finalLinked'] is False,'unproved scope')
        self.bodies={r['state']:r for r in d['bodies']};self.routes=d['routes']
    def start(self,button,gap,down,facing):
        require(button in ('x','y','a','b') and type(down)==bool and facing in (-1,1) and math.isfinite(gap) and -120<=gap<=400,'human stationary entry')
        commands=(button,'holddown') if down else (button,)
        ctx={'statetype':'C' if down else 'S','stateno':11 if down else 0,'ctrl':1,'time':0,'movecontact':0,'p2bodydist x':Fraction(f32(gap))}
        for row in self.routes:
            if fires(row,ctx,commands):
                require(row['target'] in self.bodies,'unadmitted original route')
                return BodyCursor(self.product,button,gap,down,facing,row['target'])
        raise ValueError('no admitted original route')
    def restore(self,row):
        f=BodyCursor(**row)
        origin=self.start(f.button,f.gap,f.down,f.facing)
        duration=sum(self.bodies[origin.state]['durations'])
        require(f.product==origin.product and f.state==origin.state and type(f.time)==int and type(f.returned)==bool and
                (f.returned and f.time==duration+1 and f.destination==(11 if f.down else 0) or
                 not f.returned and 0<=f.time<=duration and f.destination==-1),'invalid source cursor')
        return f
    def step(self,f,movecontact,movehit,p2state):
        self.restore(asdict(f));require(not f.returned,'terminal source cursor')
        require(type(movecontact)==type(movehit)==int and 0<=movehit<=movecontact<=600 and p2state in ('S','C','A'),'observed contact facts')
        b=self.bodies[f.state];duration=sum(b['durations'])
        ctx=dict(time=f.time,stateno=f.state,animtime=f.time-duration,movecontact=movecontact,movehit=movehit,p2statetype=p2state)
        for i in range(len(b['durations'])):ctx[f'animelemtime({i+1})']=f.time-sum(b['durations'][:i])
        out=[];returned=False;destination=-1;visits=0
        for row in b['controllers']:
            visits+=1
            if not fires(row,ctx):continue
            kind=row['kind'];out.append(dict(site=row['site'],kind=kind,payload=deepcopy(row['payload'])))
            if kind=='changestate':
                returned=True;destination=row['payload']['value'];break
        require(returned==(f.time==duration),'terminal source clock')
        return BodyStep(replace(f,time=f.time+1,returned=returned,destination=destination),tuple(out),visits)
