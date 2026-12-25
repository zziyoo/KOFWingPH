"""Only source-unit, camera-safe, flat-ground position expressions for scoped objects."""
from .expressions import Expr,evaluate,parse_expression
import re
from .source_objects import ObjectGap,expect,literal

def position_values(c,kind):
    fields={k:v for k,v in c['entries'] if k in ('x','y')}
    expect(fields or kind=='turn',c,'pos','position controller has no source axes')
    out={}
    for key,raw in fields.items():
        if kind=='posset' and key=='x':
            # In one controller read and write subtract/add the same physical camera origin.
            try:matches=parse_expression(raw)==parse_expression('root,pos x')
            except ValueError:matches=False
            expect(matches,c,'x','literal or unproved PosSet.x cannot use world origin instead of the camera')
            out[key]=Expr('rootpos','x').document()
        else:
            n=literal(raw,c,key,'dynamic or fractional source displacement not proved')
            expect(abs(n)<=1_000_000,c,key,'source displacement exceeds limit')
            out[key]=Expr('number',str(n)).document()
    return out

def velocity_raw(raw, row, field):
    expect(isinstance(raw, str) and re.fullmatch(r"[+-]?(?:\d+(?:\.\d*)?|\.\d+)", raw),
           row, field, 'object velocity requires a literal source component')
    try:
        value = evaluate(parse_expression(raw), {})
    except ValueError as error:
        raise ObjectGap(row, field, str(error)) from error
    scaled = value * 65536
    expect(abs(value) <= 256 and scaled == int(scaled), row, field,
           'source velocity is outside the exact neutral fixed-point motion domain')
    return int(scaled)


def velocity_values(row):
    fields = {key: value for key, value in row['entries'] if key in ('x', 'y')}
    expect(fields, row, 'vel', 'velocity controller has no authored axes')
    return {key: Expr('fixed', str(velocity_raw(value, row, key))).document() for key, value in fields.items()}


def position_expr(e,info,row):
    if e==parse_expression('p2dist x<0'):
        version=info.get('mugenversion')
        expect(version in ('1.0','1.1'),row,'trigger','spatial P2Dist comparison needs a proved native version')
        return Expr('symbol','p2behind')
    if e.kind == 'binary' and e.value in ('=', '!=', '<', '<=', '>', '>='):
        for axis, symbol in (('pos y', 'posysign'), ('vel y', 'velysign')):
            signed = Expr('symbol', axis)
            if signed in e.args and Expr('number', '0') in e.args:
                return Expr('binary', e.value, tuple(Expr('symbol', symbol) if a == signed else a for a in e.args))
    if e==Expr('symbol','pos y'):return Expr('symbol','posy')
    return Expr(e.kind,e.value,tuple(position_expr(a,info,row) for a in e.args))
