"""Selected public nonfalling ground hit states, actual parameterized functions."""
from hashlib import sha256
import re
from .common_guard import BYTECODE
from .common_jump_start import instructions
from .state200 import collision_boxes

ANIMATION_SOURCE="6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2"
ACTIONS=(5000,5001,5002,5005,5006,5007,5010,5011,5012,5015,5016,5017,5020,5021,5022,5025,5026,5027)

def program(source,library,ir,sources,root,require,pin):
    if root is None:
        require(source.guard_bytecode==BYTECODE,'missing archive-bound normal hit bytecode proof')
    else:
        root=root.resolve();entry=root/'src/bytecode.go'
        require(entry.resolve().is_relative_to(root) and entry.is_file() and entry.stat().st_size<4*1024**2,'missing pinned normal hit bytecode')
        require(sha256(entry.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==BYTECODE,'unexpected normal hit bytecode')
    require({5000,5001,5010,5011}<=set(library['selected']),'local ground hit shadows public source')
    require(not any(re.search(r'(?im)^\s*\[Function\b',text) for text in sources.values()),'unproved competing function')
    rows=source.text.splitlines()
    functions=[]
    for name,params,start,end,header in (
        ('IkSys_GetHitShaking',['lanim'],464,479,'[Function IkSys_GetHitShaking(lAnim)]'),
        ('IkSys_GetHitKnockedBack',['lanim','nextstate'],479,497,'[Function IkSys_GetHitKnockedBack(lAnim, nextState)]')):
        require(rows[start-1].strip()==header,'unproved normal hit function')
        functions.append(dict(name=name,parameters=params,line=start,
            instructions=instructions(enumerate(rows[start:end-1],start+1),require,guard=True,normalhit=True)))
    states=[]
    for n,start,end,axis,physics,header in (
        (5000,497,516,'S','N','[StateDef 5000; type: S; movetype: H; physics: N; velset: 0, 0;]'),
        (5001,516,522,'S','S','[StateDef 5001; type: S; movetype: H; physics: S;]'),
        (5010,522,541,'C','N','[StateDef 5010; type: C; movetype: H; physics: N; velset: 0, 0;]'),
        (5011,541,547,'C','C','[StateDef 5011; type: C; movetype: H; physics: C;]')):
        require(library['declarations'][str(n)]==start and rows[start-1].strip()==header,'unproved normal hit StateDef')
        states.append(dict(state=n,line=start,stateType=axis,physics=physics,moveType='H',animation=None,
            entryVelocity=[0,0] if physics=='N' else None,control=None,
            instructions=instructions(enumerate(rows[start:end-1],start+1),require,guard=True,normalhit=True)))
    animations=[];has_held=False
    for n in ACTIONS:
        found=[a for a in ir['actions'] if a['action']==n]
        require(len(found)==1 and not any(collision_boxes(found[0],1,normalize_edges=True)),f'unproved unique nonattacking normal hit AIR {n}')
        a=found[0];durations=[f['time'] for f in a['frames']]
        held=bool(durations and durations[-1]==-1 and n%10>=5)
        if held:
            # Native Animation.AnimTime = curtime - totaltime; a terminal
            # -1 sets totaltime=-1 and Action increments curtime forever.
            require(source.held_animation_source==ANIMATION_SOURCE,'missing archive-bound held animation clock proof')
            has_held=True
        require(a['loop_start'] is None and 1<=len(durations)<=128 and all(0<v<=3600 for v in durations[:-1]) and
            (held or 0<durations[-1]<=3600) and sum(v if v>0 else 1 for v in durations)<=3600,
            f'unproved finite or terminal-held ground hit AIR {n}')
        animations.append(dict(action=n,durations=durations))
    owner=ir["sourceInfo"]["characterCnsMember"]
    result=dict(format=1,sourceSha256=pin,bytecodeSha256=BYTECODE,ownerFile=owner,ownerSha256=ir["sourceFiles"][owner],airSha256=source.air,functions=functions,states=states,animations=animations)
    if has_held:result['animationSha256']=ANIMATION_SOURCE
    return result
