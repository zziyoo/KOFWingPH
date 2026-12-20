"""The unified CLI either links the authored shared corpus or keeps it inert."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from actor_corpus_acceptance import generate


class AuthoredActorCorpusTests(unittest.TestCase):
    def test_own_a_and_h_states_are_linked_in_one_definition(self):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'actor',True)
            report=json.loads((out/'import-report.json').read_text())
            self.assertEqual([],report['gaps'])
            self.assertEqual([150,152,154,800,801,820,5000,5010,5020],report['phaseCoverage']['finalLinked']['object'])
            self.assertEqual([],report['phaseCoverage']['coreVerified']['object'])
            (body,)=json.loads((out/'source-object-plan.json').read_text())['definitions']
            self.assertEqual(711,body['sourceId'])
            attack_state=next(v for v in body['states'] if v['program']['state']==820)
            self.assertEqual('A',attack_state['headerAxes']['moveType'])
            self.assertIn('hitdef',[c['kind'] for c in attack_state['program']['controllers']])
            self.assertEqual([],body['combat']['phases'][0]['attacks'])  # not the legacy elapsed-time attack adapter
            self.assertEqual([820],[r['state'] for r in body['stateCombat'] if r['attacks']])

    def test_recovery_motion_outside_runtime_contract_is_diagnosed_by_the_unified_cli(self):
        for fault in ('recoveryTurn','recoveryVelSet','recoveryVelAdd','recoveryPosAdd','recoveryHeadVelocity'):
            with self.subTest(fault=fault),tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/'reject',True,fault)
                report=json.loads((out/'import-report.json').read_text())
                self.assertTrue(report['gaps'],'an unplayable owned motion must not be advertised as linked')
                self.assertIn('owned A/H motion',json.dumps(report['gaps']))
                self.assertEqual([],report['phaseCoverage']['finalLinked']['object'])
                self.assertFalse((out/'source-object-plan.json').exists())

    def test_unproved_authored_windows_and_unopted_corpora_stay_unplayable(self):
        for fault,anchor in [('activation','first active'),('exit','authored exit'),('inactiveAttack','no Clsn1'),('notOptedIn','movetype')]:
            with self.subTest(fault=fault),tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/'reject',True,fault)
                report=json.loads((out/'import-report.json').read_text())
                self.assertTrue(report['gaps'])
                self.assertIn(anchor,json.dumps(report['gaps']))
                self.assertEqual([],report['phaseCoverage']['finalLinked']['object'])
                self.assertFalse((out/'source-object-plan.json').exists())
