"""E3: bounded CMD route proof feeding the existing native command/cancel paths."""
from collections import defaultdict
from fractions import Fraction

from .combat import frac, number, command
from .combat_profile import ast_document, constant
from .expressions import Expr, evaluate
from .source_motion import fixed_point_raw
from .source_text import source_lines

SCALE=65536
CONTACT={'movehit':'hit','moveguarded':'guard','movecontact':'contact'}


class RouteGap(ValueError):
    def __init__(self,row,reason):
        self.gap=dict(file=row['file'],line=row['line'],field='ordered-route',reason=reason)
        super().__init__(reason)


def source_constants(ir,sources):
    result={}
    for row in ir['otherSections']:
        section=row['title']
        if section not in ('size','velocity'):continue
        section_lines=source_lines(sources[row['file']])
        lines=defaultdict(list)
        for i in range(row['line'],len(section_lines)):
            code=section_lines[i].partition(';')[0].strip()
            if code.startswith('['):break
            if '=' in code:lines[code.split('=',1)[0].strip().lower()].append(i+1)
        for key,text in row['entries']:
            if section=='size' and key not in ('ground.front','ground.back','air.front','air.back'):continue
            if section=='velocity' and key not in ('walk.fwd','walk.back','run.fwd','run.back'):continue
            if section=='velocity' and ',' in text:
                parts=text.split(',')
                if len(parts)!=2:raise RouteGap(row,'invalid source velocity constant '+key)
                values=dict(zip((key+'.x',key+'.y'),parts))
            else:values={key:text}
            for name,raw in values.items():
                ident=section+'.'+name
                if ident in result:raise RouteGap(row,'duplicate source constant '+ident)
                try:value=number(raw)
                except (SyntaxError,ValueError,ZeroDivisionError) as error:raise RouteGap(row,str(error)) from error
                result[ident]=dict(value=value,file=row['file'],line=lines[key][0],key=key,section=section,
                    source=text,sha256=ir['sourceFiles'][row['file']])
    return result


def fold(n,constants):
    if n.kind=='redirect' or n.kind=='call' and n.value in ('helper','numhelper','numproj','numprojid',
        'numtarget','projhit','projguarded','projcontact','playeridexist'):
        raise ValueError('object-dependent trigger requires R19-F: '+n.value)
    if n.kind=='call' and n.value=='const':
        name=n.args[0].value if len(n.args)==1 and n.args[0].kind=='symbol' else ''
        if name not in constants:raise ValueError('unresolved character source constant: '+name)
        return constant(constants[name]['value'])
    return Expr(n.kind,n.value,tuple(fold(a,constants) for a in n.args))


def dnf(n):
    if n.kind in ('group','binary') and n.value in ('&&','||'):
        a,b=map(dnf,n.args)
        result=[x+y for x in a for y in b] if n.value=='&&' else a+b
        if len(result)>16:raise ValueError('too many ordered trigger groups')
        return result
    return [(n,)]


def read_route(row,target,rank,constants,source=None,posture=None):
    def relation(n,symbol,ops):
        return n.kind=='binary' and n.value in ops and n.args[0]==Expr('symbol',symbol)
    try:
        values=dict(row['entries'])
        if set(values)-{'type','value','ctrl',*(k for k in values if k.startswith('trigger'))} or values.get('ctrl','0')!='0':
            raise ValueError('unsupported ChangeState attributes for ordered route')
        if row['condition'] is None:raise ValueError('unparsed ordered condition')
        arms=[];identities=set()
        for conditions in dnf(fold(ast_document(row['condition']),constants)):
            old=source;pose=posture;name=None;minimum=None;limit=None;ctrl=False;contact=None;clock=[]
            for n in conditions:
                if relation(n,'command',('=',)) and n.args[1].kind=='string':
                    if name is not None:raise ValueError('multiple literal CMD gates in one branch')
                    name=n.args[1].value
                elif relation(n,'statetype',('=',)) and n.args[1].kind=='string':
                    if pose is not None and pose!=n.args[1].value:raise ValueError('contradictory posture')
                    pose=n.args[1].value
                elif n==Expr('symbol','ctrl') or n==Expr('binary','=',(Expr('symbol','ctrl'),constant(1))):
                    ctrl=True
                elif relation(n,'stateno',('=',)):
                    v=evaluate(n.args[1],{})
                    if type(v) is not int or old is not None and old!=v:raise ValueError('contradictory source state')
                    old=v
                elif relation(n,'p2bodydist x',('<','<=')):
                    v=fixed_point_raw(Fraction(evaluate(n.args[1],{})),'body distance')-int(n.value=='<')
                    if v<0:raise ValueError('negative threshold outside body distance adapter')
                    limit=v if limit is None else min(v,limit)
                elif n.kind=='symbol' and n.value in CONTACT:
                    if contact:raise ValueError('multiple contact predicates in one branch')
                    contact=CONTACT[n.value]
                else:
                    for node in n.walk():
                        if (node.kind in ('assign','redirect') or
                            node.kind=='call' and node.value!='animelemtime' or
                            node.kind=='symbol' and node.value not in ('time','animtime') and not node.value.startswith('animelemtime(')):
                            raise ValueError('unmapped ordered source condition: '+node.value)
                    clock.append(n)
            if pose not in ('S','C'):raise ValueError('ordered CMD requires explicit grounded posture')
            if old is None:
                if not ctrl or not name or clock or contact:raise ValueError('neutral route needs control and literal CMD')
            elif ctrl or (source is None)==(name is None):raise ValueError('unmapped command/control ownership')
            identities.add((old,pose,name,limit))
            arms.append((tuple(clock),contact))
        if len(identities)!=1:raise ValueError('ordered branches disagree on predecessor/command/posture/distance')
        old,pose,name,limit=identities.pop()
        if len(set(arms))!=len(arms):raise ValueError('duplicate source trigger branches')
        return dict(source=old,target=target,posture=pose,command=name,maximum=limit,arms=arms,row=row,rank=rank,
                    kind='neutral' if old is None else 'automatic' if name is None else 'cancel')
    except (ValueError,KeyError,ZeroDivisionError) as error:raise RouteGap(row,str(error)) from error


def source_widths(constants):
    result={}
    for pose in ('ground','air'):
        names={axis:'size.'+pose+'.'+axis for axis in ('front','back')}
        if pose=='air' and not any(n in constants for n in names.values()):continue
        if not all(n in constants for n in names.values()):raise ValueError('missing source Size '+pose+' widths')
        result[pose+'BodyWidths']={axis:frac(constants[n]['value']) for axis,n in names.items()}
    return result


def ticks(arm,move):
    prog=move['sourceProgram'];start,active,end=[move[k] for k in ('startupFrames','activeFrames','recoveryFrames')]
    total=start+active+end
    result=[]
    for t in range(total):
        context={'time':t,'animtime':t-total,**{f'animelemtime({i+1})':t-at for i,at in enumerate(prog['frameStarts'])}}
        for clock in arm:
            # Source expression represents AnimElemTime as a call, evaluator binds by this same key.
            if not evaluate(clock,context):break
        else:result.append(t)
    if not result or result!=list(range(result[0],result[-1]+1)):
        raise ValueError('route window is not contiguous on its actual source clock')
    return result


def realize(route, move, target, buffer):
    result=[]
    lim=route['maximum']
    p=move['sourceProgram']
    if p['initialStateType']!=route['posture'] or any(c['kind']=='statetypeset' and 'statetype' in c['values']
                                                    for c in p['controllers']):
        raise ValueError('ordered source route cannot prove its live source posture')
    if route['kind']=='automatic':
        if len(route['arms'])!=1 or lim is not None or route['arms'][0][1] not in ('hit','contact'):
            raise ValueError('automatic route requires one contact-confirmed clock clause')
        clock,contact=route['arms'][0];ts=ticks(clock,move)
        return dict(targetMoveId=target['moveId'],earliestTick=ts[0],latestTick=ts[-1],requiresHit=contact=='hit',orderedSourceRoute=True)
    target_gate=target.get('maximumStartBodyDistance')
    if target_gate and (lim is None or Fraction(**target_gate)*SCALE<lim):
        raise ValueError('cancel has wider distance than target neutral gate')
    start,active=move['startupFrames'],move['activeFrames']
    for clock,contact in route['arms']:
        ts=ticks(clock,move)
        if ts[0]<=start:raise ValueError('startup cancel and exact first active tick not supported')
        phases=[]
        if ts[0]<=start+active:phases.append('Active')
        if ts[-1]>start+active:phases.append('Recovery')
        spec=dict(targetMoveId=target['moveId'],windowFirstFrame=ts[0],windowLastFrame=ts[-1],phases=','.join(phases),
                  requiresHitConfirm=contact in ('contact','hit'),requiresBlockConfirm=contact in ('contact','guard'),
                  allowWhiff=contact is None,maximumInputAge=buffer-1,orderedSourceRoute=True)
        if lim is not None:spec['maximumBodyDistance']=frac(Fraction(lim,SCALE))
        result.append(spec)
    return result


def plan(ir,sources,states,commands,routes,policy,terminals,fighter_id):
    from .whole_registry import _shape
    constants=source_constants(ir,sources);result=[];errors=[];bad=set()
    by_line=sorted((c['file'],c['line'],n,c) for n,rows in routes.items() for c in rows)
    # File ordering follows parser input, never alphabetically guessed.
    order={x:i for i,x in enumerate(ir['sourceFileOrder'])}
    for rank,(_,_,n,c) in enumerate(sorted(by_line,key=lambda x:(order[x[0]],x[1]))):
        try:r=read_route(c,n,rank,constants)
        except RouteGap as exc:
            errors.append({**exc.gap,'state':n});bad.update(states);continue  # unclassified global could compete
        result.append(r)
    for n,rows in states.items():
        if len(rows)!=1:continue
        state=rows[0]
        for c in state['controllers']:
            deps=c['stateDependencies']
            if c['type']!='changestate' or len(deps)!=1 or str(deps[0]) in terminals:continue
            try:r=read_route(c,deps[0],100000+c['line'],constants,n,dict(state['entries']).get('type'))
            except RouteGap as exc:errors.append({**exc.gap,'state':n});bad.add(n);continue
            result.append(r)
    groups=defaultdict(list);incoming=defaultdict(list);outgoing=defaultdict(list);cmds={}
    for r in result:
        n=r['target'];s=r['source'];name=r['command']
        incoming[n].append(r)
        if s is not None:outgoing[s].append(r)
        else:groups[name,r['posture']].append(r)
        if name is None:continue
        if name not in cmds:
            try:
                rows=commands[name]
                bufs={int(dict(c['entries']).get('buffer.time','1')) for c in rows}
                if len(bufs)!=1 or not 1<=next(iter(bufs))<=8:raise ValueError('invalid CMD buffer.time aliases')
                shapes=[_shape(command(dict(c['entries'])['command'],policy['buttons'])) for c in rows]
                cmds[name]=dict(id=fighter_id+'Cmd'+str(len(cmds)),rank=r['rank'],buffer=bufs.pop(),shapes=shapes)
            except (KeyError,ValueError) as error:
                errors.append({**RouteGap(r['row'],'unresolved literal CMD: '+str(error)).gap,'state':n})
                # A neutral route has no source state: None is a route
                # marker, not a state ID in the closure/diagnostic set.
                bad.add(n)
                if s is not None:bad.add(s)
                continue
    for (name,pose),seq in groups.items():
        limits=[r['maximum'] for r in seq]
        if any(limits[i] is None or limits[i+1] is not None and limits[i]>=limits[i+1] for i in range(len(seq)-1)):
            for r in seq:
                bad.add(r['target'])
                errors.append({**RouteGap(r['row'],'source order is not increasing distance followed by optional fallback').gap,
                               'state':r['target']})
    # Native recognition keeps one result. A more specific /F+x may preempt a
    # bare x only if its own unconditional neutral route precedes that entire group.
    used=list(cmds)
    for i,a in enumerate(used):
        for b in used[i+1:]:
            for u in cmds[a]['shapes']:
                for v in cmds[b]['shapes']:
                    if u[1]!=v[1]:continue
                    if (len(u[0])>0 and not v[0] and cmds[a]['rank']<cmds[b]['rank'] and
                        all(r['maximum'] is None and r['source'] is None for r in result if r['command']==a) and
                        all(r['source'] is None for r in result if r['command']==b)):
                        continue
                    # Only identical footprints or directional-versus-bare
                    # overlap are considered; distinct motion overlaps need proof.
                    for r in result:
                        if r['command'] not in (a,b):continue
                        bad.add(r['target'])
                        if r['source'] is not None:bad.add(r['source'])
                        errors.append({**RouteGap(r['row'],'unproved CMD competition: '+a+' / '+b).gap,'state':r['target']})
    return result,constants,groups,incoming,outgoing,cmds,bad,errors
