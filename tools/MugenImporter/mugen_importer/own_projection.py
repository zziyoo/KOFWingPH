"""Proof of a source helper's own body suppression, not a global visual flag."""
from .combat_profile import constant
from .expressions import Expr
from .source_coordinates import base_mugen1
from .source_objects import ObjectGap, clean, cond, expect, literal

OWN_PAIR = frozenset(("invisible", "noshadow"))


def prove(link,row,target,*,configuration):
    try:
        base_mugen1(link.original.get("sourceInfo",{}))
    except ValueError as error:
        raise ObjectGap(row,"type",str(error)) from error
    fields=clean(row,{"flag","flag2"})
    flags={fields.get("flag","").lower(),fields.get("flag2","").lower()}
    expect(flags==OWN_PAIR,row,"flag","opening configuration requires the exact own invisible and noshadow pair")
    expect(fields.get("persistent","1")=="1",row,"persistent","own projection needs its ordinary repeated assertion cadence")
    predicate=cond(row)
    if configuration:
        expect(predicate==constant(1),row,"trigger","own projection on the configuration helper must be unconditional")
    elif predicate!=constant(1):
        expect((predicate.kind,predicate.value)==("binary","=") and predicate.args[0]==Expr("symbol","time") and
               predicate.args[1].kind=="number" and 0<=literal(predicate.args[1].value,row,"trigger")<=3600,
               row,"trigger","own projection needs unconditional or one literal local Time assertion")
    key=f"own-projection:{row['file']}:{row['line']}"
    if key not in link.nodes:
        link.node(key,"object-own-projection-assertion",row,flags=sorted(OWN_PAIR),
                  resetsOn="eligible-own-tick",affects="actor-body-shadow-reflection")
        link.edge("contains",f"object:{target}",key,row,"flag","after-own-prepare")
    return predicate
