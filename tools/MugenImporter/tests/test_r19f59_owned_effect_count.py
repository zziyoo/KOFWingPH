import json
import sys
import tempfile
import unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/'R19F'))
from root_palette_bootstrap_acceptance import generate

class OwnedEffectCountTests(unittest.TestCase):
    def report(self,case):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'authored','input-preintro-config-global-bars-retained-count-'+case)
            plan=out/'source-object-plan.json'
            return json.loads((out/'import-report.json').read_text()),json.loads(plan.read_text()) if plan.is_file() else None
    def test_exact_own_population_closed_against_real_root_producers(self):
        for case,idn in [('active',58),('renumbered',173),('multi-state',58)]:
            with self.subTest(case=case):
                r,p=self.report(case)
                self.assertFalse(r['gaps'],r['gaps'][:2]);self.assertIsNotNone(p)
                self.assertEqual([410,411],r['coverage']['linked'])
                w,=[w for w in p['globalControllers'] if w['slot']=='var(25)' and w['value']['value']=='1']
                count=w['condition']['args'][1]['args'][0]
                self.assertEqual(('numexplod','',str(idn)),(count['kind'],count['value'],count['args'][0]['value']))
                self.assertEqual([410,411] if case=='multi-state' else [410,410],[q['state'] for q in w['ownedEffectSources']])
                ge=r['objectGraph']['edges'];self.assertEqual(2,len([e for e in ge if e['kind']=='provides-owned-effect-count']))
                self.assertEqual(1,len([e for e in ge if e['kind']=='reads-committed-owned-effect-count']))
    def test_wrong_owner_cardinality_or_unclosed_conditions_are_not_zero(self):
        for case in ('helper-only','unlinked-root','enemy','extra','unknown-id','dynamic','wrong-threshold','op-only','wildcard'):
            with self.subTest(case=case):
                r,p=self.report(case)
                self.assertTrue(r['gaps']);self.assertIsNone(p)
                self.assertEqual([],r['coverage']['linked'])
                wanted=('no bounded same-root source producer corpus' if case in ('helper-only','unknown-id') else
                        'unclosed root action generator' if case=='unlinked-root' else 'complete eligible opening interval')
                self.assertTrue(any(wanted in e['reason'] for e in r['gaps']),r['gaps'][:3])
    def test_unread_root_and_helper_effects_do_not_add_a_global_count_dependency(self):
        r,p=self.report('unread');self.assertIsNotNone(p);self.assertFalse(r['gaps'])
        self.assertFalse(any(e['kind']=='reads-committed-owned-effect-count' for e in r['objectGraph']['edges']))
    def test_unproved_extra_cmd_and_other_global_reads_remain_blocked_in_original_source(self):
        for case,wanted in [('extra-cmd-count','pure ChangeState'),('extra-write-count','interval-proved integral expression')]:
            with self.subTest(case=case):
                r,p=self.report(case)
                self.assertIsNone(p);self.assertEqual([],r['coverage']['linked'])
                self.assertTrue(any(wanted in gap['reason'] for gap in r['gaps']),r['gaps'])
        r,p=self.report('extra-write-control')
        self.assertIsNotNone(p);self.assertEqual([410,411],r['coverage']['linked']);self.assertFalse(r['gaps'])
