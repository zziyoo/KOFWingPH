"""Only source-unit, camera-safe, flat-ground position expressions for scoped objects."""
from .expressions import Expr,parse_expression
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

def position_expr(e,info,row):
    if e==parse_expression('p2dist x<0'):
        version=info.get('mugenversion')
        expect(version in ('1.0','1.1'),row,'trigger','spatial P2Dist comparison needs a proved native version')
        return Expr('symbol','p2behind')
    if e==Expr('symbol','pos y'):return Expr('symbol','posy')
    return Expr(e.kind,e.value,tuple(position_expr(a,info,row) for a in e.args))
