"""A second DEF must change the executable receiver, never just a display label."""
from pathlib import Path
import os
import unittest

from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir, selected_state


@unittest.skipUnless(os.getenv("R19_RANGE_MATRIX"), "requires the private five archives")
class OpponentSource(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        root = Path(os.environ["R19_RANGE_MATRIX"])
        cls.matrix = root
        cls.issuer, = root.glob("V1*.zip")
        cls.target, = root.glob("U7*.zip")
        src, air, missing, cls.meta = archive_inputs(cls.target)
        if missing:
            raise AssertionError(missing)
        cls.ir = build_ir(src, air)

    def test_hidden_opt_in_and_target_identity(self):
        from range_link import link
        for a, b, hidden in ((self.issuer, self.target, False), (self.issuer, self.issuer, True),
                             (self.target, self.issuer, True), (self.issuer, self.matrix / "Krizalid.zip", True)):
            with self.subTest(a=a, b=b, hidden=hidden), self.assertRaises(ValueError):
                link(a, b, hidden=hidden)

    def test_receiver_owns_defense_recovery_and_the_independent_wakeup_slots(self):
        from range_link import link
        sites = []
        pair = link(self.issuer, self.target, hidden=True, origins=sites)
        keys = [(s["role"], s["state"], s["ordinal"]) for s in sites]
        self.assertEqual(len(keys), len(set(keys)))
        for key in (("peer", 5120, 6), ("peer", 5150, 3), ("peer", 5101, 4), ("issuer", 800, 3),
                    ("issuer", -1, 23), ("issuer", 215, 6), ("issuer", 210, 6)):
            self.assertIn(key, keys)
        self.assertFalse(any(s["line"] <= 0 for s in sites))
        self.assertTrue(all(set(s) == {"role", "line", "state", "ordinal", "kind"} for s in sites))
        b = pair["Target"]
        self.assertEqual((1000, 200, 15), (b["Life"], b["Defense"], b["Front"]))
        self.assertEqual((4, .7, 60, 20), tuple(b["Recovery"][s] for s in
                                                 ("FloorTicks", "BounceGravity", "DownTicks", "RiseTicks")))
        self.assertEqual((1, 12, 3), (b["Refresh"], b["ThrowTicks"], b["AllTicks"]))
        self.assertEqual([10, 12, 55, 12, 10, 49], b["Air"]["Idle"]["Ticks"])
        self.assertEqual(5110, b["Air"]["Knockout"]["Number"])
        self.assertEqual([54, 67, 100, 102], [pair[key] for key in
                         ("CommandLimit", "StandingNT", "StandingST", "CrouchST")])
        self.assertNotEqual(pair["IssuerArchive"], b["Archive"])
        self.assertEqual((618, 21, 47, [2, 3]), (b.get("Back256"), b["Air"].get("Back", {}).get("Number"),
                                                b["Air"].get("JumpLand", {}).get("Number"),
                                                b["Air"].get("JumpLand", {}).get("Ticks")))
        self.assertEqual((1, 13), (b.get("PaletteThrowTicks"), pair.get("CounterThrowTicks")))
        self.assertEqual(([3, 2, 2, 2], [3]), (pair.get("Run"), pair.get("Brake")))
        self.assertEqual((618, 11), (b.get("Walk256"), b.get("AirFront")))
        self.assertEqual((55 * 256, 1621, 3, 3), (pair.get("CommandExclusive256"), pair.get("Run256"),
                                                 pair.get("RunLead"), pair.get("BrakeTicks")))
        self.assertEqual((215, 125, 44, 44), tuple(pair["Fallback"][x] for x in
                                                   ("State", "Damage", "StopP1", "StopP2")))

    def test_landing_cannot_reuse_another_library_or_an_unverified_guard(self):
        from range_link import lower_target
        for state, op, key, value in (
            (0, 0, "trigger1", "1"), (-2, 198, "trigger1", "0"),
            (5100, 13, "value", "5110"), (5101, 5, "trigger1", "1"),
            (5110, 12, "value", "5120"), (5120, 5, "trigger1", "AnimTime=-1"),
            (5120, 6, "value2", ",NT"), (5120, 7, "ctrl", "0"),
            (5100, 3, "trigger1", "1"), (5101, 0, "trigger2", "1"),
            (5110, 2, "triggerall", "1"), (5110, 11, "trigger1", "1"),
            (5120, 0, "trigger1", "1"), (5150, 3, "trigger1", "1"),
            (5150, 6, "time", "2"), (20, 2, "x", "0"), (50, 7, "value", "0"),
            (52, 2, "value", "0"), (52, 4, "trigger1", "1"), (-2, 10, "value", ",ST"),
        ):
            c = selected_state(self.ir, state)["controllers"][op]
            original = c["entries"]
            try:
                c["entries"] = [(k, v) for k, v in original if k != key] + [(key, value)]
                with self.subTest(state=state, op=op, key=key), self.assertRaises(ValueError):
                    lower_target(self.ir, self.meta)
            finally:
                c["entries"] = original
        state = selected_state(self.ir, 5100)
        original = state["file"]
        try:
            state["file"] = self.meta["dependencies"]["st"]
            with self.assertRaises(ValueError):
                lower_target(self.ir, self.meta)
        finally:
            state["file"] = original

    def test_five_inputs_distinguish_borrowed_numbers_from_the_receivers_own_states(self):
        from range_link import inventory
        rows = {r["key"]: r for r in inventory(self.matrix)}
        self.assertEqual(5, len(rows))
        for row in rows.values():
            self.assertEqual([10, 2, 8, 7], row.get("verifiedReceiverFrames"))
        self.assertEqual([5100, 5101, 5110, 5120, 5150], rows["rugal"]["own"])
        self.assertEqual([], rows["rugal"]["borrowedNumbersInOwnBank"])
        self.assertIn(820, rows["terry"]["borrowedNumbersInOwnBank"])
        for name in ("kyo", "krizalid"):
            self.assertIn("stcommon", rows[name]["missing"])
            self.assertNotIn(5100, rows[name]["own"])
        self.assertEqual(["rugal"], [r["key"] for r in rows.values() if r["selectedPeer"]])


if __name__ == "__main__":
    unittest.main()
