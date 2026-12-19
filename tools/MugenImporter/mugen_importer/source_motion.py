"""Compile one source ground-movement state: looping animation, source velocity, input-driven exit.

R19-E1. The controller semantics are shared with the combat path — the same lowering helpers
and the same native runtime program — this module only adds the motion phase and the
looping-action contract. Nothing here is character- or state-number specific.
"""
from copy import deepcopy
from fractions import Fraction
import re

from .combat import fields, frac, number, rectangle
from .combat_profile import ast_document, lower_expression, runtime_document
from .expressions import Expr, evaluate, ExpressionError
from .source_ir import selected_state
from .state200 import Section, collision_boxes

# The native runtime stores motion values as exact fixed-point raw numbers.
FIXED_POINT_SCALE = 1 << 16
MOTION_KINDS = ('velset', 'veladd', 'velmul', 'posadd', 'posset')


def fixed_point_raw(value, label):
    """Exact fixed-point raw value; a source velocity off the grid is rejected, never rounded."""
    raw = Fraction(value) * FIXED_POINT_SCALE
    if raw.denominator != 1:
        raise ValueError('source ' + label + ' does not fit the exact fixed-point grid')
    if abs(raw.numerator) > 2 ** 31:
        raise ValueError('source ' + label + ' exceeds the supported motion range')
    return raw.numerator


def motion_values(kind, row, number_value, *, airborne=False):
    """Shared data/validation across the combat and ground-loop adapters."""
    if kind == 'posset':
        if 'x' in row:
            raise ValueError('PosSet x requires an authoritative source camera origin')
        if 'y' not in row:
            raise ValueError('PosSet needs a vertical coordinate')
        y = number_value(row['y'])
        if y > 0 or (not airborne and y):
            raise ValueError('PosSet y outside the supported floor-relative movement domain')
    if kind == 'posadd' and 'y' in row and not airborne and number_value(row['y']):
        raise ValueError('ground motion cannot change vertical position')
    values = {axis: {'kind': 'number', 'value': str(fixed_point_raw(number_value(row[axis]),
                'motion value')), 'args': []} for axis in ('x', 'y') if axis in row}
    if not values:
        raise ValueError('a motion instruction needs at least one component')
    return values


def assert_special_values(row):
    # Only a per-player, per-tick flag with an existing authoritative native hook.
    flags = [row[k] for k in ('flag', 'flag2', 'flag3') if k in row]
    if [flag.lower() for flag in flags] != ['noautoturn']:
        raise ValueError('unsupported AssertSpecial flag: ' + ', '.join(flags))
    return {'noautoturn': {'kind': 'number', 'value': '1', 'args': []}}


def landing_trigger(condition):
    """Exact nonascending floor predicate. Other ChangeState guards are E3 work."""
    def conjunction(n):
        if n.value=='&&' and n.kind in ('group','binary'):
            return [x for child in n.args for x in conjunction(child)]
        return [n]
    leaves=conjunction(condition)
    from .expressions import Expr
    return len(leaves)==2 and set(leaves)=={
        Expr('binary','>=',(Expr('symbol',axis),Expr('number','0'))) for axis in ('pos y','vel y')}


def prove_ordered_loop_exit(condition, budget):
    """Find the first possible source exit, under exact relative held-direction cases.

    Never reinterpret a loop's visual period as action duration. Here the
    observable terminal contract is supported clocks plus held directions;
    other clocks/runtime effects need their own source proof.
    """
    bindings={'holdfwd':'F','holdback':'B','holdup':'U','holddown':'D'}
    for node in condition.walk():
        if (node.kind not in ('number','symbol','unary','binary','group','command') or
            node.kind=='symbol' and node.value!='time' or
            node.kind=='command' and node.value not in bindings):
            raise ValueError('loop budget cannot prove the source terminal outside time and held-direction conditions')
    def substitute(node,direction):
        if node.kind=='command':
            return Expr('number',str(int(bindings[node.value] in direction)))
        return Expr(node.kind,node.value,tuple(substitute(x,direction) for x in node.args))
    branches=[substitute(condition,direction) for direction in ('','F','B','U','D','FU','FD','BU','BD')]
    for tick in range(budget):
        if any(evaluate(branch,{'time':tick}) for branch in branches):
            return tick
    raise ValueError('loop budget expires before any possible source terminal')


def compile_motion_profile(ir, air, policy, profile, entry_state, fighter_id, visual_id, *, ordered=None):
    """Lower one looping movement state into a native move plus a bounded runtime program."""
    report = {'format': 1, 'fighterId': fighter_id, 'status': 'unsupported', 'releaseAccepted': False,
        'actionType': 'movement', 'wholeCharacterStatus': 'partial', 'profile': deepcopy(profile),
        'gaps': [], 'mappedBodyControllers': 0, 'entryRoutesMatched': 0, 'excludedEntryRoutes': 0,
        'adaptations': [],
        'scope': 'Explicit isolated source movement action; no global, AI or whole-character equivalence.'}
    fighter = deepcopy(policy['fighter'])
    fighter.update(schemaVersion=2, fighterId=fighter_id, displayName=fighter_id,
        useCommandPriority=True, commands=[], moves=[])
    binding = deepcopy(policy.get('binding', {'schemaVersion': 2, 'scale': 1, 'fallback': None, 'clips': {}, 'states': {}}))
    binding.update(visualId=visual_id, moves={}, moveSounds={}, effects={})
    file = 'profile'
    line = 0
    try:
        state = selected_state(ir, entry_state)
        file = state['file']
        line = state['line']
        header = fields(Section(state['title'], line, state['entries']))
        allowed = {'type', 'movetype', 'physics', 'anim', 'ctrl', 'velset', 'sprpriority', 'facep2', 'poweradd'}
        if set(header) - allowed:
            raise ValueError('unmapped StateDef properties: ' + ','.join(sorted(set(header) - allowed)))
        if header.get('type') not in ('S', 'C') or header.get('movetype', 'I') != 'I':
            raise ValueError('a grounded non-attacking movement state is required')
        physics = header.get('physics', 'N').upper()
        if physics not in ('S', 'C', 'N'):
            raise ValueError('unsupported source physics: ' + physics)
        if header.get('ctrl', '0') != '0':
            raise ValueError('the movement state must start without control')
        constants = {k.lower(): v for k, v in profile['stableContext'].items()}
        variables = deepcopy(profile.get('initialVariables', {}))
        externals = profile.get('externalConstants', {})
        if set(constants) & set(variables):
            raise ValueError('mutable variable cannot be declared constant')

        def lower(text):
            return lower_expression(parse_source(text), constants, variables, externals)

        def parse_source(text):
            from .expressions import parse_expression
            return parse_expression(text)

        def motion_number(text):
            if ordered is None:return number(text)
            from .ordered_routes import fold
            return evaluate(fold(parse_source(text),ordered['constants']),{})

        # AIR: a looping action is required — a finite animation is never converted into a loop.
        action_id = int(Fraction(header['anim']))
        actions = [a for a in ir['actions'] if a['action'] == action_id]
        if len(actions) != 1:
            raise ValueError('selected AIR must be unique')
        action = actions[0]
        loop_start = action.get('loop_start')
        if loop_start is None:
            raise ValueError('the movement action needs an explicit AIR LoopStart')
        times = [f['time'] for f in action['frames']]
        if any(t <= 0 for t in times):
            raise ValueError('the movement action needs positive finite frame durations')
        cycle = times[loop_start:]
        cycle_frames = len(cycle)
        starts = []
        at = 0
        # F21's controller-clock contract is opt-in for genuine mid-action
        # creators. Keep frozen legacy source-motion programs/clock unchanged.
        creation_clock = 'objectCreationLowerer' in profile and any(
            c['type'] == 'helper' for c in state['controllers'])
        for duration in (times if creation_clock else cycle):
            starts.append(at)
            at += duration
        animation_length=at
        budget = at
        declared = profile.get('maximumFrames')
        if ordered is not None and declared is None:
            raise ValueError('ordered loop budget must be explicitly declared (maximumLoopFrames)')
        if declared is not None:
            if not isinstance(declared, int) or declared < 3 or declared > 3600:
                raise ValueError('maximumFrames must bound the loop budget')
            budget = declared
        if budget < 3:
            raise ValueError('the movement action needs a positive frame budget')
        report['sourceAnimation'] = action_id
        report['animationLoopStart'] = loop_start
        report['frameBudget'] = budget

        # Body controllers: only motion instructions and the terminal transition are supported.
        controllers = []
        terminal = None
        for c in state['controllers']:
            file,line=c['file'],c['line']
            row = fields(Section(c['title'], c['line'], c['entries']))
            kind = c['type']
            common = {'type', 'persistent', 'ignorehitpause', *[k for k in row if k.startswith('trigger')]}
            if c['condition'] is None:
                raise ValueError('body controller has an unparsed condition')
            condition = runtime_document(lower_expression(ast_document(c['condition']), constants, variables, externals),
                variables, predicate=True)
            persistent = int(Fraction(row.get('persistent', '1')))
            if persistent not in (0, 1) and not (kind=="helper" and 2<=persistent<=128):
                raise ValueError('unsupported source persistence')
            if kind=='helper' and 'objectCreationLowerer' in profile:
                allowed={'helpertype','id','stateno','keyctrl','pos','postype','facing','pausemovetime','supermovetime'}
                if set(row)-common-allowed:raise ValueError('unmapped action Helper fields')
                values=profile['objectCreationLowerer'](c,variables)
                controllers.append(dict(kind=kind,condition=condition,persistent=persistent,ignoreHitPause=row.get('ignorehitpause','0')=='1',values=values))
                continue
            if kind in MOTION_KINDS or kind == 'assertspecial':
                allowed_fields = {'x', 'y'} if kind in MOTION_KINDS else {'flag','flag2','flag3'}
                extra = set(row) - common - allowed_fields
                if extra:
                    raise ValueError('unmapped motion controller fields: ' + ','.join(sorted(extra)))
                values = motion_values(kind,row,motion_number) if kind in MOTION_KINDS else assert_special_values(row)
                controllers.append({'kind': kind, 'condition': condition, 'persistent': persistent,
                    'ignoreHitPause': row.get('ignorehitpause', '0') == '1', 'values': values})
                continue
            if kind == 'changestate':
                extra = set(row) - common - {'value', 'ctrl'}
                if extra:
                    raise ValueError('unmapped terminal controller fields: ' + ','.join(sorted(extra)))
                if row.get('ctrl') != '1' or profile['terminalStates'].get(row['value']) != 'Standing':
                    raise ValueError('the movement exit must be an explicit controlled standing terminal')
                if terminal is not None:
                    raise ValueError('only one terminal transition is supported')
                terminal = integer_source(row['value'])
                if ordered is not None:
                    report['firstPossibleSourceExit']=prove_ordered_loop_exit(ast_document(condition),budget)
                controllers.append({'kind': 'terminal', 'condition': condition, 'persistent': persistent,
                    'ignoreHitPause': False, 'values': {}})
                continue
            raise ValueError('unmapped movement body controller: ' + kind)
        if terminal is None:
            raise ValueError('the movement action needs an explicit terminal transition')
        report['mappedBodyControllers'] = len(controllers)

        # Entry route: the declared command must select this state.
        entry = {**constants, **profile['entryContext']}
        if entry.get('ctrl') != 1 or entry.get('statetype') not in ('S', 'C'):
            raise ValueError('the profile must declare a controlled grounded entry')
        routes = [] if ordered is None else ordered['routes']
        excluded = []
        for global_ in ir['states'] if ordered is None else ():
            if global_['number'] != -1:
                continue
            for c in global_['controllers']:
                if c['type'] != 'changestate' or dict(c['entries']).get('value') != str(entry_state):
                    continue
                if c['condition'] is None:
                    raise ValueError('the selected entry route has an unparsed condition')
                expression = lower_expression(ast_document(c['condition']), entry, variables, externals)
                if evaluate(expression, {}):
                    routes.append(c)
                else:
                    excluded.append({'file': c['file'], 'line': c['line'], 'reason': 'proved false in the declared entry environment'})
        if not routes:
            raise ValueError('no complete original command entry in this profile')
        report['entryRoutesMatched'] = len(routes)
        report['excludedEntryRoutes'] = len(excluded)

        commands = [c for c in ir['commands'] if dict(c['entries']).get('name', '').strip('"') == profile['entryCommand']]
        if not commands:
            raise ValueError('selected command definition missing')
        move_id = f'{fighter_id}State{entry_state}'
        command_id=ordered['id'] if ordered else move_id
        for index, c in enumerate(commands):
            row = fields(Section(c['title'], c['line'], c['entries']))
            if set(row) - {'name', 'command', 'time', 'buffer.time'}:
                raise ValueError('unmapped command attributes')
            from .combat import command as source_command
            item = source_command(row['command'], policy['buttons'])
            item.update(commandId=command_id if index == 0 else command_id + 'Alias' + str(index),
                maxSequenceFrames=int(Fraction(row.get('time', '15'))), priority=0)
            if ordered:
                item.update(bufferLifetimeFrames=ordered['buffer']-1,priority=ordered['priority'])
            if index:
                item['aliasOf'] = command_id
            fighter['commands'].append(item)

        boxes = collision_boxes(action, 2, normalize_edges=True)
        # The hurtbox timeline must cover the whole budget; a looping action repeats its last span.
        spans = []
        for duration, frame_boxes in zip(times, boxes):
            spans.append({'frames': duration, 'boxes': [rectangle(b) for b in frame_boxes]})
        covered = sum(span['frames'] for span in spans)
        if covered < budget:
            spans[-1] = {'frames': spans[-1]['frames'] + budget - covered, 'boxes': spans[-1]['boxes']}
        move = {'moveId': move_id, 'commandId': command_id, 'displayName': f'Movement State {entry_state}',
            'allowedFrom': {'S': 'Standing', 'C': 'Crouching'}[entry['statetype']],
            'startupFrames': 1, 'activeFrames': 1, 'recoveryFrames': budget - 2,
            'attacks': [], 'throws': [], 'projectiles': [], 'cancels': [],
            'hurtboxTimeline': spans}
        if 'facep2' in header:
            move['faceOpponentOnStart'] = bool(int(Fraction(header['facep2'])))
        program = {'format': 1, 'state': entry_state, 'animation': action_id, 'frameStarts': starts,
            'initialMoveType': 'I', 'initialStateType': header['type'], 'initialVariables': variables,
            'attackOwners': [], 'controllers': controllers}
        if creation_clock:
            program['animationLoop'] = {'firstTick': sum(times[:loop_start]), 'length': animation_length}
        if physics != 'N':
            program['initialPhysics'] = physics
        if physics=='S' and 'sourceStandFriction' in policy:
            spec=policy['sourceStandFriction']
            if set(spec)!={'retention','stopBelow'}:
                raise ValueError('standing friction requires its source retention and stop threshold')
            retention,threshold=(number(spec[key]) for key in ('retention','stopBelow'))
            if not 0<=retention<=1 or threshold<0:
                raise ValueError('standing friction outside the supported range')
            program['standingFriction']={key:fixed_point_raw(value,'standing friction')
                for key,value in (('retention',retention),('stopBelow',threshold))}
        if 'velset' in header:
            parts = header['velset'].split(',')
            if len(parts) != 2:
                raise ValueError('velset requires two components')
            program['initialVelocity'] = {
                'x': fixed_point_raw(motion_number(parts[0]), 'initial velocity'),
                'y': fixed_point_raw(motion_number(parts[1]), 'initial velocity')}
        move['sourceProgram'] = program
        fighter['moves'] = [move]
        clip = 'source_' + str(entry_state)
        binding['clips'][clip] = {'action': action_id, 'clock': 'move', 'loop': True,
            'layer': int(Fraction(header.get('sprpriority', '0')))}
        binding['moves'][move_id] = {phase: clip for phase in ('Startup', 'Active', 'Recovery')}
        report.update(status='complete-in-profile-pending-runtime-validation', sourceAnimation=action_id,
            animationFrames=budget, controlReturnsAt=budget,
            dependencyCoverage={'required': [entry_state, terminal], 'sourceBodies': [entry_state],
                'declaredTerminalAdapters': [terminal], 'resolved': 2, 'total': 2},
            controllerExecution='bounded-runtime-native-motion')
    except (ValueError, KeyError, ExpressionError, ZeroDivisionError) as error:
        fighter['moves'] = []
        fighter['commands'] = []
        report['gaps'].append({'file': file, 'line': line, 'field': 'motion-profile', 'reason': str(error)})
    return fighter, binding, report


def integer_source(text):
    value = Fraction(text)
    if value.denominator != 1:
        raise ValueError('expected an integral source value: ' + text)
    return value.numerator
