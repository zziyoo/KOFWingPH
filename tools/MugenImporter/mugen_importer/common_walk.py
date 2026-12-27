"""Selected public walk State 20 controller, independent of host transitions."""
from .common_jump_start import instructions
from .source_float import bits
from .state200 import collision_boxes


def program(source,library,ir,require,pin):
    require(20 in library['selected'],'local State 20 shadows selected common walk')
    rows=source.text.splitlines();begin=library['declarations']['20'];end=library['declarations']['40']
    require(rows[begin-1].strip()=='[StateDef 20; type: S; physics: S; sprpriority: 0;]',
            'unexpected walk StateDef header')
    code=instructions(enumerate(rows[begin:end-1],begin+1),require)
    owner=ir['sourceInfo']['characterCnsMember'];constants={}
    for section,key,minimum,maximum,name in (
        ('velocity','walk.back',-32,0,'velocity.walk.back.x'),
        ('velocity','walk.fwd',0,32,'velocity.walk.fwd.x'),
        ('movement','stand.friction',0,1,'movement.stand.friction')):
        table=[s for s in ir['otherSections'] if s['title']==section and s['file']==owner]
        require(len(table)==1,'ambiguous owner '+section)
        values=[v for k,v in table[0]['entries'] if k==key]
        require(len(values)==1,'unresolved explicit '+key)
        raw=values[0].strip();value=bits(raw,table[0],key);number=float(raw)
        require(minimum<=number<=maximum and number!=0,'unproved walk constant '+key)
        constants[name]=value
    actions=[]
    for n in (0,5,20,21):
        found=[a for a in ir['actions'] if a['action']==n]
        require(len(found)==1 and not any(collision_boxes(found[0],1,normalize_edges=True)),
                f'unproved unique nonattacking walk AIR {n}')
        a=found[0];durations=[f['time'] for f in a['frames']];loop=a['loop_start']
        require(1<=len(durations)<=128 and all(0<v<=3600 for v in durations) and
                sum(durations)<=3600 and (loop is None or n in (20,21) and 0<=loop<len(durations)),
                f'unproved walk AIR {n} duration/loop')
        actions.append(dict(action=n,durations=durations,loopStart=loop))
    return dict(format=1,sourceSha256=pin,state=20,line=begin,stateType='S',physics='S',
                spritePriority=0,control=None,constants=constants,animations=actions,instructions=code)
