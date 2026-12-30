"""Bounded schedules for explicitly reviewed Projectile controllers."""
from itertools import accumulate
import re

from .expressions import trigger_expression


def _index(node):
    if node.kind != 'number' or not re.fullmatch('[0-9]{1,10}', node.value):
        raise ValueError('projectile clocks require unsigned integer literals')
    return int(node.value)


def _exact(node):
    if node.value == '=' and node.kind == 'legacy-animelem':
        element, age = node.args
        return _index(element), _index(age)
    if node.value == '=' and node.kind == 'binary':
        left, age = node.args
        if left.kind == 'symbol' and left.value == 'time':
            return None, _index(age)
        if left.kind == 'call' and left.value == 'animelemtime' and len(left.args) == 1:
            return _index(left.args[0]), _index(age)
    raise ValueError('expected an exact Time, AnimElem or AnimElemTime projectile trigger')


def clock_terms(entries):
    """Return (one-based element or None for Time, offset) for every leaf.

    Keep all occurrences of each trigger key. This proof examines both sides
    even for short-circuit operators. Each leaf must name the same single tick,
    so neither disjunction nor conjunction can add a second firing.
    """
    def visit(node):
        if node.kind in ('group', 'binary') and node.value in ('&&', '||'):
            for child in node.args:
                yield from visit(child)
            return
        yield _exact(node)

    return tuple(visit(trigger_expression(entries)))


def count_terms(entries, pid):
    """One zero-count predicate conjoined with a clock. Never lift from OR."""
    def leaves(node):
        if node.kind in ('binary', 'group') and node.value == '&&':
            for child in node.args:
                yield from leaves(child)
        else:
            yield node

    row = dict(entries)
    if row.get('ignorehitpause', '0') != '0' or row.get('persistent', '1') not in ('0', '1'):
        raise ValueError('projectile counting requires ordinary owner-clock advancement')
    terms, gates, lower = [], [], []
    for node in leaves(trigger_expression(entries)):
        if node.kind == 'legacy-animelem' and node.value == '>=':
            lower.append(tuple(map(_index, node.args)))
            continue
        if node.kind == 'unary' and node.value == '!':
            operand, = node.args
        elif (node.kind == 'binary' and node.value == '=' and
              node.args[1].kind == 'number' and node.args[1].value == '0'):
            operand = node.args[0]
        else:
            terms.append(_exact(node))
            continue
        if operand.kind == 'symbol' and operand.value == 'numproj':
            gates.append('Owner')
        elif operand.kind == 'call' and operand.value == 'numprojid' and len(operand.args) == 1:
            if _index(operand.args[0]) != pid or not 1 <= pid <= 2147483647:
                raise ValueError('NumProjID requires the same positive literal projid')
            gates.append('SameId')
        else:
            terms.append(_exact(node))

    if len(gates) != 1:
        raise ValueError('countSource requires one conjoined NumProj or NumProjID zero check')
    if lower:
        if terms or len(lower) != 1 or gates != ['SameId'] or row.get('persistent', '1') != '1':
            raise ValueError('repeated emission requires one persistent same-ID lower bound')
        return tuple(lower), 'SameIdUntilExit'
    if not terms:
        raise ValueError('projectile count requires an explicit firing clock')
    return tuple(terms), gates[0]


def resolve_tick(terms, durations):
    """Resolve against the owner's finite AIR, never the projectile animation."""
    if not durations or any(t <= 0 for t in durations) or sum(durations) > 3600:
        raise ValueError('projectile owner needs a finite positive AIR within 3600 ticks')
    starts = list(accumulate(durations, initial=0))
    ticks = set()
    for element, offset in terms:
        if element is None:
            tick = offset
        elif 1 <= element <= len(durations) and 0 <= offset < durations[element - 1]:
            tick = starts[element - 1] + offset
        else:
            raise ValueError('projectile trigger outside the selected owner AIR element')
        ticks.add(tick)
    if len(ticks) != 1:
        raise ValueError('all projectile conditions must prove the same single firing tick')
    return ticks.pop()


def _launch(terms, owner):
    if owner['loop_start'] is not None:
        raise ValueError('a repeating owner animation cannot prove a single firing tick')
    durations = [f['time'] for f in owner['frames']]
    tick = resolve_tick(terms, durations)
    if not 0 < tick < sum(durations) - 1:
        raise ValueError('projectile needs positive startup and recovery')
    return tick


def launch_tick(entries, owner):
    return _launch(clock_terms(entries), owner)


def counted_launch(entries, owner, pid):
    terms, rule = count_terms(entries, pid)
    if rule == 'SameIdUntilExit' and terms[0][0] != len(owner['frames']):
        raise ValueError('repeated emission must start within the final finite owner AIR element')
    return _launch(terms, owner), rule


def active_p1_launch(entries, owner, pid):
    """Match only the three conjoined predicates exercised on the reference.

    The native controller can still execute at AnimTime=0 before ChangeState.
    The explicit Time bound is essential even for a non-looping owner.
    """
    checks = [(k, v) for k, v in entries if k.startswith('trigger')]
    if [k for k, _ in checks] != ['trigger1'] * 3 or dict(entries).get('persistent', '1') != '1':
        raise ValueError('ikemenP1Active requires three trigger1 lines with ordinary persistence')
    element = len(owner['frames'])
    total = sum(f['time'] for f in owner['frames'])
    def matches(index, pattern):
        return re.fullmatch(pattern, checks[index][1], re.I | re.ASCII)
    if not matches(0, rf'AnimElem\s*=\s*{element}\s*,\s*>=\s*0') or not matches(1, rf'Time\s*<\s*{total}'):
        raise ValueError('ikemenP1Active needs the final element start and Time < owner AIR length')
    if matches(2, rf'NumProjID\s*\(\s*{pid}\s*\)\s*=\s*0'):
        gate = 'ActiveSameIdUntilExit'
    elif matches(2, r'NumProj\s*=\s*0'):
        gate = 'ActiveOwnerUntilExit'
    else:
        raise ValueError('ikemenP1Active needs NumProj or matching positive NumProjID equal to zero')
    return _launch(((element, 0),), owner), gate


def finite_prefix(removal, action):
    """Only shorten a positive, non-looping AIR. Never infer or extend TTL."""
    if not re.fullmatch('[0-9]{1,4}', removal or '') or action['loop_start'] is not None:
        return False
    durations = [f['time'] for f in action['frames']]
    return (all(t > 0 for t in durations) and 2 <= int(removal) <= 1200 and
            int(removal) < sum(durations) <= 3600)
