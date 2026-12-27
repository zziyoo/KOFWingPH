"""Pinned comparisons are optional in an ordinary shallow checkout."""
from copy import deepcopy
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from tools.CloneZeroS4 import audit


class FileTests(unittest.TestCase):
    def test_unverified_members_and_substituted_archive_are_rejected(self):
        with tempfile.TemporaryDirectory() as folder:
            directory = Path(folder)
            for name in audit.MEMBERS.values():
                (directory / name).write_bytes(b"[StateDef 1000]")
            with self.assertRaisesRegex(ValueError, "member"):
                audit.members(directory)
            with self.assertRaisesRegex(ValueError, "archive"):
                audit.archive(directory / next(iter(audit.MEMBERS.values())))


class HistoryTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        for revision in (audit.e5.E5, audit.Q6):
            status = subprocess.run(["git", "--no-replace-objects", "--no-lazy-fetch", "cat-file",
                                     "-e", revision], cwd=audit.e5.ROOT, capture_output=True)
            if status.returncode:
                raise unittest.SkipTest("requires the two pinned Git revisions")
        cls.data, cls.hashes = audit.e5.history()
        cls.q6 = audit.q6()

    def test_public_evidence_cannot_authorize_source(self):
        with patch.object(audit.link, "inspect", side_effect=AssertionError):
            receipt = audit.history()
        expected = audit.e5.ROOT / "docs/clone-zero-s4/history.json"
        self.assertEqual(json.loads(expected.read_bytes()), receipt)
        self.assertTrue(receipt["hidden"])
        self.assertIs(receipt["runtimeAdmitted"], False)
        self.assertIs(receipt["sourceVerified"], False)
        self.assertEqual(9, receipt["identicalEvidenceBlobs"])
        self.assertEqual({"cases": 16, "frames": 2072, "restores": 96}, receipt["ground"])
        self.assertEqual(424, receipt["jointFrames"])
        self.assertEqual(1284, receipt["reflectionFrames"])

    def test_q6_must_not_be_interpreted_as_generic_coverage(self):
        def reject(change):
            q = deepcopy(self.q6)
            change(q)
            with self.assertRaises(ValueError):
                audit.compare(self.data, self.hashes, q)
        reject(lambda q: q["package"]["install"].update(releaseAccepted=True))
        reject(lambda q: q["package"]["standardBlockers"]["targetStateFrom1000"][1].update(pairLinked=True))
        reject(lambda q: q["package"]["standardBlockers"]["unloweredCreators"][0].update(line=3526))
        reject(lambda q: q["package"]["standardBlockers"]["routeGaps"].pop())
        reject(lambda q: q["result"]["scope"].update(unchangedRoster=False))

    def test_cross_branch_binding_includes_the_relocated_fighter_and_both_loaders(self):
        for key in ("fighter", "joint", "samples", "route", "reflection", "loader"):
            q = deepcopy(self.q6)
            q["hashes"][key] = "0"*64
            with self.subTest(key=key), self.assertRaises(ValueError):
                audit.compare(self.data, self.hashes, q)
        with self.assertRaises(ValueError):
            audit.compare(self.data, dict(self.hashes, strikes="0"*64), self.q6)
        for changed in (self.q6, self.data):
            with self.subTest(changed="q6" if changed is self.q6 else "e5"):
                with patch.dict(changed, loader=changed["loader"]+b"\n"), self.assertRaises(ValueError):
                    audit.compare(self.data, self.hashes, self.q6)

    def test_wrong_counter_or_late_contact_cannot_pass_the_extra_joint_check(self):
        for field, tick in (("v6", 26), ("v6", 27), ("contact", 37), ("v9", 33), ("aState", 12)):
            joint = deepcopy(self.data["joint"])
            joint["cases"][1]["frames"][tick][joint["fields"].index(field)] += 1
            with self.subTest(field=field, tick=tick), self.assertRaises(ValueError):
                audit.check_joint(dict(self.data, joint=joint))
