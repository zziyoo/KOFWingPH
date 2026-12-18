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
