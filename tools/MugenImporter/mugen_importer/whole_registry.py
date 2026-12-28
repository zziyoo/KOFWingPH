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
from .expressions import evaluate, parse_expression, trigger_expression
from .source_ir import build_ir, select_archive_positive_states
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


def _variables(state, allow_object_payload=False, root_slots=()):
    """Admit a shared slot only if this action writes it before every entry read.

    The bounded runtime does not yet persist variable banks through arbitrary
    neutral state transitions. Never replace a cross-action read with zero.
    A literal VarSet at tick zero (or unconditionally) provides a source proof.
    """
    ready = set()
    range_slots=set()
    used = set()
    for c in state['controllers']:
        row = dict(c['entries'])
        assignments = {key for key in row if VARIABLE.fullmatch(key)}
        if c['type']=='varrangeset':
            from .native_range_set import literal_range_set
            try:possible=set(literal_range_set(row).slots);range_slots.update(possible)
            except ValueError as error:raise SourceGap(c,'variable',str(error)) from error
        elif c['type']=='varrandom':
            from .native_random import literal_var_random
            try:possible={literal_var_random(row)[0]}
            except ValueError as error:raise SourceGap(c,'variable',str(error)) from error
        elif c['type'] in ('varset','varadd') and ('v' in row or 'fv' in row):
            family='var' if 'v' in row else 'fvar'
            try:index=evaluate(parse_expression(row.get('v',row.get('fv'))),{})
            except ValueError as error:raise SourceGap(c,'variable','unproved source write index') from error
            if type(index) is not int or not 0<=index<(60 if family=='var' else 40):
                raise SourceGap(c,'variable','invalid source write index')
            possible={f'{family}({index})'}
        else:possible=set()
        assignments |= possible
        def canonical_slot(spelling):
            m=VARIABLE.fullmatch(spelling)
            return f"{m[1].lower()}({int(m[2])})" if m else spelling
        if {canonical_slot(slot) for slot in assignments|possible}&set(root_slots):
            raise SourceGap(c,'variable','action-local writer aliases the persistent root bank')
        refs=set()
        for key,value in c['entries']:
            if allow_object_payload and c['type']=='hitdef' and key in ('damage','pausetime','guard.pausetime'):
                from .combat_profile import split_values
                def local_symbols(node):
                    if node.kind=='redirect':return # object scope is separately checked by the F6 lowerer
                    if node.kind=='call' and node.value in ('var','fvar') and len(node.args)==1 and node.args[0].kind=='number':
                        name=node.value+'('+node.args[0].value+')'
                        if canonical_slot(name) in root_slots and name!=canonical_slot(name):
                            raise SourceGap(c,'variable','padded action read needs a canonical proved persistent root operand')
                        if name not in root_slots:refs.add(name)
                    for a in node.args:local_symbols(a)
                for part in split_values(value):local_symbols(parse_expression(part))
            else:
                refs|={name.lower()+'('+i+')' for name,i in VARIABLE.findall(value)}
        if any(s!=canonical_slot(s) and canonical_slot(s) in root_slots for s in refs):
            raise SourceGap(c,'variable','padded action read needs a canonical proved persistent root operand')
        if c['type'] == 'varadd':
            refs |= assignments
        missing = refs-ready
        if missing:
            raise SourceGap(c, 'variable', 'requires cross-action variable state: '+', '.join(sorted(missing)))
        used |= refs | assignments
        if any(k!=canonical_slot(k) and canonical_slot(k) in range_slots for k in used):
            raise SourceGap(c,'variable','padded variable alias overlaps an owned VarRangeSet write')
        if c['type'] in ('varset','varrandom','varrangeset'):
            conditions = [re.sub(r'\s+', '',v.lower()) for k,v in c['entries'] if k.startswith('trigger')]
            if conditions in (['time=0'], ['1']):
                ready |= assignments
    return {key:0 for key in sorted(used)}


def _scope(domain):
    if not isinstance(domain,dict) or set(domain)-{'schemaVersion','entryPostures','nativeTerminals','maximumLoopFrames','routeModel','sourceObjects','rootNeutralState','rootIntegerSlots','rootFloatSlots','nativeRoundEntry','nativeOpeningHost','nativeOpeningState','nativeOpeningExit','nativeOpeningSuccessor','nativeOpeningOwnRandom','nativeOpeningBranches','nativeOpeningBranchIdentity','nativeOpeningBranchReturns','nativeStandingTurn','rootPaletteBootstrap','rootOpeningConfigHelper','rootOpeningRetirement','winnerReturnTerminal','constantOnHitDefense','constantNoAirGuard','commonRootHost'}:
        raise ValueError('unknown character domain settings; external runtime constants are not adapters')
    if domain.get('schemaVersion') != 1:
        raise ValueError('unsupported character source domain')
    if domain.get('routeModel') not in (None,'E3'):
        raise ValueError('unknown ordered route model')
    postures=domain.get('entryPostures')
    if not isinstance(postures,list) or not postures or any(p not in ('S','C','A') for p in postures):
        raise ValueError('explicit supported entry postures required')
    terminal_return_host=domain.get('commonRootHost') in ('controlled-posture-common-crouch-return-v1','controlled-motion-common-crouch-return-v1','controlled-motion-common-run-v1','controlled-motion-common-run-descent-v1','controlled-motion-common-run-backdash-v1','controlled-motion-common-ground-guard-v1','controlled-motion-common-ground-guard-contact-v1','controlled-motion-common-ground-combat-v1')
    terminals=domain.get('nativeTerminals')
    if not isinstance(terminals,dict) or any(not re.fullmatch(r'\d+',k) or v not in (('Standing','Landing','Crouching') if terminal_return_host else ('Standing','Landing'))
                                              for k,v in terminals.items()):
        raise ValueError('unmapped native terminal declaration')
    maximum=domain.get('maximumLoopFrames')
    if maximum is not None and (type(maximum) is not int or not 3<=maximum<=3600):
        raise ValueError('invalid bounded loop observation budget')
    if 'rootNeutralState' in domain:
        n=domain['rootNeutralState']
        if type(n) is not int or not 0<=n<=9_999_999 or terminals!=({str(n):'Standing','11':'Crouching'} if terminal_return_host else {str(n):'Standing'}) or postures!=(['S','C'] if domain.get('commonRootHost') in ('controlled-posture-common-crouch-jump-set-v1','controlled-posture-common-walk-crouch-jump-set-v1','controlled-posture-common-crouch-return-v1','controlled-motion-common-crouch-return-v1','controlled-motion-common-run-v1','controlled-motion-common-run-descent-v1','controlled-motion-common-run-backdash-v1','controlled-motion-common-ground-guard-v1','controlled-motion-common-ground-guard-contact-v1','controlled-motion-common-ground-combat-v1') else ['S']) or domain.get('sourceObjects',{}).get('targetStateRuntime'):
            raise ValueError('source root neutral needs its explicit bounded standing terminal and a non-paired domain')
    if 'commonRootHost' in domain:
        from .common_root import validate_domain
        validate_domain(domain)
    if 'winnerReturnTerminal' in domain:
        arm=domain['winnerReturnTerminal']
        if ('rootNeutralState' not in domain or 'rootIntegerSlots' not in domain or
            not isinstance(arm,dict) or len(arm)!=1 or
            not all(re.fullmatch(r'0|[1-9][0-9]{0,6}',str(n)) and target=='Standing' and n not in terminals for n,target in arm.items())):
            raise ValueError('isolated winner return must name one distinct native Standing; it cannot expand battle move terminals')
    if 'rootIntegerSlots' in domain:
        slots=domain['rootIntegerSlots'];model=domain.get('sourceObjects')
        if ('rootNeutralState' not in domain or not isinstance(model,dict) or model.get('schemaVersion')!=2 or
            not isinstance(slots,list) or not 0<len(slots)<=60 or
            any(type(n) is not int or not 0<=n<60 for n in slots) or len(set(slots))!=len(slots)):
            raise ValueError('native root integers need unique bounded slots in an isolated source root-neutral v2 domain')
    if isinstance(domain.get('sourceObjects'),dict) and any(domain['sourceObjects'].get(k) is True for k in ('rootOnly','ownMinusThreeWithRootCreators')):
        if ('rootNeutralState' not in domain or 'rootIntegerSlots' not in domain or
            set(domain)-{'schemaVersion','entryPostures','nativeTerminals','maximumLoopFrames','sourceObjects','rootNeutralState','rootIntegerSlots'}):
            raise ValueError('root-only bank requires its own authored neutral and integer domain without other runtime adapters')
    if 'nativeRoundEntry' in domain and (domain['nativeRoundEntry'] is not True or 'rootIntegerSlots' not in domain
                                            or 'rootOpeningConfigHelper' in domain or 'rootPaletteBootstrap' in domain):
        raise ValueError('source native round entry requires its own root owner and no competing opening host')
    if 'nativeOpeningHost' in domain and (domain['nativeOpeningHost'] is not True or domain.get('nativeRoundEntry') is not True or
            domain.get('rootNeutralState')!=0 or 'winnerReturnTerminal' in domain or 'rootOpeningRetirement' in domain):
        raise ValueError('native opening host requires its independently owned native entry and actual source State 0')
    if 'nativeOpeningState' in domain and (domain.get('nativeOpeningHost') is not True or
            type(domain['nativeOpeningState']) is not int or not 0<domain['nativeOpeningState']<=9_999_999 or
            domain['nativeOpeningState']==5900):
        raise ValueError('separate native opening state requires an explicit bounded distinct authored state and host')
    if 'nativeOpeningExit' in domain and (domain['nativeOpeningExit'] is not True or 'nativeOpeningState' not in domain):
        raise ValueError('authored opening exit requires its separate linked native state and explicit opt-in')
    if 'nativeOpeningSuccessor' in domain and (domain['nativeOpeningSuccessor'] is not True or domain.get('nativeOpeningExit') is not True):
        raise ValueError('native opening successor requires the explicitly authored exit domain')
    if 'nativeOpeningOwnRandom' in domain and (domain['nativeOpeningOwnRandom'] is not True or 'nativeOpeningState' not in domain):
        raise ValueError('native opening own random requires the explicitly owned distinct source state and host')
    if 'nativeOpeningBranches' in domain and (domain['nativeOpeningBranches'] is not True or 'nativeOpeningState' not in domain or
            'nativeOpeningExit' in domain or 'nativeOpeningSuccessor' in domain):
        raise ValueError('ordered native opening branches require a distinct opening host with no competing single-exit domain')
    if 'nativeOpeningBranchIdentity' in domain and (domain['nativeOpeningBranchIdentity'] is not True or domain.get('nativeOpeningBranches') is not True):
        raise ValueError('native opening branch identity needs the explicitly owned ordered branch table')
    if 'nativeOpeningBranchReturns' in domain and (domain['nativeOpeningBranchReturns'] is not True or domain.get('nativeOpeningBranches') is not True):
        raise ValueError('native opening branch returns need the explicitly owned ordered branch table')
    if 'nativeStandingTurn' in domain and (domain['nativeStandingTurn'] is not True or domain.get('nativeOpeningHost') is not True):
        raise ValueError('native standing Turn requires an explicitly authored State 0 and authoritative opening host')
    if 'rootFloatSlots' in domain:
        slots=domain['rootFloatSlots']
        if ('rootIntegerSlots' not in domain or not isinstance(slots,list) or not 1<=len(slots)<=60 or
            any(type(n) is not int or not 0<=n<60 for n in slots) or len(set(slots))!=len(slots)):
            raise ValueError('typed root float storage needs a proved root owner and unique bounded slots')
    if 'rootPaletteBootstrap' in domain and ('rootIntegerSlots' not in domain or type(domain['rootPaletteBootstrap']) is not int or not 0<=domain['rootPaletteBootstrap']<=2_147_483_647):
        raise ValueError('opening source palette bootstrap needs a literal helper ID and owned integers')
    if 'rootOpeningConfigHelper' in domain and ('rootPaletteBootstrap' not in domain or
        type(domain['rootOpeningConfigHelper']) is not int or not 0<domain['rootOpeningConfigHelper']<=2_147_483_647 or
        domain['rootOpeningConfigHelper']==domain['rootPaletteBootstrap']):
        raise ValueError('ordered opening configuration needs a distinct positive authored helper ID')
    if 'rootOpeningRetirement' in domain and (domain['rootOpeningRetirement'] is not True or
        'rootOpeningConfigHelper' not in domain):
        raise ValueError('conditional opening retirement needs the declared ordered configuration helper')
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


def _first_entry_animation(state, ir, domain, routes):
    """Equivalent local reset before any authored observation, not arbitrary inheritance.

    The native -1 phase enters the new state, StateDef initializes when not
    in hitpause, then current state controllers run. A first, unredirected
    ChangeAnim at Time=0 uses the same local animation/sprite owner and
    default element as StateDef anim=N. The bounded legacy neutral-entry
    adapters cannot yet model other inherited playback heads.
    """
    def fail(row,reason):
        raise SourceGap(row,'anim','unproved inherited animation entry: '+reason)
    if domain.get('routeModel') or 'sourceObjects' in domain or 'rootNeutralState' in domain:
        fail(state,'ordered, source-neutral or object-owned entry requires a separate clock proof')
    if not routes:fail(state,'requires a literal root CMD entry')
    route_sites={(r['file'],r['line']) for r in routes}
    for route in routes:
        fields=[k for k,v in route['entries'] if not k.startswith('trigger')]
        if len(fields)!=len(set(fields)) or set(fields)-{'type','value'}:
            fail(route,'entry affects animation/clock or has unsupported route fields')
    # A generated neutral move is not evidence for a different entry phase.
    # Refuse literal alternative owners and unproved dynamic targets rather
    # than silently treating every path as the CMD entry.
    for owner in ir['states']:
        for c in owner['controllers']:
            if c['type'] not in ('changestate','selfstate','targetstate','helper','runstate'):
                continue
            if owner['number']==-1 and (c['file'],c['line']) in route_sites:
                continue
            raw=dict(c['entries']).get('stateno' if c['type']=='helper' else 'value','')
            if not re.fullmatch(r'-?[0-9]{1,10}',raw) or int(raw)==state['number']:
                fail(c,'another possible state-entry owner has no compatible reset proof')
    header=dict(state['entries'])
    axes={'type','movetype','physics'}
    numbers={'ctrl','sprpriority','facep2','poweradd','juggle','velset'}
    if (len(header)!=len(state['entries']) or set(header)-axes-numbers-{'anim'} or
       any(not re.fullmatch(r'[A-Za-z]',header[k]) for k in axes & header.keys()) or
       any(not re.fullmatch(r'[+-]?\d+(?:\.\d+)?(?:\s*,\s*[+-]?\d+(?:\.\d+)?){0,2}',header[k])
           for k in numbers & header.keys()) or header.get('facep2','0')!='0'):
        fail(state,'source header is not a literal supported entry context')
    if not state['controllers']:fail(state,'no authored first ChangeAnim')
    first=state['controllers'][0]
    fields=dict(first['entries'])
    if (first['type']!='changeanim' or len(fields)!=len(first['entries']) or
        set(fields)-{'type','trigger1','value','persistent','ignorehitpause'} or
        first['condition']!=parse_expression('time=0').document() or
        fields.get('persistent','1') not in ('0','1') or fields.get('ignorehitpause','0')!='0' or
        not re.fullmatch(r'[0-9]{1,7}',fields.get('value',''))):
        fail(first,'first controller must be a local literal ChangeAnim at exactly Time=0')
    action=int(fields['value'])
    projected={**state,'entries':[(k,v) for k,v in state['entries'] if k!='anim']+[('anim',str(action))],
               'controllers':state['controllers'][1:]}
    effective={**ir,'states':[projected if row is state else row for row in ir['states']]}
    receipt={'rule':'first-local-time-zero-changeanim','action':action,'file':first['file'],'line':first['line'],
             'header':'explicit-minus-one' if header.get('anim')=='-1' else 'omitted',
             'scope':'proved-neutral-cmd-entry-reset'}
    return effective,projected,receipt


def compile_registered_character(sources, air, policy, domain, fighter_id, visual_id):
    if not re.fullmatch(r'[A-Za-z][A-Za-z0-9_-]{0,45}',fighter_id) or not re.fullmatch(r'[a-z0-9_-]+',visual_id):
        raise ValueError('invalid isolated character identity')
    postures,terminals=_scope(domain)
    from .constant_on_hit_defense import FLAG as defense_flag, FIELD as defense_field, check_configuration, inspect as inspect_defense
    from .constant_noairguard import FLAG as noair_flag, check_configuration as check_noair, inspect as inspect_noair
    check_configuration(domain,policy)
    check_noair(domain,policy)
    from .air import select_equivalent_air_blocks
    # Native round birth has a separate stronger full-table proof: it must
    # see every authored AIR header (including equivalent duplicates).
    # Do not let a resource-only normalization bypass that lifecycle gate.
    from . import common_states, common_root
    raw_air=air
    air_selection=None
    if not domain.get('nativeRoundEntry'):
        air,air_selection=select_equivalent_air_blocks(air)
    raw_ir=build_ir(sources,air)
    common_host='commonRootHost' in domain
    common_air=domain.get('commonRootHost') in common_root.AIR_HOSTS
    library=common_states.compile_library(sources,raw_air,raw_ir,standing_only=common_host and not common_air,
                                          public_jump=domain.get('commonRootHost') in common_root.PUBLIC_JUMP_HOSTS,
                                          public_crouch=domain.get('commonRootHost') in common_root.PUBLIC_CROUCH_HOSTS,
                                          public_walk=domain.get('commonRootHost') in common_root.WALK_HOSTS,
                                          public_run=domain.get('commonRootHost') in common_root.RUN_HOSTS,
                                          descending=domain.get('commonRootHost') in common_root.DESCENT_HOSTS,
                                          public_backdash=domain.get('commonRootHost') in common_root.BACKDASH_HOSTS,
                                          public_guard=domain.get('commonRootHost') in common_root.GROUND_GUARD_HOSTS)
    if common_host and not library:
        raise ValueError('commonRootHost requires an explicit verified external state library')
    if library:
        raw_ir=common_root.compiler_scope(raw_ir,library)
    if library and not common_host and not isinstance(domain.get('sourceObjects'),dict):
        raise ValueError('external common states require the unified source object domain')
    defense_site,defense_receipt,defense_gap=inspect_defense(raw_ir, domain.get(noair_flag) is True) if domain.get(defense_flag) else (None,None,None)
    noair_site,noair_receipt,noair_gap=inspect_noair(raw_ir, domain.get(defense_flag) is True) if domain.get(noair_flag) else (None,None,None)
    ir,source_selection=select_archive_positive_states(raw_ir)
    from .winner_outro import markers
    from .winner_selector import sections as selector_sections
    from .winner_root import sections as root_sections
    if (markers(ir) or selector_sections(ir) or root_sections(ir)) and not isinstance(domain.get("sourceObjects"),dict):
        raise ValueError("NewKOF WinnerOutro source declaration needs the v2 object domain")
    qualify_contacts=any(c['type']=='nothitby' or c['type']=='hitby' and
                         dict(c['entries']).get('value')==dict(c['entries']).get('value2')==''
                         for st in ir['states'] for c in st['controllers'])
    original_ir=ir
    object_link=None
    if 'sourceObjects' in domain:
        from .source_objects import prepare
        cfg=domain['sourceObjects']
        from .global_objects import valid_domain
        if not valid_domain(cfg):
            raise ValueError('unsupported bounded source object domain')
        if not ir['states']:raise ValueError('source object domain needs authored states')
        object_link=prepare(ir,sources,air,{**domain,**cfg},policy,fighter_id)
        ir=object_link.ir
        # The root reader saw the original selected CMD; the other adapters
        # can see a redundant, native-true switch as omitted, but not any
        # non-neutral default that would affect their own routes.
        if any(n.get('clockFlags') for n in object_link.nodes.values()):
            member=ir.get('sourceInfo',{}).get('commandMember')
            for section in ir['otherSections']:
                if section['file']==member and section['title']=='defaults':
                    section['entries']=[(k,v) for k,v in section['entries'] if not
                        (k in ('command.buffer.hitpause','command.buffer.pauseend') and v=='1')]

    states=defaultdict(list);routes=defaultdict(list);commands=defaultdict(list);actions=defaultdict(list)
    gaps=list(ir['parseIssues'])
    unknown_globals=list(object_link.gaps) if object_link else []
    if defense_gap:unknown_globals.append(defense_gap)
    if noair_gap:unknown_globals.append(noair_gap)
    gaps.extend(unknown_globals)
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
                    from .automatic_root import automatic
                    if not automatic(c,int(val),domain.get('rootNeutralState')):
                        routes[int(val)].append(c)
                elif any(site is not None and (c['file'],c['line'])==(site['file'],site['line'])
                         for site in (defense_site,noair_site)):
                    # Both local certificates require complete linkage of the entire simple corpus.
                    continue
                elif c['type']!='null':
                    reason=SourceGap(c,'global','unconverted global controller or dynamic route: '+c['type']).gap
                    gaps.append(reason)
                    unknown_globals.append(reason)
    from .automatic_root import collect as collect_automatic,bind as bind_automatic
    auto,auto_report=collect_automatic(original_ir,states,domain.get('rootNeutralState'),object_link)
    ordered=domain.get('routeModel')=='E3'
    if auto and not ordered:
        auto_report['blocked'].append({**auto_report['parsed'][0],'field':'entry',
            'reason':'automatic root dispatch needs E3 to prove all competing CMD routes'})
    gaps.extend(auto_report['blocked']);unknown_globals.extend(auto_report['blocked'])
    if ordered:
        from .ordered_routes import plan, source_widths, realize, RouteGap, SCALE
        from .combat import frac
        from fractions import Fraction
        try:
            route_rows,constants,neutral_routes,by_target,by_source,cmds,unclosed,route_errors=plan(
                ir,sources,states,commands,routes,policy,terminals,fighter_id)
            gaps.extend(route_errors)
            if any(r['maximum'] is not None for r in route_rows):
                policy=deepcopy(policy)
                policy['fighter'].update(source_widths(constants))
        except (RouteGap,ValueError,KeyError) as e:
            gap=getattr(e,'gap',dict(file='profile',line=0,field='ordered-route',reason=str(e)))
            gaps.append(gap);unknown_globals.append(gap)
            route_rows=[];constants={};neutral_routes={};by_target={};by_source={};cmds={};unclosed=set(states)

        def entry_for(n,seen=()):
            if n in seen:raise ValueError('cycle has no literal command entry')
            entries=by_target.get(n,[])
            if not entries:raise ValueError('no reachable ordered command or state route')
            names={r['command'] for r in entries if r['command'] is not None}
            poses={r['posture'] for r in entries}
            if len(poses)!=1 or len(names)>1:
                raise ValueError('multiple ordered commands/postures for one state need a variant adapter')
            pose=poses.pop()
            if pose not in postures:raise ValueError('ordered entry posture outside declared domain')
            if names:return names.pop(),pose
            parents={r['source'] for r in entries}
            if len(parents)!=1:raise ValueError('automatic-only state needs a unique predecessor')
            name,_=entry_for(parents.pop(),(*seen,n))
            return name,pose
    # Gather potential neutral entry claims even when the target BODY cannot
    # lower. Otherwise a later supported route could steal that command.
    run_route=None;backdash_route=None
    if domain.get('commonRootHost') in common_root.RUN_HOSTS:
        try:_,_,run_route=common_root.run_entry(ir,library)
        except ValueError:pass
    if domain.get('commonRootHost') in common_root.BACKDASH_HOSTS:
        try:_,_,backdash_route=common_root.run_entry(ir,library,backdash=True)
        except ValueError:pass
    incoming=defaultdict(set)
    for target,target_routes in ({} if ordered else routes).items():
        for route in target_routes:
            if route is run_route or route is backdash_route:continue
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
        if n==100 and run_route is not None or n==105 and backdash_route is not None:continue
        gaps.append(SourceGap(routes[n][0],'entry','entry route references missing source state '+str(n)).gap)
    for reason in ir['airDiagnostics']:
        gaps.append(dict(file='AIR',line=None,field='AIR',reason=reason))

    fighter=deepcopy(policy['fighter'])
    fighter.update(schemaVersion=2,fighterId=fighter_id,displayName=fighter_id,useCommandPriority=True,commands=[],moves=[])
    binding=deepcopy(policy.get('binding',{'schemaVersion':2,'scale':1,'fallback':None,'clips':{},'states':{}}))
    binding.update(visualId=visual_id,moves={},moveSounds={},effects={})
    rows={};products={};claims=defaultdict(set)
    neutral_state=domain.get('rootNeutralState');source_neutral=None;neutral_air=set();neutral_excluded=[];neutral_standing=None;neutral_birth=None;neutral_clock=None
    common_landing=None
    if neutral_state is not None:
        from .root_neutral import lower as lower_neutral, air_data
        source=[common_root.origin(library)] if common_host else states.get(neutral_state,[])
        try:
            if len(source)!=1:
                raise SourceGap(source[0] if source else {'file':'source-domain','line':None},'statedef',
                                'source neutral requires one unambiguous authored state')
            if routes.get(neutral_state):
                raise SourceGap(routes[neutral_state][0],'entry',
                                'source neutral explicit -1 entry routes need an ordered proof, including automatic routes')
            if common_host:
                neutral_result=common_root.standing(library,ir,policy,fighter_id,host=domain['commonRootHost'])
            else:
                neutral_result=lower_neutral(source[0],actions,policy,ir.get('sourceInfo',{}),ir['otherSections'],object_link,
                                      native_standing_turn=domain.get('nativeStandingTurn') is True)
            source_neutral,neutral_air,neutral_excluded,neutral_standing,neutral_birth,neutral_clock=neutral_result
            if object_link and object_link.round_entry:
                neutral_air.update(op['animation'] for op in object_link.round_entry.get('animationSteps',()))
                intro=object_link.round_entry.get('openingNeutral')
                if intro:
                    if neutral_clock is None:
                        raise SourceGap(source[0],'anim','native opening-to-standing transfer requires both exact finite AIR clocks')
                    neutral_air.update(a['animation'] for a in intro['animations'])
            air_data(source[0],actions,neutral_air,finite_clock=neutral_clock is not None, allowed_held=(11,41,42,43,44,45,46,130,131) if domain.get('commonRootHost') in common_root.GROUND_GUARD_HOSTS else (11,41,42,43,44,45,46) if domain.get('commonRootHost') in common_root.DESCENT_HOSTS else (11,41,42,43) if domain.get('commonRootHost') in common_root.PUBLIC_CROUCH_HOSTS else (41,42,43) if common_air else ())  # local proof before lowering dependent moves
            if common_host and 'commonLanding' in source_neutral:
                common_landing,=states.pop(source_neutral['commonLanding']['state'])
            if common_host and 'authoredJump' in source_neutral:
                states.pop(40)
        except (SourceGap,ValueError) as e:
            source_neutral=None
            gaps.append({**(e.gap if isinstance(e,SourceGap) else SourceGap(source[0],'anim',str(e)).gap),'state':neutral_state})
    for n,instances in sorted(states.items()):
        state=instances[0];header=dict(state['entries'])
        row=rows[n]=dict(state=n, file=state['file'],line=state['line'],capability=None,dependencies=[],generated=False,closed=False)
        if n==neutral_state:
            row['capability']='source-root-neutral'
            row['localSemantics']=source_neutral is not None
            continue
        try:
            if len(instances)!=1:
                raise SourceGap(state,'statedef','ambiguous duplicate source state '+str(n))
            lowering_ir=ir
            if 'anim' not in header or header['anim']=='-1':
                lowering_ir,projected,entry_animation=_first_entry_animation(state,ir,domain,routes[n])
                header=dict(projected['entries'])
                row['entryAnimation']=entry_animation
            anim=int(header['anim'])
            if anim<0:raise SourceGap(state,'anim','negative AIR header requires explicit native animation semantics')
            if len(actions[anim])!=1:
                raise SourceGap(state,'anim','missing or duplicated AIR action '+str(anim))
            compatible=[cap for cap in CAPABILITIES if cap.accepts(header,actions[anim][0])]
            if len(compatible)!=1:
                raise SourceGap(state,'capability','no unique adapter for type/movetype/physics: '+
                                '/'.join(header.get(k,'(implicit)') for k in ('type','movetype','physics')))
            capability,=compatible
            row['capability']=capability.name
            for c in state['controllers']:
                if c['type']=='helper' and object_link and (c['file'],c['line']) in object_link.action_sites:continue
                if c['type'] not in ('changestate','selfstate','targetstate','targetbind','helper'):continue
                if c['type']=='targetbind':
                    from .source_target_bind import prove_root_site
                    try:prove_root_site(object_link,c,n)
                    except (ValueError,KeyError) as error:raise SourceGap(c,'targetBind',str(error)) from error
                    row['dependencies'].append(dict(kind='targetbind',adapter='paired-helper-target-bind',binding=c['receiverBinding'],file=c['file'],line=c['line']))
                    continue
                if c['type']=='targetstate':
                    # A receiver's own state with an equal ID is not proof that
                    # an externally dispatched body is linked. Keep the gate
                    # until the transfer's qualified corpus and exit are bound.
                    edge=c['receiverStateTransfer']
                    if object_link is not None and object_link.transfer_runtime:
                        from .source_transfer_graph import prove_root_site
                        try:prove_root_site(object_link,c,n)
                        except ValueError as error:raise SourceGap(c,'targetStateTransfer',str(error)) from error
                        row['dependencies'].append(dict(target=edge['state'],adapter='paired-helper-target-state',file=c['file'],line=c['line']))
                        continue
                    row['dependencies'].append(dict(kind='targetstate',transfer=dict(edge),target=edge.get('state'),adapter=None,
                                                    file=c['file'],line=c['line']))
                    detail=edge.get('reason','receiver transfer and return graph not linked')
                    raise SourceGap(c,'targetStateTransfer',f"TargetState({edge.get('state','?')}) library={edge['library']}: {detail}")
                if len(c['stateDependencies'])!=1:
                    raise SourceGap(c,'dependency','unresolved dynamic target of '+c['type'])
                target=c['stateDependencies'][0]
                native=terminals.get(str(target)) if c['type']=='changestate' else None
                neutral_return=source_neutral is not None and (native=='Standing' and target==neutral_state or
                    domain.get('commonRootHost') in common_root.RETURN_HOSTS and native=='Crouching' and target==11 and header.get('type')=='C')
                shadowing=native is not None and target in states and not neutral_return
                dependency=dict(target=target,adapter='source-root-neutral' if neutral_return else None if shadowing else native,line=c['line'],file=c['file'])
                row['dependencies'].append(dependency)
                common=common_states.bind(library,dependency,c['type'])
                if common is not None:
                    if common and common_host and neutral_return:
                        dependency['adapter']='source-root-neutral'
                        continue
                    if native is not None:
                        raise SourceGap(c,'dependency','native adapter would shadow the selected common state '+str(target))
                    if not common:
                        raise SourceGap(c,'dependency','selected ZSS state has no converted program '+str(target))
                    # The target is known, but its entry and exit owners still
                    # need actual root links. It is not a native terminal.
                    continue
                if shadowing:
                    dependency['blockedNativeAdapter']=native
                    raise SourceGap(c,'dependency','native adapter would shadow source state '+str(target))
                if native is None and target not in states:
                    # Object bodies are removed from the root-state namespace.
                    # A rejected Helper creator is an upstream error, not a
                    # missing source definition. Keep the same closure veto.
                    if c['type']=='helper' and object_link and target in object_link.parsed_bodies:
                        raise SourceGap(c, 'dependency', f'authored object state {target} exists but its creation site did not lower; see objectGraph.unresolved')
                    raise SourceGap(c,'dependency','missing source state '+str(target))
            native_order=None
            if ordered:
                if capability.name not in ('attack','loop-motion') or header.get('type') not in ('S','C'):
                    raise SourceGap(state,'adapter','ordered E3 contract currently covers grounded attacks and neutral loops')
                if capability.name=='loop-motion' and (any(r['kind']!='neutral' for r in by_target.get(n,[])) or by_source.get(n)):
                    raise SourceGap(state,'adapter','ground loop has no action-transition adapter')
                name,posture=entry_for(n)
                if n in unclosed:
                    err=SourceGap(state,'entry','invalid or ambiguous ordered route')
                    if not object_link:raise err
                    # The whole-object importer may still inspect a real, independently
                    # lowered route. The original uncertainty remains a hard link veto.
                    gaps.append({**err.gap,'state':n})
                native_order=dict(id=cmds[name]['id'],buffer=cmds[name]['buffer'],priority=10000-cmds[name]['rank'],
                    routes=[r['row'] for r in by_target[n]],constants=constants,
                    autoControllers=[i for i,c in enumerate(state['controllers']) if any(
                        r['kind']=='automatic' and r['row']==c for r in by_source.get(n,[]))])
                for route in by_source.get(n,[]):
                    if route['target'] not in states:
                        if library and route['target'] in library['selected']:
                            raise SourceGap(route['row'],'dependency','ordered route to unlinked common state '+str(route['target']))
                        raise SourceGap(route['row'],'dependency','missing source state '+str(route['target']))
                    if not any(d['target']==route['target'] and not d['adapter'] for d in row['dependencies']):
                        row['dependencies'].append(dict(target=route['target'],adapter=None,
                            line=route['row']['line'],file=route['row']['file']))
            else:
                name,posture=_routes_for(state,routes[n],commands,postures)
            _body_inputs(state,commands)
            profile={'entryCommand':name,'entryContext':{'command':name,'ctrl':1,'statetype':posture},
                     'stableContext':{},'initialVariables':_variables(state,object_link is not None,object_link.root_ranges if object_link else ()),'terminalStates':terminals}
            if domain.get('commonRootHost') in common_root.RETURN_HOSTS:profile['sourceCrouchReturn']=True
            if domain.get('commonRootHost') in common_root.GUARD_CONTACT_HOSTS:profile['sourceGuardContact']=True
            if domain.get('commonRootHost')==common_root.GROUND_COMBAT_HOST:profile['sourceGroundHitContact']=True
            if qualify_contacts and object_link:profile['emitSourceHitAttr']=True
            if object_link:
                profile['pairedTargetStateEnabled']=object_link.transfer_runtime
                profile['pairedTargetBindEnabled']=object_link.target_bind_runtime
                from .action_objects import lower as lower_action_object
                from .source_explods import lower as lower_effect
                profile.update(effectLowerer=lambda c:lower_effect(c,actions,object_link),objectOperandResolver=object_link.resolve_operand,rootObjectSlots=set(object_link.root_ranges),
                               objectCreationLowerer=lambda c,v:lower_action_object(object_link,n,c,v))
            if 'maximumLoopFrames' in domain:profile['maximumFrames']=domain['maximumLoopFrames']
            f,b,report=capability.lower(lowering_ir,air,policy,profile,n,fighter_id,visual_id,
                **({'ordered':native_order} if ordered else {}))
            if report['gaps'] or len(f['moves'])!=1:
                for gap in report['gaps']:
                    gaps.append({**gap,'state':n})
                if not report['gaps']:
                    raise SourceGap(state,'adapter','adapter produced no single action')
                continue
            row['localSemantics']=True  # independent adapter ran; namespace/resource checks follow
            m,=f['moves'];mid=m['moveId']
            if ordered:
                direct=[r for r in by_target[n] if r['kind']=='neutral']
                if len(direct)>1:raise SourceGap(state,'entry','multiple neutral rules for one state not supported')
                if direct and direct[0]['maximum'] is not None:
                    m['maximumStartBodyDistance']=frac(Fraction(direct[0]['maximum'],SCALE))
                if not direct:m['isFollowUp']=True
            clips={k:b['clips'][k] for k in b['moves'][mid].values()}
            for ref,clip in clips.items():
                if ref in binding['clips'] and binding['clips'][ref]!=clip:
                    raise SourceGap(state,'clip','conflict with base animation binding: '+ref)
            for sound in b['moveSounds'].get(mid,[]):
                if policy.get('soundResources',{}).get(sound.get('original'))!=sound.get('sound'):
                    raise SourceGap(state,'sound','missing authorized sound binding: '+str(sound.get('original')))
            products[n]=(f,b,clips);row['generated']=True
            row['entryCommand']=name
            if not ordered:
                for cmd in f['commands']:
                    claims[('input',posture,_shape(cmd))].add(n)
            claims[('moveId',mid)].add(n)
            if not ordered:
                for cmd in f['commands']:claims[('commandId',cmd['commandId'])].add(n)
            for ref,clip in clips.items():
                claims[('clip',ref)].add(n)
        except SourceGap as error:gaps.append({**error.gap,'state':n})
        except (ValueError,KeyError,ZeroDivisionError) as error:
            gaps.append({**SourceGap(state,'adapter',str(error)).gap,'state':n})

    # Resolve claims before insertion: an ambiguous pair invalidates BOTH owners.
    blocked=set(products) if unknown_globals else set()
    # Action banks are inherited by later moves. A padded key in another
    # move must not become a second dictionary slot for the same numeric index.
    range_claims=defaultdict(set);padded_claims=defaultdict(set)
    for owner,(product,_,__) in products.items():
        for move in product.get('moves',[]):
            program=move.get('sourceProgram',{})
            for key in program.get('initialVariables',{}):
                normalized=re.sub(r'\(0([0-9])\)',r'(\1)',key)
                if key!=normalized:padded_claims[normalized].add(owner)
            for controller in program.get('controllers',[]):
                if controller['kind']!='varrangeset':continue
                values=controller['values'];lo=int(values['first']['value']);hi=int(values['last']['value'])
                if lo<0:continue
                family='var' if 'value' in values else 'fvar'
                for index in range(lo,hi+1):range_claims[f'{family}({index})'].add(owner)
    for key in sorted(range_claims.keys() & padded_claims.keys()):
        owners=range_claims[key]|padded_claims[key];blocked.update(owners)
        for owner in sorted(owners):
            gaps.append({**SourceGap(states[owner][0],'variable','cross-action padded variable alias overlaps range slot '+key).gap,'state':owner})
    if ordered and object_link:blocked.update(unclosed)
    if unknown_globals:
        # References to absent states still veto routes, but are not authored
        # state definitions. Their route diagnostics already carry the source site.
        for n in sorted(blocked & states.keys()):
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
    if ordered:
        for r in route_rows:
            src,target=r['source'],r['target']
            if src is None or src not in products:continue
            try:
                if target not in products:raise ValueError('source route target did not generate: '+str(target))
                a=products[src][0]['moves'][0];b=products[target][0]['moves'][0]
                if a['allowedFrom']!=b['allowedFrom']:raise ValueError('route changes posture without an adapter')
                value=realize(r,a,b,cmds[r['command']]['buffer'] if r['command'] else 1)
                if r['kind']=='automatic':
                    if 'contactTransition' in a:raise ValueError('competing automatic ChangeState routes')
                    a['contactTransition']=value
                else:a['cancels'].extend(value)
            except (ValueError,KeyError,ZeroDivisionError) as error:
                blocked.add(src)
                gaps.append({**SourceGap(r['row'],'dependency',str(error)).gap,'state':src})
        # No fallback steal: all branches of one competing neutral command must be generated and viable.
        for seq in neutral_routes.values():
            ids={r['target'] for r in seq}
            if ids-products.keys() or ids&blocked:blocked|=ids
    pending=set(products)-blocked
    closed=set()
    while pending:
        ready={n for n in pending if all(d['adapter'] or d['target'] in closed for d in rows[n]['dependencies'])}
        if not ready:break
        closed|=ready;pending-=ready
    for n in sorted(pending):
        gaps.append({**SourceGap(states[n][0],'dependency','cycle or unclosed state dependency').gap,'state':n})
    if ordered:
        footprints=defaultdict(set)
        for r in route_rows:
            if r['kind']=='neutral' and r['command'] in cmds:
                for shape in cmds[r['command']]['shapes']:footprints[shape[1],r['posture']].add(r['target'])
        while True:
            before=set(closed)
            for seq in footprints.values():
                if seq-closed:closed-=seq
            closed={n for n in closed if all(d['adapter'] or d['target'] in closed for d in rows[n]['dependencies'])}
            reachable={r['target'] for r in route_rows if r['kind']=='neutral'} & closed
            while True:
                more={r['target'] for r in route_rows if r['source'] in reachable and r['target'] in closed}
                if more<=reachable:break
                reachable|=more
            closed&=reachable
            if closed==before:break
            for n in sorted(before-closed):
                gaps.append({**SourceGap(states[n][0],'dependency',
                    'competing or upstream ordered route is not closed; native input fallback would change').gap,'state':n})
    neutral_animations={}
    if library and not common_host:
        # The remaining effective declarations are inventoried, not lowered.
        # Preserve the whole-character veto even if every ZIP-local route closes.
        gaps.append(dict(file=library['file'],line=None,field='commonStateLink',
                         reason='unconverted common programs or unlinked native root lifecycle'))
    if source_neutral is not None and not gaps and closed and all(n in closed or n==neutral_state for n in states):
        try:
            if auto:
                try:bind_automatic(auto,original_ir,closed,route_rows,products)
                except ValueError as error:
                    site=auto_report['parsed'][0]
                    auto_report['blocked'].append({**site,'field':'dependency','reason':str(error)})
                    raise SourceGap(site,'dependency',str(error)) from error
            for n in closed:
                move=products[n][0]['moves'][0]
                p=move.get('sourceProgram',{})
                if p.get('initialStateType') not in (('S','C') if domain.get('commonRootHost') in common_root.POSTURE_HOSTS else ('S',)) or p.get('initialPhysics','N') not in ('N','S') or not any(
                   d['adapter']=='source-root-neutral' for d in rows[n]['dependencies']):
                    raise SourceGap(states[n][0],'dependency','source neutral requires a grounded source program and its actual authored return')
                if any(int(v)!=0 for v in p.get('initialVelocity',{}).values()) or any(
                    c['kind'] in ('veladd','velmul') or c['kind']=='velset' and
                    any(int(v['value'])!=0 for v in c['values'].values()) for c in p['controllers']):
                    raise SourceGap(states[n][0],'velocity','source neutral return does not admit residual authored velocity')
            if neutral_clock and neutral_clock['rootModeSlots'] and any(
                m.get('superPause',{}).get('movetime',0)>0 for n in closed for m in products[n][0]['moves']):
                raise SourceGap(states[neutral_state][0],'pause','source neutral modes require nonmovable SuperPause')
            if domain.get('commonRootHost') in common_root.GUARD_CONTACT_HOSTS:
                from .common_guard_contact import compile_owner
                source_neutral['commonGuardContacts']=compile_owner(sources,raw_air,sorted(closed),normal=domain.get('commonRootHost')==common_root.GROUND_COMBAT_HOST)
            if domain.get('commonRootHost')==common_root.GROUND_COMBAT_HOST:
                from .common_ground_hit_contact import compile_owner as normal_owner
                source_neutral['commonGroundHitContacts']=normal_owner(sources,raw_air,sorted(closed))
            neutral_animations=air_data(source[0],actions,neutral_air|{int(dict(states[n][0]['entries'])['anim']) for n in closed},
                                        finite_clock=neutral_clock is not None, allowed_held=(11,41,42,43,44,45,46,130,131) if domain.get('commonRootHost') in common_root.GROUND_GUARD_HOSTS else (11,41,42,43,44,45,46) if domain.get('commonRootHost') in common_root.DESCENT_HOSTS else (11,41,42,43) if domain.get('commonRootHost') in common_root.PUBLIC_CROUCH_HOSTS else (41,42,43) if common_air else ())
        except (SourceGap,ValueError) as e:
            gaps.append({**(e.gap if isinstance(e,SourceGap) else SourceGap(source[0],'anim',str(e)).gap),'state':neutral_state})
    if neutral_state is not None and not neutral_animations:
        if not gaps:gaps.append({**SourceGap(source[0],'dependency','source neutral return domain is not fully linked').gap,'state':neutral_state})
        closed=set()
    if neutral_animations:
        fighter['sourceNeutral']={**source_neutral,'animations':list(neutral_animations.values())}
        if object_link and object_link.palette_bootstrap is not None:
            object_link.palette_bootstrap['visualId']=visual_id
            fighter['sourceNeutral']['openingPaletteProvider']=deepcopy(object_link.palette_bootstrap)
        if auto:
            fighter['sourceNeutral']['automaticEntries']=auto
            if object_link.prefix_copies:
                fighter['sourceNeutral']['minusOnePrefix']=[{k:r[k] for k in ('slot','source','order')} for r in object_link.prefix_copies]
        if domain.get('commonRootHost') in common_root.GROUND_GUARD_HOSTS:
            fighter['forwardGuardDistance']=dict(numerator=source_neutral['commonGuardDistance']['front'],denominator=1)
        for n in closed:
            returning=products[n][0]['moves'][0]
            returning['sourceProgram']['rootNeutralReturn']=next(e['returnState'] for e in source_neutral['commonEntries'] if e['state']==n) if domain.get('commonRootHost') in common_root.RETURN_HOSTS else neutral_state
            if domain.get('commonRootHost') in common_root.GROUND_GUARD_HOSTS:
                returning['guardThreatFrames']=sum(returning[k] for k in ('startupFrames','activeFrames','recoveryFrames'))
            if common_host:
                returning.pop('actionBufferFrames',None)
                returning['excludeFromActionBuffer']=True
        for a,t in neutral_animations.items():
            binding['clips'][f'sourceNeutral_{a}']=dict(action=a,clock='move',loop=t['loopStart'] is not None)
        if not common_host:rows[neutral_state]['closed']=True
    registered={}
    sequence=sorted(closed,key=lambda n:min(r['rank'] for r in by_target[n])) if ordered else sorted(closed)
    for n in sequence:
        f,b,clips=products[n];mid=f['moves'][0]['moveId']
        if ordered:
            for cmd in f['commands']:
                prior=registered.setdefault(cmd['commandId'],cmd)
                if prior!=cmd:raise ValueError('inconsistent shared CMD alias definition')
        else:fighter['commands'].extend(f['commands'])
        fighter['moves'].extend(f['moves'])
        binding['clips'].update(clips);binding['moves'][mid]=b['moves'][mid]
        if mid in b['moveSounds']:binding['moveSounds'][mid]=b['moveSounds'][mid]
        rows[n]['closed']=True
    if ordered:
        fighter['commands'].extend(registered.values())
    coverage=dict(parsed=sorted(states),generated=sorted(products),dependencyClosed=sorted(closed),coreVerified=[],windowsVerified=[])
    report=dict(format=2,fighterId=fighter_id,sourceFiles=ir['sourceFiles'],sourceDomain=deepcopy(domain),
        capabilities=[cap.name for cap in CAPABILITIES],states=list(rows.values()),coverage=coverage,
        convertedStates=[{'state':n,'moveId':products[n][0]['moves'][0]['moveId']} for n in sorted(closed)],
        unroutedStates=sorted(states.keys()-closed),installedInFighter=sorted(closed),gaps=gaps,
        status='incomplete' if gaps or len(closed)+bool(neutral_animations and not common_host)!=len(states) else 'isolated-generated-pending-runtime-validation',
        releaseAccepted=False)
    if source_selection:report['sourceStateSelection']=source_selection
    if air_selection:report['sourceAirSelection']=air_selection
    if ordered:
        report['characterConstants']={key:{**value,'value':frac(value['value'])} for key,value in constants.items()}
        report['routes']=[dict(kind=r['kind'],source=r['source'],target=r['target'],command=r['command'],
           line=r['row']['line'],file=r['row']['file'],closed=r['target'] in closed and
           (r['source'] is None or r['source'] in closed)) for r in route_rows]
    from .object_evidence import collect
    if object_link:object_link.finish(fighter,binding,report)
    common_states.record(library,report)
    if library:
        linked=common_host and bool(neutral_animations) and not report['gaps']
        common_root.dispatch(library,report,original_ir,linked,common_landing)
    if neutral_state is not None:
        if report['gaps']:
            fighter.pop('sourceNeutral',None)
            neutral_animations.clear()
        identity_pair=report.get('rootIdentityPairing')=='required-at-roster-load'
        opening_pair=domain.get('nativeOpeningHost') is True
        report['rootNeutralCoverage']={'parsed':[neutral_state] if neutral_state in states or common_host else [],
            'localSemantics':[neutral_state] if source_neutral is not None else [],
            'locallyGenerated':[neutral_state] if source_neutral is not None else [],
            'dependencyClosed':[neutral_state] if neutral_animations and not identity_pair and not opening_pair else [],
            'finalLinked':[neutral_state] if neutral_animations and not identity_pair and not opening_pair else [],
            'coreVerified':[],'windowsVerified':[],'unreachableControllers':[x for x in neutral_excluded if x['kind']!='afterimage-time-one-default-zero-draw']}
        # A reached controller proved observationally inert is not unreachable.
        # Publish this certificate only for the fully linked source corpus.
        no_visible=[x for x in neutral_excluded if x['kind']=='afterimage-time-one-default-zero-draw']
        if no_visible and not report['gaps']:
            report['rootNeutralCoverage']['provedPresentationNoOp']=no_visible
        if identity_pair or opening_pair:report['rootNeutralCoverage']['intraArchiveDependencyClosed']=[neutral_state] if neutral_animations else []
        if neutral_standing is not None:
            report['rootNeutralCoverage']['standingPhysics']=neutral_standing
        if neutral_birth is not None:
            report['rootNeutralCoverage']['standingBirth']=neutral_birth
        if neutral_clock is not None:
            report['rootNeutralCoverage']['animationClock']=neutral_clock
    if auto_report['parsed']:
        report['automaticRootCoverage']={**auto_report,'dependencyClosed':len(auto) if neutral_animations else 0,
            'finalLinked':len(auto) if neutral_animations else 0,'coreVerified':0,'windowsVerified':0}
    from .phase_coverage import record
    record(report)
    from .source_transfer_graph import inventory as transfer_inventory
    transfers=transfer_inventory(original_ir)
    if transfers:report['targetStateTransfers']=transfers
    from .native_winner_fragments import diagnose
    native_winners=diagnose(original_ir,object_link,policy)
    if native_winners:report['nativeWinnerFragments']=native_winners
    from .native_range_set import inspect_local_ranges
    local_ranges=inspect_local_ranges(original_ir)
    if local_ranges:report['localRangeControllers']=local_ranges
    if domain.get('nativeRoundEntry'):
        local=object_link.round_entry if object_link else None
        linked=bool(report.get('sourceObjectPlan',{}).get('nativeRoundEntry')) and not report['gaps'] and 'sourceNeutral' in fighter
        identity_pair=report.get('rootIdentityPairing')=='required-at-roster-load'
        opening_host=domain.get('nativeOpeningHost') is True
        report['nativePositiveEntryCoverage']={'sourceHeadCount':sum(s['number']==5900 for s in original_ir['states']),
            'wholeLocalProgram':bool(local),'controllerWrites':len(local['writes']) if local else 0,
            'dependencyClosed':linked and not identity_pair and not opening_host,'finalLinked':linked and not identity_pair and not opening_host,'coreVerified':False,'windowsVerified':False}
        if identity_pair or opening_host:report['nativePositiveEntryCoverage']['intraArchiveDependencyClosed']=linked
        if opening_host:report['nativePositiveEntryCoverage']['requiresOpeningHost']=True
        if 'nativeOpeningState' in domain:
            n=domain['nativeOpeningState'];generated=bool(local and local.get('openingNeutral'))
            ids=[n]
            if generated and local.get('openingSuccessor'):
                ids.append(local['openingSuccessor']['state'])
            if generated and local.get('openingBranches'):
                ids.extend(p['state'] for p in local['openingBranches']['states'])
            report['nativeOpeningStateCoverage']={'parsed':[x for x in ids if any(s['number']==x for s in original_ir['states'])],
                'localSemantics':ids if generated else [],'locallyGenerated':ids if generated else [],
                'intraArchiveDependencyClosed':linked and generated,'requiresOpeningHost':True,
                'dependencyClosed':False,'finalLinked':False,'coreVerified':False,'windowsVerified':False}
            if generated and local['openingNeutral'].get('openingOwnRandom'):
                report['nativeOpeningStateCoverage']['ownRandomAtEntry']=True
                report['nativeOpeningStateCoverage']['ownRandomRanges']={key:list(ends) for key,ends in sorted(object_link.native_opening_random_ranges.items())}
            if generated and local.get('openingSuccessor'):
                report['nativeOpeningStateCoverage']['authoredExitTarget']=local['openingSuccessor']['state']
            if generated and local.get('openingBranches'):
                report['nativeOpeningStateCoverage']['authoredBranchTick']=local['openingBranches']['tick']
                report['nativeOpeningStateCoverage']['orderedBranchTargets']=[b['target'] for b in local['openingBranches']['rows']]
                if local['openingBranches'].get('identity'):
                    report['nativeOpeningStateCoverage']['immutableBranchIdentity']=True
                if local['openingBranches'].get('returns'):
                    report['nativeOpeningStateCoverage']['authoredBranchReturns']=local['openingBranches']['returns']
            if generated and 'openingExitTick' in local:
                report['nativeOpeningStateCoverage']['authoredExitTick']=local['openingExitTick']
            if generated and local.get('openingExitOnAnimEnd') is True:
                report['nativeOpeningStateCoverage']['authoredExitPredicate']='AnimTime=0'
    from .native_round_host import round_host_audit
    round_host=round_host_audit(original_ir,air)
    if round_host:report['nativeRoundHostEvidence']=round_host
    evidence=collect(original_ir,sources)
    if evidence['reads']:
        report['objectDependencies']=evidence
    if defense_receipt is not None:
        report[defense_flag]=defense_receipt
        if report['gaps'] or report['status']!='isolated-generated-pending-runtime-validation' or not closed:
            from .combat import apply_archive_gaps
            apply_archive_gaps(fighter,binding,report,[SourceGap(defense_site,defense_flag,
                'constant defense certificate needs a fully closed, nonempty simple root corpus').gap])
        else:
            fighter[defense_field]=defense_receipt['ratio'].copy()
            defense_receipt['finalLinked']=True
    if noair_receipt is not None:
        report[noair_flag]=noair_receipt
        if report['gaps'] or report['status']!='isolated-generated-pending-runtime-validation' or not closed:
            from .combat import apply_archive_gaps
            apply_archive_gaps(fighter,binding,report,[SourceGap(noair_site,noair_flag,
                'constant NoAirGuard certificate needs a fully closed, nonempty simple root corpus').gap])
        else:
            fighter['movement']['noAirGuard']=True
            noair_receipt['finalLinked']=True
    return fighter,binding,report
