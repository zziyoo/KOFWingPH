"""Literal, read-only live Target operands. No offline opponent substitution."""
from .expressions import Expr, evaluate


def integer(node):
    if not (node.kind == 'number' or node.kind == 'unary' and node.value in ('+', '-') and
            len(node.args) == 1 and node.args[0].kind == 'number'):
        raise ValueError('Target selector requires an integer literal')
    value = evaluate(node, {})
    if not isinstance(value, int) or not -2147483648 <= value <= 2147483647:
        raise ValueError('Target selector outside int32')
    return Expr('number', str(value))


def query(node):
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
        if prop.kind != 'symbol' or prop.value not in ('stateno', 'movetype', 'statetype', 'life', 'pos y'):
            raise ValueError('Target property has no admitted source reader')
        return Expr('targetread', prop.value.replace(' ', ''), (target_id, index))
    return node
