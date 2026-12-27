"""Compare the independent action data with every native role-frame, including trades."""
import csv
import json
import unittest
from collections import Counter, defaultdict
from fractions import Fraction
from pathlib import Path

import state1000_settlement as model

DOC = Path(__file__).resolve().parents[2] / "docs/clone-zero-import"


def compare(name, actual, expected):
    checks = 0
    for t, (sample, prediction) in enumerate(zip(actual, expected, strict=True)):
        for key, value in prediction.items():
            if sample[key] != value:
                raise AssertionError(f"{name} rel{t} {key}: projected {value}, native {sample[key]}")
            checks += 1
    return checks


def views(case):
    scenario = case["scenario"]
    windows = scenario["inputs"]
    presses = [w for w in windows if "x" in w["buttons"]]
    for w in presses:
        seat = w["seat"]
        direction = 1 if "right" in w["buttons"] else -1
        name = scenario["name"]
        args = dict(seat=seat, direction=direction, length=case["frames"], button=w["startRS2"])
        if len(presses) == 2:
            mode = "clash"
            name += f"/p{seat+1}"
        elif guard := next((g for g in windows if g["seat"] != seat), None):
            mode = "crouch" if "down" in guard["buttons"] else "stand"
            args.update(guard_start=guard["startRS2"], guard_end=guard["startRS2"]+guard["lenRS2"])
        else:
            distance = (case["startX"][1-seat] - case["startX"][seat]) * direction
            mode = {40: "hit", 230: "whiff"}[distance]
        yield name, mode, model.projection(mode, **args)


class Settlement(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.meta = json.loads((DOC / "state1000.json").read_text(encoding="utf-8"))
        cls.samples = defaultdict(list)
        with (DOC / "state1000.csv").open(encoding="utf-8", newline="") as stream:
            for row in csv.DictReader(stream):
                name = row.pop("case")
                cls.samples[name].append({k: float(v) if v else None for k, v in row.items()})

    def test_all_role_frames(self):
        cases = self.meta["cases"] + self.meta["clashes"]
        self.assertEqual(18, len({c["scenario"]["name"] for c in cases}))
        roles = set()
        counts = Counter()
        checks = frames = 0
        for case in cases:
            for name, mode, projection in views(case):
                with self.subTest(name=name):
                    self.assertNotIn(name, roles)
                    roles.add(name)
                    counts[mode] += 1
                    actual = self.samples[name]
                    checks += compare(name, actual, projection)
                    frames += len(actual)
        self.assertEqual(set(self.samples), roles)
        self.assertEqual(dict(hit=4, stand=4, crouch=4, whiff=4, clash=4), counts)
        self.assertEqual(2480, frames)
        print(f"{len(cases)} scenarios, {len(roles)} roles, {frames} role-frames, {checks} field comparisons")

    def test_hitdef_execution_clocks_and_full_payloads(self):
        total = sum(model.ACTION["durations"])
        self.assertEqual(total, sum(model.START[k] for k in ("startupFrames", "activeFrames", "recoveryFrames")))
        for kind in ("contact", "whiff"):
            definitions = []
            seen = set()
            for tick in range(total):
                hd = model.activate(tick, model.base(0, len(seen)), 1, 0)
                if hd:
                    definitions.append(dict(hd, rel=12+tick))
                    if kind == "contact":
                        model.advance_decay(seen, hd["id"], 1)
            self.assertEqual(self.meta["hitDefs"][kind], definitions)
            self.assertEqual([25, 27, 29, 31, 33, 36], [d["rel"] for d in definitions])
            self.assertEqual(model.START["startupFrames"], definitions[0]["rel"]-12)
            self.assertEqual(model.START["activeFrames"], definitions[-1]["rel"]-definitions[0]["rel"]+1)
        self.assertIsNone(model.activate(13, 12, 1, 1))
        self.assertIsNone(model.activate(23, 1, 1, 0))
        self.assertEqual(1005, model.activate(24, 1, 1, 0)["id"])

    def test_floor_then_scale_then_ceiling(self):
        self.assertEqual([12, 6, 3, 1, 1, 1], [model.base(0, i) for i in range(6)])
        self.assertEqual([138, 46], model.damage(model.base(8, 0), 1))
        self.assertEqual([7, 3], model.damage(model.base(0, 5), 1))
        self.assertEqual([11, 4], model.damage(model.base(0, 2), Fraction(1, 2)))
        self.assertEqual([1000, 333], model.damage(145, 1))

    def test_contact_requires_matching_id_and_is_once_per_instance(self):
        seen = set()
        for hid, contact, count in ((1000, 0, 0), (None, 1, 0), (999, 1, 0), (1000, 1, 1),
                                    (1000, 2, 1), (1004, 1, 2), (1005, 1, 2)):
            self.assertEqual(count, model.advance_decay(seen, hid, contact))
        self.assertEqual(1, model.advance_decay(set(), 1000, 1))

    def test_redirect_filters_and_reentry(self):
        for hid in (None, 1004, 1006):
            self.assertIsNone(model.redirect(hid, 1, 0, "S", 5000))
            self.assertIsNone(model.redirect(hid, 0, 1, "C", 152))
        for hit, guard, posture, state, dest in (
            (1, 0, "A", 5000, 1005), (0, 1, "C", 152, 1007), (0, 1, "S", 150, 1006),
            (0, 2, "S", 1007, 1006), (0, 1, "A", 154, None), (0, 0, "S", 0, None)):
            self.assertEqual(dest, model.redirect(1005, hit, guard, posture, state))
            if dest:
                self.assertIsNone(model.redirect(1005, hit, guard, posture, dest))

    def test_first_divergence_is_located(self):
        name = "cz1000_p1_right_hit"
        for t, field in ((26, "bLife"), (27, "hitDef"), (37, "shake"), (38, "stateOwner"),
                         (39, "bState"), (103, "v9"), (156, "received")):
            wrong = list(self.samples[name])
            wrong[t] = dict(wrong[t], **{field: -999})
            with self.assertRaisesRegex(AssertionError, f"{name} rel{t} {field}"):
                compare(name, wrong, model.projection("hit", 0, 1, len(wrong)))


if __name__ == "__main__":
    unittest.main()
