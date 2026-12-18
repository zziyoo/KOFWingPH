"""Bounded whole-character lowering. Status is evidence, not a release label.

Discover states/routes from one input IR, invoke a capability by structure, then
link only generated actions whose source dependencies and namespace claims close.
The original one-state adapters remain authoritative for controller semantics.
"""
from collections import defaultdict
from copy import deepcopy
from dataclasses import dataclass
from typing import Callable
import re

from .action_profile import compile_finite_profile
from .combat import command as compile_input
from .combat_profile import compile_battle_profile
from .expressions import evaluate, trigger_expression
from .source_ir import build_ir
from .source_motion import compile_motion_profile


@dataclass(frozen=True)
class Capability:
    name: str
    accepts: Callable
    lower: Callable


CAPABILITIES = (
    Capability('attack', lambda header, action: header.get('movetype', 'I').upper() == 'A',
               compile_battle_profile),
    Capability('loop-motion', lambda header, action: header.get('movetype', 'I').upper() == 'I'
               and action.get('loop_start') is not None, compile_motion_profile),
    Capability('finite-nonattack', lambda header, action: header.get('movetype', 'I').upper() == 'I'
               and action.get('loop_start') is None, compile_finite_profile),
)
HELD_INPUTS = {'holdfwd':'/F', 'holdback':'/B', 'holdup':'/U', 'holddown':'/D'}
VARIABLE = re.compile(r'\b(f?var)\(\s*(\d+)\s*\)', re.I)


class SourceGap(ValueError):
    def __init__(self, row, field, reason):
        self.gap = dict(file=row['file'], line=row['line'], field=field, reason=reason)
        super().__init__(reason)


def _variables(state):
    """Admit a shared slot only if this action writes it before every entry read.

    The bounded runtime does not yet persist variable banks through arbitrary
    neutral state transitions. Never replace a cross-action read with zero.
    A literal VarSet at tick zero (or unconditionally) provides a source proof.
    """
    ready = set()
    used = set()
    for c in state['controllers']:
        row = dict(c['entries'])
        assignments = {key for key in row if VARIABLE.fullmatch(key)}
        refs = {name.lower()+'('+i+')' for key,value in c['entries']
                for name,i in VARIABLE.findall(value)}
        if c['type'] == 'varadd':
            refs |= assignments
        missing = refs-ready
        if missing:
            raise SourceGap(c, 'variable', 'requires cross-action variable state: '+', '.join(sorted(missing)))
        used |= refs | assignments
        if c['type'] == 'varset':
            conditions = [re.sub(r'\s+', '',v.lower()) for k,v in c['entries'] if k.startswith('trigger')]
            if conditions in (['time=0'], ['1']):
                ready |= assignments
    return {key:0 for key in sorted(used)}


def _scope(domain):
    if not isinstance(domain,dict) or set(domain)-{'schemaVersion','entryPostures','nativeTerminals','maximumLoopFrames'}:
        raise ValueError('unknown character domain settings; external runtime constants are not adapters')
    if domain.get('schemaVersion') != 1:
        raise ValueError('unsupported character source domain')
    postures=domain.get('entryPostures')
    if not isinstance(postures,list) or not postures or any(p not in ('S','C','A') for p in postures):
        raise ValueError('explicit supported entry postures required')
    terminals=domain.get('nativeTerminals')
    if not isinstance(terminals,dict) or any(not re.fullmatch(r'\d+',k) or v not in ('Standing','Landing')
                                              for k,v in terminals.items()):
        raise ValueError('unmapped native terminal declaration')
    maximum=domain.get('maximumLoopFrames')
    if maximum is not None and (type(maximum) is not int or not 3<=maximum<=3600):
        raise ValueError('invalid bounded loop observation budget')
    return list(dict.fromkeys(postures)),terminals


def _routes_for(state, routes, commands, postures):
    number=state['number']
    if not routes:
        raise SourceGap(state,'entry','no literal source command route to state '+str(number))
    found=set()
    for route in routes:
        cond=trigger_expression(route['entries'])
        # A neutral entry must be independent of AI, previous moves, mutable
        # state, distance and external objects. Those require E3/F capabilities.
        for node in cond.walk():
            if (node.kind in ('call','redirect','assign','legacy-animelem') or
                node.kind=='symbol' and node.value not in ('command','ctrl','statetype')):
                raise SourceGap(route,'entry','entry needs runtime route evaluation: '+str(node.value))
        names=set()
        for node in cond.walk():
            if (node.kind=='binary' and node.args[0].kind=='symbol'
                    and node.args[0].value=='command'):
                rhs=node.args[1]
                if node.value!='=' or rhs.kind!='string' or rhs.value not in commands:
                    raise SourceGap(route,'command','undefined or nonliteral neutral command: '+str(rhs.value))
                names.add(rhs.value)
        if not names:
            raise SourceGap(route,'command','no defined source command in entry predicate')
        for posture in postures:
            neutral={'statetype':posture,'ctrl':1,'command':''}
            if evaluate(cond,neutral):
                raise SourceGap(route,'entry','ungated command entry')
            for name in names:
                context={**neutral,'command':name}
                if evaluate(cond,context):
                    if evaluate(cond,{**context,'ctrl':0}):
                        raise SourceGap(route,'entry','entry without control requires cancellation routing')
                    found.add((name,posture))
    if len(found)!=1:
        raise SourceGap(state,'entry','expected one admissible command/posture; found '+str(sorted(found)))
    return found.pop()


def _body_inputs(state, commands):
    for c in state['controllers']:
        for key,value in c['entries']:
            if not key.startswith('trigger'):continue
            for name in re.findall(r'\bcommand\s*!?=\s*"([^"]+)"',value,re.I):
                definitions=commands.get(name,[])
                actual={dict(d['entries']).get('command') for d in definitions}
                if name not in HELD_INPUTS or actual!={HELD_INPUTS[name]}:
                    raise SourceGap(c,'command','unresolved runtime command mapping: '+name)


def _shape(command):
    # Same recognition footprint can compete even if authors chose different
    # sequence lifetimes/priorities. Do not silently use dictionary order.
    return (tuple(command['directions']),tuple(sorted(command['buttons'])),
            bool(command.get('matchHeldDirection')),command.get('chargeHoldFrames',0))


def compile_registered_character(sources, air, policy, domain, fighter_id, visual_id):
    if not re.fullmatch(r'[A-Za-z][A-Za-z0-9_-]{0,45}',fighter_id) or not re.fullmatch(r'[a-z0-9_-]+',visual_id):
        raise ValueError('invalid isolated character identity')
    postures,terminals=_scope(domain)
    ir=build_ir(sources,air)
    states=defaultdict(list);routes=defaultdict(list);commands=defaultdict(list);actions=defaultdict(list)
    gaps=list(ir['parseIssues'])
    unknown_globals=[]
    for section in ir['otherSections']:
        if section['title']=='remap' and any(k!=v for k,v in section['entries']):
            gap=SourceGap(section,'global','nonidentity CMD remap needs a shared input adapter').gap
            gaps.append(gap);unknown_globals.append(gap)
        if section['title']=='defaults' and any({'command.time':'15','command.buffer.time':'1'}.get(k)!=v
                                                for k,v in section['entries']):
            gap=SourceGap(section,'global','nondefault CMD timing not shared by all registered adapters').gap
            gaps.append(gap);unknown_globals.append(gap)
    for row in ir['commands']:
        commands[dict(row['entries']).get('name','').strip('"')].append(row)
    for row in ir['actions']:
        actions[row['action']].append(row)
    for state in ir['states']:
        n=state['number']
        if n>=0:
            states[n].append(state)
        else:
            for c in state['controllers']:
                val=dict(c['entries']).get('value','')
                if n==-1 and c['type']=='changestate' and re.fullmatch(r'\d+',val):
                    routes[int(val)].append(c)
                elif c['type']!='null':
                    reason=SourceGap(c,'global','unconverted global controller or dynamic route: '+c['type']).gap
                    gaps.append(reason)
                    unknown_globals.append(reason)
    # Gather potential neutral entry claims even when the target BODY cannot
    # lower. Otherwise a later supported route could steal that command.
    incoming=defaultdict(set)
    for target,target_routes in routes.items():
        for route in target_routes:
            try:
                expr=trigger_expression(route['entries'])
                for pose in postures:
                    try:
                        without_input=evaluate(expr,{'ctrl':1,'command':'','statetype':pose})
                    except ValueError:
                        # Routes whose true/false decision depends on unsupported
                        # runtime state could fire before every covered action.
                        without_input=True
                    if without_input:
                        reason=SourceGap(route,'global','unbounded global entry may preempt registered commands').gap
                        gaps.append(reason);unknown_globals.append(reason)
                        break
                for node in expr.walk():
                    if node.kind!='string' or node.value not in commands:continue
                    for cmd in commands[node.value]:
                        command_text=dict(cmd['entries']).get('command','')
                        footprint=_shape(compile_input(command_text,policy['buttons']))
                        for pose in postures:
                            try:
                                maybe=evaluate(expr,{'ctrl':1,'command':node.value,'statetype':pose})
                            except ValueError:
                                maybe=True  # runtime-only predicates cannot disprove competition
                            if maybe:incoming[('input',pose,footprint)].add(target)
            except (KeyError,ValueError,SyntaxError,ZeroDivisionError):
                # Recognition cannot be proved disjoint for a malformed neutral route.
                reason=SourceGap(route,'entry','cannot prove neutral input competition for this route').gap
                gaps.append(reason);unknown_globals.append(reason)
    for n in sorted(routes.keys()-states.keys()):
        gaps.append(SourceGap(routes[n][0],'entry','entry route references missing source state '+str(n)).gap)
    for reason in ir['airDiagnostics']:
        gaps.append(dict(file='AIR',line=None,field='AIR',reason=reason))

    fighter=deepcopy(policy['fighter'])
    fighter.update(schemaVersion=2,fighterId=fighter_id,displayName=fighter_id,useCommandPriority=True,commands=[],moves=[])
    binding=deepcopy(policy.get('binding',{'schemaVersion':2,'scale':1,'fallback':None,'clips':{},'states':{}}))
    binding.update(visualId=visual_id,moves={},moveSounds={},effects={})
    rows={};products={};claims=defaultdict(set)
    for n,instances in sorted(states.items()):
        state=instances[0];header=dict(state['entries'])
        row=rows[n]=dict(state=n, file=state['file'],line=state['line'],capability=None,dependencies=[],generated=False,closed=False)
        try:
            if len(instances)!=1:
                raise SourceGap(state,'statedef','ambiguous duplicate source state '+str(n))
            anim=int(header['anim'])
            if len(actions[anim])!=1:
                raise SourceGap(state,'anim','missing or duplicated AIR action '+str(anim))
            compatible=[cap for cap in CAPABILITIES if cap.accepts(header,actions[anim][0])]
            if len(compatible)!=1:
                raise SourceGap(state,'capability','no unique adapter for type/movetype/physics: '+
                                '/'.join(header.get(k,'(implicit)') for k in ('type','movetype','physics')))
            capability,=compatible
            row['capability']=capability.name
            for c in state['controllers']:
                if c['type'] not in ('changestate','selfstate','targetstate','helper'):continue
                if len(c['stateDependencies'])!=1:
                    raise SourceGap(c,'dependency','unresolved dynamic target of '+c['type'])
                target=c['stateDependencies'][0]
                native=terminals.get(str(target)) if c['type']=='changestate' else None
                row['dependencies'].append(dict(target=target,adapter=native,line=c['line'],file=c['file']))
                if native and target in states:
                    raise SourceGap(c,'dependency','native adapter would shadow source state '+str(target))
                if native is None and target not in states:
                    raise SourceGap(c,'dependency','missing source state '+str(target))
            name,posture=_routes_for(state,routes[n],commands,postures)
            _body_inputs(state,commands)
            profile={'entryCommand':name,'entryContext':{'command':name,'ctrl':1,'statetype':posture},
                     'stableContext':{},'initialVariables':_variables(state),'terminalStates':terminals}
            if 'maximumLoopFrames' in domain:profile['maximumFrames']=domain['maximumLoopFrames']
            f,b,report=capability.lower(ir,air,policy,profile,n,fighter_id,visual_id)
            if report['gaps'] or len(f['moves'])!=1:
                for gap in report['gaps']:
                    gaps.append({**gap,'state':n})
                if not report['gaps']:
                    raise SourceGap(state,'adapter','adapter produced no single action')
                continue
            m,=f['moves'];mid=m['moveId']
            clips={k:b['clips'][k] for k in b['moves'][mid].values()}
            for ref,clip in clips.items():
                if ref in binding['clips'] and binding['clips'][ref]!=clip:
                    raise SourceGap(state,'clip','conflict with base animation binding: '+ref)
            for sound in b['moveSounds'].get(mid,[]):
                if policy.get('soundResources',{}).get(sound.get('original'))!=sound.get('sound'):
                    raise SourceGap(state,'sound','missing authorized sound binding: '+str(sound.get('original')))
            products[n]=(f,b,clips);row['generated']=True
            row['entryCommand']=name
            for cmd in f['commands']:
                claims[('input',posture,_shape(cmd))].add(n)
            claims[('moveId',mid)].add(n)
            for cmd in f['commands']:claims[('commandId',cmd['commandId'])].add(n)
            for ref,clip in clips.items():
                claims[('clip',ref)].add(n)
        except SourceGap as error:gaps.append({**error.gap,'state':n})
        except (ValueError,KeyError,ZeroDivisionError) as error:
            gaps.append({**SourceGap(state,'adapter',str(error)).gap,'state':n})

    # Resolve claims before insertion: an ambiguous pair invalidates BOTH owners.
    blocked=set(products) if unknown_globals else set()
    if unknown_globals:
        for n in sorted(blocked):
            uncertain=unknown_globals[0]
            reason=f"global behavior unresolved at {uncertain['file']}:{uncertain['line']}: {uncertain['reason']}"
            gaps.append({**SourceGap(states[n][0],'dependency',reason).gap,'state':n})
    for key,owners in claims.items():
        if key[0]=='input':
            owners=owners | incoming.get(key,set())
        # Sharing the very same animation binding is safe; unlike a dict.update,
        # a divergent binding with the same ID rejects every affected product.
        if key[0]=='clip' and len(owners)>1:
            first=products[next(iter(owners))][2][key[1]]
            if all(products[n][2][key[1]]==first for n in owners):
                continue
        if len(owners)>1:
            blocked.update(owners)
            for n in sorted(owners):
                where=states[n][0] if states.get(n) else routes[n][0]
                gaps.append({**SourceGap(where,'link','competing '+str(key)+' among states '+str(sorted(owners))).gap,'state':n})
    pending=set(products)-blocked
    closed=set()
    while pending:
        ready={n for n in pending if all(d['adapter'] or d['target'] in closed for d in rows[n]['dependencies'])}
        if not ready:break
        closed|=ready;pending-=ready
    for n in sorted(pending):
        gaps.append({**SourceGap(states[n][0],'dependency','cycle or unclosed state dependency').gap,'state':n})
    for n in sorted(closed):
        f,b,clips=products[n];mid=f['moves'][0]['moveId']
        fighter['commands'].extend(f['commands']);fighter['moves'].extend(f['moves'])
        binding['clips'].update(clips);binding['moves'][mid]=b['moves'][mid]
        if mid in b['moveSounds']:binding['moveSounds'][mid]=b['moveSounds'][mid]
        rows[n]['closed']=True
    coverage=dict(parsed=sorted(states),generated=sorted(products),dependencyClosed=sorted(closed),coreVerified=[],windowsVerified=[])
    return fighter,binding,dict(format=2,fighterId=fighter_id,sourceFiles=ir['sourceFiles'],sourceDomain=deepcopy(domain),
        capabilities=[cap.name for cap in CAPABILITIES],states=list(rows.values()),coverage=coverage,
        convertedStates=[{'state':n,'moveId':products[n][0]['moves'][0]['moveId']} for n in sorted(closed)],
        unroutedStates=sorted(states.keys()-closed),installedInFighter=sorted(closed),gaps=gaps,
        status='incomplete' if gaps or len(closed)!=len(states) else 'isolated-generated-pending-runtime-validation',
        releaseAccepted=False)
