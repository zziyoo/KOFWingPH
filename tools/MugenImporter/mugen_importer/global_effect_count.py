"""Narrow pre-CMD root population proof. An unrelated helper or another seat is not a producer."""
import re
from collections import Counter
from .combat_profile import constant
from .expressions import parse_expression
from .source_objects import ObjectGap, cond, expect

OPEN=parse_expression("roundstate=[0,1]")

def source_id(test):
    if test.kind not in ('group','binary') or test.value!='||' or len(test.args)!=2 or test.args[0]!=OPEN:return None
    eq=test.args[1]
    if (eq.kind,eq.value)!=('binary','=') or len(eq.args)!=2 or eq.args[1]!=constant(1):return None
    arg=eq.args[0]
    if (arg.kind,arg.value)!=('call','numexplod') or len(arg.args)!=1:return None
    n=arg.args[0]
    if n.kind!='number' or n.args or not re.fullmatch(r'0|[1-9][0-9]{0,9}',n.value):return None
    return int(n.value) if int(n.value)<=2147483647 else None

def provenance(link,row,eid):
    found=[]
    for state in link.original['states']:
        if state['number'] in link.parsed_bodies:continue
        for c in state['controllers']:
            if c['type']!='explod':continue
            fields=dict(c['entries']);raw=fields.get('id','')
            expect(re.fullmatch(r'0|[1-9][0-9]{0,9}',raw) and int(raw)<=2147483647,c,'id',
                   'owned effect count has a root emitter with unresolved ID')
            if int(raw)!=eid:continue
            raw=fields.get('anim','')
            expect(state['number']>=0 and re.fullmatch(r'0|[1-9][0-9]{0,9}',raw) and int(raw)<=2147483647,c,'anim',
                   'owned effect count needs a literal action from a root action producer')
            found.append((state['number'],int(raw),c))
    expect(found and len(found)<=128,row,'trigger','owned effect count has no bounded same-root source producer corpus')
    return found

def qualify(link,moves,report):
    if not link.opening_config or not link.opening_config.retained_bar_rows:return
    row=link.opening_config.retained_bar_rows[-1];eid=source_id(cond(row))
    if eid is None:return
    try:
        found=provenance(link,row,eid)
        actual=sorted((p['state'],site,int(c['values']['anim']['value'])) for m in moves.values()
            if (p:=m.get('sourceProgram')) for site,c in enumerate(p['controllers'])
            if c['kind']=='explod' and int(c['values']['id']['value'])==eid)
        expect(len(actual)==len({(st,site) for st,site,_ in actual}),row,'trigger','ambiguous counted root program site')
        expect(Counter((state,anim) for state,site,anim in actual)==Counter((state,anim) for state,anim,_ in found),
               row,'trigger','unclosed root action generator for a counted source effect')
        identity=f'owned-effect:{eid}';node=f"global:{row['file']}:{row['line']}"
        link.node(identity,'root-owned-explod-population',row,sourceId=eid,owner='executing-root')
        link.edge('reads-committed-owned-effect-count',node,identity,row,'trigger','pre-CMD/previous-effect-commit')
        for state,anim,c in found:
            link.edge('provides-owned-effect-count',f'state:{state}',identity,c,'id','current-action/ordered-emission')
        order=link.global_order[(row['file'],row['line'])]
        matching=[w for w in link.global_controllers if w['order']==order]
        expect(len(matching)==1,row,'trigger','owned effect count has no uniquely compiled root writer')
        writer=matching[0]
        writer['ownedEffectSources']=[dict(state=state,controller=site,animation=anim) for state,site,anim in actual]
    except ObjectGap as error:
        link.failure(error,'owned-effect-count')
        report['gaps'].append(link.gaps[-1])
