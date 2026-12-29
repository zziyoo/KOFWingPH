"""Literal, read-only live Target operands. No offline opponent substitution."""
from .expressions import Expr, evaluate, parse_expression


def integer(node):
    if not (node.kind == 'number' or node.kind == 'unary' and node.value in ('+', '-') and
            len(node.args) == 1 and node.args[0].kind == 'number'):
        raise ValueError('Target selector requires an integer literal')
    value = evaluate(node, {})
    if not isinstance(value, int) or not -2147483648 <= value <= 2147483647:
        raise ValueError('Target selector outside int32')
    return Expr('number', str(value))


def query(node, *, allow_gethit=False, allow_bound=False):
    if allow_gethit and node.kind=="call" and node.value=="gethitvar":
        if len(node.args)!=1 or node.args[0].kind!="symbol" or node.args[0].value not in (("hittime","guarded","hitshaketime","isbound") if allow_bound else ("hittime","guarded","hitshaketime")):
            raise ValueError("GetHitVar requires a proved local receiver field")
        return Expr("gethitvar",node.args[0].value)
    if node.kind in ('call', 'symbol') and node.value == 'numtarget':
        if node.kind == 'call' and len(node.args) != 1:
            raise ValueError('NumTarget requires one literal ID or its bare default')
        return Expr('numtarget', '', (integer(node.args[0]) if node.args else Expr('number', '-1'),))
    if node.kind == 'redirect' and node.args[0].value == 'target':
        selector, prop = node.args
        if selector.kind not in ('call', 'symbol') or len(selector.args) > 2 or selector.kind == 'call' and not selector.args:
            raise ValueError('Target redirection requires literal ID/index')
        args = tuple(integer(a) for a in selector.args)
        target_id = args[0] if args else Expr('number', '-1')
        index = args[1] if len(args) == 2 else Expr('number', '0')
        if int(index.value) < 0:
            raise ValueError('Target redirection index must be nonnegative')
        if prop.kind != 'symbol' or prop.value not in ('stateno', 'movetype', 'statetype', 'life', 'pos y','ishelper'):
            raise ValueError('Target property has no admitted source reader')
        return Expr('targetread', prop.value.replace(' ', ''), (target_id, index))
    return node


def receiver_expression(node, *, allow_bound=False):
    converted=query(node,allow_gethit=True,allow_bound=allow_bound)
    if converted is not node:return converted
    return Expr(node.kind,node.value,tuple(receiver_expression(a,allow_bound=allow_bound) for a in node.args))


def uses_target(node):
    return any(n.kind in ('call','symbol') and n.value=='numtarget' or
               n.kind=='redirect' and n.args[0].value=='target' for n in node.walk())


def drop_values(fields):
    if set(fields)-{'excludeid', 'keepone'}:
        raise ValueError('unproved TargetDrop selector or redirection')
    result = {name: integer(parse_expression(fields.get(name, default)))
              for name, default in [('excludeid', '-1'), ('keepone', '1')]}
    if result['keepone'].value not in ('0', '1'):
        raise ValueError('TargetDrop keepone requires literal zero or one')
    if int(result['excludeid'].value) >= 0 and result['keepone'].value == '1':
        raise ValueError('TargetDrop random keepone selection is not admitted')
    return {name: node.document() for name, node in result.items()}
