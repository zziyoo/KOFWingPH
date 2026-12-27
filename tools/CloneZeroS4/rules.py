"""Small, pure offline checks. No scene, command matcher or fighter registration."""
from dataclasses import dataclass, fields
from fractions import Fraction
from math import ceil
from typing import NamedTuple


def require(ok, label):
    if not ok:
        raise ValueError(label)


def _seat(seat):
    require(type(seat) is int and seat in (0, 1), "seat")


def _exact(value, reference):
    # Equality alone admits False as an object id, or an integer as an opt-in.
    return (type(value) is type(reference) and value == reference
            and all(type(getattr(value, f.name)) is type(getattr(reference, f.name))
                    for f in fields(reference)))


@dataclass(frozen=True)
class Entry:
    """Facts AFTER S3's first-winner decision. Only the joint ground probe."""
    seat: int
    state: int
    line: int
    allowed: bool = False
    phase: int = 2
    prior: int = 11
    human: bool = True
    helper: bool = False
    palette: int = 1
    airborne: bool = False
    paused: bool = False
    projectiles: int = 0
    opponent_cast: bool = False
    owned: bool = True
    ordinary_targets: bool = False
    ctrl: bool = True
    latched: bool = False
    command: bool = True
    shortcut: bool = False
    var9: int = 0
    var5: int = 0
    fvar1: float = 1.0
    counter: bool = False
    boost: bool = False


def entry_seat(winner, *, hidden=False):
    require(hidden is True and type(winner) is Entry, "offline opt-in")
    _seat(winner.seat)
    require(_exact(winner, Entry(winner.seat, 1000, 653)), "unsupported dispatch")
    return winner.seat


def ordered_sites(bank, rows, sites):
    require(len(rows) == len(sites), f"{bank} controller count")
    for row, (line, op) in zip(rows, sites, strict=True):
        require(row["file"] == bank and type(row["line"]) is int
                and row["line"] == line and row["type"] == op, f"{bank}@{line} expected {op}")


class Activation(NamedTuple):
    ident: int
    tick: int
    line: int
    increment: int | None


class Borrow(NamedTuple):
    outcome: str
    line: int
    state: int
    release: int
    kind: str = ""
    duration: int = 0


class Sensor(NamedTuple):
    birth: int
    boxes: tuple
    return_frames: int


class Return(NamedTuple):
    kind: int
    impact_anim: int
    speed: int
    damage: int


def payload(base, minimum, count, numerator, denominator):
    """Nominal var(5)=0, fvar(1)=1. Floor first, clamp, then ceil each channel."""
    require(all(type(v) is int and v > 0 for v in (base, minimum, numerator, denominator))
            and type(count) is int and 0 <= count <= 5, "unproved damage inputs")
    scaled = max(minimum, base >> count)
    return -(-scaled * numerator // denominator)


def register(site, received, *, contact):
    """An isolated contact on its activation tick. Whiffs grant no increment."""
    if contact is False and received is None:
        return None
    require(contact is True and type(received) is int and received == site.ident, "contact ID")
    return site.tick, site.tick + 1, site.increment


def redirect(cases, seat, required_id, target_id, outcome):
    _seat(seat)
    require(type(target_id) is int and target_id == required_id, "target ID")
    choice, = [b for b in cases if b.outcome == outcome]
    # Body, borrowed state/anim library, state number, restored library, SelfState.
    return 1-seat, seat, choice.state, 1-seat, choice.release


def landing_delay(launch, velocity, gravity):
    """From ground level. Apply VelAdd before each movement and check on the next step."""
    v, g = Fraction(str(velocity)), Fraction(str(gravity))
    require(type(launch) is int and launch >= 0 and v < 0 < g, "ballistic inputs")
    # Displacement after n movements is n * (v + (n+1)*g/2).
    return launch + max(1, ceil(-2*v/g - 1))


def transfer_path(cases, seat, required_id, target_id, outcome):
    """Offsets from the borrowed body's first sample. The tuple records library, not body id."""
    body, owner, state, _, release = redirect(cases, seat, required_id, target_id, outcome)
    current, = [b for b in cases if b.state == state]
    edges = [(0, owner, state)]
    if outcome == "crouch":
        # 1007 declares S. With the retained target and MoveGuarded still true,
        # the earlier standing TargetState wins on the very next pass.
        require(current.kind == "S", "unproved crouch re-entry")
        current, = [b for b in cases if b.outcome == "stand"]
        edges.append((1, owner, current.state))
    require(current.duration > 0 and current.release == release, "unproved release")
    return (*edges, (edges[-1][0]+current.duration, body, release))


class Payment(NamedTuple):
    tick: int
    count: int
    debit: int
    attacker_power: int
    defender_power: int


def nominal(plan, seat, mode):
    """Only uniform first-active-tick contacts, or all whiffs. No collision solver."""
    _seat(seat)
    if mode == "whiff":
        return (), ()
    require(mode in ("hit", "stand", "crouch"), "no mixed, air or partial history")
    channel = 0 if mode == "hit" else 1
    payments = []
    obtained, given, debit, count = plan.start_power, 0, 0, 0
    for site, damage, power in zip(plan.activations, plan.damage, plan.power, strict=True):
        _, tick, add = register(site, site.ident, contact=True)
        require(count == len(payments) and (not payments or payments[-1].tick < site.tick),
                "unproved contact order")
        count += int(add is not None)
        debit += damage[channel]
        obtained += power[0][channel]
        given += power[1][channel]
        payments.append(Payment(tick, count, debit, obtained, given))
    last = plan.activations[-1].ident
    return tuple(payments), transfer_path(plan.targets, seat, plan.target_id, last, mode)


@dataclass(frozen=True)
class Incoming:
    """One fresh Q6 test object. Coordinates relative to the sensor, Y up."""
    owner: int
    id: int
    kind: int
    vx: int
    vy: int
    x: int
    y: int
    damage: int = 43
    attr: str = "AP"
    reflectable: bool = True
    reflected: bool = False
    frozen: bool = False
    timeline: bool = False
    extra_power: int = 0


class Reflection(NamedTuple):
    owner: int
    consumed: int
    created: int
    kind: int
    vx: int
    damage: int
    override: int
    fire: int
    destroy: int


def reflect(sensor, shot, seat, tick, incoming, next_id, *, parent_state=1000, parent_hit=False,
            existing_9000=0, consumed=None):
    """Single live sensor, unpaused local clock, fixed facing per joint seat.

    Return a one-shot ownership edge only. No caller can feed this to BattleCore.
    The generic attack object vocabulary is deliberately not accepted here.
    """
    _seat(seat)
    facing = 1-2*seat
    require(type(incoming) is Incoming and all(type(v) is int for v in (
        incoming.id, incoming.x, incoming.y, next_id, tick))
        and 0 < incoming.id < next_id and tick >= 0, "fresh projectile")
    require(_exact(incoming, Incoming(1-seat, incoming.id, 8100, -10*facing, 0,
                                      incoming.x, incoming.y)), "outside incoming fixture")
    require(type(parent_state) is int and parent_state >= 0 and type(parent_hit) is bool
            and type(existing_9000) is int and existing_9000 in (0, 1)
            and (consumed is None or type(consumed) is int and 0 < consumed < next_id),
            "unproved sensor condition")
    if parent_state != 1000 or parent_hit or existing_9000 or consumed is not None:
        return None
    age = tick - sensor.birth
    if not 0 <= age < len(sensor.boxes):
        return None
    left, right, bottom, top = sensor.boxes[age]
    x, y = incoming.x*facing, incoming.y
    # The measured incoming fixture has half extents 5x5. Edge touch is a miss.
    if x+5 <= left or x-5 >= right or y+5 <= bottom or y-5 >= top:
        return None
    return Reflection(seat, incoming.id, next_id, shot.kind, facing*shot.speed, shot.damage,
                      tick, tick+1, tick+1+sensor.return_frames)
