"""Literal normal root HitDef receipt, independent of guard defaults."""
from .common_guard_contact import compile_contact,integer,scalar,unique
from .common_states import compile_ground_hit,require,PIN
from .source_ir import build_ir

def compile_owner(sources,air,states):
    ir=build_ir(sources,air)
    body=compile_ground_hit(sources,air,None)
    owner=body['program']
    mov=[x for x in ir['otherSections'] if x['title']=='movement' and x['file']==owner['ownerFile']]
    require(len(mov)==1,'unique normal hit receiver movement')
    m=unique(mov[0]['entries'])
    def friction(k):
        f=scalar(m[k],1);require(f>0,'unproved normal hit friction');return f
    records=[]
    for n in states:
        g=compile_contact(sources,air,sources,air,n,None,normal=True)['receipt']
        c=next(c for s in ir['states'] if s['number']==n for c in s['controllers'] if c['type']=='hitdef')
        row=unique(c['entries'])
        def pair(k):
            p=[integer(x.strip()) for x in row[k].split(',')]
            require(len(p)==2,'explicit normal hit tuple');return p
        h=integer(row['ground.hittime']);require(1<=h<=598,'unproved normal hit authored duration')
        slide=integer(row['ground.slidetime']) if 'ground.slidetime' in row else None
        v=scalar(row.get('ground.velocity','0'))
        require(v==0,'normal hit host requires zero ground velocity')
        ground={'high':1,'low':2}.get(row.get('ground.type','High').lower())
        anim={'light':0,'medium':1,'hard':2}.get(row.get('animtype','Light').lower())
        require(ground is not None and anim is not None,'unproved ground hit type')
        p=pair('pausetime')
        r={k:g[k] for k in ('state','controllerIndex','attackerFile','attackerLine','attackerSha256')}
        r.update(triggerTime=int(row['trigger1'].split('=')[1]),authoredHit=h,authoredSlide=slide,
            hitTime=h+1,slideTime=slide or 0,attackerPause=p[0],shakeTime=p[1],groundType=ground,animType=anim,groundTypeSource=row.get('ground.type'),animTypeSource=row.get('animtype'),
            groundVelocity=v,damage=pair('damage')[0],attackerPower=pair('getpower')[0],receiverPower=pair('givepower')[0],
            standOverride=scalar(row['stand.friction'],1) if 'stand.friction' in row else None,
            crouchOverride=scalar(row['crouch.friction'],1) if 'crouch.friction' in row else None)
        records.append(r)
    require(records,'missing normal hit sites')
    tables=[x for x in ir['otherSections'] if x['title']=='data']
    require(not tables or len(tables)==1 and tables[0]['file']==owner['ownerFile'],'unproved normal payment Data source')
    data=unique(tables[0]['entries']) if tables else {}
    require(all(data.get(k,str(v)).strip()==str(v) for k,v in (('attack',100),('defence',100),('power',3000))) and 'defense' not in data,'unproved neutral native normal payment')
    return dict(format=1,neutralPaymentBase=dict(file=owner['ownerFile'],sha256=owner['ownerSha256'],line=tables[0]['line'] if tables else 0,attack=100,defence=100,power=3000),charSha256=PIN['src/char.go'],receiverFile=owner['ownerFile'],receiverSha256=owner['ownerSha256'],
        receiverLine=mov[0]['line'],standFriction=friction('stand.friction'),crouchFriction=friction('crouch.friction'),
        attackReceipts=records,groundHit=body,dependencyClosed=False,finalLinked=False)
