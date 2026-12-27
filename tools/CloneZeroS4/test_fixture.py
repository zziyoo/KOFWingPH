"""A tiny invented two-impact S0 program exercises the math without any character files."""
from types import SimpleNamespace
import unittest

from tools.CloneZeroS4 import link
from tools.CloneZeroS4.rules import Borrow, Entry, nominal
from CloneZeroS0.source import Source, build_ir


def two_impacts(gate=9, ident=61):
    program = f"""
[Statedef 1000]
type = S
[State 1000, initialize]
type = VarSet
trigger1 = Time = 0
var(6) = 0
[State 1000, count]
type = VarAdd
trigger1 = NumTarget({ident})
trigger1 = MoveContact
var(6) = 1
persistent = 0
ignorehitpause = 1
[State 1000, scale]
type = VarSet
trigger1 = 1
fvar(2) = Floor((9+Var(5))*(0.5**Var(6)))
[State 1000, clamp]
type = VarSet
trigger1 = 0
fvar(2) = 2
"""
    for attack, element, offset in ((61, 2, 0), (62, 3, 1)):
        program += f"""
[State 1000, impact]
type = HitDef
triggerall = !Var({gate})
trigger1 = AnimElem = {element}, = {offset}
id = {attack}
damage = Ceil(FVar(2)*FVar(1)*100/7), Ceil(FVar(2)*FVar(1)*8/7)
getpower = 12,7
givepower = 2,4
"""
    ir = build_ir({"ST": program}, "")
    if ir["parseIssues"]:
        raise ValueError(ir["parseIssues"])
    return Source({}, ir, ir, {})


class FixtureTests(unittest.TestCase):
    def test_original_input_checks_timing_powers_and_rounding_but_cannot_link(self):
        z = two_impacts()
        with self.assertRaises(ValueError):
            link.inspect(z, Entry(1, 1000, 653), hidden=True)
        stages, amounts, power = link._activate(z, [3, 2, 3])
        self.assertEqual([3, 6], [s.tick for s in stages])
        self.assertEqual(((129, 11), (58, 5)), amounts)
        probes = (Borrow("hit", 7, 321, 531, "A", 10), Borrow("stand", 8, 322, 0, "S", 4))
        plan = SimpleNamespace(activations=stages, damage=amounts, power=power,
                               start_power=1, target_id=62, targets=probes)
        self.assertEqual((((4, 1, 129, 13, 2), (7, 1, 187, 25, 4)), ((0, 1, 321), (10, 0, 531))),
                         nominal(plan, 1, "hit"))
        self.assertEqual((((4, 1, 11, 8, 4), (7, 1, 16, 15, 8)), ((0, 0, 322), (4, 1, 0))),
                         nominal(plan, 0, "stand"))

    def test_wrong_gate_and_wrong_increment_owner(self):
        for args in (dict(gate=8), dict(ident=62)):
            with self.subTest(args=args), self.assertRaises(ValueError):
                link._activate(two_impacts(**args), [3, 2, 3])
