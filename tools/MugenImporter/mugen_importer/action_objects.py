"""Source-ordered action creation. Conditions remain in the ordinary runtime AST."""
from .combat_profile import constant, lower_expression, runtime_document
from .expressions import parse_expression
from .source_objects import expect


def lower(link, state, controller, variables):
    site = (controller['file'], controller['line'])
    rule = next((r for r in link.rules if r.get('_sourceSite') == site), None)
    expect(rule is not None, controller, 'helper', 'action creation site was not proved')
    row = dict(controller['entries'])
    values = {'site': constant(rule['controllerSite']).document()}
    from .combat_profile import split_values
    from .object_states import object_invariants
    from .expressions import Expr
    owner=next(s for s in link.original['states'] if s['number']==state)
    bounds=object_invariants([owner],link,link.original.get('sourceInfo',{}).get('mugenversion'))
    def bind(expr):
        if expr.kind=='call' and expr.value=='var':
            lowered=lower_expression(expr,{},variables,{})
            expect(lowered.value in bounds,controller,'pos','creator slot lacks a proved live interval')
            return Expr('bounded','',(lowered,*(constant(n) for n in bounds[lowered.value])))
        return Expr(expr.kind,expr.value,tuple(bind(a) for a in expr.args))
    parts = split_values(row.get('pos', '0,0'))
    expect(len(parts) == 2, controller, 'pos', 'source birth requires two axes')
    for axis, text in zip(('x', 'y'), parts):
        expr = link.resolve_operand(state, controller, 'pos', parse_expression(text))
        doc, interval = runtime_document(lower_expression(bind(expr), {}, variables, {}), variables, return_bounds=True)
        expect(-1_000_000 <= interval[0] <= interval[1] <= 1_000_000, controller, 'pos', 'birth offset lacks a bounded integer range')
        values[axis] = doc
    values['facing'] = constant(int(row.get('facing', '1'))).document()
    return values
