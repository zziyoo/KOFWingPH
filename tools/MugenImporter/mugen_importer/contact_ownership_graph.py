"""Potential contact-state dependencies, separate from executable admission.

The state owner, actor, AIR owner and sprite owner are independent slots.
This resolver never evaluates a hit, target selector or conditional branch.
Old source_transfer_graph and runtime/checkpoint schemas remain unchanged.
"""
from collections import Counter, defaultdict, deque
from copy import deepcopy
from hashlib import sha256
import json
import re

from .expressions import ExpressionError, parse_expression
from .source_ir import select_archive_positive_states
from .finite_guard_domain import animation_candidates

MAX_STATES = 128
MAX_VALUES = 32

def canonical(value):
    return json.dumps(value,ensure_ascii=False,sort_keys=True,separators=(',',':')).encode()

def fingerprint(value):
    return sha256(canonical(value)).hexdigest()

def finite_values(source):
    """Finite *possible* int32 destinations, not an evaluation of the trigger.

    A conditional with either unresolved branch is unresolved as a whole.
    No arithmetic folding, floating conversion, variable substitution or
    input prediction is inferred. Signed negative literals are retained.
    """
    if not isinstance(source,str) or len(source)>4096:return None
    try:
        tree=parse_expression(source).document()
        def read(e,depth=0):
            if depth>32:raise ValueError("expression depth")
            kind,op,args=e['kind'],e['value'],e['args']
            if kind=='number' and re.fullmatch(r'\d{1,10}',op):
                values={int(op)}
            elif kind=='unary' and op in ('-','+') and len(args)==1 and args[0]['kind']=='number' and re.fullmatch(r'\d{1,10}',args[0]['value']):
                values={int(op+args[0]['value'])}
            elif kind=='call' and op=='ifelse' and len(args)==3:
                values=read(args[1],depth+1)|read(args[2],depth+1)
            else:raise ValueError("unbounded destination")
            if not all(-2147483648<=v<=2147483647 for v in values) or len(values)>MAX_VALUES:
                raise ValueError("destination bounds")
            return values
        return tuple(sorted(read(tree)))
    except (ValueError,ExpressionError,RecursionError):
        return None

def _site(row):
    return dict(file=row['file'],line=row['line'])

def _fields(row):
    p=defaultdict(list)
    for k,v in row['entries']:p[k].append(v)
    return p

def _one(fields,key):
    rows=fields.get(key,())
    return rows[0] if len(rows)==1 else None

class Bank:
    """One resolved archive inventory; ID is not assumed to imply a slot.

    The CLI proves its archive and common library using archive_inputs.
    Tests and callers can use synthetic inventory banks. No runtime
    authority is conferred by this type or by a matching report digest.
    """
    def __init__(self,archive,ir,sprites,common_declarations=()):
        if not re.fullmatch(r'[0-9a-f]{64}',archive):raise ValueError("invalid archive identity")
        self.archive=archive
        effective,selection=select_archive_positive_states(deepcopy(ir))
        self.ir=effective
        self.selection=selection
        self.states=defaultdict(list)
        self.actions=defaultdict(list)
        for row in effective['states']:self.states[row['number']].append(row)
        for row in effective['actions']:self.actions[row['action']].append(row)
        self.sprites=Counter(tuple(r) for r in sprites)
        if any(len(r)!=2 or any(type(n) is not int for n in r) for r in self.sprites):
            raise ValueError("invalid sprite reference")
        self.common=frozenset(common_declarations)
        if any(type(n) is not int or n<0 or n>2147483647 for n in self.common):
            raise ValueError("invalid external state declaration")
        self.source_digest=fingerprint(effective)
        self.sprite_digest=fingerprint(sorted((g,i,n) for (g,i),n in self.sprites.items()))
        self._archive_identity=(self.archive,self.common)

    def check_snapshot(self):
        if self._archive_identity!=(self.archive,self.common) or self.source_digest!=fingerprint(self.ir) or self.sprite_digest!=fingerprint(sorted((g,i,n) for (g,i),n in self.sprites.items())):
            raise ValueError("source bank changed after indexing")
        states=defaultdict(list);actions=defaultdict(list)
        for row in self.ir['states']:states[row['number']].append(row)
        for row in self.ir['actions']:actions[row['action']].append(row)
        if states!=self.states or actions!=self.actions:
            raise ValueError("source bank index drift")

    def identity(self):
        return dict(archive=self.archive,source=self.source_digest,sprites=self.sprite_digest,
                    externalCommon=sorted(self.common))

    def state_ref(self,n,slot):
        rows=self.states.get(n,())
        status=('localDeclared' if len(rows)==1 else 'ambiguousState' if rows else
                'externalCommonDeclared' if n in self.common else 'missingState')
        return dict(number=n,library=slot,status=status,definitions=[_site(row) for row in rows])

    def summary(self):
        controllers=Counter(c['type'] for row in self.ir['states'] for c in row['controllers'])
        globals_=Counter(c['type'] for row in self.ir['states'] if row['number']<0 for c in row['controllers'])
        refs=[(f['group'],f['image']) for row in self.ir['actions'] for f in row['frames'] if f['group']>=0]
        return dict(identity=self.identity(),declaredStates=len(self.ir['states']),
            distinctPositiveStates=sum(n>=0 for n in self.states),controllers=dict(sorted(controllers.items())),
            globalControllers=dict(sorted(globals_.items())),parseIssues=len(self.ir['parseIssues']),
            airDiagnostics=len(self.ir['airDiagnostics']),
            ambiguousPositiveStates=sum(n>=0 and len(rows)>1 for n,rows in self.states.items()),
            selectedSuppressions=len((self.selection or {}).get('suppressedDefinitions',[])),
            actions=len(self.ir['actions']),missingOwnSpriteUses=sum(self.sprites[r]==0 for r in refs),
            ambiguousOwnSpriteUses=sum(self.sprites[r]>1 for r in refs),
            runtimeComplete=False)

    def animation_ref(self,n,slot,sprite_bank,sprite_slot):
        rows=self.actions.get(n,())
        ref=dict(action=n,animationLibrary=slot,spriteLibrary=sprite_slot,
                 definitions=len(rows),status='resolved',airSyntaxUnproved=any('duplicate action' not in d.lower() for d in self.ir['airDiagnostics']),requiredSprites=[],frameCount=0,missingSprites=[],ambiguousSprites=[],invalidRefs=[])
        if n==-2:
            ref['status']='noSprite';return ref
        if n<0:
            ref['status']='unsupportedAnimation';return ref
        if len(rows)!=1:
            ref['status']='ambiguousAnimation' if rows else 'missingAnimation';return ref
        refs=set((f['group'],f['image']) for f in rows[0]['frames'])
        ref['frameCount']=len(rows[0]['frames'])
        ref['requiredSprites']=[list(r) for r in sorted(refs) if r!=(-1,-1)]
        for g,i in sorted(refs):
            if g==i==-1:continue
            if g<0 or i<0:ref['invalidRefs'].append([g,i])
            elif sprite_bank.sprites[(g,i)]==0:ref['missingSprites'].append([g,i])
            elif sprite_bank.sprites[(g,i)]!=1:ref['ambiguousSprites'].append([g,i])
        if not rows[0]['frames']:ref['status']='emptyAnimation'
        elif any(ref[k] for k in ('missingSprites','ambiguousSprites','invalidRefs')):ref['status']='unresolvedSprites'
        return ref

def _dispatches(state):
    for controller in state['controllers']:
        kind=controller['type']
        p=_fields(controller)
        if kind in ('hitdef','reversaldef','projectile'):
            fields=[k for k in ('p1stateno','p2stateno') if k in p]
        elif kind=='targetstate':fields=['value']
        else:continue
        for field in fields:
            value=_one(p,field)
            targets=finite_values(value)
            slot='issuer'
            issues=[]
            if targets is None:issues.append('unboundedDestination')
            if 'redirectid' in p or 'readplayerid' in p:issues.append('unprovedOwner')
            if kind=='targetstate':
                for key in ('id','index'):
                    if key in p:
                        possible=finite_values(_one(p,key))
                        if possible is None or len(possible)!=1:issues.append('unprovedTargetSelector')
            if field=='p2stateno' and 'p2getp1state' in p:
                # Native compiles the value after P2StateNo (which sets true)
                # and evaluates it as a boolean. Only exact literal 0/1 is
                # admitted to a single owner slot; no branch folding.
                setting=_one(p,'p2getp1state')
                choices=finite_values(setting)
                if choices==(0,):slot='receiver'
                elif choices!=(1,):issues.append('unprovedOwner')
            if len(p.get('type',()))!=1:issues.append('ambiguousController')
            # P1StateNo is an issuer self-transition, not a borrowed victim.
            actor='issuer' if field=='p1stateno' else 'receiver'
            if controller.get('condition') is None:issues.append('unparsedTrigger')
            yield controller,dict(controller=kind,field=field,stateLibrary=slot,actor=actor,
                destinations=list(targets) if targets is not None else [],
                triggerParsed=controller.get('condition') is not None,
                scope='sourceOwnerWhenExecuted',entry='deferredStateBody',
                runtimeComplete=False),issues

def _resolve(issuer,receiver,state,controller,dispatch,dispatch_issues):
    banks={'issuer':issuer,'receiver':receiver}
    issues=[dict(kind=k,**_site(controller)) for k in sorted(set(dispatch_issues))]
    route=dict(origin=dict(state=state['number'],**_site(controller)),dispatch=dispatch,
               entry=[],borrowedStates=[],receiverReturns=[],animations=[],edges=[],
               issues=issues,controllerRequirements={},runtimeComplete=False)
    if state['number']>=0 and len(issuer.states[state['number']])!=1:
        issues.append(dict(kind='ambiguousSourceState',state=state['number']))
    def resolve_state(number,slot,rows,site):
        r=banks[slot].state_ref(number,slot)
        rows.append(r)
        if r['status']!='localDeclared':
            issues.append(dict(kind=r['status'],number=number,library=slot,**site))
        return r
    def anim(raw,slot,site,skip_minus_one=False,condition=None):
        analysis=animation_candidates(raw,condition)
        if analysis is None:
            issues.append(dict(kind='unboundedAnimation',**site));return
        for n in analysis.values:
            if n==-1 and skip_minus_one:continue
            ref=banks[slot].animation_ref(n,slot,receiver,'receiver')
            guarded=n in analysis.presence_required
            route['animations'].append({**ref,**site,'receiverPresenceGuarded':guarded})
            if ref['airSyntaxUnproved'] and n>=0:issues.append(dict(kind='airSyntaxUnproved',animation=n,library=slot,**site))
            if ref['status'] not in ('resolved','noSprite'):
                for key,kind in [('missingSprites','missingSprite'),('ambiguousSprites','ambiguousSprite'),('invalidRefs','invalidSpriteRef')]:
                    if ref[key]:issues.append(dict(kind=kind,animation=n,library='receiver',count=len(ref[key]),**site))
                if ref['status']!='unresolvedSprites':
                    issues.append(dict(kind='guardedMissingAnimation' if guarded and slot=='receiver' and ref['status']=='missingAnimation' else ref['status'],animation=n,library=slot,**site))
    pending=deque()
    for n in dispatch['destinations']:
        if n<0:continue # native p1/p2/target state transfer is inactive
        slot=dispatch['stateLibrary']
        r=resolve_state(n,slot,route['entry'],_site(controller))
        if dispatch['actor']=='receiver' and slot=='issuer' and r['status']=='localDeclared' and not dispatch_issues:
            pending.append(n)
    seen=set();kinds=Counter()
    while pending:
        n=pending.popleft()
        if n in seen:continue
        if len(seen)>=MAX_STATES:
            issues.append(dict(kind='stateBudget',state=n));break
        seen.add(n)
        body,=issuer.states[n]
        route['borrowedStates'].append(dict(number=n,library='issuer',**_site(body)))
        header=_fields(body)
        if 'anim' in header:
            anim(_one(header,'anim'),'receiver',_site(body),skip_minus_one=True)
        for c in body['controllers']:
            kind=c['type'];p=_fields(c);site=_site(c);kinds[kind]+=1
            if c.get('condition') is None:issues.append(dict(kind='unparsedTrigger',state=n,**site))
            if kind in ('changestate','selfstate','changeanim','changeanim2'):
                if any(k in p for k in ('redirectid','readplayerid','animplayerno','spriteplayerno')):
                    issues.append(dict(kind='unprovedOwner',state=n,**site));continue
                if kind in ('changeanim','changeanim2'):
                    anim(_one(p,'value'),'issuer' if kind=='changeanim2' else 'receiver',site,condition=c.get('condition'));continue
                if 'anim' in p:anim(_one(p,'anim'),'receiver',site,skip_minus_one=True,condition=c.get('condition'))
                choices=finite_values(_one(p,'value'))
                if choices is None:
                    issues.append(dict(kind='unboundedDestination',state=n,**site));continue
                for dest in choices:
                    if dest<0:
                        issues.append(dict(kind='unsupportedStateDestination',state=n,**site));continue
                    slot='receiver' if kind=='selfstate' else 'issuer'
                    route['edges'].append(dict(source=n,destination=dest,kind=kind,library=slot,**site))
                    if slot=='receiver':resolve_state(dest,slot,route['receiverReturns'],site)
                    else:
                        r=banks[slot].state_ref(dest,slot)
                        if r['status']=='localDeclared':pending.append(dest)
                        else:issues.append(dict(kind=r['status'],number=dest,library=slot,**site))
            elif kind in ('targetstate','runstate','helper') or kind in ('hitdef','projectile','reversaldef') and any(k in p for k in ('p1stateno','p2stateno')):
                issues.append(dict(kind='nestedOwnershipFrontier',state=n,controller=kind,**site))
    route['controllerRequirements']=dict(sorted(kinds.items()))
    if route['borrowedStates'] and not route['receiverReturns']:
        issues.append(dict(kind='noReceiverReturn',state=state['number']))
    # An inactive literal -1 is not a resolved playable state.
    route['referenceStatus']='unresolved' if issues else 'resolved' if route['entry'] else 'inactive'
    return route

def inventory(issuer,receiver):
    """Deterministic pair inventory; a same-bank mirror still has two slots."""
    issuer.check_snapshot();receiver.check_snapshot()
    routes=[]
    for state in issuer.ir['states']:
        for controller,dispatch,issues in _dispatches(state):
            routes.append(_resolve(issuer,receiver,state,controller,dispatch,issues))
    return dict(schema='contact-ownership-reference-v1',issuer=issuer.archive,receiver=receiver.archive,
                issuerIdentity=issuer.identity(),receiverIdentity=receiver.identity(),
                routes=routes,runtimeComplete=False)

def verify(issuer,receiver,report):
    """Recompute from source banks; a caller-provided receipt cannot grant authority."""
    if canonical(inventory(issuer,receiver))!=canonical(report):
        raise ValueError("contact ownership report does not match its source banks")
