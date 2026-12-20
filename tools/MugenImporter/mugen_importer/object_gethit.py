"""Explicit receiver-owned source corpus for the already verified F44 runtime."""
from copy import deepcopy
from .source_objects import clean, clock, expect, literal, pair
from .combat import rectangle, frac
from .state200 import collision_boxes

ENTRIES=(5000,5010,5020,150,152,154)


def lower(sid, obj, creator, actions, commands, policy, link, rows, lower_neutral):
    from .object_states import assemble
    target=obj['number'];header=dict(obj['entries'])
    expect(header.get('movetype')=='I' and header.get('physics')=='N',obj,'statedef','receiver needs its own I/N entry')
    setters=[c for c in obj['controllers'] if c['type']=='lifeset']
    expect(len(setters)==1,obj,'life','one source birth LifeSet required')
    setter=setters[0];fields=clean(setter,{'value'})
    expect(clock(setter,'time')==0 and fields.get('persistent')=='0' and obj['controllers'][0] is setter,
           setter,'life','birth LifeSet must precede all source controls and execute once')
    hp=literal(fields.get('value'),setter,'value');expect(1<=hp<=100000,setter,'value','invalid receiver health')
    anim=literal(header.get('anim'),obj,'anim');matches=actions[anim]
    expect(len(matches)==1,obj,'anim','receiver AIR must be unambiguous')
    action=matches[0];hurt=collision_boxes(action,2,normalize_edges=True)
    expect(hurt and hurt[0] and all(h==hurt[0] for h in hurt) and not any(collision_boxes(action,1)),
           obj,'anim','receiver needs one static hurt shape and no attacks')
    shadow_rows=deepcopy(rows)
    shadow_rows[target][0]['controllers']=[c for c in shadow_rows[target][0]['controllers'] if c['type']!='lifeset']
    # F45 legacy receiver profiles keep their scoped static shape. For a paired
    # F46 receiver every machine program has its own authored collision timeline;
    # the neutral controller adapter sees a collision-free shadow, never the runtime.
    shadow_actions=deepcopy(actions)
    timelines={}
    if link.transfer_runtime:
        from .object_states import reachable
        states=reachable(target,rows)
        for state in ENTRIES:states.update(reachable(state,rows))
        for state in sorted(states):
            if len(rows.get(state,()))!=1:continue  # the controller assembler diagnoses the missing state
            row=rows[state][0]
            animation=literal(dict(row['entries']).get('anim'),row,'anim')
            found=actions[animation]
            expect(len(found)==1,row,'anim','paired receiver needs unique authored AIR')
            air=found[0]
            try:
                strikes=collision_boxes(air,1)
                boxes=collision_boxes(air,2,normalize_edges=True)
            except ValueError as error:
                expect(False,row,'anim',str(error))
            expect(not any(strikes) and 0<len(boxes)<=128 and all(len(element)<=16 for element in boxes)
                and not any(element and frame['flip'] for element,frame in zip(boxes,air['frames'])),row,'anim',
                'paired receiver AIR requires bounded, unflipped Clsn2 and no Clsn1')
            timelines[animation]=[[rectangle(box) for box in element] for element in boxes]
            shadow_actions[animation][0]['collisions']=[]
        expect(len(link.receiver_air.keys()|timelines.keys())<=128,obj,'anim','paired receiver AIR timeline budget exceeded')
    else:
        shadow_actions[anim][0]['collisions']=[]
    definition,slots,physical=assemble(sid,target,creator,False,shadow_actions,commands,policy,link,shadow_rows,lower_neutral)
    from .object_states import transitions
    expect(target not in transitions(definition),obj,'life','return to birth LifeSet needs a real state re-entry life controller')
    sites=[r for r in link.rules if r['targetDefinitionId']==definition['id']]
    expect(len(sites)==1 and sites[0]['phase']=='GlobalTick',creator,'pos',
           'receiver import currently proves one root GlobalTick allocation site')
    placement=clean(creator,{'helpertype','id','stateno','keyctrl','pos','postype','pausemovetime','supermovetime','facing','name','ownpal'},independent_pause=True)
    expect(placement.get('postype','p1')=='p1' and placement.get('keyctrl','0')=='0',creator,'pos','receiver source owner/position is unproved')
    x,y=pair(placement.get('pos','0,0'),creator,'pos')
    expect(max(abs(x),abs(y))<=2048,obj,'pos','receiver spawn outside bounded combat domain')
    for rule in link.rules:
        if rule['targetDefinitionId']==definition['id']:
            rule['space']={'basis':'Parent','x':x,'y':y}
    definition['combat']={'maxHealth':hp,'spawnX':frac(0),'spawnY':frac(0),'velocityX':frac(0),'velocityY':frac(0),'gravity':frac(0),'phases':[
        {'firstTick':0,'sourceState':target,'animation':anim,'hurtboxes':[rectangle(r) for r in hurt[0]],'attacks':[]}]}
    for state in ENTRIES:
        expect(any(s['program']['state']==state and s['program']['initialMoveType']=='H' for s in definition.get('states',())),
               obj,'gethit','receiver is missing its actual local H entry '+str(state))
        link.edge('implicit-owned-gethit-entry',f'object:{target}',f'object:{state}',obj,'statedef','accepted-contact/local-source-corpus')
    link.receiver_air.update(timelines)
    return definition,slots,physical
