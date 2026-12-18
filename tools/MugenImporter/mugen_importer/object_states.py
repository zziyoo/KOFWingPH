"""Same-owner object program graph. No global/root state substitution."""
from .expressions import parse_expression
from .source_ir import state_header_axes
from .source_objects import ObjectGap,cond,expect,literal


def dead_in_helper(c):
    return (c['type'] in ('changestate','selfstate') and c.get('condition') is not None
            and cond(c)==parse_expression('!ishelper'))


def reachable(entry,rows):
    # Inventory is deliberately independent of whether the entry's own creator can be translated.
    seen={entry};pending=[entry]
    while pending:
        cur=pending.pop()
        if len(rows.get(cur,()))!=1:continue
        for ctrl in rows[cur][0]['controllers']:
            if ctrl['type'] not in ('changestate','selfstate') or dead_in_helper(ctrl):continue
            for target in ctrl['stateDependencies']:
                if target>=0 and target in rows and target not in seen:
                    seen.add(target);pending.append(target)
    return seen


def wire_axes(row):
    raw=state_header_axes(row['entries'])
    out={}
    for key,wire,default,proven in [('type','type','S','SC'),('movetype','moveType','I','I'),('physics','physics','N','N')]:
        axis=raw[key]
        expect(axis['origin']!='unknown',row,key,'invalid or ambiguous object header '+key)
        val=axis['value']
        expect(val=='U' or val in proven,row,key,'unsupported object '+key+' '+str(val))
        out[wire]=None if axis['origin']=='default' else val
    return out


def targets(definition):
    return [definition['program']['state'],*[row['program']['state'] for row in definition.get('states',())]]


def transitions(definition):
    return {int(ins['values']['target']['value']) for variant in [definition,*definition.get('states',())]
            for ins in variant['program']['controllers'] if ins['kind'] in ('changestate','selfstate')}


def assemble(sid,entry,creator,inputs,actions,commands,policy,link,rows,lower):
    """Every reachable state belongs to this object's verified source corpus. Never call a native root exit."""
    definitions={}
    todo=[entry]
    while todo:
        n=todo.pop()
        if n in definitions:continue
        expect(len(rows.get(n,[]))==1,creator,'value','missing/ambiguous object target '+str(n))
        row=rows[n][0]
        result=lower(sid,row,creator,inputs if n==entry else False,actions,commands,policy,link)
        definitions[n]=result
        todo.extend(sorted(transitions(result[0])-definitions.keys(),reverse=True))
    base,slots,physical=definitions[entry]
    if len(definitions)>1 or transitions(base):
        expect(not inputs,creator,'keyctrl','cross-state physical input owner not proved')
        expect(all(d.get('lifetime')=='Persistent' for d,_,_ in definitions.values()),creator,'anim',
               'multi-state object requires source-supported persistent local timelines')
        variants=[]
        for n,(d,_,_) in sorted(definitions.items()):
            expect(set(base['program']['initialVariables'])==set(d['program']['initialVariables']),
                   rows[n][0],'variable','cross-state object bank declaration needs exact shared slots')
            if n!=entry:variants.append({k:d[k] for k in ('program','totalFrames','headerAxes')})
        base['states']=variants
        # No projection of an entry-only bound over arbitrary subsequent writes.
        slots={}
    return base,slots,physical

def variable_operand(raw,sid,row,link):
    """Only a proven bounded live owner-slot read; no captured value replaces the read."""
    from .source_global_bank import slot_ref
    from .expressions import Expr
    from .combat_profile import constant
    try:e=parse_expression(raw)
    except ValueError:return None
    if e.kind!='redirect' or e.args[0] not in (Expr('symbol','root'),Expr('symbol','parent')):return None
    slot=slot_ref(e.args[1])
    expect(slot and slot.startswith('var('),row,'value','unresolved dynamic parent slot')
    owner=link.creations[sid][1]['number']
    feeds=[p for p,(n,_,_,_) in link.creations.items() if n==owner]
    parent=e.args[0].value=='parent'
    if parent and owner in link.parsed_bodies:
        expect(len(feeds)==1,row,'value','ambiguous parent definition for variable read')
        bounds=link.slots.get((feeds[0],slot))
        # Do not use a parent interval which another authored child can invalidate.
        for state in link.original['states']:
            if state['number'] not in link.parsed_bodies:continue
            for c in state['controllers']:
                if c['type'] not in ('parentvarset','parentvaradd'):continue
                from .source_objects import variable
                try:written=variable(c,dict(c['entries']))[0]
                except ObjectGap:written=None
                expect(written is not None and written!=slot,row,'value','nested read may be modified by an unbounded child writer')
    else:
        bounds=link.root_ranges.get(slot)
        # A scope declaration does not make the transitively read root slot initialized.
        initialized=any(r['type']=='varset' and s==slot and cond(r)==constant(1)
                        and (r['file'],r['line']) in link.global_order
                        for r,order,s,_ in link.global_pending)
        expect(initialized,row,'value','root parent read lacks unconditional authored initialization')
    expect(bounds is not None,row,'value','parent/root slot lacks a proved runtime interval: '+slot)
    result=Expr('parentvar' if parent else 'rootvar','var',(e.args[1].args[0],*(constant(n) for n in bounds)))
    link.edge('reads-exact-parent-slot' if parent else 'reads-root-variable',f'object:{link.creations[sid][0]}',
              f'slot:{feeds[0]}:{slot}' if parent and owner in link.parsed_bodies else 'root:'+slot,
              row,'value','at-controller/owner-instance')
    return result,bounds


def standalone_products(link,rows,actions,commands,policy,lower):
    """Generate real *state components*, not fake spawnable source-ID definitions.

    A creator/parent may be blocked yet a complete downstream local coordinate
    program can compile. This narrow capability accepts only independent
    neutral position/turn/null programs with no external owner/slot assumptions.
    """
    from collections import defaultdict
    incoming=defaultdict(set)
    for n in link.parsed_bodies:
        for state in rows[n]:
            for c in state['controllers']:
                if c['type'] in ('changestate','selfstate') and not dead_in_helper(c):
                    for dest in c['stateDependencies']:
                        if dest>=0:incoming[dest].add(n)
    installed={n for d in link.definitions.values() for n in targets(d)}
    for n in sorted(link.parsed_bodies-installed):
        if len(rows[n])!=1 or not incoming[n]:continue
        row=rows[n][0]
        types=[c['type'] for c in row['controllers']]
        if not types or not set(types)<={'posset','posadd','turn','null'}:continue
        # A component cannot invent a runtime root or assume a creator's input/facing.
        # Require source-only local operands; reference-dependent programs stay blocked.
        if any('root' in v.lower() or 'parent' in v.lower() or 'command' in v.lower()
               for c in row['controllers'] for _,v in c['entries']):continue
        try:generated,slots,physical=lower(None,row,row,False,actions,commands,policy,link)
        except ObjectGap as error:
            link.failure(error,'independent-object-state');link.gaps[-1]['objectState']=n
            continue
        if slots or physical or len(generated['program']['controllers'])!=len(types):continue
        # The AIR clock describes this state's authored presentation, *not* an object TTL.
        prog=generated['program']
        link.local_programs[n]={'schemaVersion':1,'kind':'LocalObjectStateProgram','state':n,
            'program':prog,'totalFrames':generated['totalFrames'],'headerAxes':generated['headerAxes'],
            'site':link.site(row),'incomingObjectStates':sorted(incoming[n]),'resource':link.animation(prog['animation']),
            'requirements':['owning instance and entry transitions','source animation binding','owning-object lifetime'],
            'finalLinked':False,'coreBehaviorVerified':False,'windowsVerified':False}
