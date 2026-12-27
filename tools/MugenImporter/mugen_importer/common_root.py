"""Opt-in, live standing root in the actor's own ST/CMD/BASE library.

This is a restricted NewKOF battle host. Only explicitly selected jump
contracts are admitted; no arbitrary intro, KO, helper, target library,
global controller or roster entry is authorized.
"""
from collections import Counter
import re

from .common_states import FILE, PIN, bind, require
from .expressions import Expr, parse_expression, trigger_expression
from .root_neutral import standing_birth
from .source_coordinates import base_mugen1


HOST = 'controlled-standing-v1'
SET_HOST = 'controlled-standing-set-v1'
AIR_HOST = 'controlled-standing-air-v1'
JUMP_HOST = 'controlled-standing-authored-jump-v1'
JUMP_SET_HOST = 'controlled-standing-authored-jump-set-v1'
PUBLIC_JUMP_HOST = 'controlled-standing-common-jump-set-v1'
PUBLIC_CROUCH_HOST = 'controlled-standing-common-crouch-jump-set-v1'
POSTURE_HOST = 'controlled-posture-common-crouch-jump-set-v1'
WALK_HOST = 'controlled-posture-common-walk-crouch-jump-set-v1'
RETURN_HOST = 'controlled-posture-common-crouch-return-v1'
MOTION_HOST = 'controlled-motion-common-crouch-return-v1'
RUN_HOST = 'controlled-motion-common-run-v1'
DESCENT_HOST = 'controlled-motion-common-run-descent-v1'
BACKDASH_HOST = 'controlled-motion-common-run-backdash-v1'
GROUND_GUARD_HOST = 'controlled-motion-common-ground-guard-v1'
GUARD_CONTACT_HOST = 'controlled-motion-common-ground-guard-contact-v1'
GROUND_COMBAT_HOST = "controlled-motion-common-ground-combat-v1"
GUARD_CONTACT_HOSTS = (GUARD_CONTACT_HOST, GROUND_COMBAT_HOST)
GROUND_GUARD_HOSTS = (GROUND_GUARD_HOST, *GUARD_CONTACT_HOSTS)
BACKDASH_HOSTS = (BACKDASH_HOST, *GROUND_GUARD_HOSTS)
DESCENT_HOSTS = (DESCENT_HOST, *BACKDASH_HOSTS)
RUN_HOSTS = (RUN_HOST, *DESCENT_HOSTS)
MOTION_HOSTS = (MOTION_HOST, *RUN_HOSTS)
RETURN_HOSTS = (RETURN_HOST, *MOTION_HOSTS)
WALK_HOSTS = (WALK_HOST, *RETURN_HOSTS)
POSTURE_HOSTS = (POSTURE_HOST, *WALK_HOSTS)
PUBLIC_CROUCH_HOSTS = (PUBLIC_CROUCH_HOST, *POSTURE_HOSTS)
PUBLIC_JUMP_HOSTS = (PUBLIC_JUMP_HOST, *PUBLIC_CROUCH_HOSTS)
SET_HOSTS = (SET_HOST, JUMP_SET_HOST, *PUBLIC_JUMP_HOSTS)
AUTHORED_JUMP_HOSTS = (JUMP_HOST, JUMP_SET_HOST)
JUMP_HOSTS = (*AUTHORED_JUMP_HOSTS, *PUBLIC_JUMP_HOSTS)
AIR_HOSTS = (AIR_HOST, *JUMP_HOSTS)


def validate_domain(domain):
    require(type(domain.get('schemaVersion')) is int and domain['commonRootHost'] in (HOST, SET_HOST, *AIR_HOSTS) and
            domain.get('rootNeutralState') == 0 and
            not set(domain) - {'schemaVersion', 'entryPostures', 'nativeTerminals', 'rootNeutralState',
                               'commonRootHost'}, 'requires the isolated controlled standing domain')


def compiler_scope(ir, library):
    """Recover the proved native order even when stcommon was missing in the ZIP."""
    order = [row['member'] for row in library['order'] if not row['repeated']]
    return {**ir, 'sourceInfo': {**ir['sourceInfo'], 'stateCompilerMembers': order,
                                'stateCompilerOrder': order}}


def origin(library):
    return dict(file=FILE, line=library['declarations']['0'])


def controlled_input(route, name, posture='S'):
    # A positive example at S/ctrl=1 does not exclude a second, crouching
    # or uncontrolled branch. Match the full source conjunction instead.
    def terms(node):
        if node.kind in ('binary', 'group') and node.value == '&&':
            for child in node.args:
                yield from terms(child)
        else:
            yield node
    guard = Counter(terms(trigger_expression(route['entries'])))
    command = Expr('binary', '=', (Expr('symbol', 'command'), Expr('string', name)))
    return any(guard == Counter((parse_expression('statetype='+posture), parse_expression(ctrl), command))
               for ctrl in ('ctrl', 'ctrl=1'))


def landing(row, ir):
    # Only enter from the NewKOF free-jump contact. The host already clamped Y
    # and the actual header clears both velocities. No aerial action inherits it.
    from .state200 import collision_boxes
    from .whole_registry import SourceGap

    def check(ok, at, message):
        if not ok:
            raise SourceGap(at, 'commonLanding', message)

    head = dict(row['entries'])
    check(len(head) == len(row['entries']) and
          not set(head) - {'type', 'movetype', 'physics', 'ctrl', 'velset', 'anim'} and
          head.get('type') == 'S' and head.get('movetype', 'I') == 'I' and head.get('physics') == 'S' and
          head.get('ctrl') == '0' and re.fullmatch(r'0\s*,\s*0', head.get('velset', '')) and
          re.fullmatch(r'[1-9][0-9]{0,6}', head.get('anim', '')), row, 'unproved authored landing header')
    animation = int(head['anim'])
    actions = [a for a in ir['actions'] if a['action'] == animation]
    check(animation != 5 and len(actions) == 1 and actions[0]['loop_start'] is None and
          not any(collision_boxes(actions[0], 1, normalize_edges=True)),
          row, 'landing requires a unique finite nonattacking AIR')
    check(len(row['controllers']) == 1, row, 'landing needs one controlled end-of-AIR transfer')
    ctl, = row['controllers']
    fields = dict(ctl['entries'])
    check(ctl['type'] == 'changestate' and len(fields) == len(ctl['entries']) and
          set(fields) == {'type', 'trigger1', 'value', 'ctrl'} and fields['value'] == '0' and
          fields['ctrl'] == '1' and trigger_expression(ctl['entries']) == parse_expression('animtime=0'),
          ctl, 'landing target must be the owned external 0 with ctrl=1 at AnimTime=0')
    return dict(state=row['number'], animation=animation, entryCtrl=False, velocity=[0, 0],
                onAnimEnd=dict(target=int(fields['value']), ctrl=True))


def authored_jump(row, ir, policy):
    """Prove a finite, stationary prep with an ordered literal launch."""
    from .state200 import collision_boxes
    from .whole_registry import SourceGap
    def check(ok, at, message):
        if not ok:
            raise SourceGap(at, 'authoredJump', message)
    head = dict(row['entries'])
    check(len(head) == len(row['entries']) and head == dict(type='S', movetype='I', physics='S', ctrl='0', anim='40'),
          row, 'unproved authored jump header')
    actions = [a for a in ir['actions'] if a['action'] == 40]
    check(len(actions) == 1 and actions[0]['loop_start'] is None and
          not any(collision_boxes(actions[0], 1, normalize_edges=True)),
          row, 'jump needs unique finite nonattacking AIR 40')
    durations = [f['time'] for f in actions[0]['frames']]
    ticks = sum(durations)
    movement = policy['fighter']['movement']
    check(durations and min(durations) > 0 and 1 <= ticks <= 30 and
          movement.get('preJumpFrames') == dict(numerator=ticks, denominator=1) and
          not movement.get('advancedMovement'), row, 'jump AIR must match the finite host preparation window')
    check(len(row['controllers']) == 2, row, 'jump requires exactly VelSet then ChangeState')
    vel, exit = row['controllers']
    vf, ef = dict(vel['entries']), dict(exit['entries'])
    check(vel['type'] == 'velset' and len(vf) == len(vel['entries']) and
          set(vf) == {'type','trigger1','x','y'} and vf['x'] == '0' and
          re.fullmatch(r'-[1-9][0-9]?', vf['y']) and 1 <= -int(vf['y']) <= 64 and
          trigger_expression(vel['entries']) == parse_expression('animtime=0'),
          vel, 'jump launch must be a literal vertical velocity at exact AIR end')
    check(exit['type'] == 'changestate' and len(ef) == len(exit['entries']) and
          set(ef) == {'type','trigger1','value','ctrl'} and ef['value'] == '50' and ef['ctrl'] == '1' and
          trigger_expression(exit['entries']) == parse_expression('animtime=0'),
          exit, 'jump transfer must target selected external 50 with ctrl=1')
    return dict(state=40,animation=40,ticks=ticks,velocity=[0,int(vf['y'])],target=50)


def run_entry(ir, library, *, backdash=False):
    # Separate direction-only route, not a fabricated attack CommandDefinition.
    rows=[x for x in ir['states'] if x['number']<0]
    require(len(rows)==1 and rows[0]['number']==-1,'run needs one owned global route table')
    direction='B' if backdash else 'F'; target=105 if backdash else 100
    candidates=[(c,dict(c['entries'])) for c in ir['commands'] if dict(c['entries']).get('command') in (f'{direction},{direction}',f'{direction}, {direction}')]
    require(len(candidates)==1 and target in library['selected'],'missing unique selected directional route')
    cmd,fields=candidates[0];name=fields.get('name','').strip('"')
    require(name and len(fields)==len(cmd['entries']) and set(fields)=={'name','command','time'} and
            re.fullmatch(r'[1-9][0-9]{0,2}',fields['time']) and 2<=int(fields['time'])<=120,
            'unproved F,F source command')
    matches=[r for r in rows[0]['controllers'] if r['type']=='changestate' and r['stateDependencies']==[target]
             and controlled_input(r,name,'S')]
    require(len(matches)==1 and sum(r['stateDependencies']==[target] for r in rows[0]['controllers'])==1,
            'requires one controlled literal run transfer')
    route=matches[0];rf=dict(route['entries'])
    require(sum(dict(c['entries']).get('name','').strip('"')==name for c in ir['commands'])==1 and
            len(rf)==len(route['entries']) and set(rf)=={'type','triggerall','trigger1','value'},
            'duplicate run name or unsupported run transfer fields')
    require(cmd['file']==route['file']==ir['sourceInfo']['commandMember'],'foreign FF route')
    return dict(name=name,directions=['Back','Neutral','Back'] if backdash else ['Forward','Neutral','Forward'],time=int(fields['time']),
                file=cmd['file'],commandLine=cmd['line'],routeLine=route['line']),cmd,route


def standing(library, ir, policy, fighter_id, *, host=HOST):
    info = ir['sourceInfo']
    base_mugen1(info)
    require(0 in library['selected'], 'a local definition shadows BASE State 0')
    body, = (p['program'] for p in library['products'] if p['program']['state'] == 0)
    birth = standing_birth(origin(library), policy)
    require(birth['action'] in (0, 5), 'standing birth must own an exact common AIR')
    require(not any(k.startswith('sourceNeutral_') for k in policy['binding']['clips']),
            'reserved standing clip already claimed')
    require(set(policy['fighter']) <= {'movement', 'groundBodyWidths', 'airBodyWidths', 'groundHurtboxes'},
            'unproved action or host policy')
    # A duplicated ST may contain positive definitions, but never replay a
    # negative schedule, silent creator, or another command table.
    globals_ = [s for s in ir['states'] if s['number'] < 0]
    cmd = info['commandMember']
    require(len(globals_) == 1 and globals_[0]['number'] == -1 and globals_[0]['file'] == cmd and
            not globals_[0]['entries'] and sum(row['member'] == cmd for row in library['order']) == 1,
            'requires owned CMD routes without competing globals')
    routes = globals_[0]['controllers']
    commands = ir['commands']
    run=None;backdash=None
    if host in RUN_HOSTS:
        run,run_cmd,run_route=run_entry(ir,library)
        commands=[c for c in commands if c is not run_cmd]
        routes=[r for r in routes if r is not run_route]
        if host in BACKDASH_HOSTS:
            backdash,bb_cmd,bb_route=run_entry(ir,library,backdash=True)
            commands=[c for c in commands if c is not bb_cmd]
            routes=[r for r in routes if r is not bb_route]
    count = len(commands)
    require((count == 1 if host not in SET_HOSTS else 2 <= count <= (8 if host in POSTURE_HOSTS else 4)) and len(routes) == count and
            all(c['file'] == cmd for c in commands), 'requires one owned route per unambiguous input')
    entries, names, buttons, targets = [], set(), set(), set()
    for raw in commands:
        command = dict(raw['entries'])
        name = command.get('name', '').strip('"')
        raw_input=command.get('command','')
        shape=re.fullmatch(r'D,\s*(DF,F|DB,B),\s*([xyzabc])',raw_input) if host in MOTION_HOSTS else None
        if shape:
            directions=['Down','DownForward','Forward'] if shape[1]=='DF,F' else ['Down','DownBack','Back']
            key=shape[2]
            valid_time=re.fullmatch(r'[1-9][0-9]{0,2}',command.get('time','')) and 2<=int(command['time'])<=120
        else:
            directions=[]
            key=raw_input
            valid_time=command.get('time')=='1' and key in ('x','y','z','a','b','c')
        button=policy['buttons'].get(key)
        require(name and name not in names and len(command)==len(raw['entries']) and valid_time and
                button in ('LightPunch','HeavyPunch','LightKick','HeavyKick') and
                (host not in MOTION_HOSTS or set(command)=={'name','command','time'}),
                'requires distinct exact mapped attack buttons and bounded controlled motions')
        names.add(name)
        matches = [(route,pose) for route in routes for pose in (('S','C') if host in POSTURE_HOSTS else ('S',))
                   if route['type'] == 'changestate' and len(route['stateDependencies']) == 1 and controlled_input(route,name,pose)]
        require(len(matches) == 1, 'requires exactly one owned literal entry per command')
        route,pose=matches[0]
        require(not directions or pose=='S','motion only admitted from controlled standing')
        key=(pose,button) if host in POSTURE_HOSTS else button
        require(key not in buttons,'competing command button in one posture')
        buttons.add(key)
        entry, = route['stateDependencies']
        require(0 < entry <= 9_999_999 and entry not in (40, 50, 52, 5900) and (host not in PUBLIC_CROUCH_HOSTS or entry not in (10,11,12)) and (host not in WALK_HOSTS or entry!=20) and entry not in targets,
                'requires distinct controlled root action entries')
        targets.add(entry)
        entries.append(dict(state=entry, button=button, posture=pose) if host in POSTURE_HOSTS else dict(state=entry, button=button))
        if host in MOTION_HOSTS:entries[-1].update(directions=directions,time=int(command['time']))
    if host in MOTION_HOSTS:require(any(e['directions'] for e in entries),'requires owned motion')
    if host in RUN_HOSTS:require(run['time']<=max(e['time'] for e in entries),'FF time exceeds owned direction history')
    if host in BACKDASH_HOSTS:require(backdash['time']<=max(e['time'] for e in entries),'BB time exceeds owned direction history')
    if host in POSTURE_HOSTS:require({e['posture'] for e in entries}=={'S','C'},'requires both controlled ground postures')
    local = Counter(s['number'] for s in ir['states'] if s['number'] >= 0)
    require(local in ((Counter(targets | {40,52}),) if host in AUTHORED_JUMP_HOSTS else (Counter(targets | {52}),) if host in PUBLIC_JUMP_HOSTS else (Counter(targets), Counter(targets | {52}))),
            'requires exactly the controlled actions and at most one authored host landing')
    for entry in targets:
        action, = (s for s in ir['states'] if s['number'] == entry)
        head = dict(action['entries'])
        require(head.get('ctrl') == '0' and head.get('type') == next(e.get('posture','S') for e in entries if e['state']==entry) and head.get('movetype') == 'A' and
                head.get('physics') == 'N' and len(head) == len(action['entries']) and
                all(c['type'] in ('hitdef', 'null', 'changestate') for c in action['controllers']),
                'requires a grounded action with locked control and no unowned effects')
        transfers = [c for c in action['controllers'] if c['type'] == 'changestate']
        require(len(transfers) == 1 and transfers[0] is action['controllers'][-1] and
                transfers[0]['stateDependencies'] in ([[0],[11]] if host in RETURN_HOSTS and head.get('type')=='C' else [[0]]) and dict(transfers[0]['entries']).get('ctrl') == '1' and
                trigger_expression(transfers[0]['entries']) == parse_expression('animtime=0'),
                'requires an exact controlled AIR-end return to the selected common root')
        if host in RETURN_HOSTS:next(e for e in entries if e['state']==entry)['returnState']=transfers[0]['stateDependencies'][0]
    # Every source entry independently passes the existing action adapter;
    # no extra command, duplicated button, fallback or unowned state is admitted.
    neutral = dict(state=0, initialAnimation=birth['action'], inheritAnimation=True, sourceAirClock=True,
                   commonProgram=body, commonOwner=fighter_id, commonHost=host)
    if host not in SET_HOSTS:
        neutral['commonEntry'] = entries[0]
    else:
        neutral['commonEntries'] = sorted(entries, key=lambda e: e['state'])
    clock = dict(model='finite-owned-air/control-before-advance', rootModeSlots=[])
    needed = {0, 5}
    if 52 in local:
        row, = (s for s in ir['states'] if s['number'] == 52)
        neutral['commonLanding'] = landing(row, ir)
        needed.add(neutral['commonLanding']['animation'])
    if host in AIR_HOSTS:
        require(52 in local and 50 in library['selected'], 'flight requires an authored landing and selected external State 50')
        flight = [p['program'] for p in library['products'] if p['program']['state'] == 50]
        require(len(flight) == 1, 'flight State 50 does not have a compiled source body')
        neutral['commonFlight'] = flight[0]
        needed.update(a['action'] for a in flight[0]['animations'])
    if host in AUTHORED_JUMP_HOSTS:
        row, = (s for s in ir['states'] if s['number'] == 40)
        neutral['authoredJump'] = authored_jump(row, ir, policy)
        needed.add(40)
    if host in PUBLIC_JUMP_HOSTS:
        jump=[p['program'] for p in library['products'] if p['program']['state']==40]
        require(len(jump)==1 and policy['fighter']['movement'].get('preJumpFrames')==
                dict(numerator=sum(jump[0]['durations']),denominator=1) and
                not policy['fighter']['movement'].get('advancedMovement'),
                'public jump requires exact AIR 40 host duration')
        # The local evaluator preserves binary32; this host additionally
        # requires lossless 16.16 projection (including the zero sign).
        import struct
        def exact(bits):
            value=struct.unpack('<f',struct.pack('<I',bits))[0]
            return bits!=0x80000000 and (value*65536).is_integer()
        require(all(exact(v) for v in jump[0]['constants'].values()),
                'public jump velocity cannot round-trip through the host fixed-point representation')
        neutral['commonJumpStart']=jump[0]
        needed.add(40)
    if host in PUBLIC_CROUCH_HOSTS:
        p=library.get('crouchProgram',{}).get('program')
        require(p and {a['action'] for a in p['animations']}=={10,11,12},
                'stationary crouch host does not admit external guard AIR6')
        neutral['commonCrouch']=p
        needed.update((10,11,12))
    if host in WALK_HOSTS:
        import struct
        walk=[p['program'] for p in library['products'] if p['program']['state']==20]
        require(len(walk)==1,'missing selected common walk')
        values=walk[0]['constants']
        def value(bits):return struct.unpack('<f',struct.pack('<I',bits))[0]
        def f32(v):return struct.unpack('<f',struct.pack('<f',v))[0]
        friction=value(values['movement.stand.friction'])
        # One held step plus the at-most-five source0 stop physics passes.
        # Reject any intermediate displacement/speed not exactly 16.16.
        for key in ('velocity.walk.back.x','velocity.walk.fwd.x'):
            v=value(values[key])
            for _ in range(6):
                require((v*65536).is_integer(),'walk velocity/stop cannot round-trip through host fixed-point')
                v=f32(v*friction)
                if abs(v)<1:v=0
        neutral['commonWalk']=walk[0]
        needed.update((20,21))
        if host in RUN_HOSTS:
            p, = (p['program'] for p in library['products'] if p['program']['state']==100)
            v=value(p['constants']['velocity.run.fwd.x'])
            for _ in range(6):
                require((v*65536).is_integer(),'run velocity/stop cannot round-trip through host fixed-point')
                v=f32(v*friction)
                if abs(v)<1:v=0
            neutral['commonRunEntry']=run
            neutral['commonRun']=dict(program=p,standingProgram=body,dependency=dict(source=100,target=0,
                kind='changestate',line=185,file=FILE,provider='ikemen-common-zss',dependencyClosed=False,finalLinked=False),
                dependencyClosed=False,finalLinked=False)
            needed.add(100)
            if host in BACKDASH_HOSTS:
                from copy import deepcopy
                bb=library['backdashProgram']['program']
                x=value(bb['constants']['velocity.run.back.x']);y=value(bb['constants']['velocity.run.back.y'])
                gravity=value(bb['movement']['yaccel']);py=0.
                for _ in range(300):
                    require(all((v*65536).is_integer() for v in (x,y,py)),'backdash flight cannot round-trip through host fixed-point')
                    py=f32(py+y);y=f32(y+gravity)
                    if y>0 and py>=0:break
                require(all((v*65536).is_integer() for v in (y,py)),'backdash contact cannot round-trip through host fixed-point')
                for _ in range(13):
                    require((x*65536).is_integer(),'backdash stop cannot round-trip through host fixed-point')
                    x=f32(x*friction)
                    if abs(x)<1:x=0
                neutral['commonBackdashEntry']=backdash
                neutral['commonBackdash']=dict(program=deepcopy(bb),standingProgram=body,
                    dependencies=[dict(source=a,target=b,kind='changestate',line=line,file=FILE,provider='ikemen-common-zss',dependencyClosed=False,finalLinked=False) for a,b,line in ((105,106,198),(106,0,214))],
                    dependencyClosed=False,finalLinked=False)
                needed.update((105,47))
    if host in GROUND_GUARD_HOSTS:
        from .common_guard import BYTECODE
        from copy import deepcopy
        owner=info['characterCnsMember']
        tables=[r for r in ir['otherSections'] if r['title']=='size' and r['file']==owner]
        require(len(tables)==1,'requires explicit owner Size guard distance')
        vals=[v for k,v in tables[0]['entries'] if k=='attack.dist']
        require(len(vals)==1 and re.fullmatch(r'[1-9][0-9]{0,2}',vals[0]) and int(vals[0])<=512 and
                not any(k.startswith('attack.dist.') for k,v in tables[0]['entries']),
                'unproved literal front-only ground guard distance')
        neutral['commonGuardDistance']=dict(front=int(vals[0]),back=0,file=owner,line=tables[0]['line'],
                                             bytecodeSha256=BYTECODE)
        neutral['commonGuard']=dict(program=deepcopy(library['guardProgram']['program']),dependencyClosed=False,finalLinked=False)
        needed.update((120,121,130,131,140,141))
    return neutral, needed, [], None, birth, clock


def dispatch(library, report, ir, linked, landing_row):
    """Post-compile dependencies. Do not conflate a selected file with a linked state."""
    generated = {p['program']['state'] for p in library['products']}
    winners = {v['state']: v['winner'] for v in library['shadowed']}

    def destination(n):
        if n in winners:
            return dict(provider='archive', **winners[n])
        if n in library['selected']:
            return dict(provider='ikemen-common-zss', file=FILE, line=library['declarations'][str(n)],
                        generated=n in generated or ('crouchProgram' in library and n in (10,11,12)) or ('backdashProgram' in library and n in (105,106)) or ('guardProgram' in library and n in (120,130,131,140)))
        return dict(provider='missing')

    edges = []
    host = report['sourceDomain'].get('commonRootHost')
    jump = host in JUMP_HOSTS
    flight = host in AIR_HOSTS
    jump_row = next((s for s in ir['states'] if s['number']==40), None) if jump else None
    if landing_row:
        # This is an owned host entry. Never turn the landing into a CMD move
        # or silently grant the uncompiled source jump an executable route.
        if jump and (jump_row or host in PUBLIC_JUMP_HOSTS):
            edges.append(dict(kind='NewKOF-up-entry', source='free-jump-preparation', target=40,
                              destination=destination(40), finalLinked=linked))
        elif flight:
            edges.append(dict(kind='NewKOF-free-jump-entry', source='free-jump-takeoff', target=50,
                              destination=destination(50), finalLinked=linked))
        else:
            edges.append(dict(kind='NewKOF-ground-contact', source='free-jump-landing', target=52,
                              destination=destination(52), finalLinked=linked))
        ctl, = landing_row['controllers']
        dep = dict(target=0, file=ctl['file'], line=ctl['line'])
        require(bind(library, dep, 'changestate'), 'landing lost its selected common program')
        dep['adapter'] = 'source-root-neutral'
        report['states'].append(dict(state=52, file=landing_row['file'], line=landing_row['line'],
                                     capability='authored-ground-landing', generated=True, closed=linked,
                                     dependencies=[dep], localSemantics=True))
        for field in ('parsed', 'generated', 'parsedAllSourceStates'):
            report['coverage'][field] = sorted(set(report['coverage'][field]) | {52})
        if not linked:
            report['unroutedStates'] = sorted(set(report['unroutedStates']) | {52})
    if jump_row and landing_row:
        ctl = jump_row['controllers'][-1]
        dep = dict(target=50, file=ctl['file'], line=ctl['line'])
        require(bind(library, dep, 'changestate'), 'jump lost its selected common flight')
        dep['adapter'] = 'source-root-neutral'
        report['states'].append(dict(state=40, file=jump_row['file'], line=jump_row['line'],
                                     capability='authored-jump-prep', generated=True, closed=linked,
                                     dependencies=[dep], localSemantics=True))
        for field in ('parsed', 'generated', 'parsedAllSourceStates'):
            report['coverage'][field] = sorted(set(report['coverage'][field]) | {40})
        if not linked:
            report['unroutedStates'] = sorted(set(report['unroutedStates']) | {40})
    for row in ir['states']:
        for ctl in row['controllers']:
            if ctl['type'] != 'changestate' or len(ctl['stateDependencies']) != 1:
                continue
            target, = ctl['stateDependencies']
            if target not in ((0,11,50) if host in RETURN_HOSTS else (0,50)):
                continue
            edges.append(dict(kind='changestate', source=row['number'], target=target, file=ctl['file'],
                              line=ctl['line'], destination=destination(target),
                              finalLinked=linked and row['number'] > 0 and (target == 0 or host in RETURN_HOSTS and target==11 or jump and row['number']==40 and target==50)))
    for product in library['products']:
        p = product['program']
        if p['state'] == 50:
            # The pinned char.go performs this transition after posUpdate.
            edges.append(dict(kind='after-posUpdate', source=50, target=52, file='src/char.go', line=12525,
                              sourceSha256=PIN['src/char.go'], destination=destination(52),
                              condition='physics=A, velY>0, at or below ground, state!=105', finalLinked=linked and flight and bool(landing_row)))
        if p['state']==40 and 'instructions' in p:
            edges.append(dict(kind='changestate',source=40,target=50,file=FILE,line=115,
                              destination=destination(50),condition='animTime=0',finalLinked=linked and jump))
        for line, _, guard, ops in p.get('blocks',[]):
            for kind, *fields in ops:
                if kind != 'changestate':
                    continue
                n = int(dict(fields)['value'][1])
                edges.append(dict(kind=kind, source=p['state'], target=n, file=FILE, line=line,
                                  destination=destination(n), condition=guard, finalLinked=False,
                                  excludedByHost='live-standing-only' if linked else None))
    if host in PUBLIC_CROUCH_HOSTS:
        for source,target,line,kind in ((0,10,None,'NewKOF-down-entry'),(10,11,49,'changestate'),
                                          (11,12,None,'NewKOF-down-release'),(12,0,68,'changestate')):
            edge=dict(kind=kind,source=source,target=target,destination=destination(target),finalLinked=linked)
            if line is not None:edge.update(file=FILE,line=line,condition='animTime=0')
            edges.append(edge)
    if host in WALK_HOSTS:
        for source,target,kind in ((0,20,'NewKOF-walk-entry'),(20,0,'NewKOF-walk-release')):
            edges.append(dict(kind=kind,source=source,target=target,destination=destination(target),finalLinked=linked))
    if host in RUN_HOSTS:
        try:
            entry,_,_=run_entry(ir,library)
            edges.append(dict(kind='owned-FF-entry',source=-1,target=100,file=entry['file'],line=entry['routeLine'],
                              destination=destination(100),finalLinked=linked))
            edges.append(dict(kind='changestate',source=100,target=0,file=FILE,line=185,
                              destination=destination(0),finalLinked=linked))
        except ValueError:
            pass
    if host in BACKDASH_HOSTS:
        try:
            entry,_,_=run_entry(ir,library,backdash=True)
            edges.append(dict(kind='owned-BB-entry',source=-1,target=105,file=entry['file'],line=entry['routeLine'],
                              destination=destination(105),finalLinked=linked))
            for a,b,line in ((105,106,198),(106,0,214)):
                edges.append(dict(kind='changestate',source=a,target=b,file=FILE,line=line,destination=destination(b),finalLinked=linked))
        except ValueError:pass
    if host in GROUND_GUARD_HOSTS:
        for a,b,line,kind in (('committed-threat',120,None,'ground-source-guard-entry'),(120,130,285,'changestate'),
            (120,131,285,'changestate'),(130,131,297,'changestate'),(131,130,309,'changestate'),
            (120,140,266,'function-changestate'),(130,140,266,'function-changestate'),(131,140,266,'function-changestate'),
            (140,0,12517,'host-guard-end'),(140,11,12517,'host-guard-end')):
            edge=dict(kind=kind,source=a,target=b,destination=destination(b),finalLinked=linked)
            if line is not None:edge.update(file='src/char.go' if a==140 else FILE,line=line)
            edges.append(edge)
    library['dispatch'] = dict(owner=report['fighterId'], library='executing-root', edges=edges,
                               host=report['sourceDomain'].get('commonRootHost'), finalLinked=linked,
                               wholeLibraryLinked=False)
    if not linked:
        return
    for product in library['products']:
        if host in RUN_HOSTS and product['program']['state']==100 or host in WALK_HOSTS and product['program']['state']==20 or product['program']['state'] == 0 or flight and product['program']['state'] == 50 or host in PUBLIC_JUMP_HOSTS and product['program']['state']==40:
            product.update(dependencyClosed=True, finalLinked=True)
    if host in PUBLIC_CROUCH_HOSTS:
        library['crouchProgram'].update(dependencyClosed=True,finalLinked=True)
    if host in BACKDASH_HOSTS:library['backdashProgram'].update(dependencyClosed=True,finalLinked=True)
    if host in GROUND_GUARD_HOSTS:library['guardProgram'].update(dependencyClosed=True,finalLinked=True)
    for row in report['states']:
        if host in GROUND_GUARD_HOSTS and row['state'] in (120,130,131,140):row['closed']=True
        if host in BACKDASH_HOSTS and row['state'] in (105,106):
            row['closed']=True
            for dep in row['dependencies']:dep.update(dependencyClosed=True,finalLinked=True)
        if host in PUBLIC_CROUCH_HOSTS and row['state'] in (10,11,12):
            row['closed']=True
            for dep in row['dependencies']:
                dep.update(dependencyClosed=True,finalLinked=True)
        if host in RUN_HOSTS and row['state']==100 or host in WALK_HOSTS and row['state']==20 or row['state'] == 0 or flight and row['state'] == 50 or host in PUBLIC_JUMP_HOSTS and row['state']==40:
            row['closed'] = True
            for dep in row['dependencies']:
                if row['state']!=40:dep['excludedByHost'] = 'live-standing-only'
        for dep in row['dependencies']:
            if dep.get('provider') == 'ikemen-common-zss' and (dep['target'] == 0 or host in RETURN_HOSTS and dep['target']==11 or jump and row['state']==40 and dep['target']==50):
                dep.update(dependencyClosed=True, finalLinked=True)
    roots = {0, 52} if landing_row else {0}
    if flight: roots.add(50)
    if jump: roots.add(40)
    if host in PUBLIC_CROUCH_HOSTS:roots.update((10,11,12))
    if host in WALK_HOSTS:roots.add(20)
    if host in RUN_HOSTS:roots.add(100)
    if host in BACKDASH_HOSTS:roots.update((105,106))
    if host in GROUND_GUARD_HOSTS:roots.update((120,130,131,140))
    report['coverage']['dependencyClosed'] = sorted(set(report['coverage']['dependencyClosed']) | roots)
    report['installedInFighter'] = sorted(set(report['installedInFighter']) | roots)
    report['unroutedStates'].remove(0)
    if flight: report['unroutedStates'].remove(50)
    if host in PUBLIC_JUMP_HOSTS: report['unroutedStates'].remove(40)
    if host in WALK_HOSTS:report['unroutedStates'].remove(20)
    if host in RUN_HOSTS:report['unroutedStates'].remove(100)
    if host in BACKDASH_HOSTS:
        for n in (105,106):report['unroutedStates'].remove(n)
    if host in GROUND_GUARD_HOSTS:
        for n in (120,130,131,140):report['unroutedStates'].remove(n)
    if host in PUBLIC_CROUCH_HOSTS:
        for n in (10,11,12):report['unroutedStates'].remove(n)


def revoke(report):
    lib = report.get('nativeCommon')
    if not lib or not lib.get('dispatch', {}).get('finalLinked'):
        return
    lib['dispatch']['finalLinked'] = False
    for edge in lib['dispatch']['edges']:
        edge['finalLinked'] = False
        edge.pop('excludedByHost', None)
    if 'guardProgram' in lib:lib['guardProgram'].update(dependencyClosed=False,finalLinked=False)
    if 'backdashProgram' in lib:lib['backdashProgram'].update(dependencyClosed=False,finalLinked=False)
    if 'crouchProgram' in lib:lib['crouchProgram'].update(dependencyClosed=False,finalLinked=False)
    for product in lib['products']:
        product.update(dependencyClosed=False, finalLinked=False)
    for row in report['states']:
        for edge in row['dependencies']:
            edge.pop('excludedByHost', None)
            if edge.get('provider') == 'ikemen-common-zss':
                edge.update(dependencyClosed=False, finalLinked=False)
