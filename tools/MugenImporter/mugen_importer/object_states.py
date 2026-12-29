"""Same-owner object program graph. No global/root state substitution."""
from .expressions import Expr,parse_expression
from .source_ir import state_header_axes
from .source_objects import ObjectGap,cond,expect,literal


def dead_in_helper(c):
    return (c['type'] in ('changestate','selfstate') and c.get('condition') is not None
            and cond(c)==parse_expression('!ishelper'))


def reachable(entry,rows):
    # Inventory is deliberately independent of whether the entry's own creator can be translated.
    seen={entry};pending=[entry]
    while pending:
        cur=pending.pop()
        if len(rows.get(cur,()))!=1:continue
        for ctrl in rows[cur][0]['controllers']:
            if ctrl['type'] not in ('changestate','selfstate') or dead_in_helper(ctrl):continue
            for target in ctrl['stateDependencies']:
                if target>=0 and target in rows and target not in seen:
                    seen.add(target);pending.append(target)
    return seen


def wire_axes(row,hit_capable=False,attack_capable=False):
    raw=state_header_axes(row['entries'])
    out={}
    for key,wire,default,proven in [('type','type','S','SCA'),('movetype','moveType','I','IHA' if attack_capable else 'IH' if hit_capable else 'I'),('physics','physics','N','N')]:
        axis=raw[key]
        expect(axis['origin']!='unknown',row,key,'invalid or ambiguous object header '+key)
        val=axis['value']
        expect(val=='U' or val in proven,row,key,'unsupported object '+key+' '+str(val))
        out[wire]=None if axis['origin']=='default' else val
    return out


def targets(definition):
    return [definition['program']['state'],*[row['program']['state'] for row in definition.get('states',())]]


def transitions(definition):
    return {int(ins['values']['target']['value']) for variant in [definition,*definition.get('states',())]
            for ins in variant['program']['controllers'] if ins['kind'] in ('changestate','selfstate')}


def assemble(sid,entry,creator,inputs,actions,commands,policy,link,rows,lower):
    """Every reachable state belongs to this object's verified source corpus. Never call a native root exit."""
    definitions={}
    corpus=reachable(entry,rows)
    hit_capable=sid in getattr(link,"hit_state_objects",set())
    if hit_capable:
        from .object_gethit import ENTRIES
        for n in (*ENTRIES,5050) if link.target_bind_runtime else ENTRIES:corpus.update(reachable(n,rows))
    has_transitions=len(corpus)>1 or any(entry in c['stateDependencies'] and not dead_in_helper(c)
                                        for c in rows[entry][0]['controllers']
                                        if c['type'] in ('changestate','selfstate'))
    scope=[rows[m][0] for m in sorted(corpus) if len(rows[m])==1]
    bindings={}
    if inputs:
        from .object_latch import latch_edge
        from .source_objects import variable
        from .expressions import Expr
        for row in scope:
            for c in row['controllers']:
                if c['type']!='varset' or not any(x==Expr('symbol','command') for x in cond(c).walk()):continue
                if row['number']==link.palette_source_target and link.opening_retirement and link.opening_retirement.owns(c):continue
                slot,_,_=variable(c,dict(c['entries']))
                button,_=latch_edge(c,cond(c),commands,policy)
                expect(slot not in bindings or bindings[slot]==button,c,'keyctrl','input slot has different physical owners across states')
                bindings[slot]=button
    todo=[entry,*sorted(corpus-{entry})] if hit_capable else [entry]
    while todo:
        n=todo.pop()
        if n in definitions:continue
        expect(len(rows.get(n,[]))==1,creator,'value','missing/ambiguous object target '+str(n))
        row=rows[n][0]
        result=lower(sid,row,creator,inputs,actions,commands,policy,link,
                     authored_timeline=has_transitions,scope_rows=scope,latch_scope=bindings)
        definitions[n]=result
        todo.extend(sorted(transitions(result[0])-definitions.keys(),reverse=True))
    base,slots,physical=definitions[entry]
    if len(definitions)>1 or transitions(base):
        expect(all(d.get('lifetime')=='Persistent' for d,_,_ in definitions.values()),creator,'anim',
               'multi-state object requires source-supported persistent local timelines')
        variants=[]
        for n,(d,_,_) in sorted(definitions.items()):
            expect(set(base['program']['initialVariables'])==set(d['program']['initialVariables']),
                   rows[n][0],'variable','cross-state object bank declaration needs exact shared slots')
            if n!=entry:
                variant={k:d[k] for k in ('program','totalFrames','headerAxes')}
                if 'explicitAnimation' in d:variant['explicitAnimation']=d['explicitAnimation']
                variants.append(variant)
        base['states']=variants
        if any(d.get('presentation') for d,_,_ in definitions.values()):base['presentation']=True
        # No projection of an entry-only bound over arbitrary subsequent writes.
        slots={}
    return base,slots,bindings if inputs else physical

def variable_operand(raw,sid,row,link):
    """Only a proven bounded live owner-slot read; no captured value replaces the read."""
    from .source_global_bank import slot_ref
    from .expressions import Expr
    from .combat_profile import constant
    try:e=parse_expression(raw) if isinstance(raw,str) else raw
    except ValueError:return None
    if e.kind!='redirect' or e.args[0] not in (Expr('symbol','root'),Expr('symbol','parent')):return None
    slot=slot_ref(e.args[1])
    expect(slot and slot.startswith('var('),row,'value','unresolved dynamic parent slot')
    expect(sid in link.creations,row,'value','parent or root variable requires an authored owner')
    owner=link.creations[sid][1]['number']
    feeds=[p for p,(n,_,_,_) in link.creations.items() if n==owner]
    parent=e.args[0].value=='parent'
    if parent and owner in link.parsed_bodies:
        expect(len(feeds)==1,row,'value','ambiguous parent definition for variable read')
        bounds=link.slots.get((feeds[0],slot))
        # Do not use a parent interval which another authored child can invalidate.
        for state in link.original['states']:
            if state['number'] not in link.parsed_bodies:continue
            for c in state['controllers']:
                if c['type'] not in ('parentvarset','parentvaradd'):continue
                from .source_objects import variable
                try:written=variable(c,dict(c['entries']))[0]
                except ObjectGap:written=None
                expect(written is not None and written!=slot,row,'value','nested read may be modified by an unbounded child writer')
    else:
        bounds=link.root_ranges.get(slot)
        # A scope declaration does not make the transitively read root slot initialized.
        initialized=any(r['type']=='varset' and s==slot and cond(r)==constant(1)
                        and (r['file'],r['line']) in link.global_order
                        for r,order,s,_ in link.global_pending)
        expect(initialized,row,'value','root parent read lacks unconditional authored initialization')
    expect(bounds is not None,row,'value','parent/root slot lacks a proved runtime interval: '+slot)
    result=Expr('parentvar' if parent else 'rootvar','var',(e.args[1].args[0],*(constant(n) for n in bounds)))
    link.edge('reads-exact-parent-slot' if parent else 'reads-root-variable',f'object:{link.creations[sid][0]}',
              f'slot:{feeds[0]}:{slot}' if parent and owner in link.parsed_bodies else 'root:'+slot,
              row,'value','at-controller/owner-instance')
    return result,bounds


def standalone_products(link,rows,actions,commands,policy,lower):
    """Generate real *state components*, not fake spawnable source-ID definitions.

    A creator/parent may be blocked yet a complete downstream local coordinate
    program can compile. This narrow capability accepts only independent
    neutral position/turn/null programs with no external owner/slot assumptions.
    """
    from collections import defaultdict
    incoming=defaultdict(set)
    for n in link.parsed_bodies:
        for state in rows[n]:
            for c in state['controllers']:
                if c['type'] in ('changestate','selfstate') and not dead_in_helper(c):
                    for dest in c['stateDependencies']:
                        if dest>=0:incoming[dest].add(n)
    installed={n for d in link.all_definitions() for n in targets(d)}
    for n in sorted(link.parsed_bodies-installed):
        if len(rows[n])!=1 or not incoming[n]:continue
        row=rows[n][0]
        types=[c['type'] for c in row['controllers']]
        if not types or not set(types)<={'posset','posadd','turn','null'}:continue
        # A component cannot invent a runtime root or assume a creator's input/facing.
        # Require source-only local operands; reference-dependent programs stay blocked.
        if any('root' in v.lower() or 'parent' in v.lower() or 'command' in v.lower()
               for c in row['controllers'] for _,v in c['entries']):continue
        try:generated,slots,physical=lower(None,row,row,False,actions,commands,policy,link)
        except ObjectGap as error:
            link.failure(error,'independent-object-state');link.gaps[-1]['objectState']=n
            continue
        if slots or physical or len(generated['program']['controllers'])!=len(types):continue
        # The AIR clock describes this state's authored presentation, *not* an object TTL.
        prog=generated['program']
        link.local_programs[n]={'schemaVersion':1,'kind':'LocalObjectStateProgram','state':n,
            'program':prog,'totalFrames':generated['totalFrames'],'headerAxes':generated['headerAxes'],
            'site':link.site(row),'incomingObjectStates':sorted(incoming[n]),'resource':link.animation(prog['animation']),
            'requirements':['owning instance and entry transitions','source animation binding','owning-object lifetime'],
            'finalLinked':False,'coreBehaviorVerified':False,'windowsVerified':False}


def creator_animation_gate(state, controller, action_rows):
    """Resolve exact element declarations to AIR evidence while retaining the source clock."""
    if controller.get('condition') is None:
        return None
    expr=cond(controller)
    if expr.kind!='legacy-animelem' or expr.value!='=' or expr.args[1].value!='0':
        return None
    raw=dict(state['entries']).get('anim','')
    if not raw.isascii() or not raw.isdecimal() or len(raw)>9:return None
    animation=int(raw)
    element=int(expr.args[0].value)
    actions=action_rows[animation]
    proof={'animation':animation,'element':element,'elementDuration':None}
    if len(actions)==1 and 1<=element<=len(actions[0]['frames']):
        proof['elementDuration']=actions[0]['frames'][element-1]['time']
    return proof


def audit_components(link, state_rows, action_rows):
    """Keep authored starts, transfers and resource proofs even when lowering rejects a site."""
    from collections import defaultdict
    from hashlib import sha256
    from .sff import read_sff

    sprites = defaultdict(list)
    sprite_source = getattr(link.sources, 'sprite_source', None)
    sprite_file = None
    resource_error = 'no DEF sprite source supplied'
    if sprite_source is not None:
        name, body = sprite_source
        try:
            for index, sprite in enumerate(read_sff(body)):
                sprites[sprite.group, sprite.image].append(index)
            sprite_file = {'file': name, 'sha256': sha256(body).hexdigest()}
            resource_error = None
        except ValueError as error:
            resource_error = str(error)

    resource_refs = {}
    transitions = defaultdict(set)
    creators = defaultdict(list)
    palette_flow = None
    for state in link.original['states']:
        number = state['number']
        for ordinal,controller in enumerate(state['controllers']):
            if controller['type'] == 'helper':
                raw = dict(controller['entries']).get('stateno', '')
                target = int(raw) if raw.isascii() and raw.isdecimal() and len(raw) <= 9 else None
                if target not in link.parsed_bodies:
                    continue
                site = link.site(controller, 'stateno')
                key = f"authored-spawn:{controller['file']}:{controller['line']}"
                source_id = dict(controller['entries']).get('id')
                link.node(key, 'authored-creation-site', controller, targetState=target, sourceId=source_id)
                scope = 'object' if number in link.parsed_bodies else 'state'
                link.edge('contains-authored-creation', f'{scope}:{number}', key, controller)
                link.edge('authored-entry', key, f'object:{target}', controller, 'stateno')
                creator={'ownerState':number,'entryState':target,'site':site,'sourceId':source_id}
                metadata=link.creator_presentation.get((controller['file'],controller['line']))
                if metadata:
                    creator['presentationMetadata']=metadata.copy()
                if 'ownpal' in dict(controller['entries']):
                    if palette_flow is None:
                        from .palette_flow import PaletteFlow
                        palette_flow = PaletteFlow(link.original,link.site)
                    creator['paletteAudit']=palette_flow.describe(state,controller,ordinal,target)
                gate=creator_animation_gate(state,controller,action_rows)
                if gate is not None:
                    creator['animationGate']=gate
                    link.edge('creator-reads-authored-air',key,link.animation(gate['animation']),controller,'trigger1','creation-site')
                creators[target].append(creator)
            elif (number in link.parsed_bodies and controller['type'] in ('changestate', 'selfstate')
                  and not dead_in_helper(controller)):
                for target in controller['stateDependencies']:
                    transitions[number].add(target)
                    link.edge('authored-object-transition', f'object:{number}', f'object:{target}', controller, 'value')

    for sid in getattr(link,"hit_state_objects",set()):
        if sid in link.creations:
            from .object_gethit import ENTRIES
            transitions[link.creations[sid][0]].update(ENTRIES)

    for state in sorted(link.parsed_bodies):
        if len(state_rows[state]) != 1:
            continue
        raw_animation = dict(state_rows[state][0]['entries']).get('anim', '')
        if not raw_animation.isascii() or not raw_animation.isdecimal() or len(raw_animation) > 9:
            continue
        animation = int(raw_animation)
        if animation in resource_refs or len(action_rows[animation]) != 1:
            continue
        action = action_rows[animation][0]
        frames = []
        for index, frame in enumerate(action['frames']):
            key = (frame['group'], frame['image'])
            blank = key[0] < 0 or key[1] < 0
            matches = sprites.get(key, ())
            frames.append({'frame': index, 'group': key[0], 'image': key[1], 'duration': frame['time'],
                           'blank': blank, 'spriteIndex': matches[0] if not blank and len(matches) == 1 else None,
                           'resolution': 'authored-blank' if blank else 'unique' if len(matches)==1 else 'ambiguous' if matches else 'missing'})
        action_source = link.nodes[link.animation(animation)]['site']
        resource_refs[animation] = {'air': action_source, 'spriteSource': sprite_file,
            'spriteSourceIssue': resource_error, 'frames': frames, 'loopStart': action['loop_start'],
            'referencesComplete': bool(frames) and all(f['blank'] or f['spriteIndex'] is not None for f in frames)}

    # Group entries that share any reachable state, including a common downstream state.
    components = []
    for entry in sorted(creators):
        states = {entry}
        pending = [entry]
        while pending:
            predecessor=pending.pop()
            children={target for target, sites in creators.items() if any(c['ownerState']==predecessor for c in sites)}
            for target in transitions[predecessor] | children:
                if target not in states:
                    states.add(target)
                    pending.append(target)
        overlapping = [group for group in components if group & states]
        for group in overlapping:
            states.update(group)
            components.remove(group)
        components.append(states)
    from .object_obligations import effect_reads
    for component in components:
        producers=defaultdict(list)
        readers=[]
        for state in sorted(component):
            if len(state_rows.get(state,()))!=1:continue
            for c in state_rows[state][0]['controllers']:
                if c['type']=='explod':
                    raw=dict(c['entries']).get('id','')
                    if raw.isascii() and raw.isdecimal() and len(raw)<=9:
                        key=f"effect:{c['file']}:{c['line']}"
                        link.node(key,'authored-effect-creation',c,sourceId=int(raw),state=state)
                        link.edge('contains-authored-effect',f'object:{state}',key,c,'id')
                        producers[int(raw)].append(key)
                for field,operand,scope,effect in effect_reads(c):readers.append((state,c,field,operand,scope,effect))
        for state,c,field,operand,scope,effect in readers:
            candidates=producers.get(effect,()) if scope=='own-instance' else ()
            if not candidates:
                key=f"effect-read:{c['file']}:{c['line']}:{field}:{operand}:{effect}"
                link.node(key,'unresolved-effect-provider',c,sourceId=effect,scope=scope)
                candidates=[key]
            for key in candidates:
                link.edge('observes-owned-effect',f'object:{state}',key,c,field,'source-execution')
    return components, creators, resource_refs, transitions


def component_receipts(link, linked, root_closed):
    if link.component_audit is None:
        return None
    groups, creators, resources, transitions = link.component_audit
    installed = {state for definition in link.all_definitions() for state in targets(definition)}
    lowered_sites = {(node['site']['file'], node['site']['controllerLine']) for node in link.nodes.values()
                     if node['kind'] == 'creation-site' and any(r['targetDefinitionId'] == f"object-{node['sourceId']}-{node['targetState']}"
                                                              for r in link.rules)}
    rows = []
    source_states = {row['number']: row for row in link.original['states'] if row['number'] in link.parsed_bodies}
    from collections import Counter
    from .combat_profile import split_values
    from .object_position import velocity_raw
    identities=Counter(c['sourceId'] for sites in creators.values() for c in sites if c['sourceId'] is not None)
    for group in sorted(groups, key=min):
        sites = [{**site,'sourceIdSiteCount':identities[site['sourceId']]} for entry in sorted(group) for site in creators.get(entry, ())]
        animations = set()
        missing_action = []
        motion_gaps=[]
        for state in sorted(group):
            definition=source_states.get(state)
            header=dict(definition['entries']) if definition else {}
            raw=header.get('anim','')
            if definition and header.get('movetype','I')=='I' and header.get('physics','N')=='N' and 'velset' in header:
                for component in split_values(header['velset']):
                    try:
                        if state in link.float_states:
                            from .source_float import bits
                            bits(component,definition,'velset')
                        else:velocity_raw(component,definition,'velset')
                    except ObjectGap as error:
                        motion_gaps.append({'state':state,'site':link.site(definition,'velset'),'reason':str(error)})
                        break
            animation = int(raw) if raw.isascii() and raw.isdecimal() and len(raw) <= 9 else None
            if animation in resources:animations.add(animation)
            else:missing_action.append(state)
        blocked_sites = [index for index, value in enumerate(sites)
                         if (value['site']['file'], value['site']['controllerLine']) not in lowered_sites]
        upstream = sorted({value['ownerState'] for value in sites
                           if value['ownerState'] not in root_closed and (value['ownerState'] not in group or value['ownerState'] not in installed) and value['ownerState'] != -2
                           and value['ownerState'] != link.native_state
                           and (not link.winner or not link.winner.accepts_owner(value['ownerState']))})
        missing_states = sorted(group - installed)
        missing_sprites = sorted(n for n in animations if not resources[n]['referencesComplete'])
        rows.append({'states': sorted(group), 'creators': sites, 'animations': sorted(animations),
                     'unloweredCreationSites': blocked_sites, 'blockedCreatorOwners': upstream,
                     'incompletePrograms': missing_states, 'missingActions': missing_action,
                     'transitions':{str(n):sorted(transitions[n]) for n in sorted(group) if transitions[n]},
                     'motionGaps':motion_gaps,
                     'finalLinked': linked and not (blocked_sites or upstream or missing_states or missing_action or missing_sprites),
                     'incompleteSpriteReferences': missing_sprites,
                     'dependencyClosed': linked and not (blocked_sites or upstream or missing_states or missing_action or missing_sprites)})
    return {'components': rows, 'animations': {str(k): v for k, v in sorted(resources.items())}}


def integer_constant(expr, version):
    """Fold constants only in the source dialect whose promotion and power rules are proved."""
    from .expressions import evaluate, ExpressionError

    for node in expr.walk():
        if node.kind == 'assign':
            raise ExpressionError('object assignment expressions require an explicit controller')
        if (node.kind == 'binary' and node.value == '**' or node.kind == 'number' and '.' in node.value):
            if version not in ('1.0', '1.1'):
                raise ExpressionError('power or float promotion requires a proved source dialect')
    result = evaluate(expr, {}, modern_power=True)
    if type(result) is not int:
        raise ExpressionError('integer object slot requires an integer or boolean expression result')
    return result


def object_invariants(rows, link, version):
    """Use only source slots whose writes have a finite, instance-wide constant envelope."""
    from collections import defaultdict
    from .source_objects import variable

    stable = defaultdict(lambda: [0])
    unknown = set()
    for row in rows:
        for c in row['controllers']:
            if c.get('condition') and any(n.kind=='assign' for n in cond(c).walk()):return {}
            if c['type']=='varrandom':
                from .native_random import literal_var_random
                try:
                    slot,_,span=literal_var_random(dict(c['entries']))
                    stable[slot].extend(span)
                except ValueError:return {}
                continue
            if c['type']=='varrangeset':
                from .native_range_set import literal_range_set
                try:operation=literal_range_set(dict(c['entries']))
                except ValueError:return {}
                for slot in operation.slots:stable[slot].append(operation.value)
                continue
            if c['type'] not in ('varset', 'varadd'):
                continue
            try:
                slot, raw, _ = variable(c, dict(c['entries']))
            except ObjectGap:
                return {}
            try:
                if c['type'] != 'varset':
                    raise ValueError('slot can accumulate')
                expr=parse_expression(raw)
                if any(n==Expr('symbol','random') for n in expr.walk()):
                    # A native sample has an exact value envelope, not a compile-time value.
                    # Prove only expressions without reads of another slot/actor here.
                    from .combat_profile import runtime_document
                    expect(all(n.kind not in ('assign','redirect') and
                               (n.kind!='symbol' or n.value=='random') and
                               (n.kind!='call' or n.value in ('abs','ifelse','cond')) for n in expr.walk()),
                           c,'value','random writer has an unproved nonlocal interval')
                    _,span=runtime_document(expr,{},return_bounds=True,wide_integer=True)
                    stable[slot].extend(span)
                else:stable[slot].append(integer_constant(expr, version))
            except ValueError:
                unknown.add(slot)
    for body in link.original['states']:
        if body['number'] not in link.parsed_bodies:
            continue
        for c in body['controllers']:
            if c['type'] not in ('parentvarset', 'parentvaradd'):
                continue
            try:
                slot, _, _ = variable(c, dict(c['entries']))
            except ObjectGap:
                return {}
            unknown.add(slot)
    return {slot: (min(values), max(values)) for slot, values in stable.items() if slot not in unknown}


def object_value(raw, sid, row, link, initial, invariants, version):
    from .combat_profile import ast_document, constant, lower_expression, runtime_document
    from .expressions import Expr

    try:
        config=link.opening_config
        if config is not None and sid==config.source_id:
            owned_expression=config.local_expressions.get((row['file'],row['line']))
            if owned_expression is not None:return owned_expression
        capture=link.opening_config_capture
        if (capture is not None and sid in link.creations and link.creations[sid][0]==link.palette_source_target and
            tuple(capture[:2])==(row['file'],row['line'])):
            operand,span=capture[2]
            provider=link.opening_config
            slot=operand.args[1].value
            link.edge('reads-ordered-opening-helper-slot',f'object:{link.palette_source_target}',
                      f'slot:{provider.source_id}:var({slot})',row,'value','after-earlier-helper/controller-commit')
            return operand,span
        expr = parse_expression(raw)
        dynamic = any(node.kind in ('symbol', 'redirect') or node.kind == 'call' and
                      node.value not in ('abs', 'floor', 'ceil', 'ifelse', 'cond') for node in expr.walk())
        if not dynamic:
            value = integer_constant(expr, version)
            return value, (value, value)

        def bind(node):
            from .source_targets import query
            target=query(node,allow_gethit=sid in getattr(link,"hit_state_objects",set()))
            if target is not node:return target
            if node.kind == 'redirect':
                operand = variable_operand(node, sid, row, link)
                expect(operand is not None, row, 'value', 'unproved object variable scope')
                return operand[0]
            if node.kind == 'call' and node.value == 'var':
                bound = lower_expression(node, {}, initial, {})
                expect(bound.value in invariants, row, 'value', 'object slot lacks a proved writable interval: '+bound.value)
                return Expr('bounded', '', (bound, *(constant(v) for v in invariants[bound.value])))
            if node.kind == 'number' and '.' in node.value or node.kind == 'call' and node.value in ('floor', 'ceil', 'fvar'):
                raise ValueError('dynamic floating-point object values require a proved typed runtime')
            if node.kind == 'binary' and node.value == '**' and version not in ('1.0', '1.1'):
                raise ValueError('runtime power requires a proved source dialect')
            if node==Expr('symbol','random'):return node
            if node.kind in ('assign', 'symbol'):
                raise ValueError('unproved runtime object value: '+node.value)
            return Expr(node.kind, node.value, tuple(bind(child) for child in node.args))

        lowered = lower_expression(bind(expr), {}, initial, {})
        document, bounds = runtime_document(lowered, initial, return_bounds=True, wide_integer=True)
        return ast_document(document), bounds
    except ObjectGap:
        raise
    except ValueError as error:
        raise ObjectGap(row, 'value', str(error)) from error
