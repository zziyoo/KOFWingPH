"""One ordinary controller-owned old-CNS NotHitBy slot; no new collision body."""
from .combat_profile import constant
from .expressions import Expr
from .source_coordinates import base_mugen1
from .source_objects import ObjectGap, clean, cond, expect, literal


# Stable normalized masks. Attack families a/t/p can select normal, special
# and hyper separately or through the authored A* family alias.
POSTURES="SCA"
CLASSES=("NA","SA","HA","NT","ST","HT","NP","SP","HP")


def require_executable(link,row,*,creator=False):
    info=link.original.get("sourceInfo",{})
    field="helper" if creator else "type"
    role=" creation site" if creator else ""
    try:
        base_mugen1(info)
    except ValueError as error:
        raise ObjectGap(row,field,str(error)) from error
    from .global_objects import executable_cns_member
    expect(executable_cns_member(info,row["file"]),row,field,
           "own NotHitBy"+role+" requires an executable DEF-selected CNS member")


def repeated_contact_clock(predicate):
    return predicate==constant(1) or ((predicate.kind,predicate.value)==("binary","<=") and
           predicate.args[0]==Expr("symbol","time") and predicate.args[1].kind=="number")


def verify_contact_program_row(row,kind,condition,values,slots):
    # Mirror the typed pre-contact gate on the emitted tree, not on a source
    # token heuristic. The existing bounded live Root read is only an
    # operand of the genuine HitDef capture, not a newly hoisted local write.
    def visit(expr,hit_value=False):
        k,v=expr["kind"],expr["value"]
        expect((k in ("number","symbol","bounded","binary","unary","group") or
                hit_value and k=="rootvar") and (k!="symbol" or v=="time" or v in slots),
               row,"value","the own pre-contact pass needs a pure local controller operand")
        for operand in expr["args"]:visit(operand,hit_value)
    visit(condition)
    for value in values.values():visit(value,kind=="hitdef")


def prove(link,row,target,*,configuration,creator,contact_total=None):
    require_executable(link,creator,creator=True)
    require_executable(link,row)
    fields=clean(row,{"value","time"},independent_pause=True)
    expect(fields.get("ignorehitpause","0")=="0",row,"ignorehitpause",
           "own NotHitBy does not admit an ignorehitpause override")
    expect(fields.get("persistent","1")=="1",row,"persistent","own NotHitBy needs ordinary repeat eligibility")
    expect(literal(fields.get("time","1"),row,"time")==1,row,"time","own NotHitBy admits exactly one tick")
    raw=fields.get("value","")
    poses,*classes=(p.strip().upper() for p in raw.split(","))
    expect(poses and set(poses)<=set(POSTURES) and len(set(poses))==len(poses),row,"value",
           "unsupported source NotHitBy posture attribute")
    bits=0
    for attribute in classes:
        attrs=([a for a in CLASSES if a[1]==attribute[1]] if attribute in ("AA","AT","AP") else [attribute])
        expect(all(a in CLASSES for a in attrs),row,"value","unsupported source NotHitBy attack attribute")
        selected=sum(1<<CLASSES.index(a) for a in attrs)
        expect(not bits&selected,row,"value","ambiguous duplicate NotHitBy attack attribute")
        bits|=selected
    state_mask=sum(1<<POSTURES.index(p) for p in poses)
    predicate=cond(row)
    if contact_total is not None:
        expect(not bits&~7,row,"value","the pre-contact bridge admits only ordinary melee attributes")
        expect(repeated_contact_clock(predicate) and (predicate==constant(1) or
               0<=literal(predicate.args[1].value,row,"trigger")<contact_total),
               row,"trigger","the pre-contact bridge needs an unconditional or literal local Time<= prefix")
    elif configuration:
        expect(predicate==constant(1),row,"trigger","opening configuration requires unconditional own NotHitBy")
    elif predicate!=constant(1):
        expect((predicate.kind,predicate.value)==("binary","=") and predicate.args[0]==Expr("symbol","time") and
               predicate.args[1].kind=="number" and 0<=literal(predicate.args[1].value,row,"trigger")<=3600,
               row,"trigger","own NotHitBy needs unconditional or one literal local Time assertion")
    key=f"own-hit-slot:{row['file']}:{row['line']}"
    if key not in link.nodes:
        link.node(key,"object-own-negative-hit-slot",row,slot=0,duration=1,stateMask=state_mask,classMask=bits)
        link.edge("contains",f"object:{target}",key,row,"value","own-eligible-prepare/source-order")
        if contact_total is not None:
            link.edge("qualifies-incoming-contact",f"object:{target}",key,row,"value","actual-own-controller/before-root-melee-contact")
    values={field:constant(n).document() for field,n in
            {"slot":0,"duration":1,"stateMask":state_mask,"classMask":bits}.items()}
    return predicate,values


def prove_empty_hitby(link,row,target,*,creator,contact_total):
    """Legacy value/value2 both empty: positive allow-set slot zero, no attributes.
    Only use this in the existing actual-melee pre-contact bridge.
    """
    require_executable(link,creator,creator=True)
    require_executable(link,row)
    fields=clean(row,{"value","value2","time"},independent_pause=True)
    expect(fields.get("value")=="" and fields.get("value2")=="",row,"value",
           "empty HitBy requires explicitly empty legacy value and value2")
    expect(fields.get("ignorehitpause","0")=="0" and fields.get("persistent","1")=="1",
           row,"ignorehitpause","empty HitBy needs ordinary repeat eligibility without ignorehitpause")
    expect(literal(fields.get("time","1"),row,"time")==1,row,"time","empty HitBy admits exactly one tick")
    predicate=cond(row)
    expect(repeated_contact_clock(predicate) and (predicate==constant(1) or
           0<=literal(predicate.args[1].value,row,"trigger")<contact_total),
           row,"trigger","empty HitBy needs an unconditional or literal local Time<= prefix")
    key=f"own-hit-slot:{row['file']}:{row['line']}"
    if key not in link.nodes:
        link.node(key,"object-own-empty-positive-hit-slot",row,slot=0,duration=1,stateMask=0,classMask=0)
        link.edge("contains",f"object:{target}",key,row,"value","own-eligible-prepare/source-order")
        link.edge("qualifies-incoming-contact",f"object:{target}",key,row,"value","actual-own-controller/before-root-melee-contact")
    return predicate,{k:constant(v).document() for k,v in
                      {"slot":0,"duration":1,"stateMask":0,"classMask":0}.items()}
