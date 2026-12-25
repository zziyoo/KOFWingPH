"""Source proof for one ordinary root-owned helper crossing an authored KO wait."""
from dataclasses import dataclass
import re

from .expressions import Expr, ExpressionError, parse_expression
from .source_objects import clock, cond, expect, literal, variable
from .state200 import collision_boxes


def site(row):
    return (row['file'],row['line'])


@dataclass
class Wait:
    source_id:int
    states:tuple
    slots:dict
    transition_site:tuple
    receipt:dict


def quiet_state(row, actions):
    from .winner_outro import fields
    h=fields(row,('type','movetype','physics','anim'))
    expect((h['type'],h['movetype'],h['physics'])==('S','I','N'),row,'statedef',
           'winner wait helper state must be inert S/I/N without root, motion or presentation effects')
    act=literal(h['anim'],row,'anim')
    rows=actions.get(act,())
    expect(act>=0 and len(rows)==1,row,'anim','winner wait helper requires a proved authored AIR')
    clip=rows[0];frames=clip['frames']
    expect(clip['loop_start'] is None and len(frames)==1 and frames[0]['group']<0 and
           frames[0]['time']==-1 and frames[0]['x']==frames[0]['y']==0 and not frames[0]['flip'] and
           not any(collision_boxes(clip,1)) and not any(collision_boxes(clip,2)),row,'anim',
           'winner wait helper must use one invisible noncolliding AIR terminal element; not finite automatic expiry or visible art')


def prove(link, decl, selector, raw, state_rows, actions, domain):
    from .winner_outro import fields
    source_id=literal(raw,decl,'waitforhelper','winner wait needs a literal reference to an existing Helper ID')
    expect(source_id>0,decl,'waitforhelper','winner wait source proof requires a positive Helper ID, not an unproved zero selector')
    expect(selector is not None and selector.wire['finishKinds']==['Knockout'],
           decl,'waitforhelper','winner helper wait is explicitly KO-only and needs an authored selector')
    pairs=[(state,c) for state in link.original['states'] for c in state['controllers']]
    births=[(s,c) for s,c in pairs if c['type']=='helper' and any(k=='id' and
             re.fullmatch(r'[0-9]{1,9}',v) and int(v)==source_id for k,v in c['entries'])]
    expect(len(births)==1,decl,'waitforhelper','winner wait requires exactly one actual source creator for this ID')
    root,create=births[0]
    expect(root['number']==-2 and not root['entries'],create,'type','retained helper must originate at one ordinary direct-root GlobalTick site')
    isolated={**create,'entries':[(k,v) for k,v in create['entries'] if not k.startswith('trigger')]}
    attrs=fields(isolated,('type','id','stateno','pausemovetime','supermovetime'),('helpertype','keyctrl','persistent'))
    expect(attrs.get('helpertype','normal').lower()=='normal' and attrs.get('keyctrl','0')=='0' and
           attrs.get('persistent','1')=='1' and attrs['pausemovetime']==attrs['supermovetime']=='0',
           create,'pausemovetime','winner wait needs normal independent zero-pause noninput creation')
    try:
        guards=[(k,parse_expression(v)) for k,v in create['entries'] if k.startswith('trigger')]
    except ExpressionError:
        expect(False,create,'trigger','unparsed winner wait creator guard')
    want=[('triggerall',parse_expression('!ishelper')),('triggerall',Expr('symbol','alive')),
          ('trigger1',parse_expression(f'numhelper({source_id})=0'))]
    expect(guards==want,create,'trigger1','winner wait creator must prove alive root and absence of the same source ID')

    def owner(raw, row):
        n=literal(raw,row,'stateno')
        choices=state_rows.get(n,())
        expect(n>=0 and len(choices)==1 and str(n) not in domain['nativeTerminals'] and n!=domain.get('nativeRoundStartState'),
               row,'stateno','winner wait needs an unambiguous owned state, not a native root state')
        out=choices[0]
        quiet_state(out,actions)
        return out

    entry=owner(attrs['stateno'],create)
    controls=entry['controllers']
    expect(bool(controls) and controls[-1]['type']=='changestate' and len(controls)<=5 and
           all(c['type']=='varset' for c in controls[:-1]),entry,'winnerWait',
           'winner wait pre-KO state allows only local initialization then one WinKO transition')
    transition=controls[-1]
    change=fields(transition,('type','trigger1','value'))
    expect(cond(transition)==Expr('symbol','winko'),transition,'trigger1',
           'winner wait transition requires exact source WinKO, not a guessed timer')
    release=owner(change['value'],transition)
    states=(entry['number'],release['number'])
    expect(states[0]!=states[1],transition,'value','winner wait release cannot alias its pre-KO state')
    slots={}
    for c in controls[:-1]:
        key,raw,allowed=variable(c,dict(c['entries']))
        fields(c,('type','trigger1',*allowed))
        value=literal(raw,c,'value','winner wait local variable initialization must be literal')
        expect(key not in slots and clock(c,'time')==0 and abs(value)<=3600,c,'variable',
               'winner wait permits one bounded local assignment per slot at time zero')
        slots[key]=value
    controllers=release['controllers']
    expect(len(controllers)==1 and controllers[0]['type']=='destroyself',release,'winnerWait',
           'winner wait release must end with its actual sole DestroySelf, never automatic expiry')
    destroy=controllers[0]
    fields(destroy,('type','trigger1'))
    guard=cond(destroy)
    if guard.kind in ('group','binary') and guard.value=='&&' and len(guard.args)==2:
        guard,check=guard.args
        expect(check.kind=='binary' and check.value=='=' and check.args[0].kind=='call' and
               check.args[0].value=='var' and len(check.args[0].args)==1 and check.args[0].args[0].kind=='number' and
               check.args[1].kind=='number',destroy,'trigger1','winner wait destruction can only read a proved owned slot')
        slot='var('+check.args[0].args[0].value+')'
        expect(slot in slots and literal(check.args[1].value,destroy,'trigger1')==slots[slot],destroy,'trigger1',
               'winner wait destruction needs the exact reachable owned slot value')
    expect(guard.kind=='binary' and guard.value=='=' and guard.args[0]==Expr('symbol','time')
           and guard.args[1].kind=='number' and 1<=literal(guard.args[1].value,destroy,'trigger1')<=120,
           destroy,'trigger1','winner wait destruction needs an actual literal release-state time in 1..120')
    for _,other in pairs:
        if site(other) in (site(create),site(transition)):continue
        expect(not set(states).intersection(other['stateDependencies']),other,'stateno',
               'winner wait helper state may not be entered by another owner or route')
    return Wait(source_id,states,slots,site(transition),{'sourceId':source_id,'sourceStates':list(states),
                'declaration':link.site(decl,'waitforhelper'),'creator':link.site(create,'stateno'),
                'transition':link.site(transition,'trigger1'),'release':link.site(destroy,'trigger1')})
