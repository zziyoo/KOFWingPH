"""Exercise the real two-archive unified CLI and its fail-closed publication boundary."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
import target_state_acceptance as original


class F46PairedSourceTests(unittest.TestCase):
    def test_distinct_authored_corpora_have_separate_receiver_and_issuer_obligations(self):
        with tempfile.TemporaryDirectory() as temp:
            for issuer in (False,True):
                out=original.generate(Path(temp)/str(issuer),issuer)
                report=json.loads((out/'import-report.json').read_text())
                self.assertEqual(report['targetStatePairing'],'required-at-roster-load')
                self.assertEqual('isolated-generated-requires-pair',report['status'])
                for stage in ('finalLinked','dependencyClosed','coreVerified','windowsVerified'):
                    self.assertEqual({'root':[],'object':[]},report['phaseCoverage'][stage])
                self.assertEqual([100],report['coverage']['intraArchiveRootClosed'])
                self.assertEqual([100],report['phaseCoverage']['locallyGenerated']['root'])
                data=json.loads((out/'source-object-plan.json').read_text())['targetStateDomain']
                self.assertEqual([320,240],data['localCoord']);self.assertIn(5000,data['emptyReceiverAnimations'])
                self.assertNotIn(800,data['emptyReceiverAnimations'])
                self.assertEqual([(8820,[8820,8821],[801])] if issuer else [],
                    [(b['entry'],b['states'],b['returns']) for b in data['bindings']])

    def test_omitted_count_or_root_only_selector_is_not_an_isolated_playable_action(self):
        make=original.controller
        for replacement in ('no_count','root'):
            def edit(state,label,kind,trigger,fields):
                if kind=='TargetState':
                    if replacement=='no_count':fields=fields.replace('triggerall=NumTarget(27)>1\n','')
                    else:trigger=trigger.replace('=1','=0')
                return make(state,label,kind,trigger,fields)
            with self.subTest(replacement=replacement),tempfile.TemporaryDirectory() as temp,patch.object(original,'controller',edit):
                where=Path(temp)/'negative'
                with self.assertRaises((ValueError,subprocess.CalledProcessError)):
                    original.generate(where,True)
                report=json.loads((where/'generated/import-report.json').read_text())
                self.assertTrue(report['gaps'])
                self.assertIn('IsHelper',json.dumps(report['gaps']))
                self.assertFalse(json.loads((where/'generated/fighter.json').read_text())['moves'])
