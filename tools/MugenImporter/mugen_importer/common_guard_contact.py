"""Literal grounded root HitDef guard receipt; not a live collision resolver."""
import re
from .common_states import compile_guard_hit,compile_library,require,PIN
from .source_ir import build_ir

def unique(entries):
    out={}
    for k,v in entries:
        require(k not in out,'duplicate guard contact field '+k)
        out[k]=v.strip()
    return out

def integer(raw):
    require(re.fullmatch(r'[+]?[0-9]{1,3}',raw) is not None,'unproved guard contact timer')
    n=int(raw);require(n<=600,'guard contact timer out of bounds');return n

def scalar(raw,limit=32):
    require(re.fullmatch(r'[+-]?(?:[0-9]{1,3}(?:\.[0-9]{0,8})?|\.[0-9]{1,8})',raw) is not None,'unproved guard contact scalar')
    n=float(raw);require(abs(n)<=limit,'guard contact scalar out of bounds');return n

def literal_guard_values(row):
    """Shared literal guard projection for this one source-owned host.
    Native Mugen 1.0 uses ground.slidetime, not ground.hittime.
    The ordinary move lowering never calls this unless source-guard opted in."""
    def pair(key):
        parts=row[key].split(',');require(len(parts)==2,'expected two pause timers');return [integer(v.strip()) for v in parts]
    pause=pair('pausetime');gp=pair('guard.pausetime') if 'guard.pausetime' in row else pause
    groundslide=integer(row.get('ground.slidetime','0'))
    gh=integer(row['guard.hittime']) if 'guard.hittime' in row else groundslide
    require(gh<=599,'guard hit duration exceeds local controller bound')
    slide=integer(row['guard.slidetime']) if 'guard.slidetime' in row else gh
    ctrl=integer(row['guard.ctrltime']) if 'guard.ctrltime' in row else slide
    gv=scalar(row.get('ground.velocity','0'));v=scalar(row['guard.velocity']) if 'guard.velocity' in row else gv
    return gp,gh,slide,ctrl,v


def compile_contact(attacker,attacker_air,receiver,receiver_air,state,root,normal=False):
    a=build_ir(attacker,attacker_air);b=build_ir(receiver,receiver_air)
    al=compile_library(attacker,attacker_air,a,standing_only=True)
    require(al is not None,'missing attacker library')
    hit=compile_guard_hit(receiver,receiver_air,root)
    for ir in (a,b):
        require(ir['sourceInfo'].get('mugenversion')=='1.0' and not ir['sourceInfo'].get('ikemenversion'),'only Mugen 1.0 timer defaults')
    found=[s for s in a['states'] if s['number']==state]
    require(len(found)==1 and state>=0,'unique local attack required')
    s=found[0]
    axes=s['headerAxes']
    require(axes['type']['value'] in ('S','C') and axes['movetype']['value']=='A' and axes['physics']['value']=='N','only grounded root attacks')
    sites=[(i,c) for i,c in enumerate(s['controllers']) if c['type']=='hitdef']
    require(len(sites)==1,'unique HitDef site required')
    i,c=sites[0];row=unique(c['entries'])
    # No transfer/redirect/override/fall/acceleration/team or unknown fields.
    allowed={'type','trigger1','attr','damage','guardflag','hitflag','pausetime','guard.pausetime','ground.hittime','ground.slidetime','guard.hittime','guard.slidetime','guard.ctrltime','ground.velocity','guard.velocity','ground.cornerpush.veloff','guard.cornerpush.veloff','getpower','givepower','stand.friction','crouch.friction'}
    if normal:allowed.update(("animtype","ground.type"))
    require(set(row)<=allowed and re.fullmatch(r'time\s*=\s*[0-9]{1,3}',row.get('trigger1',''),re.I) is not None,'unproved HitDef guard scope')
    require(row.get('attr','').replace(' ','').upper() in ('S,NA','C,NA','S,SA','C,SA') and row.get('guardflag','').upper() in ('MA','HA','LA','M','H','L'),'unproved ground block flags')
    gp,gh,slide,ctrl,v=literal_guard_values(row)
    # Legacy cornerpush default = guard velocity * 1.3. Only zero offset admitted.
    corner=scalar(row['ground.cornerpush.veloff']) if 'ground.cornerpush.veloff' in row else v*1.3
    guard_corner=scalar(row['guard.cornerpush.veloff']) if 'guard.cornerpush.veloff' in row else corner
    require(corner==0 or 'guard.cornerpush.veloff' in row,'unproved inherited cornerpush')
    require(guard_corner==0,'nonzero guard cornerpush not supported')
    mov=[x for x in b['otherSections'] if x['title']=='movement' and x['file']==b['sourceInfo']['characterCnsMember']]
    require(len(mov)==1,'unique receiver movement required')
    m=unique(mov[0]['entries'])
    def friction(k):
        require(k in row or k in m,'missing receiver friction')
        f=scalar(row[k] if k in row else m[k],1);require(f>0,'unproved receiver friction');return f
    return dict(format=1,charSha256=PIN['src/char.go'],receipt=dict(state=state,controllerIndex=i,
        attackerFile=c['file'],attackerLine=c['line'],attackerSha256=a['sourceFiles'][c['file']],
        receiverFile=mov[0]['file'],receiverLine=mov[0]['line'],receiverSha256=b['sourceFiles'][mov[0]['file']],
        attackerPause=gp[0],shakeTime=gp[1],hitTime=gh,slideTime=slide,ctrlTime=ctrl,guardVelocity=v,
        standFriction=friction('stand.friction'),crouchFriction=friction('crouch.friction'),
        origins=dict(hitTime='guard.hittime' if 'guard.hittime' in row else 'ground.slidetime',
            groundSlide='ground.slidetime' if 'ground.slidetime' in row else 'zero-constructor',
            slideTime='guard.slidetime' if 'guard.slidetime' in row else 'guard.hittime',
            ctrlTime='guard.ctrltime' if 'guard.ctrltime' in row else 'guard.slidetime',
            pause='guard.pausetime' if 'guard.pausetime' in row else 'pausetime',
            velocity='guard.velocity' if 'guard.velocity' in row else 'ground.velocity',
            standFriction='hitdef' if 'stand.friction' in row else 'receiver',
            crouchFriction='hitdef' if 'crouch.friction' in row else 'receiver')),
        guardHit=hit,dependencyClosed=False,finalLinked=False)


def compile_owner(sources, air, states, normal=False):
    """Emit independent attacker receipts and receiver material from one actual
    source archive. No policy-provided operands and no opponent assumptions."""
    ir=build_ir(sources,air)
    records=[]
    owner=None
    for n in states:
        p=compile_contact(sources,air,sources,air,n,None,normal=normal)
        r=p['receipt']
        hit=next(c for s in ir['states'] if s['number']==n for c in s['controllers'] if c['type']=='hitdef')
        fields=unique(hit['entries'])
        def pair(name):
            vals=[integer(x.strip()) for x in fields[name].split(',')]
            require(len(vals)==2,'explicit guard payment pair required')
            return vals
        # Initial live host only admits no move-induced push/launch and
        # independently verifies the lowered structural guard payment.
        v=r['guardVelocity']
        require(r['hitTime']>=0 and (v==0 or -8<=v<0 and float(v).is_integer() and
                ('guard.velocity' in fields or 'ground.velocity' in fields) and scalar(fields.get('ground.cornerpush.veloff','1'))==0 and r['hitTime']<=16),
                'unproved bounded explicit guard velocity or zero cornerpush')
        if v!=0:r['motionCornerpush']=0  # explicit zero, effective inherited guard offset verified above
        # Independent/default timing is not recoverable from the old structural
        # AttackDefinition. Keep literal presence separately from resolved values.
        if 'guard.slidetime' in fields or 'guard.ctrltime' in fields or 'guard.hittime' not in fields or v!=0 and 'guard.velocity' not in fields:
            def optional(k,parser):
                return parser(fields[k]) if k in fields else None
            r['clockSource']=dict(ordinaryPause=pair('pausetime'),guardPause=pair('guard.pausetime') if 'guard.pausetime' in fields else None,
                groundSlide=optional('ground.slidetime',integer),guardHit=optional('guard.hittime',integer),
                guardSlide=optional('guard.slidetime',integer),guardCtrl=optional('guard.ctrltime',integer),
                groundVelocity=optional('ground.velocity',scalar),guardVelocity=optional('guard.velocity',scalar))

        damage=pair('damage');get=pair('getpower');give=pair('givepower')
        r.update(triggerTime=int(fields['trigger1'].split('=')[1].strip()),
                 guardDamage=damage[1],attackerPower=get[1],receiverPower=give[1])
        mov=next(x for x in ir['otherSections'] if x['title']=='movement' and x['file']==r['receiverFile'])
        m=unique(mov['entries'])
        require('stand.friction' in m and 'crouch.friction' in m,'receiver movement friction required independently of HitDef override')
        stand=scalar(m['stand.friction'],1);crouch=scalar(m['crouch.friction'],1)
        require(stand>0 and crouch>0,'unproved receiver base friction')
        current=dict(format=1,charSha256=p['charSha256'],receiverFile=r['receiverFile'],
                     receiverLine=r['receiverLine'],receiverSha256=r['receiverSha256'],
                     standFriction=stand,crouchFriction=crouch,guardHit=p['guardHit'])
        if owner is None:owner=current
        require(current==owner,'unstable receiver source owner')
        records.append(r)
    require(owner is not None,'missing selected guard contact actions')
    result={**owner,'attackReceipts':records,'dependencyClosed':False,'finalLinked':False}
    # Native CharData.init defaults to attack/defence=100, power=3000.
    # Author data is read by the native engine even though legacy structural
    # move lowering does not represent these multipliers. Do not authorize
    # deferred nonzero chip until the owner has a separate literal proof.
    tables=[x for x in ir['otherSections'] if x['title']=='data']
    if any(r['guardDamage'] or r['attackerPower'] or r['receiverPower'] for r in records):
        if not tables or len(tables)==1 and tables[0]['file']==owner['receiverFile']:
            row=unique(tables[0]['entries']) if tables else {}
            if all(row.get(k,str(v)).strip()==str(v) for k,v in (('attack',100),('defence',100),('power',3000))) and 'defense' not in row:
                result['neutralPaymentBase']=dict(file=owner['receiverFile'],sha256=owner['receiverSha256'],
                    line=tables[0]['line'] if tables else 0,attack=100,defence=100,power=3000)
    return result
