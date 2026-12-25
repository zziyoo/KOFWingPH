"""Bounded source-root identity predicates; immutable metadata, never aliases."""
import re
from .expressions import Expr

_ENUM_STRINGS=frozenset('SCALIHN') # the parser's unquoted posture/movetype tokens


def valid_text(value):
    return isinstance(value,str) and len(value)<=128 and all(
        ' '<=c<='~' and c not in '"\\;' for c in value)


def from_definition(info,properties):
    # Match the proved native getText no-escape quoted, nonlocalized subset.
    # Keep actual identity separate from sourceInfo/diagnostic metadata.
    if len(info)!=1 or properties.get('coordinateScopeError'):
        return None
    out={}
    for key,wire in (('name','name'),('author','authorName')):
        rows=[v for k,v in info[0].entries if k==key]
        if len(rows)!=1 or not re.fullmatch(r'"[^"]*"',rows[0]) or not valid_text(rows[0][1:-1]):
            return None
        out[wire]=rows[0][1:-1]
    return out


def identity_subject(expr,*,opening=False):
    """Pure exact selector recognition, usable before a source link exists."""
    if expr.kind!='binary' or expr.value not in ('=','!=') or len(expr.args)!=2:
        return None
    subject,literal=expr.args
    actor='self'
    if subject.kind=='redirect' and len(subject.args)==2:
        selected,subject=subject.args
        if selected not in (Expr('symbol','enemy'),Expr('call','enemy',(Expr('number','0'),))):
            return None  # EnemyNear/P2/other enemy index have distinct native semantics
        actor='enemy'
    if opening and actor=='self' and subject==Expr('symbol','p2name'):
        selector='p2.name'  # admitted only in the separately proved native two-root birth
    elif subject.kind=='symbol' and subject.value in ('name','authorname'):
        selector=actor+'.'+subject.value
    else:return None
    return actor,selector,literal


def predicate(expr,link,row,node,*,opening=False,phase=None):
    from .source_objects import expect
    subject=identity_subject(expr,opening=opening)
    if subject is None:return None
    actor,selector,literal=subject
    expect(link.root_identity is not None,row,'trigger','source root identity predicates require admitted DEF identity provenance')
    # The shared AST represents some unquoted enum symbols as string too.
    # Refuse those ambiguous spellings rather than guessing a quoted value.
    expect(literal.kind=='string' and valid_text(literal.value) and literal.value not in _ENUM_STRINGS,
           row,'trigger','identity comparison requires an unambiguous bounded quoted literal')
    key='source-root-identity:'+selector
    if key not in link.nodes:
        link.node(key,'root-identity-provider',row,selector=selector,pairedProviderRequired=opening or actor=='enemy')
    link.edge('reads-root-identity',node,key,row,'trigger',phase or ('native-5900/before-write' if opening else 'pre-CMD/live-bound-root'))
    if opening or actor=='enemy':link.identity_pair=True
    comparison=Expr('identityeq',selector,(Expr('identityliteral',literal.value),))
    return comparison if expr.value=='=' else Expr('unary','!', (comparison,))
