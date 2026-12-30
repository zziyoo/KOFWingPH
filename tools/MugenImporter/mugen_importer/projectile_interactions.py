"""Reviewed mappings for the static CNS compiler. Geometry and clocks come
from source. NewKOF interaction rules are explicit, never inferred from boxes."""
from copy import deepcopy
from decimal import Decimal
import hashlib
import json
import re

from .source_coordinates import coordinate_proof
from .source_text import source_lines
from .state200 import collision_boxes, read_sections

KEY = 'projectileInteractions'
FIXED_BOUND_FIELDS = frozenset(('projedgebound', 'projstagebound'))


def read_policy(text):
    policy = json.loads(text)
    duplicates = set()
    if KEY in policy:
        # Detect ambiguous JSON and validate authored decimal digits before any
        # float conversion. Keep the existing parser for unrelated fighter fields.
        def fields(pairs):
            obj = {}
            for name, value in pairs:
                if name in obj:
                    duplicates.add(name)
                obj[name] = value
            return obj
        policy[KEY] = json.loads(text, object_pairs_hook=fields, parse_float=Decimal)[KEY]
    return policy, sorted(duplicates)


def source_digest(sources, air):
    """Order matters, absolute paths and checkout newline style do not."""
    texts = [s.replace('\r\n', '\n').replace('\r', '\n') for s in (*sources.values(), air)]
    return hashlib.sha256(json.dumps(texts, ensure_ascii=False, separators=(',', ':')).encode()).hexdigest()


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def keys(obj, required, optional=()):
    require(isinstance(obj, dict), 'expected a projectile interaction object')
    missing = set(required) - obj.keys()
    extra = obj.keys() - set(required) - set(optional)
    require(not missing and not extra, f'missing {sorted(missing)}, unsupported {sorted(extra)}')


def bounded(obj, key, low=0, high=2147483647):
    n = obj[key]
    require(type(n) is int and low <= n <= high, f'{key} must be an integer in {low}..{high}')
    return n


def fixed_margin(row):
    """The fixed NewKOF stage has one horizontal margin, with no camera clock."""
    require('edgebound' not in row and FIXED_BOUND_FIELDS <= row.keys(),
            'matchedFixedBounds requires both projedgebound and projstagebound without edgebound')
    values = (row['projedgebound'], row['projstagebound'])
    require(all(re.fullmatch(r'[0-9]{1,3}', v) for v in values) and
            int(values[0]) == int(values[1]) <= 160,
            'matchedFixedBounds requires equal integer margins in 0..160')
    return int(values[0])


def priority_kind(values):
    """Only unsigned literals fit the reviewed, single-contact points contract."""
    if len(values) != 1:
        return 'priorityDuplicate' if values else 'priorityMissing'
    value, = values
    if not re.fullmatch('[0-9]+', value):
        return 'priorityExpression'
    if len(value) > 10 or not 1 <= int(value) <= 64:
        return 'priorityOutOfRange'
    return 'priorityLiteral'


def validate_shot(entry):
    keys(entry, ('state', 'projId', 'projAnim', 'clashBoxSource', 'interaction'),
         ('edgeBoundSource', 'countSource', 'prioritySource'))
    if 'countSource' in entry:
        require(entry['countSource'] == 'ownerAtFrameStart', 'unsupported countSource')
        bounded(entry, 'projId', 1)
    if 'edgeBoundSource' in entry:
        require(entry['edgeBoundSource'] == 'matchedFixedBounds', 'unsupported edgeBoundSource')
    bounded(entry, 'projAnim')
    require(entry['clashBoxSource'] in ('attack', 'airClsn2'), 'choose attack or airClsn2 geometry')
    profile = entry['interaction']
    switches = ('reflectable', 'destructibleByStrikes', 'clashesWithProjectiles')
    keys(profile, switches, ('freezeDuringSuperPause', 'clashHits', 'priority', 'maxReflections'))
    for flag in (*switches, 'freezeDuringSuperPause'):
        require(type(profile.get(flag, False)) is bool, f'{flag} must be a boolean')
    if 'prioritySource' in entry:
        require(entry['prioritySource'] == 'ikemenSingleHit', 'unsupported prioritySource')
        bounded(entry, 'projId', 1)
        require(entry['clashBoxSource'] == 'airClsn2' and profile['clashesWithProjectiles'],
                'source priority requires paired Clsn2 and projectile clashes')
        require('priority' not in profile and profile.get('clashHits', 1) == 1,
                'source priority is incompatible with authored priority or multiple clash hits')
    if 'maxReflections' in profile:
        require(profile['reflectable'], 'maxReflections requires reflectable')
        bounded(profile, 'maxReflections', 1, 1200)
    for name, low in [('clashHits', 1), ('priority', 0)]:
        if name in profile:
            require(profile['clashesWithProjectiles'], f'{name} requires clashesWithProjectiles')
            bounded(profile, name, low, 64)
    return (bounded(entry, 'state'), bounded(entry, 'projId'))


def validate_response(entry):
    keys(entry, ('state', 'action', 'projectileResponse'), ('reflectionDamageMultiplier',))
    bounded(entry, 'action')
    require(entry['projectileResponse'] in ('Reflect', 'Destroy'), 'choose Reflect or Destroy explicitly')
    if 'reflectionDamageMultiplier' in entry:
        factor = entry['reflectionDamageMultiplier']
        require(entry['projectileResponse'] == 'Reflect' and type(factor) in (float, int, Decimal),
                'reflectionDamageMultiplier requires Reflect and a JSON number')
        decimal = Decimal(str(factor))
        require(decimal.is_finite() and Decimal('0.1') <= decimal <= 10 and
                decimal == decimal.quantize(Decimal('0.000001')), 'reflectionDamageMultiplier outside 0.1..10 or excess precision')
    return bounded(entry, 'state')


def issue(report, reason):
    report['gaps'].append(dict(file='policy', line=None, field=KEY, expression='', reason=str(reason)))


def reject(fighter, binding, report):
    # No partially linked character or fallback to an attack-only build.
    fighter.clear()
    fighter.update(moves=[], commands=[])
    binding.clear()
    report[KEY]['linked'] = []
    report.update(convertedStates=[], status='incomplete', releaseAccepted=False)


class ProjectileReview:
    def __init__(self, spec, sources, air, receipt, domain):
        require(domain is None, 'projectileInteractions is not a source-domain capability')
        keys(spec, ('schemaVersion', 'reviewedSourceSha256', 'projectiles', 'responses'))
        bounded(spec, 'schemaVersion', 1, 1)
        require(spec['reviewedSourceSha256'] == receipt['sourceSha256'],
                'reviewedSourceSha256 mismatch. Recheck source and AIR before accepting the reported SHA-256.')
        info = getattr(sources, 'source_info', None)
        if info is not None:
            require('coordinateScopeError' not in info and 'stateCompilerOrder' in info,
                    'ambiguous DEF source scope or compilation order')
            require('localcoord' not in info or coordinate_proof(info).dimensions == (320, 240),
                    'reviewed geometry requires unscaled DEF coordinates')
            for file, text in sources.items():
                for section in read_sections(text):
                    if re.match(r'statedef\s', section.title):
                        require(file in info['stateCompilerOrder'], f'{file} is not an executable DEF state member')
                    if section.title == 'command':
                        require(file == info.get('commandMember'), f'{file} is not the DEF command member')
        self.shots, self.responses = {}, {}
        for name, mapping, validate in [('projectiles', self.shots, validate_shot),
                                        ('responses', self.responses, validate_response)]:
            require(isinstance(spec[name], list), f'{name} must be an array')
            for entry in spec[name]:
                selector = validate(entry)
                require(selector not in mapping, f'duplicate {name} selector {selector}')
                mapping[selector] = entry
        require(self.shots or self.responses, 'empty interaction review')
        self.states = set(self.responses) | {state for state, _ in self.shots}
        self.uses_priority = any('prioritySource' in e for e in self.shots.values())
        if self.uses_priority:
            require(all('prioritySource' in e or not e['interaction']['clashesWithProjectiles']
                        for e in self.shots.values()), 'mixed projectile priority rules')
        self.track_ids = self.uses_priority or any('countSource' in entry for entry in self.shots.values())
        self.fixed_states = {state for (state, _), entry in self.shots.items() if 'edgeBoundSource' in entry}
        self.linked = receipt['linked']
        self.air = source_lines(air)

    def projectile_fields(self, state, row, integer):
        if state not in self.fixed_states:
            return row
        entry = self.shots.get((state, integer(row['projid'])))
        if not entry or 'edgeBoundSource' not in entry:
            return row
        # fields() has already rejected duplicates. The original section stays
        # intact for the source digest, diagnostics and receipt.
        margin = fixed_margin(row)
        return {**{k: v for k, v in row.items() if k not in FIXED_BOUND_FIELDS}, 'edgebound': str(margin)}

    def validate_owner(self, head, action, transitions, total):
        require(head.get('movetype', '').upper() == 'A' and head['type'].upper() in ('S', 'C'),
                'reviewed source needs an attacking ground state')
        require(len(transitions) == 1 and transitions[0][:2] == (total, 0),
                'reviewed state needs a single neutral exit at AIR end')
        self.validate_action(action)

    def validate_action(self, action):
        self.validate_air_rows(self.air, action)

    @staticmethod
    def validate_air_rows(lines, action):
        # parse_air projects away certain directives. Reject unverified transforms
        # and malformed declarations instead of exporting an approximate rectangle.
        selected = False
        for line, text in enumerate(lines, 1):
            row = text.partition(';')[0].strip()
            if row.startswith('['):
                header = re.fullmatch(r'\[\s*begin\s+action\s+(-?[0-9]+)\s*\]', row, re.I)
                selected = header is not None and int(header[1]) == action['action']
            elif selected and row:
                require(re.fullmatch(r'clsn[12](?:default)?\s*:\s*[0-9]+|'
                                     r'clsn[12]\[\s*[0-9]+\s*\]\s*=\s*(?:-?[0-9]+\s*,\s*){3}-?[0-9]+|'
                                     r'(?:-?[0-9]+\s*,\s*){2}0\s*,\s*0\s*,\s*[1-9][0-9]*', row, re.I),
                        f"unsupported AIR geometry/timing at line {line} in action {action['action']}")

    @staticmethod
    def check_controller(row):
        require([k for k in row if k.startswith('trigger')] == ['trigger1'] and
                re.fullmatch(r'(time|animelem)\s*=\s*[0-9]+', row['trigger1'], re.I),
                'a reviewed controller needs one exact trigger1 time or AnimElem')

    def response(self, file, state, section, row, at, action, boxes, flat, rectangle, integer):
        entry = self.responses.pop(state, None)
        require(entry and action['action'] == entry['action'], f'no unique reviewed ReversalDef for state {state}')
        self.check_controller(row)
        require(re.fullmatch(r'SCA\s*,\s*AP', row.get('reversal.attr', ''), re.I),
                'only reviewed projectile-only SCA, AP ReversalDef is supported')
        require(row.get('numhits') == '0', 'reviewed ReversalDef requires numhits = 0')
        pause = [integer(v) for v in row['pausetime'].split(',')]
        require(len(pause) == 2 and all(0 <= n <= 60 for n in pause), 'invalid reversal pausetime')
        windows = []
        for frame, index in enumerate(flat):
            if not boxes[index]:
                continue
            require(frame >= at, 'Clsn1 before ReversalDef activation')
            if windows and windows[-1]['lastFrame'] + 1 == frame and boxes[flat[frame-1]] == boxes[index]:
                windows[-1]['lastFrame'] = frame
                continue
            require(all(abs(v) <= 8192 for box in boxes[index] for v in box), 'reversal box exceeds local bounds')
            window = dict(firstFrame=frame, lastFrame=frame, boxes=[rectangle(b) for b in boxes[index]],
                          sourceHitstop=pause[0], targetHitstop=pause[1], projectileResponse=entry['projectileResponse'])
            if 'reflectionDamageMultiplier' in entry:
                window['reflectionDamageMultiplier'] = float(entry['reflectionDamageMultiplier'])
            windows.append(window)
        require(windows and windows[0]['firstFrame'] == at, 'missing Clsn1 at ReversalDef activation')
        self.linked.append(dict(file=file, line=section.line, state=state, action=entry['action'],
                                controller='ReversalDef', authoredResponse=entry['projectileResponse'],
                                windows=[[w['firstFrame'], w['lastFrame']] for w in windows]))
        return windows

    def projectile(self, file, state, section, row, pid, at, action, flat, attacks, shot, rectangle):
        entry = self.shots.pop((state, pid), None)
        if entry is None:
            return  # Unselected shots retain the old collision contract.
        require(action['action'] == entry['projAnim'], 'projAnim differs from reviewed AIR action')
        # launch_tick checked all original trigger entries against the owner.
        # The action here belongs to the entity and has a different clock.
        self.validate_action(action)
        require(re.fullmatch(r'[SCA]\s*,\s*[NSH]P', row['attr'], re.I), 'unsupported projectile attr')
        edge = shot['edgeBound']
        require(0 <= edge['numerator'] <= 160 * edge['denominator'], 'edgebound outside 0..160')
        profile = shot['interaction'] = deepcopy(entry['interaction'])
        if 'prioritySource' in entry:
            kind = priority_kind([row['projpriority']] if 'projpriority' in row else [])
            require(kind == 'priorityLiteral', f'{kind}: expected a literal projpriority in 1..64')
            shot['sourcePriorityPoints'] = int(row['projpriority'])
        separate = entry['clashBoxSource'] == 'airClsn2'
        if separate:
            boxes = collision_boxes(action, 2, normalize_edges=True)
            for index, group in enumerate(boxes):
                require(len(group) == len(attacks[index]) and len(group) <= 1,
                        f'expected one Clsn2 per active Clsn1 and none in gaps at AIR element {index+1}')
                require(all(abs(v) <= 8192 for b in group for v in b), f'Clsn2 exceeds bounds at AIR element {index+1}')
            require(boxes[flat[0]] == boxes[flat[1]], 'distinct spawn/age-one Clsn2 requires a spawn-span mechanism')
            # Each span carries its own box, including returns to Clsn2Default.
            # Source priority samples endpoints. Fixed priority also tests sweeps.
            profile['clashHitbox'] = rectangle(boxes[flat[0]][0])

        spans = []
        previous = None
        for span in shot['timeline']['hitSpans']:
            age = span['firstFrame']
            if separate:
                span['clashHitbox'] = rectangle(boxes[flat[age]][0])
            hit = span['hit']
            require(all(0 <= stop['defenderFrames'] <= 60 for stop in hit['hitstopByOutcome'].values()),
                    'projectile defender pause outside 0..60')
            # The payload compiler uses melee active-frame indices. Only the
            # outer span clock drives this HitDef. Keep gaps and all real changes.
            hit['firstActiveFrame'] = hit['lastActiveFrame'] = 0
            content = {k: v for k, v in span.items() if k not in ('firstFrame', 'lastFrame')}
            if previous == content and spans[-1]['lastFrame'] == age - 1:
                spans[-1]['lastFrame'] = age
            else:
                spans.append(span)
                previous = content
        shot['timeline']['hitSpans'] = spans
        self.linked.append(dict(file=file, line=section.line, state=state, controller='Projectile',
                                projId=pid, action=action['action'], clashBoxSource=entry['clashBoxSource'],
                                spawnTick=at, airFrames=sum(f['time'] for f in action['frames']),
                                lifetimeFrames=shot['lifetimeFrames'],
                                ages=[[s['firstFrame'], s['lastFrame']] for s in spans]))
        if 'edgeBoundSource' in entry:
            self.linked[-1].update(edgeBoundSource=entry['edgeBoundSource'], edgeBound=edge['numerator'])
        if 'countSource' in entry:
            self.linked[-1].update(countSource=entry['countSource'], spawnWhenEmpty=shot['spawnWhenEmpty'])
        if 'prioritySource' in entry:
            self.linked[-1].update(prioritySource=entry['prioritySource'],
                                   sourcePriorityPoints=shot['sourcePriorityPoints'])

    def finish(self, fighter, binding, report):
        for move in fighter['moves']:
            rows = move.get('projectiles', ())
            if (any('spawnWhenEmpty' in p for p in rows) and
                    any('sourcePriorityPoints' in p for p in rows) and
                    any('sourcePriorityPoints' not in p for p in rows)):
                issue(report, 'counted projectile controllers require a single birth phase per move')
        for selector in [*self.shots, *self.responses]:
            issue(report, f'no compiled source for projectile interaction selector {selector}')
        if report['unroutedStates']:
            issue(report, f"unrouted states: {report['unroutedStates']}")
        if report['gaps']:
            reject(fighter, binding, report)
