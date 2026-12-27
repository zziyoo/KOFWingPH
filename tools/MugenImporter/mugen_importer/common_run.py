"""Selected public run 100; no host run command or roster admission."""
from .common_jump_start import instructions
from .source_float import bits
from .state200 import collision_boxes


def program(source,library,ir,require,pin):
    require(100 in library['selected'],'local State 100 shadows selected common run')
    rows=source.text.splitlines();begin=library['declarations']['100'];end=library['declarations']['105']
    require(rows[begin-1].strip()=='[StateDef 100; type: S; physics: S; anim: 100; sprpriority: 1;]',
            'unexpected run StateDef header')
    code=instructions(enumerate(rows[begin:end-1],begin+1),require,run_flags=True)
    owner=ir['sourceInfo']['characterCnsMember']
    tables=[s for s in ir['otherSections'] if s['title']=='velocity' and s['file']==owner]
    require(len(tables)==1,'ambiguous run owner velocity')
    values=[v for k,v in tables[0]['entries'] if k=='run.fwd']
    require(len(values)==1,'unresolved explicit run.fwd')
    components=[x.strip() for x in values[0].split(',')]
    require(1<=len(components)<=2,'unproved run.fwd arity')
    literal=[bits(c,tables[0],'run.fwd') for c in components]
    require(0<float(components[0])<=32 and (len(components)==1 or float(components[1])==0),'unproved grounded run.fwd')
    found=[a for a in ir['actions'] if a['action']==100]
    require(len(found)==1 and not any(collision_boxes(found[0],1,normalize_edges=True)),'unproved unique nonattacking run AIR100')
    a=found[0];durations=[f['time'] for f in a['frames']];loop=a['loop_start']
    require(1<=len(durations)<=128 and all(0<v<=3600 for v in durations) and sum(durations)<=3600
            and type(loop) is int and 0<=loop<len(durations),'unproved explicit run AIR100 loop')
    return dict(format=1,sourceSha256=pin,state=100,line=begin,stateType='S',physics='S',
                spritePriority=1,control=None,constants={'velocity.run.fwd.x':literal[0]},
                animation=dict(action=100,durations=durations,loopStart=loop),instructions=code)
