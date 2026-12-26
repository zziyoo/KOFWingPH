"""Prove opted-in constant/range and isolated integer copy writers on the live seat bank."""
import re
from .expressions import Expr,parse_expression,trigger_expression,ExpressionError
from .combat_profile import constant
from .source_objects import ObjectGap,cond,expect,variable,clauses
from . import global_objects

def slot_ref(e):
    if (e.kind=='call' and e.value in ('var','fvar') and len(e.args)==1 and
        e.args[0].kind=='number' and re.fullmatch(r'[0-9]{1,2}',e.args[0].value)):
        return f'{e.value}({int(e.args[0].value)})'

def root_assignment(row,fields,admitted_float):
    """Bounded owner only: keep helper and historical untyped writers unchanged."""
    if not admitted_float:return variable(row,fields)  # keep legacy semantics and original blocker grouping
    keys=[k for k in fields if re.fullmatch(r'fvar\(\d+\)',k)]
    if not keys and 'fv' not in fields:return variable(row,fields)
    field='fv' if 'fv' in fields else (keys[0] if len(keys)==1 else '')
    index=fields.get('fv','') if field=='fv' else field[5:-1]
    expect(bool(re.fullmatch(r'[0-9]{1,2}',index)) and int(index) in admitted_float,row,'variable','unproved or unowned float root slot')
    expr=fields.get('value') if field=='fv' else fields[field]
    expect(row['type']=='varset' and isinstance(expr,str) and
           re.fullmatch(r'-?[0-9]{1,8}',expr) and abs(int(expr))<=2**24,row,'value',
           'float root writes require an exactly represented literal; arithmetic writers are not admitted')
    return f'fvar({int(index)})',expr,({'fv','value'} if field=='fv' else {field})

def explicit_value(e,row):
    # Return the actual AST as well as its mathematical bounds proof. The
    # executable never substitutes this range proof for the authored expression.
    if e.kind=='number' and re.fullmatch(r'[0-9]{1,10}',e.value):
        val=int(e.value)
    elif e.kind=='unary' and e.value in ('+','-') and len(e.args)==1:
        val=explicit_value(e.args[0],row)*(-1 if e.value=='-' else 1)
    elif e.kind=='binary' and e.value in ('+','-','*','**'):
        left,right=(explicit_value(x,row) for x in e.args)
        if e.value=='**':
            expect(e.args[1].kind=='number' and 0<=right<=30,row,'value','power exponent must be literal 0..30')
            val=left**right
        elif e.value=='*':val=left*right
        elif e.value=='-':val=left-right
        else:val=left+right
    else:raise ObjectGap(row,'value','global write needs an interval-proved integral expression, not '+str(e.value))
    expect(-2**31<=val<2**31,row,'value','global arithmetic overflow')
    return val

def read(e,link,row,field,node,phase):
    slot=slot_ref(e); bounds=link.root_ranges.get(slot)
    expect(bounds is not None,row,field,'unresolved or not interval-proved root slot '+str(slot))
    link.edge('reads-root-variable',node,'root:'+slot,row,field,phase)
    return Expr('rootvar',e.value,(constant(int(e.args[0].value)),*(constant(n) for n in bounds)))

def prove_copies(link,copies,pending,ranges):
    """Only independent, declared integer slots with a complete narrow writer domain.

    Copies are not arithmetic, default inference, or a transfer between actors.
    Keep copy destinations out of any other writer or source interval, so a
    later proof cannot silently change a previous root read's bound.
    """
    if not copies:return
    owner_slots={f"var({n})" for n in (link.native_integers or {}).get("slots",())}
    dests={dst for dst,_,_ in copies}
    sources={src for _,src,_ in copies}
    involved=dests|sources
    external=set(link.native_opening_random_ranges)
    if link.opening_config is not None:external.update(link.opening_config.parent_slots)
    if link.palette_value_range is not None:external.add(link.palette_value_range[0])
    expect(not involved & external,copies[0][2],'variable',
           'root copy slots overlap another native provider')
    for dst,src,row in copies:
        expect(dst in owner_slots and src in owner_slots and src not in dests,row,'value',
               'root copy needs distinct independently owned native integer source and destination slots')
        expect(any(slot==src and ctl['type']=='varset' and not slot_ref(value)
                   for ctl,_,slot,value in pending),row,'value',
               'root copy source lacks an independent interval-proved constant VarSet')
        expect(not any(slot==dst and not slot_ref(value)
                       for ctl,_,slot,value in pending),row,'variable',
               'root copy destination also has a non-copy global writer')
    # No broadened parent or native source writes can silently enter a copied
    # slot. Reject ambiguous/indirect assignments rather than guessing the
    # destination or actor. The existing linker still proves all other rows.
    for state in link.original['states']:
        for ctl in state['controllers']:
            if any(':=' in v for _,v in ctl['entries']):
                raise ObjectGap(ctl,'variable','inline source write is not proved for isolated root copy')
            kind=ctl['type']
            if kind in ('varrandom','varrangeset'):
                raise ObjectGap(ctl,'variable','random or range writer is not proved for isolated root copy')
            if kind not in ('varset','varadd','parentvarset','parentvaradd'):continue
            if link.own_minus_three_with_root_creators and state['number'] in (link.isolated_phase_body,link.isolated_phase_successor) and kind in ('varset','varadd'):continue
            if (state['number']==-2 or link.own_minus_three and state['number']==-3) and kind in ('varset','varadd'):continue
            fields=dict(ctl['entries'])
            # Plain, statically identified integer writes to unrelated slots
            # cannot affect these intervals; an unknown writer is a blocker.
            try:other,_,used=root_assignment(ctl,fields,(link.native_integers or {}).get('floatSlots',()))
            except ObjectGap:
                raise ObjectGap(ctl,'variable','ambiguous writer scope for isolated root copy')
            leaves=[k for k,_ in ctl['entries'] if not re.fullmatch(r'trigger(?:all|[1-9]\d*)',k)]
            expect(set(leaves)<=used|{'type','ignorehitpause','persistent'} and len(leaves)==len(set(leaves)),
                   ctl,'variable','unmapped or duplicate writer fields for isolated root copy')
            expect(other not in involved,ctl,'variable','root copy slot has another possible writer outside State -2' if not link.own_minus_three else
                   'root copy slot has another possible writer outside admitted global phases')
    for dst,src,row in copies:
        lo,hi=ranges[src]
        old=ranges[dst]
        ranges[dst]=(min(lo,old[0]),max(hi,old[1]))

def collect(link,rows,normalized):
    native={f"var({n})":(0,0) for n in (link.native_integers or {}).get("slots",())}
    floats=(link.native_integers or {}).get("floatSlots",())
    native.update({f"fvar({n})":(0,0) for n in floats})
    if link.round_entry:
        from .native_root_entry import initial_cells
        for key,v in initial_cells(link.round_entry):
            lo,hi=native.get(key,(0,0));native[key]=min(lo,v),max(hi,v)
    # Initial native opening random writers are discovered before *any*
    # checked readers lower their root bounds. Include birth values and
    # global writes as usual; never substitute sampled values or int32-wide
    # defaults for these actual literal RandI endpoint domains.
    for key,(lo,hi) in link.native_opening_random_ranges.items():
        old=native.get(key,(0,0));native[key]=(min(old[0],lo),max(old[1],hi))
    if link.opening_config is not None:native.update(link.opening_config.parent_slots)
    if link.palette_value_range is not None:
        name,values=link.palette_value_range;native[name]=values
    if not rows:
        link.root_ranges.update(native)
        return
    expect(len(rows)==(2 if link.own_minus_three else 1),rows[0],'statedef','ambiguous continuous global state')
    pending=[]; ranges=dict(native); adds=[]; copies=[]
    for g in rows:
        expect(not g['entries'],g,'statedef','unsupported global header has unmodelled effects')
        for order,row in enumerate(g['controllers']):
            link.global_order[(row['file'],row['line'])]=order
            if g['number']==-3:link.global_phases[(row['file'],row['line'])]=-3
            if row['type']=='palfx' and link.root_palette_enabled:
                link.palette_pending.append((row,order));continue
            if row['type'] not in ('varset','varadd'):continue
            with link.checking('global-writer'):
                env=dict(row['entries']);slot,raw,keys=root_assignment(row,env,floats)
                keys|={'type','ignorehitpause','persistent'}
                leaves=[k for k,_ in row['entries'] if not re.fullmatch(r'trigger(?:all|[1-9]\d*)',k)]
                expect(set(leaves)<=keys and len(leaves)==len(set(leaves)),row,'variable','unmapped/duplicate global writer fields')
                expect(env.get('persistent','1')=='1' and env.get('ignorehitpause','0') in ('0','1'),row,'pause','unsupported global writer persistence or pause')
                try:value=parse_expression(raw)
                except ExpressionError as err:raise ObjectGap(row,'value',str(err)) from err
                ref=slot_ref(value)
                if ref and row['type']=='varset' and slot.startswith('var(') and ref.startswith('var(') and link.native_integers:
                    copies.append((slot,ref,row))
                    pending.append((row,order,slot,value))
                    continue
                amount=explicit_value(value,row)
                if row['type']=='varset':
                    old=ranges.get(slot,(amount,amount));ranges[slot]=(min(old[0],amount),max(old[1],amount))

                else:adds.append((slot,amount,row))
                pending.append((row,order,slot,value))
    for slot,amount,row in adds:
        with link.checking('global-writer-range'):
            expect(slot in ranges,row,'variable','root VarAdd lacks an authored VarSet')
            # A bound on the receiving slot must be a mandatory AND term; an
            # arbitrary predicate or a sample trace cannot prove an interval.
            tests=[e for e in clauses(cond(row),'&&') if e.kind=='binary' and slot_ref(e.args[0])==slot and e.args[1].kind=='number'
                   and e.value in (('<','<=') if amount>0 else ('>','>='))]
            expect(len(tests)==1 and amount!=0,row,'trigger','unproved global VarAdd range for '+slot)
            t=tests[0];edge=int(t.args[1].value)+amount+(-1 if t.value=='<' else 1 if t.value=='>' else 0)
            lo,hi=ranges[slot];ranges[slot]=min(lo,edge),max(hi,edge)
            expect(-2**31<=ranges[slot][0]<=ranges[slot][1]<2**31,row,'value','root VarAdd overflows int32')
    with link.checking('global-copy-range'):
        prove_copies(link,copies,pending,ranges)
    link.root_ranges.update(ranges)
    link.global_pending=pending
    # Writers are separately declared above, allowing lexical source order to
    # span creator sites. Object read proofs need the complete body inventory.
def lower_writers(link,normalized,policy):
    for row,order,slot,value in link.global_pending:
        with link.checking('global-controller'):
            expect(slot in link.root_ranges,row,'variable','no proved root variable domain')
            node=link.node(f"global:{row['file']}:{row['line']}",'global-controller',row,order=order)
            link.node('root:'+slot,'root-variable',row,slot=slot,scope='seat/plan')
            pred=global_objects.guard_ast(cond(row),link,row,node,live_policy=policy,identity_writer=True)
            if slot_ref(value):
                value=read(value,link,row,'value',node,'pre-CMD/source-order')
            link.global_controllers.append(dict(order=order,kind={'varset':'VarSet','varadd':'VarAdd'}[row['type']],slot=slot,
                condition=pred.document(),value=value.document(),ignoreHitPause=dict(row['entries']).get('ignorehitpause')=='1'))
            phase=link.global_phases.get((row['file'],row['line']))
            if phase is not None:link.global_controllers[-1]['phase']=phase
            link.edge('contains',f'state:{phase if phase is not None else -2}',node,row,phase='pre-CMD')
            link.edge('writes-root-variable',node,'root:'+slot,row,'value','pre-CMD/source-order')
            normalized.add((row['file'],row['line']))

def route_guard(c,target,link):
    entries=[];terms=[]
    node=f"route:{c['file']}:{c['line']}"
    for k,v in c['entries']:
        if k=='triggerall':
            try:expr=parse_expression(v)
            except ExpressionError as err:raise ObjectGap(c,k,str(err)) from err
            if any(slot_ref(n) for n in expr.walk()) and not any(n.kind=='redirect' for n in expr.walk()):
                if node not in link.nodes:link.node(node,'command-route',c)
                terms.append(global_objects.guard_ast(expr,link,c,node));continue
        entries.append((k,v))
    gate=None
    for term in terms:gate=term if gate is None else Expr('group','&&',(gate,term))
    identity=gate.document() if gate else None
    expect(target not in link.move_guards or link.move_guards[target]==identity,c,'triggerall','ambiguous per-command root guard')
    link.move_guards[target]=identity
    if gate is not None:c.update(entries=entries,condition=trigger_expression(entries).document())
