"""Offline invariants for the two public D6 tables. No private inputs."""
import csv
import hashlib
import json
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
from hit_source import excluded, parse_expression
import real_trace


DOC = real_trace.DOC.parent / "r19-global-literal-hit-context"


def table(path):
    return list(csv.DictReader(path.read_text("ascii").splitlines()))


class ReceiverTests(unittest.TestCase):
    def test_no_override_proof_rejects_unknown_disjunctions(self):
        # An unknown can be discarded only with a false conjunct.
        for value, expected in (("ctrl && time", True), ("ctrl || time", False),
                                ("stateno = [0,4999]", True), ("stateno = [0,5000]", False),
                                ("stateno = 5050", False), ("stateno != 5050", False),
                                ("ctrl || stateno = 5200", False), ("var(52)", False)):
            with self.subTest(value=value):
                self.assertEqual(excluded(parse_expression(value), zero51=True), expected)
        term = parse_expression("ctrl || var(51)")
        self.assertFalse(excluded(term, zero51=False))
        self.assertTrue(excluded(term, zero51=True))

    def test_receipts_bind_both_seats_and_the_old_observer(self):
        rec = json.loads((DOC / "native.json").read_bytes())
        old = json.loads((real_trace.DOC / "receipt.json").read_bytes())
        self.assertEqual(rec["pin"], real_trace.PIN)
        self.assertEqual(rec["dllSha256"], old["dllSha256"])
        self.assertEqual(rec["d5ProjectionSha256"], old["projectionSha256"])
        self.assertEqual(rec["selectionTicksPerSeat"], real_trace.EXPECTED)
        self.assertEqual(rec["physicalSeats"], [1, 2])
        self.assertEqual(set(rec["tables"]), {"native.csv", "native.clocks.csv"})
        for name, expected in rec["tables"].items():
            data = (DOC / name).read_text("ascii").encode("ascii")
            self.assertEqual(hashlib.sha256(data).hexdigest(), expected)
        self.assertEqual((rec["framesPerSeat"], rec["hitsPerSeat"]), (243, 70))

    def test_arm_is_not_contact_and_contact_is_not_payment(self):
        impacts = table(DOC / "native.csv")
        frames = table(DOC / "native.clocks.csv")
        old = {(r["case"], int(r["t"])): r for r in table(real_trace.DOC / "frames.csv")}
        self.assertEqual((len(frames), len(impacts)), (243, 70))
        clocks = {(r["case"], int(r["t"])): r for r in frames}
        self.assertEqual(clocks.keys(), old.keys())
        for case in real_trace.EXPECTED:
            contacts = [r for r in impacts if r["case"] == case]
            self.assertEqual(len(contacts), 24 if case == "palette11" else 23)
            late = clocks[case, 562]
            self.assertEqual(late["armed"], "2023")
            self.assertEqual(late["contact"], "2023" if case == "palette11" else "")
            life = 1000
            for index, hit in enumerate(contacts, start=1):
                t = int(hit["contact"])
                key = case, t+1
                self.assertEqual(int(hit["gate"]), t+1)
                self.assertEqual(clocks[case, t]["contact"], hit["id"])
                self.assertEqual(int(hit["v6"]), index-1)
                self.assertEqual((hit["lifeBefore"], hit["shake"], hit["hpGate"]), (str(life), "1", "0"))
                life -= int(hit["damage"])
                self.assertEqual((hit["lifeAfter"], old[key]["life"]), (str(life), str(life)))
                self.assertEqual(hit["pending"], old[key]["state"])
                self.assertEqual(hit["gateClock"], clocks[key]["gateClock"])
                self.assertEqual(hit["after"], old[key]["at192"])

    def test_clock_inheritance_precedes_every_explicit_restart(self):
        seen = {case: [] for case in real_trace.EXPECTED}
        for row in table(DOC / "native.clocks.csv"):
            self.assertEqual((row["v51"], row["v51Present"], row["v51Reads"], row["minusRejected"]),
                             ("0", "0", "0", "57"))
            self.assertEqual(row["gateClock"], row["minusClock"])
            if not row["headers"].startswith("5050."):
                continue
            t = int(row["t"])
            seen[row["case"]].append(t)
            self.assertEqual(row["minusPending"], "1")
            inherited = row["gateClock"]
            self.assertEqual(row["headers"].split("|")[0], "5050.AHN=" + inherited)
            self.assertEqual(row["writes"], "5050@1836=" + inherited + ">5050/1/0/0/1")
            self.assertEqual(row["endClock"], "5050/1/1/1/2")
            self.assertEqual(row["recovery"] == "1", row["case"] == "recover" and t == 551)
        self.assertEqual(seen, real_trace.EXPECTED)
