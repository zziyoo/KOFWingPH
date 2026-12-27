"""Selected public ground guard-hit states, actual parameterized functions."""
from .common_guard import program as guard_program,BYTECODE
from .common_jump_start import instructions
from .state200 import collision_boxes


def program(source,library,ir,sources,root,require,pin):
    guard=guard_program(source,library,ir,sources,root,require,pin)
    require({150,151,152,153}<=set(library['selected']),'local guard hit shadows public source')
    rows=source.text.splitlines()
    first=guard['functions'][0]
    functions=[dict(**first,parameter=None)]
    for name,param,start,end in (('IkSys_GuardShaking','anim',349,357),('IkSys_GuardKnockedBack','nextState',357,374)):
        require(rows[start-1].strip()==f'[Function {name}({param})]','unproved guard hit function header')
        functions.append(dict(name=name,parameter=param.lower(),line=start,
            instructions=instructions(enumerate(rows[start:end-1],start+1),require,guard=True,guardhit=True)))
    states=[]
    for n,start,end,axis,physics,anim,header in (
        (150,374,383,'S','N',None,'[StateDef 150; type: S; movetype: H; physics: N; velset: 0, 0;]'),
        (151,383,389,'S','S',150,'[StateDef 151; type: S; movetype: H; physics: S; anim: 150;]'),
        (152,389,398,'C','N',None,'[StateDef 152; type: C; movetype: H; physics: N; velset: 0, 0;]'),
        (153,398,404,'C','C',151,'[StateDef 153; type: C; movetype: H; physics: C; anim: 151;]')):
        require(library['declarations'][str(n)]==start and rows[start-1].strip()==header,'unproved guard hit StateDef')
        states.append(dict(state=n,line=start,stateType=axis,physics=physics,moveType='H',animation=anim,
            entryVelocity=[0,0] if anim is None else None,control=None,
            instructions=instructions(enumerate(rows[start:end-1],start+1),require,guard=True,guardhit=True)))
    animations=[]
    for n in (150,151):
        found=[a for a in ir['actions'] if a['action']==n]
        require(len(found)==1 and not any(collision_boxes(found[0],1,normalize_edges=True)),f'unproved unique nonattacking guard hit AIR {n}')
        a=found[0];durations=[f['time'] for f in a['frames']]
        require(a['loop_start'] is None and 1<=len(durations)<=128 and all(0<v<=3600 for v in durations[:-1]) and
                durations[-1]==-1 and sum(v if v>0 else 1 for v in durations)<=3600,f'unproved held guard hit AIR {n}')
        animations.append(dict(action=n,durations=durations))
    return dict(format=1,sourceSha256=pin,bytecodeSha256=BYTECODE,functions=functions,states=states,animations=animations)
