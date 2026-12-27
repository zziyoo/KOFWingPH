"""Independent, non-interactive root Helper births from a selected SFF v1 bank.

This is a local program boundary. An unrelated actor's PalFX is not copied at
birth. Its own controller, the root trigger and the complete owner lifecycle
still go through the ordinary whole-character linker.
"""
from collections import defaultdict
from copy import deepcopy
from hashlib import sha256
import json
import re

from .act_selection import sff_v1_base_slots
from .air import select_equivalent_air_blocks
from .global_objects import executable_cns_member
from .object_states import creator_animation_gate, reachable, targets
from .palette_flow import READ_PATTERN, STRING_LITERAL
from .pcx import decode_pcx, read_act
from .sff import read_sff
from .source_objects import expect, pair


def eligible(link, owner, fields):
    """Never substitute this proof for a shared, global, nested or input birth."""
    return (getattr(link.sources, 'act_selection', None) is not None and
            any(c['type'] == 'palfx' for s in link.original['states'] for c in s['controllers']) and
            link.original.get('sourceInfo', {}).get('mugenversion') == '1.0' and
            owner['number'] >= 0 and owner['number'] not in link.parsed_bodies and
            owner['number'] != link.native_state and not link.winner and
            fields.get('ownpal') == '1' and fields.get('keyctrl') == '0' and
            fields.get('helpertype', 'normal').lower() == 'normal' and
            fields.get('postype', 'p1').lower() == 'p1' and
            fields.get('persistent') == '0' and
            all(fields.get(k, default) == default for k, default in
                (('facing', '1'), ('pausemovetime', '0'), ('supermovetime', '0'))) and
            re.fullmatch(r'[0-9]{1,9}', fields.get('id', '')) and
            re.fullmatch(r'[0-9]{1,9}', fields.get('stateno', '')) and
            re.match(r'(?i)animelem\s*=', fields.get('trigger1', '')))


def prove(link, owner, row, fields, states, actions, presentation):
    info = link.original['sourceInfo']
    source = link.sources
    selected = source.act_selection
    expect(selected is getattr(source, '_archive_act', None) and
           source.sprite_source is getattr(source, '_archive_sprite', None), row, 'ownpal',
           'selected ACT or SFF changed after reading the source archive')
    corpus = getattr(source, '_birth_inputs', None)
    expect(corpus and corpus[0] == tuple(source.items()) and
           corpus[2] == json.dumps(source.source_info, sort_keys=True) and
           (link.air == corpus[1] or link.air == select_equivalent_air_blocks(corpus[1])[0]),
           row, 'ownpal', 'source, DEF order or AIR changed after reading the selected archive')
    expect(not info.get('ikemenversion') and info.get('localcoord', '').strip() in ('320', '320,240') and
           info.get('stateCompilerOrder') and
           all(executable_cns_member(info, s['file']) for s in link.original['states']),
           row, 'ownpal', 'independent birth needs an unambiguous DEF-referenced CNS corpus')
    n, entry = owner['number'], int(fields['stateno'])
    gate = creator_animation_gate(owner, row, actions)
    expect(len(states[n]) == 1 and gate and gate['elementDuration'] is not None and
           len([k for k, _ in row['entries'] if k.startswith('trigger')]) == 1,
           row, 'ownpal', 'expected one exact creator AIR element')
    clock = actions[gate['animation']][0]
    before = clock['frames'][:gate['element'] - 1]
    header = dict(owner['entries'])
    expect(header.get('type', '').upper() == 'S' and header.get('ctrl') == '0' and
           header.get('velset', '').replace(' ', '') == '0,0' and
           len(header) == len(owner['entries']) and fields.get('ignorehitpause', '0') in ('0', '1') and
           clock['loop_start'] is None and len(before) < 1024 and all(0 < f['time'] <= 3600 for f in before) and
           (gate['elementDuration'] == -1 or 0 < gate['elementDuration'] <= 3600) and
           all(c['type'] in ('varset', 'playsnd', 'null') for c in owner['controllers'][:owner['controllers'].index(row)]),
           row, 'ownpal', 'unproved creator entry clock or competing animation')
    x, y = pair(fields.get('pos', '0,0'), row, 'pos')
    expect(max(abs(x), abs(y)) <= 1_000_000, row, 'pos', 'birth offset out of bounds')
    # HelperInit copies a mapping, not its parent transient effect. KeyCtrl=0
    # normal helpers do not execute the root -3/-2/-1 actions. -4 still runs.
    body = reachable(entry, states)
    expect(n not in body and all(len(states[s]) == 1 and
           dict(states[s][0]['entries']).get('movetype', 'I').upper() == 'I' for s in body) and
           not any(s['controllers'] for s in link.original['states'] if s['number'] <= -4),
           row, 'ownpal', 'ambiguous body or shared helper phase')
    for state in link.original['states']:
        for c in state['controllers']:
            if c['type'] == 'palfx':
                expect('redirectid' not in dict(c['entries']) and state['number'] not in body,
                       row, 'ownpal', 'redirected or object-local palfx is not a parent-only effect')
            if state['number'] in body:
                expect(c['type'] in ('posset', 'posadd', 'velset', 'veladd', 'velmul', 'turn',
                                     'changestate', 'selfstate', 'null') and
                       not any(READ_PATTERN.search(STRING_LITERAL.sub('', raw)) for _, raw in c['entries']),
                       row, 'ownpal', 'unproved child controller or palette observation')
    presentation.independent_root_helper_palette(row, fields['ownpal'])
    # Require unique physical references for the *entire* reachable AIR
    # corpus. A missing sprite must not inherit some other frame's bank.
    references = set()
    for state in sorted(body):
        raw = dict(states[state][0]['entries']).get('anim', '')
        expect(re.fullmatch('[0-9]{1,9}', raw) and len(actions[int(raw)]) == 1, row, 'ownpal',
               'missing or ambiguous object AIR action')
        for frame in actions[int(raw)][0]['frames']:
            key = frame['group'], frame['image']
            if min(key) >= 0:
                references.add(key)
    expect(0 < len(references) <= 256, row, 'ownpal', 'missing or excessive visible sprite references')
    try:
        palette = decode(source, references)
    except ValueError as error:
        expect(False, row, 'ownpal', str(error))
    return dict(ownerState=n, entryState=entry, site=link.site(row, 'ownpal'), element=gate['element'],
                animation=gate['animation'], tick=sum(f['time'] for f in before), states=sorted(body),
                durations=[f['time'] for f in before] + [gate['elementDuration']],
                offset=[x, y], ignoreHitPause=fields.get('ignorehitpause', '0') == '1',
                palette=palette)


def decode(source, references):
    selected = source.act_selection
    table = read_act(selected.contents)
    rgba = b''.join(table[i:i+3] + bytes([255 if i else 0]) for i in range(0, 768, 3))
    palette_hash = sha256(rgba).hexdigest()
    _, data = source.sprite_source
    sprites = read_sff(data)
    banks, remapped = sff_v1_base_slots(sprites)
    index = defaultdict(list)
    for i, sprite in enumerate(sprites):
        index[sprite.group, sprite.image].append(i)
    if len(index[0, 0]) != 1 or len(index[9000, 0]) > 1 or remapped != {0}:
        raise ValueError('unproved SFF v1 base or portrait bank')
    result = []
    for key in sorted(references):
        if len(index[key]) != 1:
            raise ValueError('missing or ambiguous birth sprite')
        i, = index[key]
        if banks[i] not in remapped:
            raise ValueError('birth sprite is not in the selected base bank')
        physical = i
        while sprites[physical].linked_to is not None:
            physical = sprites[physical].linked_to
        image = decode_pcx(sprites[physical].pcx, table)
        result.append(dict(group=key[0], image=key[1], spriteIndex=i, physical=physical,
                           bank=banks[i], width=image.width, height=image.height,
                           paletteRgbaSha256=palette_hash, rgbaSha256=sha256(image.rgba).hexdigest()))
    return dict(**selected.receipt(), ownership='independent', copyRemap=True,
                inheritLocalEffect=False, sffSha256=sha256(data).hexdigest(), sprites=result)


def bind_site(link, rule, owner, controller):
    """Attach the original resolved slot to the executing site and plan fingerprint."""
    from .action_objects import lower
    site = (controller['file'], controller['line'])
    proof = link.birth_palettes.get(site)
    if proof is None:
        return
    expect(rule['phase'] == 'RootController', controller, 'ownpal',
           'selected independent birth requires an exact root controller')
    rule.update(paletteOwnership='independent',
                birthClock=dict(state=proof['ownerState'], animation=proof['animation'],
                                durations=proof['durations'], x=proof['offset'][0], y=proof['offset'][1],
                                ignoreHitPause=proof['ignoreHitPause']),
                birthPalette={k: proof['palette'][k] for k in ('slot', 'actSha256', 'sffSha256')})
    # Reuse the normal AST lowering, including position bounds. These operands
    # belong to the action controller, not a second offset in the spawn rule.
    proof['operands'] = lower(link, owner['number'], controller, {})


def products(link, report):
    """Certify the site-to-body boundary without promoting an unconverted owner."""
    definitions = {d['id']: d for d in link.all_definitions()}
    components = report.get('objectComponents', {}).get('components', ())
    out = []
    for site, proof in link.birth_palettes.items():
        rule = link.action_sites.get(site)
        if rule is None or 'operands' not in proof or 'birthPalette' not in rule:
            continue
        definition = definitions.get(rule['targetDefinitionId'])
        if not definition or sorted(targets(definition)) != proof['states']:
            continue
        component = next((g for g in components if proof['entryState'] in g['states']), None)
        if component is None:
            continue
        members = [definition, *definition.get('states', ())]
        names = {'sourceObject_' + str(m['program']['animation']) for m in members}
        clips = {key: deepcopy(link.clips[key]) for key in sorted(names) if key in link.clips}
        public = {k: deepcopy(v) for k, v in rule.items() if not k.startswith('_')}
        # ID alone is ambiguous. Require the same file, controller and entry,
        # including all of this body's literal edges and visible AIRs.
        sites = [i for i, c in enumerate(component['creators']) if
                 (c['site']['file'], c['site']['controllerLine']) == site]
        values = proof['operands']
        operands = dict(site=public['controllerSite'], x=proof['offset'][0], y=proof['offset'][1], facing=1)
        exact = values == {k: dict(kind='number', value=str(v), args=[]) for k, v in operands.items()}
        local = (exact and len(sites) == 1 and sites[0] not in component['unloweredCreationSites'] and
                 definition.get('presentation') is True and
                 definition['program']['state'] == proof['entryState'] and
                 len(clips) == len(names) and
                 not any(component[k] for k in ('missingActions', 'incompleteSpriteReferences',
                                                'incompletePrograms', 'motionGaps')) and
                 all(set(component['transitions'].get(str(n), ())) <= set(proof['states'])
                     for n in proof['states']))
        plan = report.get('sourceObjectPlan', {})
        linked = (local and component['finalLinked'] and not report['gaps'] and
                  public in plan.get('spawnRules', ()) and definition in plan.get('definitions', ()))
        out.append(dict(**proof, rule=public, definition=deepcopy(definition), clips=clips,
                        birthDependencyClosed=local, finalLinked=linked))
    if out:
        report['objectBirthProducts'] = out
