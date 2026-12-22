"""Source-proved, ordered own configuration provider for the opening VM."""
from dataclasses import dataclass
import re

from .combat_profile import constant, runtime_document
from .expressions import Expr, ExpressionError, parse_expression, requires_live_hitdefattr
from .source_coordinates import base_mugen1
from .source_objects import ObjectGap, clauses, clean, cond, expect, literal, variable


@dataclass(frozen=True)
class ConfigProvider:
    source_id: int
    target: int
    creator: dict
    slots: dict
    parent_slots: dict
    local_expressions: dict
    unconditional_own_projection: bool
    retained_bar_rows: tuple


def literal_power_equality(raw,info,row):
    """Prove the checked-integer island; preserve both source operators for execution."""
    try:
        base_mugen1(info)
    except ValueError as error:
        raise ObjectGap(row,"value",str(error)) from error
    try:
        expr=parse_expression(raw)
    except ExpressionError as error:
        raise ObjectGap(row,"value","unparsed opening configuration arithmetic: "+str(error)) from error
    expect((expr.kind,expr.value)==("binary","=") and
           (expr.args[0].kind,expr.args[0].value)==("binary","**"),
           row,"value","opening configuration admits only a literal integer power equality")
    power,compare=expr.args

    def atom(node):
        negative=(node.kind,node.value)==("unary","-")
        leaf=node.args[0] if negative else node
        expect(leaf.kind=="number" and re.fullmatch(r"[0-9]{1,10}",leaf.value),
               row,"value","opening configuration power needs an actual integer literal")
        magnitude=int(leaf.value)
        # The native parser treats an attached MIN token differently from
        # negating a separated, already clamped positive atom. The IR loses
        # that whitespace; refuse the ambiguous boundary rather than guessing.
        expect(magnitude<=2147483647,row,"value","opening configuration power signed literal is outside the proved int32 token range")
        return -magnitude if negative else magnitude

    base,exponent,comparison=atom(power.args[0]),atom(power.args[1]),atom(compare)
    expect(0<=exponent<=30,row,"value","opening configuration power needs a literal exponent from 0 to 30")
    lowered=Expr("binary","=",(Expr("binary","**",(constant(base),constant(exponent))),constant(comparison)))
    try:
        runtime_document(lowered,{},wide_integer=True)
    except ValueError as error:
        raise ObjectGap(row,"value",str(error)) from error
    # Only for later owned-reader bounds; the controller still executes the
    # original checked power and integer equality, not this proof value.
    return lowered,int(base**exponent==comparison)


def prove(link, source_id, palette_target, owner, palette_creator, rows):
    from .global_objects import creator_clock

    found=link.creations.get(source_id)
    expect(found is not None,palette_creator,"helper","missing exact owned configuration creator")
    target,root,creator,fields=found
    expect(target!=palette_target and root is owner and root['number']==-2 and
           root['controllers'].index(creator)<root['controllers'].index(palette_creator),
           creator,"helper","configuration creator must be before the reader in the same source -2")
    honor=creator_clock(creator)
    expect(fields.get('keyctrl','0')=='0' and fields.get('ignorehitpause','0')=='0' and
           fields.get('postype','p1').lower()=='p1' and honor is not None and
           all(n>=0 for n in honor.values()),creator,"helper",
           "opening configuration needs one direct non-input P1 Helper with actual finite clock")
    eligible=clauses(cond(creator),'&&')
    expect(len(eligible)==3 and set(eligible)=={parse_expression(s) for s in
           ('Alive','!IsHelper',f'NumHelper({source_id})=0')},creator,"trigger",
           "configuration needs its exact always-eligible living owner and same-ID population guards")
    expect(len(rows.get(target,()))==1,creator,"stateno","missing or ambiguous executable configuration state")
    body=rows[target][0]
    axis=dict(body['entries'])
    expect(axis.get("type","S")=="S" and axis.get("movetype","I")=="I" and axis.get("physics","N")=="N"
           and axis.get("ctrl")=="0" and set(axis)<={"type","movetype","physics","anim","ctrl","sprpriority"},
           body,"statedef","opening configuration requires a control-locked idle own state")
    amounts={}; ready=set(); parent={}; expressions={}; own_projection=False; own_hit_filter=False; global_bars=False
    retained=()
    native={f'var({n})' for n in link.native_integers['slots']}
    for row in body['controllers']:
        if row['type']=='assertspecial':
            from .global_bar_assertion import is_bar,guard
            if is_bar(row):
                expect(not global_bars,row,"flag","configuration helper admits one global bar assertion")
                global_bars=True
                from .global_bar_assertion import retained_writers
                retained=retained_writers(link,guard(link,row),row) # rechecked at lowering
                continue
            from .own_projection import prove as own_projection_proof
            expect(not own_projection,row,"flag","configuration helper admits one own projection assertion pair")
            own_projection_proof(link,row,target,configuration=True)
            own_projection=True
            continue
        if row['type']=='nothitby':
            from .own_hit_eligibility import prove as own_hit_proof
            expect(not own_hit_filter,row,"type","configuration helper admits one owned NotHitBy slot writer")
            own_hit_proof(link,row,target,configuration=True,creator=creator)
            own_hit_filter=True
            continue
        expect(row['type'] in ('varset','parentvarset'),row,"type","unsupported opening configuration controller: "+row['type'])
        slot,raw,keys=variable(row,dict(row['entries']))
        entries=clean(row,keys)
        expect(entries.get('persistent','1')=='1',row,"persistent","opening configuration needs its ordinary source cadence")
        pred=cond(row)
        if row['type']=='parentvarset':
            value=literal(raw,row,"value","configuration parent slot value is not a proved source literal")
            expect(slot in native,row,'variable','opening configuration parent write requires an explicit native root slot')
            expect(pred==constant(1),row,'trigger','opening configuration parent write must be unconditional')
            expect(slot not in parent,row,'variable','opening configuration parent slot has competing writers')
            parent[slot]=(min(0,value),max(0,value))
            owner_slot=link.node('root:'+slot,'root-variable',row,slot=slot,scope='seat/native-root')
            writer=link.node(f"opening-config-parent:{row['file']}:{row['line']}",'configuration-parent-writer',row,slot=slot)
            link.edge('contains',f'object:{target}',writer,row,phase='configuration-helper/source-order')
            link.edge('writes-opening-native-parent',writer,owner_slot,row,'value','actual-root/after-owner-controller')
            continue
        if re.fullmatch(r"-?\d{1,9}",raw):
            value=literal(raw,row,"value")
        else:
            expect(pred==constant(1),row,"trigger","opening configuration power write must be unconditional")
            lowered,value=literal_power_equality(raw,link.original.get("sourceInfo",{}),row)
            expressions[(row['file'],row['line'])]=(lowered,(value,value))
            key=link.node(f"opening-config-arithmetic:{row['file']}:{row['line']}",
                          'configuration-integer-power-equality',row,slot=slot,sourceDialect='MUGEN 1.0')
            link.edge('contains',f'object:{target}',key,row,'value','configuration-helper/source-order')
        expect(pred==constant(1) or pred.kind=="binary" and pred.value in ("=",">=") and
               pred.args[0]==Expr("symbol","time") and pred.args[1].kind=="number" and
               0<=literal(pred.args[1].value,row,"trigger")<=3600,
               row,"trigger","unproved configuration local clock condition")
        amounts.setdefault(slot,[0]).append(value)
        if pred==constant(1) or pred==parse_expression("Time=0"):ready.add(slot)
    # Do not infer a full initialized provider from a parsed Statedef.
    expect(bool(ready),body,"variable","configuration has no actual birth initialization")
    return ConfigProvider(source_id,target,creator,{slot:(min(amounts[slot]),max(amounts[slot])) for slot in ready},parent,expressions,own_projection,retained)


def redirect(raw,proof,row):
    try:
        e=parse_expression(raw) if isinstance(raw,str) else raw
    except ExpressionError as error:
        raise ObjectGap(row,"value","unparsed source opening capture expression: "+str(error)) from error
    if requires_live_hitdefattr(e):
        raise ObjectGap(row,"value","opening capture expression needs a live HitDefAttr provider")
    if e.kind!="redirect" or len(e.args)!=2 or (e.args[0].kind,e.args[0].value)!=("call","helper"):
        return None
    selector,reference=e.args
    args=selector.args
    expect(len(args) in (1,2) and args[0].kind=="number" and
           literal(args[0].value,row,"value")==proof.source_id,
           row,"value","opening capture requires its exact owned configuration Helper")
    expect(len(args)==1 or args[1]==constant(0),row,"value","only native Helper index zero is proven for the singleton")
    expect(reference.kind=="call" and reference.value=="var" and len(reference.args)==1 and
           reference.args[0].kind=="number",row,"value","opening capture needs an actual integer slot")
    index=literal(reference.args[0].value,row,"value")
    span=proof.slots.get(f"var({index})")
    expect(span is not None,row,"value","same-seat configuration slot has no proved first execution writer")
    return Expr("currenthelpervar","var",(constant(proof.source_id),constant(index),*(constant(v) for v in span))),span
