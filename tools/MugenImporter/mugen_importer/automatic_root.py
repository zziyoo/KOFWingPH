"""Owned, source-ordered -1 dispatch into an authored neutral. Not a Command."""
import re
from .combat_profile import constant
from .expressions import Expr
from .source_objects import cond,clauses,ObjectGap
from .source_global_bank import slot_ref


def automatic(row,target,neutral):
    # Do not strip triggerall before assigning the route's owner.
    return (neutral is not None and target==neutral and row['type']=='changestate' and
            not any(re.search(r'\bcommand\b',v,re.I) for k,v in row['entries'] if k.startswith('trigger')))


def collect(ir,states,neutral,link):
    owners=[s for s in ir['states'] if s['number']==-1]
    out=[];issues=[];parsed=[];providers=[];missing=set()
    def literal(e,limit=9_999_999):
        if e.kind=='number' and re.fullmatch(r'[0-9]{1,9}',e.value) and int(e.value)<=limit:return int(e.value)
        return None
    for owner in owners:
        for order,row in enumerate(owner['controllers']):
            fields=dict(row['entries'])
            if neutral is None or not re.fullmatch(r'[0-9]{1,7}',fields.get('value','')):continue
            if not automatic(row,int(fields['value']),neutral):continue
            site={'file':row['file'],'line':row['line'],'order':order}
            parsed.append(site);errs=[];keys=[k for k,v in row['entries'] if not re.fullmatch(r'trigger(?:all|[1-9][0-9]*)',k)]
            if len(owners)!=1 or owner['entries']:errs.append('ambiguous -1 owner or header')
            if set(keys)-{'type','value','ctrl','persistent','ignorehitpause'} or len(keys)!=len(set(keys)):
                errs.append('unproved ChangeState fields or continue behavior')
            if fields.get('ctrl')!='1':errs.append('ctrl requires explicit 1: unavailable source no-control standing phase')
            if fields.get('ignorehitpause','0')!='0' or fields.get('persistent','1')!='1':errs.append('unproved pause/persistence clock')
            source=None;time=None;guards=[];proof=[]
            try:parts=clauses(cond(row),'&&')
            except ObjectGap as e:parts=[];errs.append(str(e))
            for p in parts:
                # Inventory unresolved providers even in an independently blocked OR/redirect.
                for n in p.walk():
                    sk=slot_ref(n)
                    if sk and (not link or sk not in link.root_ranges):missing.add(sk)
                if p.kind!='binary' or len(p.args)!=2 or p.value not in ('=','!=','<','<=','>','>='):
                    errs.append('unproved provider: '+str(p.document()));continue
                a,b=p.args;v=literal(b,2**31-1)
                if a==Expr('symbol','stateno') and p.value=='=' and v is not None and source is None:
                    source=v
                    if v>9_999_999:errs.append('StateNo exceeds source-state runtime bound')
                    if len(states.get(v,()))!=1 or v==neutral:
                        errs.append(f'no distinct authored root action StateNo {v}; native walking/stance has no source-number provider')
                    elif dict(states[v][0]['entries']).get('ctrl')!='0':
                        errs.append('predecessor needs an explicit source ctrl=0; cannot infer facing/control at transition')
                elif a==Expr('symbol','time') and p.value=='=' and v is not None and time is None:
                    time=v
                    if v>9_999_999:errs.append("time exceeds supported automatic root clock")
                elif (slot:=slot_ref(a)) and v is not None:
                    # Require an actual total -2 initializer on every eligible dispatch tick.
                    # An interval, parent write, or action-local slot is not a same-phase initializer.
                    rows=([r for r in link.global_controllers if r['slot']==slot] if link else [])
                    authored=link.global_pending if link else []
                    init=[r for r in rows if r['kind']=='VarSet' and r['condition']=={'kind':'number','value':'1','args':[]}]
                    copied=next((r for r in link.prefix_copies if r['slot']==slot),None) if link else None
                    if (not init and not copied) or slot not in link.root_ranges:
                        missing.add(slot)
                        errs.append('missing total -2 root writer before -1 for '+slot)
                    else:
                        if copied:proof.append({**copied,'phase':'-1 / before first transition'})
                        proof+= [dict(slot=slot,order=o,file=c['file'],line=c['line'],phase='-2 / before -1')
                            for c,o,s,_ in authored if s==slot and any(r['order']==o for r in rows)]
                    if link and slot in link.root_ranges:
                        lo,hi=link.root_ranges[slot]
                        guards.append(Expr('binary',p.value,(Expr('rootvar',a.value,(a.args[0],constant(lo),constant(hi))),b)))
                else:errs.append('unproved provider: '+str(p.document()))
            if source is None:errs.append('ordered proof needs one literal authored predecessor StateNo')
            if not guards:errs.append('missing proved root-variable provider')
            if len(guards)>16 or len(parsed)>64:errs.append('automatic dispatch budget exceeded')
            if errs:
                issues.append({**site,'field':'entry','reason':'ordered proof for automatic -1: '+'; '.join(dict.fromkeys(errs))})
            else:
                condition=guards[0]
                for other in guards[1:]:condition=Expr('group','&&',(condition,other))
                out.append(dict(order=order,fromState=source,atTime=time,condition=condition.document()))
                providers.append({**site,'writers':proof})
    return out,{'parsed':parsed,'providers':providers,'locallyGenerated':len(out),'blocked':issues,
                'prefixWriters':link.prefix_copies if link else [],
                'unprovedWriterSites':{slot:writer_sites(ir,states,slot) for slot in sorted(missing)}}


def bind(auto,ir,closed,rows,products):
    """Only earlier actual -1 cancels can preempt an automatic entry while source is active.
    Ordinary ctrl entries cannot consume the same tick until the actual source terminates."""
    owner=next(s for s in ir['states'] if s['number']==-1)
    order={(c['file'],c['line']):i for i,c in enumerate(owner['controllers'])}
    for item in auto:
        sid=item['fromState']
        if sid not in closed:raise ValueError(f'no linked predecessor for automatic -1: {sid}')
        # More than one same-target rule from the same predecessor makes the winning
        # source rank unobservable in existing native recognition. Never guess.
        source=products[sid][0]['moves'][0]
        if 'contactTransition' in source or 'inputFollowUp' in source or any(
                m.get('superPause',{}).get('movetime',0)>0 for n in closed for m in products[n][0]['moves']):
            raise ValueError('unproved current-state successor or movable SuperPause in automatic root domain')
        cmd=[r for r in rows if r['source']==sid and r['kind']=='cancel']
        if len({r['target'] for r in cmd})!=len(cmd):raise ValueError('ambiguous same-target CMD provenance')
        # TryPriorityCancel chooses a single eligible proposal using global CMD rank;
        # two distinct rows here can straddle auto in the opposite source order.
        if len(cmd)>1:raise ValueError('multiple CMD cancel rows on automatic predecessor: source order not proved')
        prior=[r['target'] for r in cmd if order[(r['row']['file'],r['row']['line'])]<item['order']]
        item['earlierCancelTargets']=sorted(prior)


def prefix(link,domain,normalized):
    """Root -1 leading VarSet copies only. Never move a writer across a transition."""
    from .expressions import parse_expression
    from .source_objects import variable
    owners=[s for s in link.original['states'] if s['number']==-1]
    neutral=domain.get('rootNeutralState')
    if neutral is None or len(owners)!=1 or owners[0]['entries']:return
    cs=owners[0]['controllers']
    if not any(dict(c['entries']).get('value')==str(neutral) and automatic(c,neutral,neutral) for c in cs):return
    guaranteed={w['slot'] for w in link.global_controllers if w['kind']=='VarSet' and w['condition']==constant(1).document()}
    for order,c in enumerate(cs):
        if c['type']!='varset' or order>=16:break
        try:
            f=dict(c['entries']);slot,text,keys=variable(c,f)
            rhs=slot_ref(parse_expression(text))
            fields=[k for k,_ in c['entries'] if not re.fullmatch(r'trigger(?:all|[1-9][0-9]*)',k)]
            if rhs not in guaranteed or rhs not in link.root_ranges or slot in link.root_ranges or (
               set(fields)-keys-{'type'} or len(fields)!=len(set(fields)) or cond(c)!=constant(1)):break
            link.root_ranges[slot]=link.root_ranges[rhs]
            link.prefix_copies.append(dict(slot=slot,source=rhs,order=order,file=c['file'],line=c['line']))
            node=link.node(f"automatic-write:{c['file']}:{c['line']}",'minus-one-root-writer',c,order=order)
            link.edge('contains','state:-1',node,c,phase='before-first-change-state')
            link.edge('reads-root-variable',node,'root:'+rhs,c,'value','minus-one-prefix/source-order')
            link.edge('writes-root-variable',node,'root:'+slot,c,'value','minus-one-prefix/source-order')
            guaranteed.add(slot);normalized.add((c['file'],c['line']))
        except (ObjectGap,ValueError):break


def writer_sites(ir,owner_states,slot):
    """Evidence of possible producers is not a guarantee of reaching a write."""
    from .source_objects import variable
    records=[]
    for state in ir['states']:
        for order,c in enumerate(state['controllers']):
            if c['type'] not in ('varset','varadd','parentvarset','parentvaradd'):continue
            try:key,_,_=variable(c,dict(c['entries']))
            except ObjectGap:continue
            if key!=slot:continue
            n=state['number']
            records.append(dict(file=c['file'],line=c['line'],state=n,order=order,kind=c['type'],
                scope=('parent-identity-unproved' if c['type'].startswith('parent') else
                       'root-negative' if n<0 else 'root-current' if n in owner_states else 'object-local')))
    return records
