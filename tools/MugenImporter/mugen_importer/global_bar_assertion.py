"""Narrow direct neutral configuration helper, positive global HUD assertion."""
import re

from .combat_profile import constant
from .expressions import Expr
from .source_objects import clean, cond, expect, variable
from .source_global_bank import slot_ref
from . import global_effect_count as effect_count


def is_bar(row):
    return any(k in ("flag","flag2","flag3") and v.lower()=="nobardisplay" for k,v in row["entries"])


def guard(link, row):
    fields=clean(row,{"flag"},independent_pause=True)
    expect(fields.get("flag","").lower()=="nobardisplay" and fields.get("persistent","1")=="1",
           row,"flag","only a single repeating positive global bar assertion is proved")
    test=cond(row)
    expect((test.kind,test.value)==("binary","=") and test.args[1]==constant(1),row,"trigger",
           "global bars require the actual same-seat Root integer equality")
    redirect=test.args[0]
    expect(redirect.kind=="redirect" and redirect.args[0]==Expr("symbol","root"),row,"trigger",
           "global bars require the executing helper's root, not its local or opponent slot")
    slot=slot_ref(redirect.args[1])
    slots={f"var({v})" for v in (link.native_integers or {}).get("slots",())}
    expect(slot is not None and slot in slots,row,"trigger","global bar root integer must have a proved birth value")
    return slot


def retained_writers(link,slot,row):
    """Only two source rows, in actual physical -2 order, for the retained branch.
    Inspect ALL applicable scalar writers again in lower(), not just this pair.
    In particular an independently valid disjunct cannot stand in for a whole OR.
    """
    if int(slot[4:-1])<link.native_integers['persistFrom']:return ()
    writes=[]
    for state in link.original["states"]:
        if state["number"]!=-2:continue
        for c in state["controllers"]:
            if c["type"] not in ("varset","varadd"):continue
            fields=dict(c["entries"])
            name,value,_=variable(c,fields)
            if name==slot:writes.append((c,value,fields.get("ignorehitpause","0")))
    expect(len(writes)==2,row,"variable","retained HUD root needs the complete ordered clear and opening provider")
    (clear,zero,cz),(enable,one,ez)=writes
    expect(clear["type"]=="varset" and zero=="0" and cz=="0" and cond(clear)==constant(1),
           clear,"variable","retained HUD root must first execute its ordinary unconditional zero writer")
    expect(enable["type"]=="varset" and one=="1" and ez=="1" and
           (cond(enable)==effect_count.OPEN or effect_count.source_id(cond(enable)) is not None),enable,"trigger",
           "retained HUD root requires the complete eligible opening interval; additional or unknown source providers remain unlinked")
    return (clear,enable)


def lower(link,row,target):
    slot=guard(link,row)
    retained_writers(link,slot,row) # includes exact clocks, scope and fully covered guard
    expect(link.opening_config and link.opening_config.target==target,row,"flag",
           "global bar assertion requires a direct proved opening configuration owner")
    # Retained native zero on fresh match + real bounded root assignments;
    # a policy declaration alone is not a provider. Reject any different
    # source writer (including per-action or parent writes that may alias).
    entries=[]
    for owner in link.original["states"]:
        for writer in owner["controllers"]:
            in_helper=owner["number"] in link.parsed_bodies
            if not in_helper:
                # A computed lvalue or a range operation is not a proved
                # scalar VarSet provider. Recognition is deliberately strict.
                expect(writer["type"] not in ("varrandom","varrangeset"),writer,"variable",
                       "global HUD root slot has an unproved indirect/range writer")
                for _,text in writer["entries"]:
                    for key in re.findall(r"(?i)\bvar\s*\(([^)]*)\)\s*:=",text):
                        expect(key.strip().isdigit() and int(key.strip())!=int(slot[4:-1]),writer,"variable",
                               "global HUD root slot has an unproved expression writer")
            if writer["type"] not in ("varset","varadd","parentvarset","parentvaradd"):continue
            written,value,_=variable(writer,dict(writer["entries"]))
            if written!=slot:continue
            # Local object data is not a root write.
            if in_helper and writer["type"] in ("varset","varadd"):continue
            from .winner_integer_writes import owns
            if owns(link,owner,writer,slot):continue # same retained slot, later authored winner-state phase
            expect(owner["number"]==-2 and writer["type"]=="varset" and value in ("0","1") and
                   any((w["file"],w["line"])==(writer["file"],writer["line"]) for w,_,_,_ in link.global_pending),writer,"variable",
                   "global HUD root slot has a writer outside the closed native global VarSet corpus")
            entries.append(int(value))
    expect(entries and 1 in entries and link.root_ranges.get(slot)==(0,1),row,"trigger",
           "global bar root slot has no closed source-authored binary provider")
    index=cond(row).args[0].args[1].args[0]
    node=link.node(f"global-bar:{row['file']}:{row['line']}","global-presentation-assertion",row,
                   owner="executing-helper",cadence="eligible-source-controller")
    link.edge("contains",f"object:{target}",node,row,"flag","object-controller-order")
    link.edge("reads-root-variable",node,"root:"+slot,row,"trigger","same-seat/current")
    link.node("global-hud:bars","global-presentation-target",row)
    link.edge("asserts-global-hud",node,"global-hud:bars",row,"flag","this-simulation-tick")
    return Expr("binary","=",(Expr("rootvar","var",(index,constant(0),constant(1))),constant(1)))
