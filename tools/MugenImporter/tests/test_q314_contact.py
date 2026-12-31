import os
import shutil
import tempfile
import struct
import unittest
from pathlib import Path

from mugen_importer.action_bank import _contact_power

def bits(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


class ContactPowerProofTests(unittest.TestCase):
    @unittest.skipUnless(os.getenv("SOURCE_ACTION_ENGINE"), "pinned engine source not selected")
    def test_pinned_defaults_and_character_override(self):
        engine = Path(os.environ["SOURCE_ACTION_ENGINE"])
        with tempfile.TemporaryDirectory() as tmp:
            copy = Path(tmp)
            (copy / "data").mkdir()
            shutil.copyfile(engine / "data/common.const", copy / "data/common.const")
            defaults = _contact_power({"actor.cns": "[Data]\nlife=1000\n"}, "actor.cns", copy)
            self.assertEqual(defaults["normalAttack"], bits(.7))
            self.assertEqual(defaults["normalReceive"], bits(.6))
            authored = _contact_power({"actor.cns": "[Constants]\nDefault.Attack.LifeToPowerMul = .85\n"}, "actor.cns", copy)
            self.assertEqual(authored["normalAttack"], bits(.85))
            self.assertIsNone(_contact_power({"actor.cns": "[Constants]\nDefault.Attack.LifeToPowerMul=.8\nDefault.Attack.LifeToPowerMul=.9\n"}, "actor.cns", copy))
            (copy / "data/common.const").write_text("[Constants]\nDefault.Attack.LifeToPowerMul=5")
            self.assertIsNone(_contact_power({"actor.cns": "[Data]\nlife=1000\n"}, "actor.cns", copy))
    def test_missing_common_constants_do_not_guess(self):
        with tempfile.TemporaryDirectory() as tmp:
            self.assertIsNone(_contact_power({"actor.cns": "[Data]\nlife=1000\n"}, "actor.cns", Path(tmp)))


if __name__ == "__main__":
    unittest.main()
