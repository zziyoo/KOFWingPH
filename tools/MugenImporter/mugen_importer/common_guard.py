"""Selected public ground guard states and two actual no-argument functions."""
from hashlib import sha256
import re
from .common_jump_start import instructions
from .state200 import collision_boxes

BYTECODE='919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8'

def program(source,library,ir,sources,root,require,pin):
    # Additional pinned bytecode proof: own ChangeState short-circuits
    # through StateBlock and CallFunction. Not needed by old import scopes.
    if root is None:
        require(source.guard_bytecode==BYTECODE,'missing archive-bound guard bytecode proof')
    else:
        root=root.resolve();entry=root/'src/bytecode.go'
        require(entry.resolve().is_relative_to(root) and entry.is_file() and entry.stat().st_size<4*1024**2,'missing pinned guard bytecode')
        require(sha256(entry.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==BYTECODE,'unexpected guard bytecode digest')
    require({120,130,131,140}<=set(library['selected']),'local guard state shadows public source')
    require(not any(re.search(r'(?im)^\s*\[Function\b',text) for text in sources.values()),'unproved competing local function')
    rows=source.text.splitlines()
    functions=[]
    for name,start,end in (('IkSys_HiToLoAndLoToHi',254,264),('IkSys_StopGuarding',264,271)):
        require(rows[start-1].strip()==f'[Function {name}()]','unproved guard function header')
        functions.append(dict(name=name,line=start,instructions=instructions(enumerate(rows[start:end-1],start+1),require,guard=True)))
    states=[]
    for state,start,end,axis,ctrl,header in (
        (120,271,291,'U',None,'[StateDef 120; type: U; physics: U;]'),
        (130,291,303,'S',None,'[StateDef 130; type: S; physics: S;]'),
        (131,303,314,'C',None,'[StateDef 131; type: C; physics: C;]'),
        (140,334,349,'U',True,'[StateDef 140; type: U; physics: U; ctrl: 1;]')):
        require(library['declarations'][str(state)]==start and rows[start-1].strip()==header,'unproved guard state header')
        states.append(dict(state=state,line=start,stateType=axis,physics=axis,control=ctrl,
                           instructions=instructions(enumerate(rows[start:end-1],start+1),require,guard=True)))
    animations=[]
    for n in (120,121,130,131,140,141):
        found=[a for a in ir['actions'] if a['action']==n]
        require(len(found)==1 and not any(collision_boxes(found[0],1,normalize_edges=True)),f'unproved unique nonattacking guard AIR {n}')
        a=found[0];durations=[f['time'] for f in a['frames']];held=n in (130,131)
        require(a['loop_start'] is None and 1<=len(durations)<=128 and all(0<v<=3600 for v in durations[:-1]) and
                (durations[-1]==-1 if held else 0<durations[-1]<=3600) and sum(v if v>0 else 1 for v in durations)<=3600,
                f'unproved guard AIR {n} duration')
        animations.append(dict(action=n,durations=durations))
    return dict(format=1,sourceSha256=pin,bytecodeSha256=BYTECODE,functions=functions,states=states,animations=animations)
