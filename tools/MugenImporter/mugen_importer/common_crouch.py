"""Selected public crouching states; controller program, not a host."""
from .common_jump_start import instructions
from .source_float import bits
from .state200 import collision_boxes


def program(source,library,ir,require,pin):
    rows=source.text.splitlines()
    declarations=library['declarations']
    specs=((10,11,'C',None),(11,12,'C',0),(12,20,'S',None))
    states=[]
    for n,following,axis,priority in specs:
        require(n in library['selected'],f'local State {n} shadows selected public crouch state')
        start,end=declarations[str(n)],declarations[str(following)]
        header=f'[StateDef {n}; type: {axis}; physics: {axis}; anim: {n};'+(' sprpriority: 0;' if priority==0 else '')+']'
        require(rows[start-1].strip()==header,'unexpected crouch StateDef header')
        code=instructions(enumerate(rows[start:end-1],start+1),require)
        states.append(dict(state=n,line=start,stateType=axis,physics=axis,animation=n,
                           spritePriority=priority,control=None,instructions=code))
    owner=ir['sourceInfo']['characterCnsMember']
    tables=[s for s in ir['otherSections'] if s['title']=='movement' and s['file']==owner]
    require(len(tables)==1,'ambiguous movement source for crouch')
    row=tables[0];movement={}
    for key in ('crouch.friction','crouch.friction.threshold'):
        values=[v for k,v in row['entries'] if k==key]
        require(len(values)==1,'unresolved explicit '+key)
        movement[key]=bits(values[0],row,key)
        value=float(values[0])
        require((0<value<=1 if key=='crouch.friction' else 0<=value<=16),'unproved crouch constant '+key)
    actions=[]
    for n in (6,10,11,12):
        found=[a for a in ir['actions'] if a['action']==n]
        if n==6 and not found:continue
        require(len(found)==1 and found[0]['loop_start'] is None and
                not any(collision_boxes(found[0],1,normalize_edges=True)),f'unproved owned crouch AIR {n}')
        durations=[f['time'] for f in found[0]['frames']]
        require(1<=len(durations)<=128 and all(0<v<=3600 for v in durations[:-1]) and
                (durations[-1]==-1 if n==11 else 0<durations[-1]<=3600) and
                0<sum(durations[:-1])+max(1,durations[-1])<=3600,f'unproved AIR {n} duration')
        actions.append(dict(action=n,durations=durations))
    return dict(format=1,sourceSha256=pin,states=states,movement=movement,animations=actions)
