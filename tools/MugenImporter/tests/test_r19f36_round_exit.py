import importlib.util
import json
from pathlib import Path
import sys
import tempfile
import unittest
from test_r19f35_object_phases import RAW,compile_phase
from test_r19f23_component_closure import FIX

POLICY='''[NewKOF.RoundExit.v1]
nominalTicks=20
maximumTicks=380
fadeTicks=4
skipAfterTicks=12
'''

class SourceRoundExitTests(unittest.TestCase):
    def test_policy_and_each_tick_flags_are_lowered_separately(self):
        source=RAW.replace('[State 761, released by real effect count and inherited variable]',
            '[State 761, exit flag]\ntype=AssertSpecial\ntrigger1=time<4\nflag=roundnotover\nflag2=roundnotskip\n[State 761, released by real effect count and inherited variable]')
        _,_,r=compile_phase(POLICY+source);self.assertFalse(r['gaps'],r['gaps'])
        self.assertEqual({'nominalTicks':20,'maximumTicks':380,'fadeTicks':4,'skipAfterTicks':12},r['sourceObjectPlan']['roundExit'])
        definition,=[d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==94]
        flags=next(c for c in definition['states'][0]['program']['controllers'] if c['kind']=='assertspecial')
        self.assertEqual({'roundnotover','roundnotskip'},set(flags['values']))
        f,_,r=compile_phase(source);self.assertTrue(r['gaps']);self.assertFalse(f['moves'])

    def test_no_unbounded_policy_unknown_version_or_unproved_flags(self):
        for policy in [POLICY.replace('380','5000'),POLICY.replace('380','22'),POLICY.replace('v1','v2'),
                       POLICY+'extra=1\n',POLICY+POLICY]:
            with self.subTest(policy=policy):
                f,_,r=compile_phase(policy+RAW);self.assertTrue(r['gaps']);self.assertFalse(f['moves']);self.assertNotIn('sourceObjectPlan',r)

    def test_cli_generates_the_300_tick_source_without_editing_outputs(self):
        root=FIX.parents[2];path=root/'tools/R19F'
        sys.path.insert(0,str(path))
        try:
            import runtime_acceptance
            with tempfile.TemporaryDirectory() as directory:
                generated=runtime_acceptance.generate(Path(directory)/'owned',phase_exit=True,long_outro=True)
                report=json.loads((generated/'import-report.json').read_text())
                self.assertEqual(300,report['winnerOutroLifecycle']['duration'])
                self.assertEqual(380,report['sourceObjectPlan']['roundExit']['maximumTicks'])
                self.assertEqual(1,len(report['resourceDelivery']['sourceObjectSounds']))
        finally:sys.path.remove(str(path))
