"""Owned pre-live retirement with a genuine source phase counter and Start command."""
from dataclasses import dataclass

from .combat_profile import constant
from .expressions import Expr, ExpressionError, parse_expression, requires_live_hitdefattr
from .opening_config_helper import redirect
from .source_objects import ObjectGap, clean, cond, expect, literal, variable


@dataclass(frozen=True)
class OpeningRetirement:
    flag: str
    counter: str
    decision: tuple
    reset: tuple
    increment: tuple
    predicate: Expr

    def owns(self,row):
        return site(row) in (self.decision,self.reset,self.increment)


def site(row):
    return row['file'],row['line']


def source_predicate(row,field,raw):
    try:
        expr = parse_expression(raw)
    except ExpressionError as error:
        raise ObjectGap(row,field,"unparsed source opening retirement predicate: "+str(error)) from error
    if requires_live_hitdefattr(expr):
        raise ObjectGap(row,field,"opening retirement predicate needs a live HitDefAttr provider")
    return expr


def start_command(link,row,raw,owner_state):
    from .source_cmd_hold import exact_fields
    from .source_objects import command_ref

    name=command_ref(source_predicate(row,"trigger1",raw))
    member=link.original.get('sourceInfo',{}).get('commandMember')
    commands=[c for c in link.original['commands'] if name is not None and
              any(k=='name' and v.strip('"')==name for k,v in c['entries'])]
    expect(len(commands)==1 and member and commands[0]['file']==member,row,'command',
           'opening Start needs one actual named command in its executable DEF CMD member')
    command=commands[0]
    values=exact_fields(command,('name','command','time'),('buffer.time','buffer.hitpause','buffer.pauseend','buffer.shared'))
    expect(values['name']=='"'+name+'"' and values['command']=='s' and values['time']=='1',row,'command',
           'opening Start requires the proved dedicated plain s edge')
    defaults=[d for d in link.original['otherSections'] if d['title']=='defaults' and d['file']==member]
    expect(len(defaults)<=1 and all(len(dict(d['entries']))==len(d['entries']) for d in defaults),row,'command',
           'opening Start has ambiguous source buffer defaults')
    opts=dict(defaults[0]['entries']) if defaults else {}
    expect(values.get('buffer.time',opts.get('command.buffer.time','1'))=='1' and
           all(values.get(k,opts.get('command.'+k,'1')) in ('0','1')
               for k in ('buffer.hitpause','buffer.pauseend','buffer.shared')),
           row,'command','opening Start needs its actual one-frame buffer and proved no-freeze sampling')
    key='opening-start:'+member+':'+str(command['line'])
    link.node(key,'owner-opening-start-command',command,bufferTime=1,
              bufferHitpause=values.get('buffer.hitpause',opts.get('command.buffer.hitpause','1'))=='1',
              bufferPauseEnd=values.get('buffer.pauseend',opts.get('command.buffer.pauseend','1'))=='1',
              bufferShared=values.get('buffer.shared',opts.get('command.buffer.shared','1'))=='1')
    link.edge('reads-owner-opening-start',f'object:{owner_state}',
              key,row,'trigger1','existing-helper/input-sample')
    return Expr("command","pressStart")


def prove(link,body,config,steps,latch):
    expect(config is not None and len(steps)>=6,body,"trigger","conditional retirement needs an owned configuration and ordered source controllers")
    decision,reset,increment=steps[1:4]
    expect([r['type'] for r in (decision,reset,increment)]==['varset','varset','varadd'],decision,'order',
           'opening retirement needs decision, counter reset and later counter increment in source order')
    flag,value,keys=variable(decision,dict(decision['entries']))
    expect(value=='1' and flag!=latch,decision,'value','retirement must set its separate local flag to one')
    triggers=[(k,v) for k,v in decision['entries'] if k.startswith('trigger')]
    if any(k not in ('triggerall','trigger1','trigger2') for k,_ in triggers):
        expect(False,decision,'phase','live phase fallback needs authentic phase-two opening handoff')
    expect([k for k,v in triggers]==['triggerall','trigger1','trigger2'] and
           source_predicate(decision,'triggerall',triggers[0][1])==parse_expression('RoundState>=1'),decision,'trigger',
           'retirement requires source triggerall and two separately ordered trigger groups')
    start=start_command(link,decision,triggers[1][1],body['number'])
    threshold=source_predicate(decision,'trigger2',triggers[2][1])
    count1,zero,rkeys=variable(reset,dict(reset['entries']))
    count2,one,ikeys=variable(increment,dict(increment['entries']))
    expect(count1==count2 and count1 not in (latch,flag) and zero=='0' and one=='1' and
           cond(reset)==parse_expression('RoundState=0') and cond(increment)==parse_expression('RoundState>=1'),
           reset,'order','retirement requires its actual reset and unit increment on the later control rows')
    for row,fields in ((decision,keys),(reset,rkeys),(increment,ikeys)):
        expect(clean(row,fields).get('persistent','1')=='1',row,'persistent','opening retirement uses its source controller on each eligible sample')
    expect(threshold.kind=='binary' and threshold.value=='>=' and threshold.args[0]==parse_expression(count1),
           decision,'order','retirement compares the previously committed owned counter before the later increment')
    rhs=threshold.args[1]
    expect(rhs.kind=='binary' and rhs.value=='+' and rhs.args[1].kind=='number' and
           rhs.args[0].kind=='binary' and rhs.args[0].value=='*' and rhs.args[0].args[1].kind=='number',
           decision,'trigger2','opening needs the authored bounded linear deadline from its same-seat configuration')
    product,offset=rhs.args; provider,scale=product.args
    # The nested redirect already has its exact leaf boundaries; no global
    # Undefined coercion is applied by this supported owned-actor domain.
    expect(provider.kind=='redirect',decision,'trigger2','opening deadline needs the actual helper-variable redirect')
    result=redirect(provider,config,decision)
    expect(result is not None,decision,'trigger2','unproved owned deadline helper operand')
    read,bounds=result
    k,b=literal(scale.value,decision,'trigger2'),literal(offset.value,decision,'trigger2')
    expect(1<=k<=60 and 1<=b<=60 and 0<=bounds[0]<=bounds[1] and bounds[1]*k+b<480,
           decision,'trigger2','actual configuration deadline is outside the bounded host clock')
    deadline=Expr("binary",">=",(Expr("symbol",count1),Expr("binary","+",(Expr("binary","*",(read,scale)),offset))))
    source_guard=Expr("group","&&",(parse_expression("RoundState>=1"),Expr("group","||",(start,deadline))))
    link.edge('reads-ordered-opening-helper-slot',f"object:{body['number']}",
              f"slot:{config.source_id}:var({read.args[1].value})",decision,'trigger2','conditional-retirement/earlier-helper-write')
    expect(cond(steps[-1])==parse_expression(flag+"=1"),steps[-1],'trigger','opening DestroySelf must consume its authored local retirement flag')
    return OpeningRetirement(flag,count1,site(decision),site(reset),site(increment),source_guard)
