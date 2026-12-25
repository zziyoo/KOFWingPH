"""Bounded standing A/HitDef track for an owned F47 I/A/H object corpus."""
from collections import defaultdict

from .combat_profile import constant
from .source_objects import OBJECT_HIT_FIELDS, clean, clock, combat_attack_descriptor, expect, literal, pair


def lower_attack(state, air, strike_elements, link, policy):
    header=dict(state['entries'])
    expect(header.get('type')=='S' and header.get('physics')=='N' and 'velset' not in header,state,'statedef',
           'owned A state requires standing N and no velocity override')
    controls=state['controllers']
    hits=[c for c in controls if c['type']=='hitdef']
    expect(len(hits)==1,state,'hitdef','owned A state requires one actual source HitDef')
    hit=hits[0]
    fields=clean(hit,OBJECT_HIT_FIELDS)
    times=[f['time'] for f in air['frames']]
    expect(air['loop_start'] is None and all(0<t<=3600 for t in times) and 0<sum(times)<=3600,
           state,'anim','owned A state needs a bounded non-looping first AIR pass')
    total=sum(times)
    exits=[c for c in controls if c['type'] in ('changestate','selfstate','destroyself')]
    expect(len(exits)==1 and exits[0] is controls[-1] and clock(exits[0],'time')==total-1,
           state,'value','owned A state needs one authored exit at the last AIR tick')
    expect(all(c['type'] in ('null','varset','varadd','hitdef','changestate','selfstate','destroyself') for c in controls),
           state,'type','unproved owned A controller side effect')
    activation=clock(hit,'time')
    shape_ticks=defaultdict(list)
    active=[]
    tick=0
    for frame,boxes in zip(air['frames'],strike_elements):
        span=list(range(tick,tick+frame['time']))
        if boxes:
            active.extend(span)
            for edges in boxes:shape_ticks[tuple(edges)].extend(span)
        tick+=frame['time']
    expect(active and 0<activation==active[0] and active[-1]<total-1 and len(shape_ticks)<=16,
           hit,'trigger','HitDef must execute at the first active AIR tick before the authored exit')
    expect(fields.get('ground.velocity','0')=='0' and fields.get('guard.velocity','0')=='0' and
           pair(fields.get('getpower',''),hit,'getpower')==(0,0) and pair(fields.get('givepower',''),hit,'givepower')==(0,0),
           hit,'ground.velocity','owned A contact currently admits no velocity or resource transfer')
    attacks=[]
    for shape,ticks in shape_ticks.items():
        expect(ticks==list(range(ticks[0],ticks[-1]+1)),hit,'anim','non-contiguous owned A shape needs an explicit collision adapter')
        attacks.append(combat_attack_descriptor(hit,shape,ticks,policy))
    # A real source HitDef runs in the machine at time=k and owns its payload.
    # Do not let static collision descriptors substitute for a missing activation.
    hit_id=literal(fields.get('id','0'),hit,'id');expect(hit_id>=0,hit,'id','negative source selection ID is unproved')
    damage,chip=pair(fields.get('damage','0,0'),hit,'damage')
    pa,pd=pair(fields.get('pausetime','0,0'),hit,'pausetime')
    ga,gd=pair(fields.get('guard.pausetime',fields.get('pausetime','0,0')),hit,'guard.pausetime')
    capture={k:constant(v).document() for k,v in dict(id=hit_id,damage=damage,guarddamage=chip,
        hitpauseattacker=pa,hitpausedefender=pd,guardpauseattacker=ga,guardpausedefender=gd).items()}
    node=link.node(f"owned-actor-hitdef:{state['number']}",'owned-state-hitdef',hit,stateNumber=state['number'],activation=activation)
    link.edge('contains-authored-hitdef',f"object:{state['number']}",node,hit,'type','ordered-state-controller')
    link.edge('activates-combat-shape',node,link.animation(air['action']),hit,'trigger1','local-state-contact-window')
    return capture,attacks
