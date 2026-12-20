"""Explicit receiver-owned source corpus for the already verified F44 runtime."""
from copy import deepcopy
from .source_objects import clean, clock, expect, literal, pair
from .combat import rectangle, frac
from .state200 import collision_boxes
from .source_coordinates import base_mugen1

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
    timelines={};owned={};captures={}
    actor=sid in link.attack_state_objects
    if actor:
        info=link.original.get('sourceInfo',{})
        try:base_mugen1(info)
        except ValueError as error:
            expect(False,{'file':info.get('definitionMember',obj['file']),
                          'line':info.get('definitionInfoLine',obj['line'])},
                   'localcoord','owned A/H: '+str(error))
    hit_entries=(*ENTRIES,5050) if link.target_bind_runtime else ENTRIES
    if link.target_bind_runtime:
        fall=rows.get(5050,())
        expect(len(fall)==1 and all(fall[0]['headerAxes'][axis]=={'origin':'explicit','value':value} for axis,value in (('type','A'),('movetype','H'),('physics','N'))) and
               'velset' not in dict(fall[0]['entries']),obj,'gethit',
               'TargetBind needs a unique receiver-owned A/H/N fall State 5050 with no unproved entry velocity')
    if link.transfer_runtime or actor:
        from .object_states import reachable
        states=reachable(target,rows)
        for state in hit_entries:states.update(reachable(state,rows))
        for state in sorted(states):
            if len(rows.get(state,()))!=1:continue  # the controller assembler diagnoses the missing state
            row=rows[state][0]
            entries=dict(row['entries'])
            if actor:
                allowed={'null','varset','varadd','changestate','selfstate','destroyself','hitdef'}|({'lifeset'} if state==target else set())
                expect('velset' not in entries and all(c['type'] in allowed for c in row['controllers']),row,'type',
                       'owned A/H motion and unsupported state side effects are not part of the linked corpus')
            if link.target_bind_runtime:
                expect('velset' not in entries,row,'velset','TargetBind does not admit a concurrent receiver velocity header')
                for control in row['controllers']:
                    kind=control['type']
                    if kind in {'null','varset','varadd','changestate','selfstate','destroyself'} or kind=='lifeset' and state==target:
                        continue
                    expect(state==5050 and kind=='veladd',control,'type',
                           'TargetBind does not admit concurrent receiver motion or side effects')
                    gravity=clean(control,{'y'})
                    rate=literal(gravity.get('y'),control,'y')
                    # Require all three source conditions, with no alternative trigger group.
                    tests=[(k,''.join(v.lower().split())) for k,v in control['entries'] if k.startswith('trigger')]
                    expect(1<=rate<=16 and gravity.get('ignorehitpause','0')=='0' and
                           {'gethitvar(isbound)=0','gethitvar(hitshaketime)=0','posy<0'}<={v for k,v in tests}
                           and all(k in ('triggerall','trigger1') for k,v in tests),control,'trigger',
                           'TargetBind gravity needs a literal downward rate, unbound, airborne and outside hit shake')
            animation=literal(entries.get('anim'),row,'anim')
            found=actions[animation]
            expect(len(found)==1,row,'anim','paired receiver needs unique authored AIR')
            air=found[0]
            try:
                strikes=collision_boxes(air,1)
                boxes=collision_boxes(air,2,normalize_edges=True)
            except ValueError as error:
                expect(False,row,'anim',str(error))
            is_attack=actor and dict(row['entries']).get('movetype')=='A'
            expect((is_attack or not any(strikes)) and 0<len(boxes)<=128 and all(len(element)<=16 for element in boxes)
                and not any((hit or wound) and frame['flip'] for hit,wound,frame in zip(strikes,boxes,air['frames'])),row,'anim',
                'owned AIR uses bounded unflipped Clsn2 and no Clsn1 outside an actual A state')
            elements=[[rectangle(box) for box in element] for element in boxes]
            if actor:
                attacks=[]
                if is_attack:
                    from .object_actor_corpus import lower_attack
                    captures[state],attacks=lower_attack(row,air,strikes,link,policy)
                owned[state]=dict(state=state,animation=animation,elements=elements,attacks=attacks)
            else:timelines[animation]=elements
            shadow_actions[animation][0]['collisions']=[]
        expect(len(link.receiver_air.keys()|timelines.keys())<=128,obj,'anim','paired receiver AIR timeline budget exceeded')
    else:
        shadow_actions[anim][0]['collisions']=[]
    def lower(*args,**kwargs):
        return lower_neutral(*args,**kwargs,actor_hit=captures.get(args[1]['number']))
    definition,slots,physical=assemble(sid,target,creator,False,shadow_actions,commands,policy,link,shadow_rows,lower)
    if actor:
        expect(bool(captures),obj,'movetype','owned A/H declaration requires a reachable offensive state')
        for row in [definition,*definition.get('states',())]:
            p=row['program'];track=owned[p['state']]
            if track['attacks']:
                track['sourceHitDefController']=next(i for i,c in enumerate(p['controllers']) if c['kind']=='hitdef')
        definition['stateCombat']=[owned[n] for n in sorted(owned)]
    from .object_states import transitions
    expect(target not in transitions(definition),obj,'life','return to birth LifeSet needs a real state re-entry life controller')
    sites=[r for r in link.rules if r['targetDefinitionId']==definition['id']]
    expect(len(sites)==1 and sites[0]['phase']=='GlobalTick',creator,'pos',
           'receiver import currently proves one root GlobalTick allocation site')
    placement=clean(creator,{'helpertype','id','stateno','keyctrl','pos','postype','pausemovetime','supermovetime','facing','name','ownpal'},independent_pause=True)
    expect(placement.get('postype','p1')=='p1' and placement.get('keyctrl','0')=='0',creator,'pos','receiver source owner/position is unproved')
    x,y=pair(placement.get('pos','0,0'),creator,'pos')
    expect(max(abs(x),abs(y))<=2048,obj,'pos','receiver spawn outside bounded combat domain')
    if actor:
        expect(y==0 and all('pauseClock' not in r for r in sites),creator,'pos',
               'owned A/H has no vertical birth offset or independent scripted pause allowance')
    for rule in link.rules:
        if rule['targetDefinitionId']==definition['id']:
            rule['space']={'basis':'Parent','x':x,'y':y}
    definition['combat']={'maxHealth':hp,'spawnX':frac(0),'spawnY':frac(0),'velocityX':frac(0),'velocityY':frac(0),'gravity':frac(0),'phases':[
        {'firstTick':0,'sourceState':target,'animation':anim,'hurtboxes':[rectangle(r) for r in hurt[0]],'attacks':[]}]}
    for state in hit_entries:
        expect(any(s['program']['state']==state and s['program']['initialMoveType']=='H' for s in definition.get('states',())),
               obj,'gethit','receiver is missing its actual local H entry '+str(state))
        link.edge('implicit-owned-gethit-entry',f'object:{target}',f'object:{state}',obj,'statedef','accepted-contact/local-source-corpus')
    link.receiver_air.update(timelines)
    return definition,slots,physical
