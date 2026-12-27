"""Selected public 105/106; no BB host or presentation claim."""
from .common_jump_start import instructions
from .source_float import bits
from .state200 import collision_boxes


def program(source,library,ir,require,pin):
    require({105,106}<=set(library['selected']),'local State 105/106 shadows selected public backdash')
    rows=source.text.splitlines();states=[]
    for state,next_state,axis,anim,priority,header in (
        (105,106,'A',105,1,'[StateDef 105; type: A; physics: A; ctrl: 0; anim: 105; sprpriority: 1;]'),
        (106,110,'S',47,None,'[StateDef 106; type: S; physics: S; ctrl: 0; anim: 47;]')):
        start=library['declarations'][str(state)];end=library['declarations'][str(next_state)]
        require(rows[start-1].strip()==header,'unexpected backdash StateDef header')
        states.append(dict(state=state,line=start,stateType=axis,physics=axis,animation=anim,
            spritePriority=priority,control=False,instructions=instructions(enumerate(rows[start:end-1],start+1),require,backdash=True)))
    owner=ir['sourceInfo']['characterCnsMember']
    tables=[s for s in ir['otherSections'] if s['title']=='velocity' and s['file']==owner]
    require(len(tables)==1,'ambiguous backdash velocity owner')
    values=[v for k,v in tables[0]['entries'] if k=='run.back']
    require(len(values)==1,'unresolved explicit run.back')
    raw=[c.strip() for c in values[0].split(',')]
    require(len(raw)==2,'unproved run.back vector')
    vector=[bits(v,tables[0],'run.back') for v in raw]
    require(-32<=float(raw[0])<0 and -16<=float(raw[1])<0,'unproved backdash velocity range')
    # Same explicit movement owner and native default threshold as State0.
    from .common_states import movement
    move=movement(ir,source.threshold)
    import struct
    gravity=struct.unpack('<f',struct.pack('<I',move['yaccel']))[0]
    require(.125<=gravity<=4,'unproved bounded backdash gravity')
    animations=[]
    for n in (105,47):
        found=[a for a in ir['actions'] if a['action']==n]
        require(len(found)==1 and not any(collision_boxes(found[0],1,normalize_edges=True)),f'unproved unique nonattacking backdash AIR {n}')
        a=found[0];durations=[f['time'] for f in a['frames']];loop=a['loop_start']
        require(1<=len(durations)<=128 and all(0<v<=3600 for v in durations) and sum(durations)<=3600 and
                (loop is None or 0<=loop<len(durations)),f'unproved finite backdash AIR {n}')
        animations.append(dict(action=n,durations=durations,loopStart=loop))
    return dict(format=1,sourceSha256=pin,states=states,constants={'velocity.run.back.x':vector[0],'velocity.run.back.y':vector[1]},
                movement=move,animations=animations)
