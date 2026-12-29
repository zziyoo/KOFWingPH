"""Read authorized ZIPs in place. Emit only fixed categories, counts and hashes.

A site is a declaration. Neither a reachable input nor native execution follows
from the presence of a controller, a projectile mask or a pair of rectangles.
"""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import re
import warnings
import zipfile

from .combat import PROJECTILE_FIELDS, archive_inputs, compile_character, decode
from .expressions import ExpressionError, _attr_masks
from .object_states import dead_in_helper
from .projectile_interactions import FIXED_BOUND_FIELDS, KEY, ProjectileReview, fixed_margin, priority_kind, read_policy
from .projectile_timing import clock_terms, counted_launch, finite_prefix, launch_tick
from .source_ir import build_ir, select_archive_positive_states
from .source_text import source_lines
from .state200 import collision_boxes

KINDS = ('projectile', 'helper', 'hitdef', 'reversaldef', 'hitoverride')
PROJECTILE_BITS = _attr_masks(('SCA', 'AP'))[1]


def unique(row, key):
    values = [value for name, value in row['entries'] if name == key]
    return values[0] if len(values) == 1 else None


def literal(row, key):
    value = unique(row, key)
    if value and re.fullmatch(r'[+]?[0-9]{1,10}', value) and int(value) <= 2147483647:
        return int(value)
    return None


def mask(row):
    attr = unique(row, 'reversal.attr' if row['type'] == 'reversaldef' else 'attr') or ''
    parts = [item.strip().upper() for item in attr.split(',')]
    try:
        _, bits = _attr_masks(parts)
    except ExpressionError:
        return 'unknownMask'
    if not bits:
        return 'unknownMask'
    if parts == ['SCA', 'AP']:
        return 'exactProjectileMaskNeedsReview'
    if not bits & PROJECTILE_BITS:
        return 'nonProjectileMask'
    if not bits & ~PROJECTILE_BITS:
        return 'otherProjectileOnlyMask'
    return 'mixedMask'


def geometry(action, lines):
    """Classify one AIR action without expanding durations into a tick array."""
    frames = action['frames']
    if not frames or action['loop_start'] is not None or any(f['time'] <= 0 for f in frames):
        return {'unsupportedAir'}
    try:
        ProjectileReview.validate_air_rows(lines, action)
    except ValueError:
        return {'unsupportedAir'}
    try:
        first, second = (collision_boxes(action, n, normalize_edges=True) for n in (1, 2))
    except ValueError:
        return {'invalidBoxes'}
    if not any(first):
        return {'noAttackBox'}
    if any(len(boxes) > 1 for boxes in first):
        return {'multipleAttackBoxes'}
    if not first[0] or (frames[0]['time'] == 1 and (len(first) == 1 or first[0] != first[1])):
        return {'differentSpawnClsn1'}
    flags = {'singleAttackGeometry'}
    if not any(second):
        flags.add('noClsn2')
    elif any(len(a) != len(b) for a, b in zip(first, second)):
        flags.add('unpairedClsn2')
    elif frames[0]['time'] == 1 and second[0] != second[1]:
        flags.add('differentSpawnClsn2')
    elif any(abs(v) > 8192 for group in second for box in group for v in box):
        flags.add('clsn2OutOfBounds')
    else:
        flags.add('pairedClsn2NeedsReview')
        if first != second:
            flags.add('distinctPairedClsn2')
    return flags


def projectile_flags(row, actions, lines, cache):
    flags = set()
    fields = {k for k, _ in row['entries'] if not k.startswith('trigger')}
    extras = fields - PROJECTILE_FIELDS - {'type', 'persistent', 'ignorehitpause'}
    if extras:
        flags.add('unsupportedFields')
    if extras - FIXED_BOUND_FIELDS:
        flags.add('otherUnsupportedFields')
    if 'projpriority' in fields:
        flags.add('sourcePriority')
        flags.add(priority_kind([v for k, v in row['entries'] if k == 'projpriority']))
        if extras - FIXED_BOUND_FIELDS - {'projpriority'}:
            flags.add('unsupportedBeyondPriorityAndBounds')
    if 'p2stateno' in fields:
        flags.add('targetTransfer')
    if 'edgebound' not in fields:
        flags.add('missingEdgeBound')
    if FIXED_BOUND_FIELDS & fields:
        flags.add('sourceBounds')
        try:
            fixed_margin({k: unique(row, k) or '' for k in fields & (FIXED_BOUND_FIELDS | {'edgebound'})})
        except ValueError:
            flags.add('unresolvedSourceBounds')
        else:
            flags.add('equalFixedBoundsNeedsReview')
    if any(k in fields and unique(row, k) != '1' for k in ('projhits', 'projremove')):
        flags.add('multiContact')
    if not re.fullmatch(r'[SCA]\s*,\s*[NSH]P', unique(row, 'attr') or '', re.I):
        flags.add('unsupportedAttribute')
    if literal(row, 'projid') is None:
        flags.add('unresolvedId')
    action_id = literal(row, 'projanim')
    if action_id is None:
        return flags | {'dynamicAction'}
    matches = actions.get(action_id, ())
    if len(matches) != 1:
        return flags | {'ambiguousAction' if matches else 'missingAction'}
    action = matches[0]
    if action_id not in cache:
        cache[action_id] = geometry(action, lines)
    lifetime = literal(row, 'projremovetime')
    if lifetime is None or not 2 <= lifetime <= 1200 or lifetime != sum(f['time'] for f in action['frames']):
        flags.add('lifetimeMismatch')
    if finite_prefix(unique(row, 'projremovetime'), action):
        flags.add('finiteLifetimePrefix')
    if ('priorityLiteral' in flags and 'multiContact' not in flags and
            literal(row, 'projid') and 'pairedClsn2NeedsReview' in cache[action_id]):
        flags.add('priorityPairNeedsReview')
    return flags | cache[action_id]


def clock_flag(row, state, actions):
    owners = actions.get(literal(state, 'anim'), ())
    try:
        if len(owners) != 1:
            clock_terms(row['entries'])
            return 'unresolvedOwnerClock'
        launch_tick(row['entries'], owners[0])
    except ValueError:
        return 'unsupportedTrigger'
    return 'exactOwnerTick'


def trigger_dependencies(condition):
    """Fixed public categories, including inputs in short-circuited branches."""
    categories = {'numprojid': 'triggerProjectileCount', 'numproj': 'triggerProjectileCount',
                  'var': 'triggerVariable', 'fvar': 'triggerVariable', 'gethitvar': 'triggerHitContext'}
    nodes = [condition] if condition else []
    while nodes:
        node = nodes.pop()
        if node['kind'] in ('call', 'symbol') and node['value'] in categories:
            yield categories[node['value']]
        nodes.extend(node['args'])


def local_target(row, key):
    if any(k == 'redirectid' for k, _ in row['entries']):
        return None
    return literal(row, key)


def helper_path(entry, states):
    """Follow local, literal transitions. Do not cross targets or assign ownership.

    A HitOverride pointing at a Projectile state is a separate replacement
    candidate. Do not merge that state into the ordinary movement graph.
    """
    if entry is None:
        return {'dynamicEntry'}, set(), set()
    if len(states.get(entry, ())) != 1:
        return {'ambiguousEntry' if entry in states else 'missingEntry'}, set(), set()
    flags, visited, overrides, pending = set(), set(), set(), [entry]
    effects = {'hitdef': 'withHitDef', 'projectile': 'withProjectile', 'reversaldef': 'withReversalDef',
               'hitoverride': 'withHitOverride', 'helper': 'nestedHelper'}
    while pending:
        number = pending.pop()
        if number in visited:
            continue
        visited.add(number)
        for ctrl in states[number][0]['controllers']:
            if not unique(ctrl, 'type'):
                flags.add('ambiguousBody')
                continue
            kind = ctrl['type']
            if kind in effects:
                flags.add(effects[kind])
            if kind == 'hitoverride':
                target = local_target(ctrl, 'stateno')
                bodies = states.get(target, ())
                if len(bodies) != 1:
                    flags.add('unresolvedOverride')
                else:
                    overrides.add(target)
                    if mask(ctrl) == 'exactProjectileMaskNeedsReview' and any(
                            c['type'] == 'projectile' and unique(c, 'type') for c in bodies[0]['controllers']):
                        flags.add('overrideToProjectile')
            if kind in ('changestate', 'selfstate') and not dead_in_helper(ctrl):
                target = local_target(ctrl, 'value')
                if len(states.get(target, ())) == 1:
                    pending.append(target)
                else:
                    flags.add('unresolvedTransition')
    return flags, visited, overrides


def inventory(sources, air, missing, dependencies):
    raw = build_ir(sources, air)
    members = {name for key, name in dependencies.items()
               if key in ('cmd', 'stcommon') or re.fullmatch('st[0-9]*', key)}
    executable = [s for s in raw['states'] if s['file'] in members]
    ir, _ = select_archive_positive_states({**raw, 'states': executable})
    states, actions = defaultdict(list), defaultdict(list)
    for state in ir['states']:
        states[state['number']].append(state)
    for action in ir['actions']:
        actions[action['action']].append(action)
    order = sources.source_info.get('stateCompilerOrder')
    cmd = sources.source_info.get('commandMember')
    counts = dict(commands=sum(c['file'] == cmd for c in raw['commands']), actions=len(ir['actions']),
                  states=len(ir['states']), excludedStates=len(raw['states']) - len(executable),
                  suppressedStates=len(executable) - len(ir['states']),
                  ambiguousStates=sum(len(rows) for n, rows in states.items() if n >= 0 and len(rows) > 1),
                  stateMembers=len(members), missingDependencies=len(missing),
                  commandMember=int(cmd is not None), constantsMember=int('cns' in dependencies),
                  unprovedOrder=int(order is None or any(m.lower().endswith('.zss') for m in members)),
                  airDiagnostics=len(ir['airDiagnostics']), parseIssues=len(ir['parseIssues']),
                  ambiguousControllerTypes=0)
    totals = {kind: Counter(sites=0) for kind in KINDS}
    cache, lines = {}, source_lines(air)
    # Membership is contextual evidence only. A body can also be used by the
    # root. Count creators separately even when they share one entry.
    entries = {local_target(c, 'stateno') for state in ir['states'] for c in state['controllers']
               if c['type'] == 'helper' and unique(c, 'type')}
    helpers, bodies, destinations = {}, set(), set()
    for entry in entries:
        helpers[entry], local, redirected = helper_path(entry, states)
        bodies.update(local)
        destinations.update(redirected)
    for state in ir['states']:
        for ctrl in state['controllers']:
            if not unique(ctrl, 'type'):
                counts['ambiguousControllerTypes'] += 1
                continue
            kind = ctrl['type']
            if kind not in totals:
                continue
            flags = {'sites'}
            if state['number'] in bodies:
                flags.add('helperPath')
            if state['number'] in destinations:
                flags.add('overrideDestination')
            if len(states[state['number']]) != 1:
                flags.add('ambiguousOwner')
            if state['number'] < 0:
                flags.add('globalOwner')
            if any(n > 1 for n in Counter(k for k, _ in ctrl['entries'] if not k.startswith('trigger')).values()):
                flags.add('duplicateFields')
            if kind == 'reversaldef':
                triggers = [(k, v) for k, v in ctrl['entries'] if k.startswith('trigger')]
                try:
                    if len(triggers) != 1:
                        raise ValueError
                    ProjectileReview.check_controller(dict(triggers))
                except ValueError:
                    flags.add('unsupportedTrigger')
            if kind == 'projectile':
                flags.add(clock_flag(ctrl, state, actions))
                flags.update(trigger_dependencies(ctrl['condition']))
                owners = actions.get(literal(state, 'anim'), ())
                pid = literal(ctrl, 'projid')
                if ('triggerProjectileCount' in flags and len(owners) == 1 and pid and
                        'duplicateFields' not in flags and 'globalOwner' not in flags):
                    try:
                        counted_launch(ctrl['entries'], owners[0], pid)
                    except ValueError:
                        pass  # Retain the default unsupportedTrigger classification.
                    else:
                        flags.add('countGateNeedsReview')
                flags.update(projectile_flags(ctrl, actions, lines, cache))
            elif kind == 'helper':
                flags.update(helpers[local_target(ctrl, 'stateno')])
            elif kind == 'hitdef':
                if re.fullmatch(r'[SCA]\s*,\s*[NSH]P', unique(ctrl, 'attr') or '', re.I):
                    flags.add('projectileAttribute')
            else:
                flags.add(mask(ctrl))
                if any(k in ('stateno', 'p1stateno', 'p2stateno', 'redirectid') for k, _ in ctrl['entries']):
                    flags.add('stateTransfer')
            totals[kind].update(flags)
    partial = any(counts[k] for k in ('ambiguousStates', 'missingDependencies', 'unprovedOrder',
                                      'airDiagnostics', 'parseIssues', 'ambiguousControllerTypes'))
    return dict(status='partial' if partial else 'parsed', inventory=counts, **totals)


def review_source(sources, air, policy):
    try:
        config, duplicates = read_policy(decode(policy.read_bytes()))
        if not isinstance(config, dict) or KEY not in config or duplicates:
            raise ValueError
        _, _, report = compile_character(sources, air, config, 'Audit', 'audit')
    except (OSError, ValueError, KeyError, TypeError, AttributeError, IndexError, ArithmeticError, RecursionError):
        return dict(status='invalid', linked=0, gaps=None)
    gaps = len(report['gaps'])
    return dict(status='rejected' if gaps else 'compiled', gaps=gaps,
                linked=0 if gaps else len(report[KEY]['linked']))


def empty_result(status):
    return dict(status=status, archiveSha256=None, definitionSha256=None,
                  inventory=None, review=None, coreVerified=None, nativeVerified=None, releaseAccepted=False,
                  **dict.fromkeys(KINDS))


def audit(path, *, definition=None, expected=None, policy=None):
    result = empty_result('unavailable')
    try:
        with path.open('rb') as stream:
            result['archiveSha256'] = hashlib.file_digest(stream, 'sha256').hexdigest()
        if expected is not None and result['archiveSha256'] != expected:
            return dict(result, status='hashMismatch')
        result['status'] = 'archiveRejected'
        if definition is not None and not definition.lower().endswith('.def'):
            return result
        sources, air, missing, provenance = archive_inputs(path, definition)
        if provenance['zipSha256'] != result['archiveSha256']:
            return dict(result, status='hashMismatch')
        result['definitionSha256'] = provenance['definitionSha256']
        result['status'] = 'parseRejected'
        result.update(inventory(sources, air, missing, provenance['dependencies']))
    except (OSError, zipfile.BadZipFile, RuntimeError, ValueError, IndexError, KeyError, OverflowError):
        return result
    if policy is not None:
        result['review'] = (review_source(sources, air, policy) if result['status'] == 'parsed'
                            else dict(status='blocked', linked=0, gaps=None))
    return result


class AuditParser(argparse.ArgumentParser):
    def error(self, message):
        # argparse normally echoes paths and any unrecognised arguments.
        self.exit(2, 'Invalid audit arguments. See --help for usage.\n')


def main():
    parser = AuditParser(description=__doc__, allow_abbrev=False,
                         epilog='Optional selection and policy arguments apply to one archive only.')
    parser.add_argument('archives', nargs='+', type=Path)
    parser.add_argument('--def-file', help='Unique DEF suffix')
    parser.add_argument('--expected-sha256')
    parser.add_argument('--policy', type=Path, help='Run an explicit existing interaction review in memory')
    args = parser.parse_args()
    if len(args.archives) != 1 and any((args.def_file, args.expected_sha256, args.policy)):
        parser.error('per-archive options require exactly one archive')
    results = []
    with warnings.catch_warnings():
        warnings.simplefilter('ignore')
        for path in args.archives:
            try:
                result = audit(path, definition=args.def_file, expected=args.expected_sha256, policy=args.policy)
            except Exception:
                # Last boundary for a shareable batch. Never emit a traceback
                # containing private member names, values or source lines.
                result = empty_result('auditError')
            results.append(result)
    print(json.dumps(dict(schemaVersion=1, archives=results), indent=2, sort_keys=True))
    return int(any(r['status'] != 'parsed' or r['review'] and r['review']['status'] != 'compiled'
                   for r in results))


if __name__ == '__main__':
    raise SystemExit(main())
