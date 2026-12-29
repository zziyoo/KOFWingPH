"""Static one-shot schedules for explicitly reviewed Projectile controllers."""
from itertools import accumulate
import re

from .expressions import trigger_expression


def _index(node):
    if node.kind != 'number' or not re.fullmatch('[0-9]{1,10}', node.value):
        raise ValueError('projectile clocks require unsigned integer literals')
    return int(node.value)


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
        if node.value == '=' and node.kind == 'legacy-animelem':
            element, age = node.args
            yield _index(element), _index(age)
            return
        if node.value == '=' and node.kind == 'binary':
            left, age = node.args
            if left.kind == 'symbol' and left.value == 'time':
                yield None, _index(age)
                return
            if left.kind == 'call' and left.value == 'animelemtime' and len(left.args) == 1:
                yield _index(left.args[0]), _index(age)
                return
        raise ValueError('expected an exact Time, AnimElem or AnimElemTime projectile trigger')

    return tuple(visit(trigger_expression(entries)))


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


def launch_tick(entries, owner):
    if owner['loop_start'] is not None:
        raise ValueError('a repeating owner animation cannot prove a single firing tick')
    durations = [f['time'] for f in owner['frames']]
    tick = resolve_tick(clock_terms(entries), durations)
    if not 0 < tick < sum(durations) - 1:
        raise ValueError('projectile needs positive startup and recovery')
    return tick


def finite_prefix(removal, action):
    """Only shorten a positive, non-looping AIR. Never infer or extend TTL."""
    if not re.fullmatch('[0-9]{1,4}', removal or '') or action['loop_start'] is not None:
        return False
    durations = [f['time'] for f in action['frames']]
    return (all(t > 0 for t in durations) and 2 <= int(removal) <= 1200 and
            int(removal) < sum(durations) <= 3600)
