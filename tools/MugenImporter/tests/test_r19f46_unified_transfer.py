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

    def test_missing_authored_coordinate_is_a_structured_nonplayable_failure(self):
        with tempfile.TemporaryDirectory() as temp:
            folder=Path(temp)/'omitted-coordinate'
            with self.assertRaises(subprocess.CalledProcessError) as failed:
                original.generate(folder,True,localcoord=False)
            self.assertNotEqual(0,failed.exception.returncode)
            output=folder/'generated'
            report_path=output/'import-report.json'
            self.assertTrue(report_path.is_file(),'the unified CLI must emit a readable rejection report')
            report=json.loads(report_path.read_text())
            self.assertEqual('incomplete',report['status'])
            self.assertFalse(report['releaseAccepted'])
            gap=next(g for g in report['gaps'] if g['field']=='localcoord')
            self.assertEqual(('Owned/workshop.def',1,'blocking'),(gap['file'],gap['line'],gap['severity']))
            self.assertTrue(report['gapSummary'])
            self.assertEqual({'root':[],'object':[]},report['phaseCoverage']['finalLinked'])
            self.assertFalse((output/'source-object-plan.json').exists())
            self.assertFalse((output/'visual').exists())
            self.assertFalse(json.loads((output/'fighter.json').read_text())['moves'])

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
