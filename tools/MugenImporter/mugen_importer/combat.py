"""Conservative, character-independent CNS/CMD/AIR compiler.

No eval, character/state-number dispatch, or implicit combat defaults. Unmapped
source stays in the machine-readable report and prevents release acceptance.
The policy supplies NewKOF-wide mechanics absent from MUGEN (e.g. friction).
"""
from __future__ import annotations
import argparse
import ast
from copy import deepcopy
from fractions import Fraction
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import zipfile

from .air import parse_air
from .state200 import read_sections, collision_boxes


def number(text):
    """Bounded constant arithmetic only; never execute source expressions."""
    if len(text) > 256:
        raise ValueError('constant expression exceeds limit')
    tree = ast.parse(text.strip(), mode='eval')
    if sum(1 for _ in ast.walk(tree)) > 64:
        raise ValueError('constant expression exceeds node limit')
    def visit(node):
        if isinstance(node, ast.Constant) and type(node.value) in (int, float):
            value = Fraction(str(node.value))
        elif isinstance(node, ast.UnaryOp) and isinstance(node.op, (ast.UAdd, ast.USub)):
            value = visit(node.operand) * (-1 if isinstance(node.op, ast.USub) else 1)
        elif isinstance(node, ast.BinOp) and isinstance(node.op, (ast.Add, ast.Sub, ast.Mult, ast.Div)):
            a, b = visit(node.left), visit(node.right)
            if isinstance(node.op, ast.Add): value = a + b
            elif isinstance(node.op, ast.Sub): value = a - b
            elif isinstance(node.op, ast.Mult): value = a * b
            else: value = a / b
        else:
            raise ValueError('unmapped dynamic expression: ' + text)
        if abs(value.numerator) > 2**53 or value.denominator > 2**31:
            raise ValueError('constant outside supported rational range')
        return value
    return visit(tree.body)


def integer(text):
    result = number(text)
    if result.denominator != 1:
        raise ValueError('expected integral constant: ' + text)
    return int(result)


def frac(value):
    value = Fraction(value)
    return {'numerator': value.numerator, 'denominator': value.denominator}


def rectangle(box):
    left, top, right, bottom = box
    return {'minX': frac(min(left, right)), 'maxX': frac(max(left, right)),
            'minY': frac(-max(top, bottom)), 'maxY': frac(-min(top, bottom))}


def fields(section):
    result = {}
    for key, value in section.entries:
        if key in result and not key.startswith('trigger'):
            raise ValueError('duplicate field: ' + key)
        result[key] = value
    return result


def command(value, mapping):
    directions, buttons = [], []
    names = {'D': 'Down', 'F': 'Forward', 'B': 'Back', 'U': 'Up',
             'DF': 'DownForward', 'DB': 'DownBack', 'UF': 'UpForward', 'UB': 'UpBack'}
    charge = 0
    held_direction = False
    for token in value.split(','):
        for part in token.strip().split('+'):
            part = part.strip()
            held = part.startswith('/')
            part = part.removeprefix('/')
            match = re.fullmatch(r'~(\d+)([DBFU]+)', part)
            if match:
                if charge or directions:
                    raise ValueError('charge must be first direction')
                charge, part = int(match[1]), match[2]
            if part in names:
                directions.append(names[part])
                held_direction |= held
                if held and len(value.split(',')) > 1:
                    raise ValueError('held direction inside motion requires explicit mapping')
            elif part in mapping:
                if held:raise ValueError('held button needs explicit held-chord mapping')
                buttons.append(mapping[part])
            else:
                raise ValueError('unsupported command modifier/button: ' + part)
    if not buttons or len(buttons) != len(set(buttons)):
        raise ValueError('command needs distinct mapped buttons')
    result = {'directions': directions, 'buttons': buttons, 'exactButtons': True,
              'bufferLifetimeFrames': 0, 'buttonToleranceFrames': 0,
              'chargeHoldFrames': charge, 'chargeReleaseToleranceFrames': 0}
    if held_direction and len(directions) == 1:
        result['matchHeldDirection'] = True
    return result


def decode(data):
    try:return data.decode('utf-8-sig')
    except UnicodeDecodeError:return data.decode('latin1')


class SourceInputs(dict):
    """Lossless source members plus separate DEF provenance; metadata is not executable CNS."""
    def __init__(self,members,*,info,sprite_source=None,external_palette_fields=None,act_selection=None,root_identity=None):
        super().__init__(members);self.source_info=dict(info)
        self.sprite_source=sprite_source
        self.external_palette_fields=external_palette_fields
        self.act_selection=act_selection
        # Retain the selection read with the DEF. A replaced slot must not reuse its proof.
        self._archive_act=act_selection
        self._archive_sprite=sprite_source
        self.root_identity=root_identity


def archive_inputs(path, definition=None, *, act_request=None, act_occupied=(), ikemen_root=None):
    """Follow DEF references inside the authorized ZIP, without extracting paths."""
    if act_request is None and (type(act_occupied) not in (tuple, list) or act_occupied):
        raise ValueError('occupied slots require explicit def-default selection')
    with zipfile.ZipFile(path) as archive:
        members={}
        if sum(x.file_size for x in archive.infolist())>512*1024*1024:raise ValueError('archive exceeds size limit')
        for item in archive.infolist():
            if item.is_dir():continue
            name=PurePosixPath(item.filename.replace('\\','/'))
            if name.is_absolute() or '..' in name.parts or ':' in str(name):raise ValueError('unsafe archive path')
            if str(name).lower() in members:raise ValueError('duplicate/case-colliding archive path')
            members[str(name).lower()]=item
        candidates=[v for k,v in members.items() if k.endswith(definition.lower() if definition else '.def')]
        if len(candidates)!=1:raise ValueError('choose one unambiguous DEF with --def-file')
        chosen=candidates[0];parent=PurePosixPath(chosen.filename.replace('\\','/')).parent
        dependencies={};inputs={};missing=[];sprite_source=None
        sections=read_sections(decode(archive.read(chosen)))
        for section in sections:
            if section.title!='files':continue
            for key,value in section.entries:
                if key not in ('cns','cmd','anim','stcommon','sprite') and not re.fullmatch(r'st\d*',key):continue
                name=parent/PurePosixPath(value.strip('"').replace('\\','/'))
                if '..' in name.parts or name.is_absolute():raise ValueError('unsafe DEF reference')
                item=members.get(str(name).lower())
                if item is None:
                    missing.append({'file':chosen.filename,'line':section.line,'section':'files','field':key,
                                    'expression':value,'reason':'missing DEF dependency in authorized archive'})
                    continue
                if item.file_size>128*1024*1024:raise ValueError('DEF member exceeds size limit')
                body=archive.read(item)
                if key=='sprite':
                    if sprite_source is None:sprite_source=(item.filename,body)
                    else:sprite_source=('',b'') # Ambiguous DEF source; never choose one silently.
                    continue
                dependencies[key]=item.filename
                inputs[item.filename]=body
        if 'anim' not in dependencies:raise ValueError('DEF animation dependency missing')
        anim=inputs.pop(dependencies['anim'])
        info_sections=[sec for sec in sections if sec.title=='info']
        properties={'definitionMember':chosen.filename}
        if len(info_sections)==1:properties['definitionInfoLine']=info_sections[0].line
        files=[sec for sec in sections if sec.title=='files']
        refs=[k for sec in files for k,_ in sec.entries
              if k in ('cns','cmd','anim','stcommon','sprite') or re.fullmatch(r'st\d*',k)]
        # A matching localized section consumes the base section even if it
        # specifies none of these keys. A coordinate certificate must identify
        # both the active dialect and the same real animated geometry.
        if len(info_sections)>1 or len(files)>1 or len(refs)!=len(set(refs)):
            properties['coordinateScopeError']='ambiguous duplicate source [Info] or [Files] coordinate scope'
        elif any(sec.title.endswith(('.info','.files')) for sec in sections):
            properties['coordinateScopeError']='unsupported localized source [Info] or [Files] scope'
        # Native compiler loads state code from cmd, st/stN, and stcommon;
        # [Files] cns alone supplies constants, not executable StateDefs.
        # Missing references may resolve to a native .zss alternate outside
        # the ZIP, so they cannot certify this scoped CNS controller domain.
        def state_compiler_ref(key):
            return key in ('cmd','stcommon') or re.fullmatch(r'st[0-9]*',key) is not None
        state_members=[member for key,member in dependencies.items() if state_compiler_ref(key)]
        repeated={member for member in state_members if state_members.count(member)>1}
        ikemen=[v for sec in info_sections for k,v in sec.entries if k=='ikemenversion']
        # The pinned native legacy CNS loader uses negoverride=true for all
        # character ST files: reading the same physical member a second time
        # cannot replace either positive or negative StateDefs. Only identical
        # ST references at distinct numeric ranks are collapsed; a duplicate
        # command/common role, a new dialect or an ambiguous rank is unproved.
        legacy_repeat=not ikemen or ikemen==['0.0']
        if repeated:
            for member in repeated:
                keys=[key for key,name in dependencies.items() if name==member and state_compiler_ref(key)]
                ranks=[key[2:].lstrip('0') or '0' for key in keys if re.fullmatch(r'st[0-9]*',key)]
                legacy_repeat=legacy_repeat and len(ranks)==len(keys)==len(set(ranks)) and not member.lower().endswith('.zss')
        if ('coordinateScopeError' not in properties and not any(state_compiler_ref(g['field']) for g in missing) and
            (not repeated or legacy_repeat)):
            properties['stateCompilerMembers']=list(dict.fromkeys(state_members))
            # Native CNS Compile loads st/stN in natural numeric order,
            # then cmd, then stcommon. Preserve source member inventory
            # separately; neither DEF row order nor basename order is proof.
            ranked=[]
            for key in dependencies:
                if not re.fullmatch(r'st[0-9]*',key):continue
                suffix=key[2:].lstrip('0') or '0'
                if len(suffix)>10 or int(suffix)>2147483647:break
                ranked.append((int(suffix),key))
            else:
                # st and st0 (likewise st1 and st01) compare equal in
                # SortedKeys. No deterministic precedence certificate.
                if len(ranked)==len({rank for rank,_ in ranked}):
                    keys=[key for _,key in sorted(ranked)]
                    keys.extend(key for key in ('cmd','stcommon') if key in dependencies)
                    properties['stateCompilerOrder']=list(dict.fromkeys(dependencies[key] for key in keys))
        cmd_fields=[v for sec in files for k,v in sec.entries if k=='cmd']
        if len(cmd_fields)==1 and dependencies.get('cmd') in inputs:
            properties['commandMember']=dependencies['cmd']
        # Built-in and configured common.const precede the character CNS. Do not
        # infer external common constants; use only an unambiguous explicit override.
        cns=[v for sec in files for k,v in sec.entries if k=='cns']
        if len(files)==len(cns)==1 and dependencies.get('cns') in inputs and not any(sec.title.endswith(('.info','.files')) for sec in sections):
            if 'coordinateScopeError' not in properties:
                properties['characterCnsMember']=dependencies['cns']
            rows=[sec for sec in read_sections(decode(inputs[dependencies['cns']])) if sec.title=='constants' or sec.title.endswith('.constants')]
            values=[v for sec in rows for k,v in sec.entries if k=='input.pauseonhitpause']
            if len(rows)==1 and rows[0].title=='constants' and len(values)==1 and values[0] in ('0','1'):
                properties['sourceCommandHitPause']=values[0]
                properties['sourceCommandConstantMember']=dependencies['cns']
        for key in ('mugenversion','ikemenversion','localcoord'):
            values=[v for sec in sections if sec.title=='info' for k,v in sec.entries if k==key]
            if len(values)==1:properties[key]=values[0]
            elif values:properties[key]='ambiguous'
        palette_fields=tuple(sorted({k for section in sections for k,_ in section.entries
            if (section.title=='files' and k.startswith('pal')) or
               (section.title=='info' and k.startswith('pal.'))}))
        from .act_selection import select_act
        selected=select_act(archive,members,chosen,sections,act_request,act_occupied) if act_request is not None else None
        from .source_root_identity import from_definition
        identity=from_definition(info_sections,properties)
        source=SourceInputs({n:decode(b) for n,b in inputs.items()}, info=properties,
                            sprite_source=sprite_source,external_palette_fields=palette_fields,act_selection=selected,
                            root_identity=identity)
        air=decode(anim)
        if selected is not None:
            # Retain immutable inputs, including an independent snapshot of nested DEF metadata.
            source._birth_inputs=(tuple(source.items()), air, json.dumps(properties, sort_keys=True))
        if ikemen_root is not None:
            from .common_states import resolve
            source.native_common=source._archive_common=resolve(ikemen_root,source,air,members,dependencies,missing)
            missing=[]
        return source,air,missing,{
            'zipSha256':hashlib.sha256(path.read_bytes()).hexdigest(),'definition':chosen.filename,'dependencies':dependencies,
            'definitionSha256':hashlib.sha256(archive.read(chosen)).hexdigest(),
            'memberSha256':{n:hashlib.sha256(b).hexdigest() for n,b in [*inputs.items(),(dependencies['anim'],anim)]}}


def compile_character(sources, air_text, policy, fighter_id, visual_id, *, source_domain=None):
    if source_domain is None and getattr(sources,'_archive_common',None) is not None:
        raise ValueError('external common states require the unified source domain')
    if source_domain is not None:
        from .whole_registry import compile_registered_character
        return compile_registered_character(sources, air_text, policy, source_domain, fighter_id, visual_id)
    if not re.fullmatch(r'[A-Za-z][A-Za-z0-9_-]*', fighter_id):
        raise ValueError('invalid fighter ID')
    if not re.fullmatch(r'[a-z0-9_-]+', visual_id):
        raise ValueError('invalid visual ID')
    report = {'format': 1, 'fighterId': fighter_id, 'sourceFiles': {}, 'gaps': [],
              'convertedStates': [], 'policyFieldsUsed': sorted(policy), 'releaseAccepted': False}
    def gap(file, section, field, expression, reason):
        if isinstance(reason,KeyError):reason='missing required source/configuration item: '+str(reason.args[0])
        report['gaps'].append({'file': file, 'line': section.line, 'section': section.title,
                               'field': field, 'expression': expression, 'reason': str(reason)})
    all_sections, states, commands, routes = [], {}, {}, []
    for file, text in sources.items():
        report['sourceFiles'][file] = hashlib.sha256(text.encode('utf-8')).hexdigest()
        owner = None
        for section in read_sections(text):
            all_sections.append((file, section))
            match = re.fullmatch(r'statedef\s+(-?\d+)', section.title)
            if match:
                owner = int(match[1])
                if owner >= 0:
                    if owner in states:
                        gap(file, section, 'statedef', str(owner), 'duplicate state; first definition retained')
                        owner = None
                    else: states[owner] = (file, section, [])
            elif section.title.startswith('state ') and owner is not None:
                if owner >= 0: states[owner][2].append(section)
                else: routes.append((file, section))
    actions, diagnostics = parse_air(air_text)
    actions = {a['action']: a for a in actions}
    for reason in diagnostics:
        report['gaps'].append({'file': 'AIR', 'line': None, 'field': 'AIR', 'expression': '', 'reason': reason})
    for file, section in all_sections:
        if section.title != 'command': continue
        try:
            row = fields(section)
            unsupported = set(row) - {'name', 'command', 'time', 'buffer.time'}
            if unsupported: raise ValueError('unmapped CMD fields: ' + ','.join(sorted(unsupported)))
            name = row['name'].strip('"')
            if name in commands: raise ValueError('duplicate command name needs alias translation: ' + name)
            item = command(row['command'], policy['buttons'])
            item.update(commandId=name, maxSequenceFrames=integer(row.get('time', '15')), priority=len(item['directions']))
            if row.get('buffer.time', '1') != '1':
                gap(file, section, 'buffer.time', row['buffer.time'], 'source latch differs from NewKOF action preinput; not silently copied')
            commands[name] = item
        except (ValueError, KeyError, SyntaxError, ZeroDivisionError) as error:
            gap(file, section, 'command', str(section.entries), error)
    fighter = deepcopy(policy['fighter'])
    fighter.update(schemaVersion=2, fighterId=fighter_id, displayName=policy.get('displayName', fighter_id),
                   useCommandPriority=True, commands=[], moves=[])
    binding = deepcopy(policy.get('binding', {'schemaVersion': 2, 'scale': 1, 'fallback': None, 'clips': {}, 'states': {}}))
    binding.update(visualId=visual_id, moves={}, moveSounds={}, effects={})
    compiled = {}
    state_issues = {}
    automatic=[]
    # Convert directly supported movement constants once per character. Optional
    # NewKOF mechanics (small hop, friction, pre-jump rules) remain explicit policy.
    movement_keys={('velocity','walk.fwd'):('walkForwardSpeed',False,0),
                   ('velocity','walk.back'):('walkBackwardSpeed',True,0),
                   ('velocity','jump.neu'):('highJumpInitialVelocity',True,1),
                   ('velocity','jump.fwd'):('horizontalJumpSpeed',True,0),
                   ('movement','yaccel'):('jumpGravity',False,0)}
    seen_constants={}
    for file,section in all_sections:
        if section.title not in ('velocity','movement','data','size'):continue
        for key,value in section.entries:
            constant_id=(section.title,key)
            if constant_id in seen_constants:
                if seen_constants[constant_id]!=value:gap(file,section,key,value,'conflicting character constant definition')
                continue
            seen_constants[constant_id]=value
            mapped=movement_keys.get((section.title,key))
            if mapped:
                try:
                    field,absolute,index=mapped;v=number(value.split(',')[index])
                    fighter['movement'][field]=frac(abs(v) if absolute else v)
                except (ValueError,IndexError,SyntaxError,ZeroDivisionError) as error:gap(file,section,key,value,error)
            elif section.title=='size' and key in ('ground.front','ground.back','air.front','air.back'):
                try:
                    family,side=key.split('.');fighter.setdefault(family+'BodyWidths',{})[side]=frac(number(value))
                except (ValueError,SyntaxError,ZeroDivisionError) as error:gap(file,section,key,value,error)
            else:gap(file,section,key,value,'unmapped character constant; retained in report, not replaced with an inferred value')

    def tick(section, action, total):
        values = [v.replace(' ', '').lower() for k, v in section.entries if k.startswith('trigger')]
        if len(values) != 1: raise ValueError('multiple trigger groups need boolean expression translation')
        value = values[0]
        if value == '1': return 0
        match = re.fullmatch(r'time=(\d+)', value)
        if match: return int(match[1])
        match = re.fullmatch(r'time>=(\d+)', value)
        if match and fields(section).get('persistent')=='0':return int(match[1])
        match = re.fullmatch(r'animelem=(\d+)', value)
        if match and 1 <= int(match[1]) <= len(action['frames']):
            return sum(f['time'] for f in action['frames'][:int(match[1])-1])
        if value == 'animtime=0': return total
        raise ValueError('unmapped timing/condition: ' + value)

    for number_, (file, header, controllers) in states.items():
        start_gaps = len(report['gaps'])
        try:
            head = fields(header)
            known_header = {'type', 'movetype', 'physics', 'anim', 'ctrl', 'velset', 'poweradd'}
            for key in set(head) - known_header: gap(file, header, key, head[key], 'unmapped state property')
            action_id = integer(head['anim'])
            action = actions[action_id]
            if not action['frames'] or action.get('loop_start') is not None or any(f['time'] <= 0 for f in action['frames']):
                raise ValueError('state needs finite positive AIR durations; no invented hold duration')
            total = sum(f['time'] for f in action['frames'])
            if total > 3600: raise ValueError('AIR exceeds supported move length')
            boxes = {n: collision_boxes(action, n, normalize_edges=True) for n in (1, 2)}
            durations = [f['time'] for f in action['frames']]
            attack_rows, steps, sounds, effects, transitions, projectile_rows = [], [], [], [], [], []
            velocity = [Fraction(0), Fraction(0)]
            gravity = Fraction(0)
            velocity_events = {}
            gain = integer(head.get('poweradd', '0'))
            if head.get('ctrl','0')!='0': raise ValueError('state returns control early; requires controlReturnsAt translation')
            if 'velset' in head: velocity = [number(v) for v in head['velset'].split(',')]
            if len(velocity) != 2: raise ValueError('velset requires two components')
            for controller in controllers:
                try:
                    row = fields(controller)
                    kind = row['type'].lower()
                    at = tick(controller, action, total)
                    constant_trigger=any(k.startswith('trigger') and v.strip()=='1' for k,v in controller.entries)
                    if constant_trigger and kind!='null' and row.get('persistent','1')!='0':
                        raise ValueError('repeated per-tick controller requires a repeated schedule; not converted to a one-shot')
                    if row.get('persistent','1') not in ('0','1') or row.get('ignorehitpause','0')!='0':
                        raise ValueError('controller persistence or hitpause execution requires explicit translation')
                    if not 0 <= at <= total: raise ValueError('controller outside AIR duration')
                    metadata = {'type','persistent','ignorehitpause', *[k for k in row if k.startswith('trigger')]}
                    supported = {
                        'hitdef': {'attr','damage','guardflag','hitflag','pausetime','guard.pausetime','ground.hittime','guard.hittime','ground.velocity','guard.velocity','air.velocity','getpower','givepower','fall','animtype'},
                        'velset': {'x','y'}, 'veladd': {'x','y'}, 'posadd': {'x','y'},
                        'gravity': set(), 'playsnd': {'value','channel'},
                        'changestate': {'value','ctrl'}, 'explod': {'anim','pos','bindtime','sprpriority','removetime'},
                        'null': set(),
                    }
                    supported['projectile']=supported['hitdef']|{'projid','projanim','projremovetime','projhits','projremove','velocity','offset','edgebound'}
                    if kind not in supported: raise ValueError('unmapped controller: ' + kind)
                    unknown = set(row) - supported[kind] - metadata
                    if unknown: raise ValueError('unmapped controller fields: ' + ','.join(sorted(unknown)))
                    if kind == 'hitdef': attack_rows.append((at,row,controller))
                    elif kind == 'projectile':projectile_rows.append((at,row,controller,supported['hitdef']))
                    elif kind in ('velset','veladd'):
                        if at in velocity_events: raise ValueError('multiple velocity controllers in one tick need ordering translation')
                        velocity_events[at] = (kind, {key: number(row[key]) for key in ('x','y') if key in row})
                    elif kind == 'posadd':
                        if number(row.get('y','0')): raise ValueError('vertical position requires airMotion translation')
                        steps.append({'frame':at,'x':frac(number(row.get('x','0')))})
                    elif kind == 'gravity':
                        raise ValueError('per-tick gravity trigger requires airMotion translation')
                    elif kind == 'playsnd':
                        match = re.fullmatch(r'[sS]?(\d+)\s*,\s*(\d+)',row['value'])
                        if not match: raise ValueError('dynamic/common sound reference')
                        sounds.append({'tick':at,'original':f'{match[1]},{match[2]}',
                            'sound':f'res://data/characters/{visual_id}/sounds/{match[1]}-{match[2]}.wav'})
                    elif kind == 'explod':
                        anim=integer(row['anim']);pos=[number(v) for v in row.get('pos','0,0').split(',')]
                        if anim not in actions: raise ValueError('effect AIR missing')
                        clip=f'effect_{anim}';binding['clips'][clip]={'action':anim,'clock':'move','loop':False}
                        if integer(row.get('bindtime','0')) not in (0,-1): raise ValueError('finite Explod binding duration needs translation')
                        if 'removetime' in row and integer(row['removetime']) != -2: raise ValueError('effect lifetime differs from AIR')
                        if len(pos)!=2 or any(x.denominator!=1 for x in pos): raise ValueError('effect offset requires integer coordinates')
                        effect_duration=sum(f['time'] for f in actions[anim]['frames'])
                        if any(f['time']<=0 for f in actions[anim]['frames']) or not 1<=effect_duration<=600: raise ValueError('effect needs finite AIR duration')
                        if row.get('bindtime')=='-1' and at+effect_duration>total:raise ValueError('effect follows across a state boundary; needs persistent owner binding translation')
                        effects.append({'tick':at,'clip':clip,'offsetX':int(pos[0]),'offsetY':int(pos[1]),
                                        'duration':effect_duration,'followOwner':row.get('bindtime')=='-1','layer':integer(row.get('sprpriority','0'))})
                    elif kind == 'changestate': transitions.append((at,integer(row['value']),controller))
                except (ValueError, KeyError, SyntaxError, ZeroDivisionError) as error:
                    gap(file, controller, 'controller', str(controller.entries), error)
            # Exact AIR boxes and per-tick displacement, never sprite-size heuristics.
            hurt = []
            for i,duration in enumerate(durations):
                hurt.append({'frames':duration,'boxes':[rectangle(b) for b in boxes[2][i]]})
            flat = [frame for i,duration in enumerate(durations) for frame in [i]*duration]
            attack_ticks = [t for t,i in enumerate(flat) if boxes[1][i] and any(at<=t for at,_,_ in attack_rows)]
            active_ticks=sorted(set(attack_ticks)|{at for at,_,_,_ in projectile_rows})
            first,last = (active_ticks[0],active_ticks[-1]) if active_ticks else (0,-1)
            move_id = f'{fighter_id}State{number_}'
            move = {'moveId':move_id,'commandId':move_id,'displayName':f'State {number_}',
                    'allowedFrom':{'S':'Standing','C':'Crouching','A':'Airborne'}[head['type'].upper()],
                    'startupFrames':first,'activeFrames':last-first+1,'recoveryFrames':total-last-1,
                    'attacks':[],'throws':[],'projectiles':[],'cancels':[],'hurtboxTimeline':hurt,
                    'powerGainOnStart':max(0,gain)}
            if gain<0:move['powerCost']=-gain
            if head.get('physics','N').upper() != 'N':
                raise ValueError('automatic source physics requires explicit friction/gravity integration')
            for t in range(total):
                if t in velocity_events:
                    kind,event = velocity_events[t]
                    for i,key in enumerate(('x','y')):
                        if key in event: velocity[i] = event[key] if kind=='velset' else velocity[i]+event[key]
                if velocity[1]: raise ValueError('vertical velocity requires airMotion translation')
                if velocity[0]: steps.append({'frame':t,'x':frac(velocity[0])})
            if steps:
                combined={}
                for step in steps:
                    value=step['x'];combined[step['frame']]=combined.get(step['frame'],Fraction(0))+Fraction(value['numerator'],value['denominator'])
                move['positionSteps']=[{'frame':t,'x':frac(x)} for t,x in sorted(combined.items())]
            for t in attack_ticks:
                _,(at,row,controller) = max(((i,v) for i,v in enumerate(attack_rows) if v[0]<=t),key=lambda pair:(pair[1][0],pair[0]))
                attr = row.get('attr','').split(',')[-1].strip().upper()
                if attr not in ('NA','SA','HA'): raise ValueError('unmapped attack kind: '+attr)
                guard = row['guardflag'].upper()
                height = {'MA':'Mid','HA':'High','LA':'Low','M':'Mid','H':'High','L':'Low'}.get(guard)
                if height is None: raise ValueError('unmapped guard flags: '+guard)
                if row.get('hitflag','MAF').upper() != 'MAF': raise ValueError('hitflag eligibility requires mapping')
                if row.get('fall','0') != '0' or 'air.velocity' in row:
                    raise ValueError('air launch/fall requires launchReaction translation')
                if row.get('animtype','light').lower() not in ('light','medium','hard'):
                    raise ValueError('unmapped hit animation')
                if row.get('animtype','light').lower()=='medium': raise ValueError('medium reaction needs explicit mechanism mapping')
                damage = [integer(v) for v in row.get('damage','0,0').split(',')]
                if len(damage) not in (1,2) or any(d<0 for d in damage):raise ValueError('unsupported damage tuple')
                pause = [integer(v) for v in row.get('pausetime','0,0').split(',')]
                blockpause = [integer(v) for v in row.get('guard.pausetime',row.get('pausetime','0,0')).split(',')]
                if len(pause)!=2 or len(blockpause)!=2: raise ValueError('pause needs two values')
                hit_time=integer(row.get('ground.hittime','0'));guard_time=integer(row.get('guard.hittime',str(hit_time)))
                if min(hit_time,guard_time)<1:raise ValueError('zero native stun needs an explicit shared mechanism, not a one-tick clamp')
                knockback=number(row.get('ground.velocity','0'));guardback=number(row.get('guard.velocity','0'))
                if knockback>0 or guardback>0:raise ValueError('inward target velocity needs pull-motion translation')
                for box in boxes[1][flat[t]]:
                    a = deepcopy(policy['attack'])
                    left,top,right,bottom=box
                    a.update(offsetForward=frac(Fraction(left+right,2)),offsetUp=frac(Fraction(-top-bottom,2)),
                             halfWidth=frac(Fraction(abs(right-left),2)),halfHeight=frac(Fraction(abs(bottom-top),2)),
                             firstActiveFrame=t-first,lastActiveFrame=t-first,damage=damage[0],guardDamage=damage[1] if len(damage)>1 else 0,
                             height=height,hitstunFrames=hit_time,blockstunFrames=guard_time,
                             groundHitReaction='Heavy' if row.get('animtype','light').lower()=='hard' else 'Light',
                             groundGuardOnly='A' not in guard,rejectsLyingTargets=True,
                             groundKnockback=frac(-knockback),blockKnockback=frac(-guardback),
                             contactGroup=attack_rows.index((at,row,controller))+1,
                             hitstopByOutcome={'hit':{'attackerFrames':pause[0],'defenderFrames':pause[1]},
                                               'block':{'attackerFrames':blockpause[0],'defenderFrames':blockpause[1]}})
                    for source,prefix in [('getpower','getPower'),('givepower','givePower')]:
                        if source in row:powers=[integer(v) for v in row[source].split(',')]
                        else:
                            multiplier=policy.get('lifeToPowerMultipliers',{}).get('attack' if source=='getpower' else 'getHit')
                            if multiplier is None:raise ValueError('missing source game configuration for default '+source)
                            powers=[int(damage[0]*number(str(multiplier)))]
                        if len(powers)==1:powers.append(powers[0]//2)
                        if len(powers)!=2: raise ValueError('power needs hit and optional guard values')
                        a[prefix+'Hit'],a[prefix+'Guard']=powers
                    move['attacks'].append(a)
                if attr=='NA': move['actionBufferFrames']=11
                elif attr=='SA': move['actionBufferFrames']=5
            for at,row,controller,hit_fields in projectile_rows:
                try:
                    anim=integer(row['projanim']);pid=integer(row['projid']);lifetime=integer(row['projremovetime'])
                    if row.get('projhits','1')!='1' or row.get('projremove','1')!='1':raise ValueError('multi-contact projectile requires contact-reset translation')
                    projectile_action=actions[anim]
                    if any(f['time']<=0 for f in projectile_action['frames']) or lifetime!=sum(f['time'] for f in projectile_action['frames']):
                        raise ValueError('projectile lifetime/AIR loop requires extended entity timeline translation')
                    maximum=policy.get('projectileMaxAlive')
                    if type(maximum) is not int:raise ValueError('explicit shared projectileMaxAlive policy required; no inferred concurrency cap')
                    hit_values={k:v for k,v in row.items() if k in hit_fields}
                    attr=hit_values.get('attr','').split(',')[-1].strip().upper()
                    if attr not in ('NP','SP','HP'):raise ValueError('projectile attr requires NP/SP/HP')
                    hit_values['attr']=hit_values['attr'].rsplit(',',1)[0]+', '+attr[0]+'A'
                    hit_source='\n'.join(k+'='+v for k,v in hit_values.items())
                    button=next(iter(policy['buttons']))
                    payload=f'''[Command]
name="payload"
command={button}
time=1
[Statedef -1]
[State -1, entry]
type=ChangeState
triggerall=command="payload"
trigger1=ctrl
trigger1=statetype=S
value={anim}
[Statedef {anim}]
type=S
physics=N
anim={anim}
ctrl=0
[State {anim}, hit]
type=HitDef
trigger1=time=0
{hit_source}
[State {anim}, end]
type=ChangeState
trigger1=animtime=0
value=0
'''
                    generated,_,payload_report=compile_character({'projectile-payload':payload},air_text,policy,fighter_id+'Payload',visual_id)
                    if payload_report['gaps']:raise ValueError('projectile payload: '+payload_report['gaps'][0]['reason'])
                    attacks=generated['moves'][0]['attacks']
                    if not attacks:raise ValueError('projectile has no executable Clsn1')
                    if any(a['hitstopByOutcome'][outcome]['attackerFrames']!=0 for a in attacks for outcome in ('hit','block')):
                        raise ValueError('projectile entity/owner pause requires a separate mechanism; this subset needs zero attacker pause')
                    velocity=[number(x) for x in row['velocity'].split(',')]
                    offset=[number(x) for x in row.get('offset','0,0').split(',')]
                    if len(velocity)!=2 or len(offset)!=2:raise ValueError('projectile vectors require two components')
                    if not 0<=velocity[0]<=64 or abs(velocity[1])>64 or not 1<=lifetime<=1200 or not 1<=maximum<=8:
                        raise ValueError('projectile exceeds NewKOF entity bounds')
                    hit=deepcopy(attacks[0]);hit.update(offsetForward=frac(offset[0]),offsetUp=frac(-offset[1]),firstActiveFrame=0,lastActiveFrame=0,contactGroup=0)
                    # The entity's header uses the legacy symmetric field; the
                    # timeline spans below carry actual hit/guard defender pauses.
                    hit['hitstopFrames']=hit.pop('hitstopByOutcome')['hit']['defenderFrames']
                    flat_projectile=[i for i,f in enumerate(projectile_action['frames']) for _ in range(f['time'])]
                    local_boxes=collision_boxes(projectile_action,1,normalize_edges=True)
                    # Core uses the first span for native spawn-tick contact and
                    # starts explicit entity ages at 1. Preserve that contract;
                    # never shift the source animation by one tick to make it fit.
                    if len(flat_projectile)<2 or not local_boxes[flat_projectile[0]] or local_boxes[flat_projectile[0]]!=local_boxes[flat_projectile[1]]:
                        raise ValueError('distinct spawn/age-one hitboxes require a spawn-span mechanism')
                    if any(len(boxes)>1 for boxes in local_boxes):raise ValueError('multiple simultaneous entity boxes require union-box support')
                    spans=[]
                    for age,i in enumerate(flat_projectile):
                        if age==0 or not local_boxes[i]:continue
                        payload_attack=next((a for a in attacks if a['firstActiveFrame']==age-generated['moves'][0]['startupFrames']),None)
                        if payload_attack is None:raise ValueError('projectile collision payload clock mismatch')
                        entity_hit=deepcopy(payload_attack);entity_hit['contactGroup']=0
                        for box in local_boxes[i]:spans.append({'firstFrame':age,'lastFrame':age,'localHitbox':rectangle(box),'hit':entity_hit,
                            'guardDamage':entity_hit.get('guardDamage',0),'contactOnEdge':False})
                    type_id=f'{fighter_id}Projectile{pid}'
                    move['projectiles'].append({'projectileTypeId':type_id,'hit':hit,'speedX':frac(velocity[0]),'speedY':frac(-velocity[1]),
                        'lifetimeFrames':lifetime,'maxAlive':maximum,'spawnAtActiveFrame':at-first,'edgeBound':frac(number(row['edgebound'])),
                        'timeline':{'movementFrames':lifetime,'hitSpans':spans,'contactOnSpawnFrame':True,'removeAfterFirstContact':True}})
                    binding['clips']['projectile_'+type_id]={'action':anim,'loop':False,'offsetX':0,'offsetY':0}
                    attr=row.get('attr','').split(',')[-1].strip().upper()
                    if attr=='NP':move['actionBufferFrames']=11
                    elif attr=='SP':move['actionBufferFrames']=5
                except (ValueError,KeyError,IndexError,SyntaxError,ZeroDivisionError) as error:
                    gap(file,controller,'projectile',str(controller.entries),error)
            for at,target,controller in transitions:
                if target==0 and at==total: continue
                if target not in states: raise ValueError(f'missing transition state {target}')
                if at>=total:raise ValueError('non-neutral transition at AIR termination needs explicit boundary translation')
                automatic.append((number_,target,at,file,controller))
            compiled[number_] = move
            clip=f'state_{number_}';binding['clips'][clip]={'action':action_id,'clock':'move','loop':False}
            binding['moves'][move_id]={p:clip for p in ('Startup','Active','Recovery')}
            if sounds: binding['moveSounds'][move_id]=sounds
            if effects: binding['effects'][move_id]=effects
        except (ValueError, KeyError, SyntaxError, ZeroDivisionError) as error:
            gap(file,header,'state',str(number_),error)
        state_issues[number_] = len(report['gaps'])-start_gaps
    pending_cancels=[]
    source_command_ids={}
    def include(state_no,command_name,priority,neutral):
        candidate=compiled[state_no]
        existing=next((m for m in fighter['moves'] if m['moveId']==candidate['moveId']),None)
        c=deepcopy(commands[command_name]);c['priority']=priority
        shared=source_command_ids.get(command_name)
        if existing:
            if shared is not None and shared!=existing['commandId']:
                raise ValueError('shared command/alternate-route alias graph requires explicit mapping')
            c['aliasOf']=existing['commandId'];c['commandId']=existing['commandId']+'Alias'+str(priority)
            if neutral:
                existing.pop('isFollowUp',None)
                if 'actionBufferFrames' in candidate:existing['actionBufferFrames']=candidate['actionBufferFrames']
        else:
            existing=deepcopy(candidate);c['commandId']=existing['commandId']=shared or existing['moveId']+'Command'
            if not neutral:existing.update(isFollowUp=True,actionBufferFrames=0)
            fighter['moves'].append(existing)
            report['convertedStates'].append({'state':state_no,'moveId':existing['moveId'],'gaps':state_issues[state_no]})
        if shared is None and not any(all(v.get(k)==c.get(k) for k in ('directions','buttons','chargeHoldFrames')) and
                   (v['commandId']==existing['commandId'] or v.get('aliasOf')==existing['commandId']) for v in fighter['commands']):
            fighter['commands'].append(c)
            source_command_ids[command_name]=c['commandId']
        return existing

    for route_index,(file,section) in enumerate(routes):
        try:
            row=fields(section)
            if row.get('type','').lower()=='null': continue
            if row.get('type','').lower()!='changestate': raise ValueError('unmapped global controller')
            target=integer(row['value'])
            if target not in compiled: raise ValueError('route target state not compiled')
            values=[v.strip() for k,v in section.entries if k.startswith('trigger')]
            if any(k.startswith('trigger') and k not in ('triggerall','trigger1') for k,_ in section.entries):
                raise ValueError('alternative trigger groups need boolean route translation')
            if set(row)-{'type','value',*[k for k in row if k.startswith('trigger')]}:
                raise ValueError('unmapped entry controller fields')
            cmd=[re.fullmatch(r'command\s*=\s*"([^"]+)"',v,re.I) for v in values]
            names=[m[1] for m in cmd if m]
            if len(names)!=1 or names[0] not in commands: raise ValueError('route requires exactly one parsed command')
            allowed=[];minimum_power=None;source_state=None;confirm=None;first_tick=None;last_tick=None
            for value in values:
                if re.fullmatch(r'command\s*=.*',value,re.I) or value.lower()=='ctrl':continue
                match=re.fullmatch(r'statetype\s*=\s*([SCA])',value,re.I)
                if match:allowed.append({'S':'Standing','C':'Crouching','A':'Airborne'}[match[1].upper()]);continue
                match=re.fullmatch(r'power\s*>=\s*(\d+)',value,re.I)
                if match:minimum_power=int(match[1]);continue
                match=re.fullmatch(r'stateno\s*=\s*(\d+)',value,re.I)
                if match:source_state=int(match[1]);continue
                match=re.fullmatch(r'time\s*(>=|<=)\s*(\d+)',value,re.I)
                if match:
                    if match[1]=='>=':first_tick=int(match[2])
                    else:last_tick=int(match[2])
                    continue
                if value.lower() in ('movehit','moveguarded','movecontact'):confirm=value.lower();continue
                raise ValueError('unmapped entry/cancel condition: '+value)
            neutral='ctrl' in [v.lower() for v in values]
            if not neutral and source_state is None:raise ValueError('route without ctrl requires an explicit source state')
            if neutral and (source_state is not None or confirm is not None):raise ValueError('mixed ctrl/cancel conditions require mapping')
            if minimum_power is not None and minimum_power!=compiled[target].get('powerCost',0):
                raise ValueError('power eligibility differs from actual source power deduction; no inferred cost')
            if not neutral and source_state not in compiled:raise ValueError('cancel source not compiled')
            move=include(target,names[0],len(routes)-route_index,neutral)
            if allowed and neutral:move['allowedFrom']=','.join(allowed)
            elif allowed and not neutral:raise ValueError('stance-filtered cancel requires standingInputOnly mapping')
            if not neutral:
                source_move=compiled[source_state];length=sum(source_move[k] for k in ('startupFrames','activeFrames','recoveryFrames'))
                first_tick=source_move['startupFrames'] if first_tick is None else first_tick
                last_tick=length-1 if last_tick is None else last_tick
                if not source_move['startupFrames']<=first_tick<=last_tick<length:raise ValueError('cancel window crosses unsupported startup or move bounds')
                pending_cancels.append((file,section,source_state,{'targetMoveId':move['moveId'],
                    'windowFirstFrame':first_tick,'windowLastFrame':last_tick,'phases':'Active,Recovery',
                    'requiresHitConfirm':confirm in ('movehit','movecontact'),
                    'requiresBlockConfirm':confirm in ('moveguarded','movecontact'),'allowWhiff':confirm is None,
                    'allowSameMove':source_state==target}))
        except (ValueError,KeyError,SyntaxError,ZeroDivisionError) as error:
            gap(file,section,'route',str(section.entries),error)
    for file,section,state_no,cancel in pending_cancels:
        origin=next((m for m in fighter['moves'] if m['moveId']==compiled[state_no]['moveId']),None)
        if origin is None:gap(file,section,'stateno',str(state_no),'cancel source has no complete entry route')
        else:origin['cancels'].append(cancel)
    pending=list(automatic)
    while pending:
        progressed=False
        for transition in list(pending):
            state_no,target,at,file,section=transition
            origin=next((m for m in fighter['moves'] if m['moveId']==compiled.get(state_no,{}).get('moveId')),None)
            if origin is None:continue
            pending.remove(transition);progressed=True
            if target not in compiled or 'contactTransition' in origin:
                gap(file,section,'value',str(target),'uncompiled or competing automatic transition');continue
            destination=next((m for m in fighter['moves'] if m['moveId']==compiled[target]['moveId']),None)
            if destination is None:
                destination=deepcopy(compiled[target]);destination.update(commandId=origin['commandId'],isFollowUp=True,actionBufferFrames=0)
                fighter['moves'].append(destination)
                report['convertedStates'].append({'state':target,'moveId':destination['moveId'],'gaps':state_issues[target]})
            origin['contactTransition']={'targetMoveId':destination['moveId'],'earliestTick':at,'latestTick':at,'whiffTick':at}
        if not progressed:
            for state_no,target,at,file,section in pending:gap(file,section,'value',str(target),'automatic chain has no compiled root entry')
            break
    report['unroutedStates']=sorted(set(states)-{v['state'] for v in report['convertedStates']})
    report['status']='incomplete' if report['gaps'] or report['unroutedStates'] else 'converted-pending-runtime-validation'
    return fighter,binding,report


def apply_archive_gaps(fighter, binding, report, missing):
    """An unseen DEF file may redefine globals/routes/dependencies: don't install partial links."""
    if not missing:
        return
    report['gaps'].extend(missing)
    report['status']='incomplete'
    if 'coverage' not in report:
        return  # preserve legacy partial audit semantics
    report['coverage']['dependencyClosed']=[]
    report['unroutedStates']=list(report['coverage']['parsed'])
    report.update(convertedStates=[],installedInFighter=[])
    fighter.update(moves=[],commands=[])
    if 'constantOnHitDefense' in report:
        fighter.pop('hitDefOnHitDefenseMultiplier',None)
        report['constantOnHitDefense']['finalLinked']=False
    if 'constantNoAirGuard' in report:
        fighter['movement'].pop('noAirGuard',None)
        report['constantNoAirGuard']['finalLinked']=False
    # Archive/resource failures invalidate a complete-corpus certificate even
    # when the source-only registry previously proved its local projection.
    report.get('rootNeutralCoverage',{}).pop('provedPresentationNoOp',None)
    if fighter.pop('sourceNeutral',None) is not None:
        r=report['rootNeutralCoverage']
        r['dependencyClosed']=r['finalLinked']=[]
        binding['clips']={k:v for k,v in binding['clips'].items() if not k.startswith('sourceNeutral_')}
    report.pop('sourceObjectPlan',None)
    if 'nativeCommon' in report:
        from .common_root import revoke
        revoke(report)
    for product in report.get('objectBirthProducts',()):
        product.update(birthDependencyClosed=False,finalLinked=False)
    if 'nativePositiveEntryCoverage' in report:report['nativePositiveEntryCoverage'].update(dependencyClosed=False,finalLinked=False)
    if 'rootIdentityCoverage' in report:report['rootIdentityCoverage'].update(dependencyClosed=False,finalLinked=False)
    if 'rootPaletteCoverage' in report:report['rootPaletteCoverage'].update(dependencyClosed=False,finalLinked=False,intraArchiveDependencyClosed=False)
    if 'winnerOutroLifecycle' in report:report['winnerOutroLifecycle']['finalLinked']=False
    if 'objectGraph' in report:report['objectGraph']['unresolved'].extend(missing)
    if 'objectComponents' in report:
        for graph in report['objectComponents']['components']:
            graph.update(dependencyClosed=False,finalLinked=False,archiveBlocked=True)
    for stage in ('linked','objectDependencyClosed'):
        if stage in report['coverage']:report['coverage'][stage]=[]
    for row in report['states']:
        row['closed']=False
    if report.get('rootIdentityPairing')=='required-at-roster-load':
        for k in ('intraArchiveRootClosed','intraArchiveObjectClosed'):report['coverage'][k]=[]
        if 'rootNeutralCoverage' in report:report['rootNeutralCoverage']['intraArchiveDependencyClosed']=[]
        if 'nativePositiveEntryCoverage' in report:report['nativePositiveEntryCoverage']['intraArchiveDependencyClosed']=False
        for row in [*report['states'],*report.get('routes',())]:
            row.update(closed=False,intraArchiveClosed=False)
        for component in report.get('objectComponents',{}).get('components',()):
            component['intraArchiveDependencyClosed']=False
    binding.update(moves={},moveSounds={},effects={})
    from .phase_coverage import record
    record(report)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--source',type=Path,action='append',help='authorized CNS/CMD; repeat for every DEF dependency')
    p.add_argument('--air',type=Path);p.add_argument('--policy',type=Path,required=True)
    p.add_argument('--archive',type=Path,help='authorized ZIP; follows CNS/CMD/ST/AIR references in DEF automatically')
    p.add_argument('--def-file',help='unique DEF suffix inside archive')
    p.add_argument('--fighter-id',required=True);p.add_argument('--visual-id',required=True)
    p.add_argument('--output',type=Path,required=True)
    p.add_argument('--ikemen-root',type=Path,help='explicit pinned source tree for missing common1.cns and its real ZSS alternate')
    p.add_argument('--act-selection',action='append',help='resolved external ACT slot 1..12, or def-default for an authored unoccupied default')
    p.add_argument('--act-occupied',action='append',choices=[str(i) for i in range(1,13)],default=[],help='already occupied slots for the same character in the default selection only')
    p.add_argument('--load-resources',action='store_true',help='decode and verify all whole-character resources from the same DEF archive')
    p.add_argument('--emit-source-ir',action='store_true',help='retain inert AST, source locations and all controller dependencies in the private output')
    p.add_argument('--action-bank-engine',type=Path,help='emit the positive root action program from a pinned engine and authorized DEF')
    p.add_argument('--projectile-clash-boxes',type=Path,help='optional bound projectile clash authoring JSON; absent cells retain native Clsn2')
    p.add_argument('--projectile-reflection',type=Path,help='optional bound NewKOF projectile reflection/reflectable flags, never inferred from native P')
    p.add_argument('--collision-layers',type=Path,help='optional bound throw, guard, guard-point and reversal rectangles for each AIR element')
    p.add_argument('--source-domain', type=Path, help='character-level native terminals and entry poses; use the unified capability registry')
    p.add_argument('--admitted-routes',choices=['diagnose','compile'],help='identify isolated runtime proof profiles; optionally compile their private packages')
    p.add_argument('--route-engine',type=Path,help='pinned runtime engine for admitted route package compilation')
    p.add_argument('--receiver-archive',type=Path,help='explicit receiver archive for ordered runtime route profile; static coverage remains issuer-local')
    p.add_argument('--command-bank-engine',type=Path,help='emit the source-native command bank from a pinned engine and authorized DEF; does not admit routes')
    p.add_argument('--ordered-selection',action='store_true',help='emit the authored root state -1 selector; requires --command-bank-engine; does not admit battle')
    p.add_argument('--ordered-negative',action='store_true',help='emit author-owned legacy -3/-2 phases; requires --command-bank-engine; no battle admission')
    p.add_argument('--command-bank-common',action='store_true',help='also append the pinned default engine common.cmd')
    a=p.parse_args()
    if a.projectile_clash_boxes and not a.action_bank_engine:p.error('--projectile-clash-boxes requires --action-bank-engine')
    if a.projectile_reflection and not a.action_bank_engine:p.error('--projectile-reflection requires --action-bank-engine')
    if a.collision_layers and not a.action_bank_engine:p.error('--collision-layers requires --action-bank-engine')
    if a.ordered_selection and not a.command_bank_engine:p.error('--ordered-selection requires --command-bank-engine')
    if a.ordered_negative and not a.command_bank_engine:p.error('--ordered-negative requires --command-bank-engine')
    if a.command_bank_common and not a.command_bank_engine:p.error('--command-bank-common requires --command-bank-engine')
    if a.command_bank_engine:
        from .admitted_route import ROOT as repository_root
        if not (a.archive and a.source_domain) or a.output.resolve().is_relative_to(repository_root):
            p.error('command bank export requires an authorized archive, unified domain and private output')
    if a.receiver_archive and not (a.archive and a.admitted_routes):p.error('--receiver-archive requires --archive and --admitted-routes')
    if a.action_bank_engine:
        from .admitted_route import ROOT as repository_root
        if not (a.archive and a.source_domain) or a.output.resolve().is_relative_to(repository_root):
            p.error('action bank export requires an authorized archive, unified domain and private output')
    if a.admitted_routes:
        from .admitted_route import ROOT as repository_root
        if not a.source_domain:p.error('admitted route diagnosis requires the whole-character source domain')
        if a.output.resolve().is_relative_to(repository_root):p.error('admitted route diagnosis requires private output outside the repository')
        if a.admitted_routes=='compile' and (not a.archive or not a.route_engine):
            p.error('route package compilation requires an authorized archive and --route-engine')
    if a.route_engine and a.admitted_routes!='compile':p.error('--route-engine requires --admitted-routes compile')
    if a.output.exists():p.error('output must be new; official configurations are never overwritten')
    if bool(a.archive)==bool(a.source) or (not a.archive and a.air is None):p.error('choose archive or source files plus AIR')
    if a.load_resources and not (a.archive and a.source_domain):p.error('resource closure requires an archive and the unified character domain')
    if a.ikemen_root is not None and not (a.archive and a.source_domain):p.error('external state resolution requires an archive and the unified source domain')
    if a.act_selection is not None:
        if len(a.act_selection)!=1:p.error('supply exactly one ACT selection')
        a.act_selection=a.act_selection[0]
    if a.act_selection is not None and not a.load_resources:p.error('ACT selection requires the unified archive resource decode')
    a.act_occupied=[int(n) for n in a.act_occupied]
    if a.act_occupied and a.act_selection!='def-default':
        p.error('ACT occupied slots apply only to def-default and must be 1..12')
    policy=json.loads(decode(a.policy.read_bytes()))
    if a.archive:
        try:
            sources,air,missing,provenance=archive_inputs(a.archive,a.def_file,act_request=a.act_selection,act_occupied=a.act_occupied,ikemen_root=a.ikemen_root)
        except ValueError as error:
            if a.act_selection is None and a.ikemen_root is None:raise
            p.error(str(error))
    else:
        sources={str(path):decode(path.read_bytes()) for path in a.source};air=decode(a.air.read_bytes());missing=[]
        provenance={'inputByteSha256':{str(path):hashlib.sha256(path.read_bytes()).hexdigest() for path in [*a.source,a.air]}}
    domain = json.loads(decode(a.source_domain.read_bytes())) if a.source_domain else None
    f,b,r=compile_character(sources,air,policy,a.fighter_id,a.visual_id,source_domain=domain)
    if a.source_domain:
        r['sourceDomainSha256']=hashlib.sha256(a.source_domain.read_bytes()).hexdigest()
    r.update(provenance,policySha256=hashlib.sha256(a.policy.read_bytes()).hexdigest())
    if a.archive and a.source_domain:
        from .source_coordinates import coordinate_receipt
        r['sourceCoordinates']=coordinate_receipt(sources.source_info)
    apply_archive_gaps(f,b,r,missing)
    action_bank_wire=None
    if a.action_bank_engine:
        from .action_bank import compile_bank as compile_actions, encode as encode_actions, summary as action_summary, apply_projectile_clash_boxes, apply_projectile_reflection, apply_collision_layers
        try:
            actions=compile_actions(a.archive,a.action_bank_engine,a.def_file)
            if a.projectile_clash_boxes:
                actions=apply_projectile_clash_boxes(actions,json.loads(a.projectile_clash_boxes.read_bytes()))
            if a.projectile_reflection:
                actions=apply_projectile_reflection(actions,json.loads(a.projectile_reflection.read_bytes()))
            if a.collision_layers:
                actions=apply_collision_layers(actions,json.loads(a.collision_layers.read_bytes()))
            action_bank_wire=encode_actions(actions)
        except (ValueError,KeyError,OSError) as error:p.error(str(error))
        if actions['archive']!=provenance.get('zipSha256'):p.error('archive changed during action bank compilation')
        r['sourceActionBank']=dict(product='source-action-bank.json',sha256=hashlib.sha256(action_bank_wire).hexdigest(),
            definition=actions['definition'],definitionSource=actions['definitionSource'],
            runtime='SourceActionBank',commandSource=actions['commandSource'],selectionLinked=False,**action_summary(actions))
    from .source_ir import build_ir, summarize_gaps
    command_bank_wire=None
    selection_wire=None
    negative_wire=None
    if a.command_bank_engine:
        from .command_bank import compile_bank
        try:bank=compile_bank(a.archive,a.command_bank_engine,a.command_bank_common,a.def_file)
        except (ValueError,KeyError,OSError) as error:p.error(str(error))
        if bank['archive']!=provenance.get('zipSha256'):p.error('archive changed during command bank compilation')
        command_bank_wire=json.dumps(bank,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode()
        r['sourceCommandBank']=dict(product='source-command-bank.json',sha256=hashlib.sha256(command_bank_wire).hexdigest(),
            rows=len(bank['commands']),names=len({c['name'] for c in bank['commands']}),commonSource=bank['commonSource'],
            runtime='SourceCommandBank',stateRoutesLinked=False,battleAdmitted=False)
    if a.ordered_selection:
        from .ordered_selection import compile_selection
        try:selection=compile_selection(sources,air,command_bank_wire,provenance['zipSha256'])
        except (ValueError,KeyError,OSError) as error:p.error(str(error))
        selection_wire=json.dumps(selection,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode()
        r['sourceOrderedSelection']=dict(product='source-ordered-selection.json',sha256=hashlib.sha256(selection_wire).hexdigest(),
            rows=len(selection['controllers']),runtime='SourceOrderedSelection',stateExecutionLinked=False,battleAdmitted=False)
    if a.ordered_negative:
        from .ordered_selection import compile_negative
        try:
            negative_sources,negative_air=sources,air
            # For a legacy DEF missing only common1.cns, the same explicitly
            # selected engine proves the fallback's negative-state absence.
            # Do not implicitly enable the separate native common runtime.
            if sources.source_info.get('stateCompilerMembers') is None and not getattr(sources,'native_common',None):
                negative_sources,negative_air,negative_gaps,negative_prov=archive_inputs(a.archive,a.def_file,ikemen_root=a.command_bank_engine)
                if negative_gaps or negative_prov['zipSha256']!=provenance['zipSha256']:
                    raise ValueError('negative phase source changed or unresolved')
            negative=compile_negative(negative_sources,negative_air,command_bank_wire,provenance['zipSha256'])
        except (ValueError,KeyError,OSError) as error:p.error(str(error))
        negative_wire=json.dumps(negative,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode()
        r['sourceOrderedNegative']=dict(product='source-ordered-negative.json',sha256=hashlib.sha256(negative_wire).hexdigest(),
            rows=sum(len(p['controllers']) for p in negative['phases']),runtime='SourceOrderedNegative',stateExecutionLinked=False,battleAdmitted=False)
    unified_wire=None
    if all(w is not None for w in (command_bank_wire,selection_wire,negative_wire,action_bank_wire)):
        from .unified_root import compile_manifest
        try:unified=compile_manifest(command_bank_wire,selection_wire,negative_wire,action_bank_wire,provenance,root_identity=sources.root_identity)
        except (ValueError,KeyError,OSError) as error:p.error(str(error))
        unified_wire=json.dumps(unified,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode()
        r['sourceUnifiedRoot']=dict(product='source-unified-root.json',sha256=hashlib.sha256(unified_wire).hexdigest(),
            runtime='SourceUnifiedRootProgram',rootExecutionLinked=True,stateExecutionLinked=False,battleAdmitted=False)
    a.output.mkdir(parents=True)
    if unified_wire is not None:(a.output/'source-unified-root.json').write_bytes(unified_wire)
    if negative_wire is not None:(a.output/'source-ordered-negative.json').write_bytes(negative_wire)
    if selection_wire is not None:(a.output/'source-ordered-selection.json').write_bytes(selection_wire)
    if command_bank_wire is not None:(a.output/'source-command-bank.json').write_bytes(command_bank_wire)
    rejected_pair=r.get('targetStatePairing')=='rejected-source-domain'
    if action_bank_wire is not None:(a.output/'source-action-bank.json').write_bytes(action_bank_wire)
    if a.load_resources and (r.get('objectBirthProducts') or r.get('nativeCommon')) and r['gaps']:
        # The character-wide export cannot start until the upstream root
        # programs also close. Do not conflate that with a local asset error.
        r['resourceExport']='blocked-by-source'
    elif a.load_resources and not rejected_pair:
        from .component_assets import export
        try:export(a.archive,a.output/'visual',sources,provenance,f,b,r)
        except (ValueError,KeyError) as error:
            apply_archive_gaps(f,b,r,[{'file':'resources','line':None,'field':'resourceClosure','reason':str(error)}])
    r['gapSummary']=summarize_gaps(r['gaps'])
    route_ok=True
    if a.admitted_routes:
        from .route_audit import integrate
        route_ok=integrate(r,a.archive,a.admitted_routes,a.route_engine,a.output,receiver_archive=a.receiver_archive)
    for name,value in [('fighter.json',f),('binding.json',b),('import-report.json',r)]:
        (a.output/name).write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    if 'sourceObjectPlan' in r:
        (a.output/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan'],ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    if a.emit_source_ir:
        (a.output/'source-ir.json').write_text(json.dumps(build_ir(sources,air),ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(f'{len(f["moves"])} moves; {len(r["gaps"])} explicit gaps; {r["status"]}. No roster changed.')


    if a.admitted_routes:
        route=r['sourceRouteAudit']['runtime']
        print(f"{route['matchedProfileCount']} certified isolated route profiles; package={route['packageStatus']}; wholeRole=false")
    return 1 if rejected_pair or not route_ok else 0


if __name__=='__main__':raise SystemExit(main())
