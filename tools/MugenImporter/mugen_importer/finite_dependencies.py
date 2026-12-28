"""Conservative integer target inventory for authored CNS controllers.

This is an opt-in dependency analysis, not a compiler or runtime permission.
A finite range means only that a successfully evaluated operand cannot choose
a target outside the reported range under the admitted native value semantics.
It does not prove when the controller fires, native compile success, evaluation
order, side effects, target selection, animation ownership or a playable body.
"""
from collections import Counter, defaultdict
from itertools import product
import re
from .expressions import parse_expression, ExpressionError, Expr

# Integer arithmetic limited to exactly representable binary32 magnitudes as
# well as native int32: comparison/undefined values can promote arithmetic.
LIMIT=2**24
MAX_VALUES=1024
MAX_COMBINATIONS=4096
POSTURES=('S','C','A','L','OTHER')
COMPARE=frozenset(('=','!=','<','>','<=','>=','&&','||','^^'))
BOOL=frozenset((0,1))

def finite_ints(text,own_banks=None):
    """Sorted conservative integer result set, or None (unknown).

    Unknown predicates do not have to be evaluated to bound numeric result
    arms. This deliberately cannot be used to replace evaluating predicates,
    random draws, redirects or controller effects in the runtime.
    """
    try:root=text if isinstance(text,Expr) else parse_expression(text)
    except (ExpressionError,ValueError):return None
    if any(n.kind=='assign' for n in root.walk()):return None

    own_banks={} if own_banks is None else own_banks
    def values(node,posture,allow_banks=True):
        k,v,a=node.kind,node.value,node.args
        if k=='number':
            if re.fullmatch(r'\d+',v):
                n=int(v)
                return {n} if n<=LIMIT else None
            return None
        if k=='symbol' and v=='random':
            # Pinned OC_random: integer Rand(0,999). Each occurrence
            # is independent for bounding, never constant folded.
            return set(range(1000))
        if k=='call' and v=='var' and len(a)==1 and allow_banks and a[0].kind=='number' and a[0].value.isdigit():
            bank=own_banks.get(int(a[0].value))
            return None if not bank or any(type(n) is not int or abs(n)>LIMIT for n in bank) else set(bank)
        if k=='unary':
            if v=='!':return set(BOOL)
            if v not in ('+','-'):return None
            x=values(a[0],posture,allow_banks)
            return None if x is None else {i if v=='+' else -i for i in x}
        if k in ('interval','legacy-animelem'):return set(BOOL)
        if k=='call' and v=='ifelse' and len(a)==3:
            # Eager native IfElse: bound BOTH value arms even if a condition
            # appears constant; dependency discovery never prunes execution.
            yes,no=values(a[1],posture,allow_banks),values(a[2],posture,allow_banks)
            return None if yes is None or no is None else yes|no
        if k=='redirect' and len(a)==2:
            # A foreign actor’s posture is not the own actor's partition.
            # State/value is unknown unless the redirected expression is
            # inherently bounded. An unavailable actor yields Undefined,
            # which converts to integer 0 for a direct native numeric read.
            child=values(a[1],None,False)
            return None if child is None else child|{0}
        if k=='binary' and len(a)==2:
            if v in COMPARE:
                if v in ('=','!=') and posture is not None:
                    l,r=a
                    if r.kind=='symbol' and r.value=='statetype':l,r=r,l
                    if (l.kind=='symbol' and l.value=='statetype' and
                        r.kind=='string' and r.value in POSTURES[:-1]):
                        return {int((posture==r.value)==(v=='='))}
                return set(BOOL)
            if v not in ('+','-','*','%'):return None
            x,y=values(a[0],posture,allow_banks),values(a[1],posture,allow_banks)
            if x is None or y is None or len(x)*len(y)>MAX_COMBINATIONS or v=='%' and 0 in y:
                return None
            result=set()
            for p,q in product(x,y):
                if v=='+':value=p+q
                elif v=='-':value=p-q
                elif v=='*':value=p*q
                else:
                    # Native signed integer remainder, not Python floor modulo.
                    value=(abs(p)%abs(q))*(-1 if p<0 else 1)
                if abs(value)>LIMIT:return None
                result.add(value)
                if len(result)>MAX_VALUES:return None
            return result
        return None
    result=set()
    for posture in POSTURES:
        vals=values(root,posture)
        if vals is None:return None
        result|=vals
        if len(result)>MAX_VALUES:return None
    return sorted(result)

# Keep numeric identities separate from state numbers and animation numbers.
# Receiver transfers need an independently proved owner pair even when a
# same-numbered local body is present; redirection disallows local resolution.
_FIELDS={
    'changestate':{'value':'executing-owner'},
    'selfstate':{'value':'receiver-own'},
    'targetstate':{'value':'issuer-borrowed','id':'target-id','index':'target-index'},
    'helper':{'stateno':'actor-own','id':'object-id'},
    'projectile':{'projid':'object-id','projanim':'animation','projhitanim':'animation','projremanim':'animation','projcancelanim':'animation'},
    'explod':{'id':'object-id','anim':'animation'},
    'changeanim':{'value':'animation'},
    'changeanim2':{'value':'borrowed-animation'},
    'hitdef':{'p1stateno':'executing-owner','p2stateno':'issuer-borrowed'},
    'reversaldef':{'p1stateno':'executing-owner','p2stateno':'issuer-borrowed'},
}
_LOCAL=frozenset(('actor-own','executing-owner'))

def audit_state_targets(ir,own_banks=None):
    """Local body candidate references, including ambiguity and owner scope.

    The caller may supply an explicitly selected IR. Never pick a winner among
    duplicate definitions in this routine. No external common states are
    silently supplied. Pair-dependent numeric targets remain unresolved here.
    Rows and expressions are private source metadata; publish only aggregates.
    """
    states=Counter(s['number'] for s in ir['states'])
    rows=[]
    for s in ir['states']:
        for c in s['controllers']:
            kind=c['type'];fields=_FIELDS.get(kind)
            if not fields:continue
            by=defaultdict(list)
            for k,v in c['entries']:by[k].append(v)
            for key,domain in fields.items():
                if key not in by:
                    # Helper default state 0 is explicit native behavior;
                    # other omitted fields do not create a new discovered edge.
                    if kind=='helper' and key=='stateno':vals=['0'];defaulted=True
                    else:continue
                else:vals=by[key];defaulted=False
                if key=='p2stateno':
                    flag=by.get('p2getp1state',['1'])
                    if flag==['0']:domain='receiver-own'
                    elif flag!=['1']:domain='unknown-owner'
                if 'redirectid' in by or kind=='selfstate' and 'readplayerid' in by:domain='unknown-owner'
                literal=len(vals)==1 and bool(re.fullmatch(r'[+-]?\d+',vals[0].strip()))
                if len(vals)==1 and domain in ('animation','borrowed-animation'):
                    m=re.fullmatch(r'[fF]\s*(\d+)',vals[0].strip())
                    if m:
                        vals=[m[1]];domain='external-common-animation';literal=True
                candidates=finite_ints(vals[0],own_banks) if len(vals)==1 else None
                # Native negative state/animation values may be sentinels.
                # Do not mistake them for a dependency on a negative body.
                possible=[] if candidates is None else candidates
                local=domain in _LOCAL
                positive=[n for n in possible if n>=0]
                rows.append(dict(state=s['number'],file=c['file'],line=c['line'],controller=kind,field=key,
                    ownerDomain=domain,defaulted=defaulted,dynamic=not literal,rangeStatus='bounded' if candidates is not None else 'unresolved',
                    candidates=possible,resolvedHere=[n for n in positive if local and states[n]==1],
                    missingHere=[n for n in positive if local and states[n]==0],
                    ambiguousHere=[n for n in positive if local and states[n]>1],
                    runtimeLinked=False))
    return dict(format=1,rows=rows,runtimeComplete=False,finalLinked=False)

def prove_own_integer_slot(ir,slot):
    """Invariance of a fresh zero-initialized actor integer slot, conditional
    on only these authored CNS bodies writing its bank. No external/common
    code, borrowed state writers, save loading or unverified snapshot allowed.
    All definitions (even unreachable or suppressed) must be supplied.
    Parent/root writes from same-archive entities count conservatively.
    """
    if type(slot) is not int or not 0<=slot<60:return None
    from .native_range_set import literal_range_set
    from .native_random import literal_var_random
    from .source_ir import _NATIVE_CNS_CONTROLLER_NAMES
    vals={0};writes=0
    writers=frozenset(('varset','varadd','parentvarset','parentvaradd','rootvarset','rootvaradd','varrandom','varrangeset'))
    forbidden=frozenset(('loadstate','loadfile','modifyplayer','runstate'))
    for state in ir['states']:
        for c in state['controllers']:
            kind=c['type'];entries=c['entries']
            if kind in forbidden or kind not in _NATIVE_CNS_CONTROLLER_NAMES:return None
            # Assignment may appear in ANY controller trigger/operand. Walk
            # the original AST and distinguish a fixed int slot from fvar.
            # An unparseable/dynamic destination invalidates the proof.
            for _,raw in entries:
                if ':=' not in raw:continue
                try:tree=parse_expression(raw)
                except ExpressionError:return None
                for a in tree.walk():
                    if a.kind!='assign':continue
                    target,rhs=a.args
                    if (target.kind!='call' or target.value not in ('var','fvar','sysvar','sysfvar') or
                        len(target.args)!=1 or target.args[0].kind!='number' or not target.args[0].value.isdigit()):
                        return None
                    if target.value!='var' or int(target.args[0].value)!=slot:continue
                    candidate=finite_ints(rhs)
                    if candidate is None:return None
                    vals.update(candidate);writes+=1
                    if len(vals)>MAX_VALUES:return None
            if kind not in writers:continue
            args=[(k,v) for k,v in entries if not k.startswith('trigger')]
            d=dict(args)
            if len(args)!=len(d):return None
            if kind=='varrangeset':
                try:range_=literal_range_set(d)
                except ValueError:return None
                if range_.field!='value' or not range_.first<=slot<=range_.last:continue
                candidate=[range_.value]
            elif kind=='varrandom':
                index=d.get('v','')
                if not re.fullmatch(r'[+-]?\d+',index.strip()) or 'fv' in d or any(re.fullmatch(r'f?var\(.*\)',k) for k in d):return None
                if int(index)!=slot:continue
                try:_,_,ends=literal_var_random(d)
                except ValueError:return None
                if ends[1]-ends[0]>=MAX_VALUES:return None
                candidate=range(ends[0],ends[1]+1)
            else:
                # Require exactly one native literal destination spelling.
                # A float/sysvar write is distinct; dynamic or conflicting
                # destinations invalidate proof even if they look unrelated.
                dest=[]
                for k,v in d.items():
                    if k in ('v','fv'):
                        if not re.fullmatch(r'[+-]?\d+',v.strip()):return None
                        dest.append((k,int(v),d.get('value')))
                    elif re.match(r'(?:f?var|sysf?var)\s*\(',k):
                        m=re.fullmatch(r'(f?var|sysf?var)\s*\(\s*([+-]?\d+)\s*\)',k)
                        if m is None:return None
                        dest.append((m[1],int(m[2]),v))
                if len(dest)!=1:return None
                family,index,value=dest[0]
                if family not in ('v','var') or index!=slot:continue
                # Redirected writers could target the same bank, but operand
                # context must not be guessed; literal result only is enough.
                if kind.endswith('add') or not isinstance(value,str):return None
                candidate=finite_ints(value)
                if candidate is None:return None
            vals.update(candidate);writes+=1
            if len(vals)>MAX_VALUES or any(abs(n)>LIMIT for n in vals):return None
    return dict(slot=slot,values=sorted(vals),writes=writes,
                scope='fresh-own-closed-writer-corpus',runtimeLinked=False)
