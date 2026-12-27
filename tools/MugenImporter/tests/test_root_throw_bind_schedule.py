from copy import deepcopy
from hashlib import sha256
import json
import os
from pathlib import Path
import unittest

from mugen_importer.combat import archive_inputs
from mugen_importer.root_throw_bind_schedule import compile_normal, lower_binds, observe, recovery_tail
from mugen_importer.source_ir import build_ir, selected_state

PRIVATE = os.environ.get("R19_ROOT_THROW_ARCHIVE")


@unittest.skipUnless(PRIVATE,"authorized private archive required")
class NormalBindingScheduleTests(unittest.TestCase):
    def setUp(self):
        self.archive=Path(PRIVATE)
        source,air,_,_=archive_inputs(self.archive)
        self.ir=build_ir(source,air)

    def test_native_schedule_and_separate_recovery_slots(self):
        plan,observations,tail=compile_normal(self.archive)
        self.assertEqual([35,35],[o["bindings"] for o in observations])
        self.assertEqual([51,51],[o["contact"] for o in observations])
        self.assertEqual([1,13,4],[t["duration"] for t in tail])
        self.assertEqual([0,0,1],[t["slot"] for t in tail])
        self.assertEqual("33e5344d4ec64f10d8bf6215e58441b80fafc67b90206271e787fb96843901d2",
                         sha256((json.dumps(plan,sort_keys=True,separators=(",",":"))+"\n").encode()).hexdigest())

    def test_reject_overlap_wrong_offset_missing_binding_and_wrong_clock(self):
        good=lower_binds(self.ir,820,810)
        for fault in ("offset","missing","window"):
            plan=deepcopy(good)
            if fault=="offset":plan["Windows"][0]["X"]+=1
            elif fault=="missing":plan["Windows"].pop()
            else:plan["Windows"][0]["End"]-=1
            with self.subTest(fault=fault),self.assertRaises(ValueError):observe(plan)
        invalid=deepcopy(self.ir)
        row=selected_state(invalid,810)["controllers"][6]
        row["entries"].append(["time","2"])
        with self.assertRaises(ValueError):lower_binds(invalid,820,810)

    def test_source_masks_do_not_merge_slots_or_ignore_final_tick(self):
        for i in (6,7):
            invalid=deepcopy(self.ir)
            row=selected_state(invalid,5120)["controllers"][i]
            row["condition"]={"kind":"number","value":"1","args":[]}
            with self.assertRaises(ValueError):recovery_tail(invalid)
