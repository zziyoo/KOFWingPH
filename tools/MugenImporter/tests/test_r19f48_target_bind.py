import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from target_bind_acceptance import generate


class TargetBindUnifiedTests(unittest.TestCase):
    def test_authored_target_bind_and_physical_h_remain_explicit_paired_dependencies(self):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'issuer',True)
            report=json.loads((out/'import-report.json').read_text())
            self.assertEqual([],report['gaps'])
            self.assertEqual('isolated-generated-requires-pair',report['status'])
            self.assertEqual([],report['phaseCoverage']['finalLinked']['object'])
            (dep,)=[x for row in report['states'] for x in row['dependencies'] if x.get('kind')=='targetbind']
            self.assertTrue(dep['binding']['pairRequired'])
            self.assertEqual(4,dep['binding']['operands']['time'])
            m=json.loads((out/'fighter.json').read_text())['moves'][0]
            (bind,)=[c for c in m['sourceProgram']['controllers'] if c['kind']=='targetbind']
            self.assertEqual({'id':'27','index':'1','time':'4','x':'11','y':'-18'}, {k:v['value'] for k,v in bind['values'].items()})
            body=json.loads((out/'source-object-plan.json').read_text())
            self.assertTrue(body['targetStateDomain']['bindingRuntime'])
            (h,)=[v for v in body['definitions'][0]['states'] if v['program']['state']==5050]
            self.assertEqual({'type':'A','moveType':'H','physics':'N'},h['headerAxes'])
            self.assertEqual(['veladd','varset','selfstate'],[c['kind'] for c in h['program']['controllers']])

    def test_unproved_bind_selector_and_unbounded_time_cannot_publish_any_moves(self):
        for fault in ('guard','time','fall','pause','redirect','z','without','both','bound-motion','unguarded-gravity','recovery-add','recovery-set','unguarded-state'):
            with self.subTest(fault=fault),tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/'issuer',True,fault=fault)
                report=json.loads((out/'import-report.json').read_text())
                self.assertTrue(report['gaps']);self.assertIn('TargetBind',json.dumps(report['gaps']))
                self.assertEqual([],json.loads((out/'fighter.json').read_text())['moves'])
                self.assertFalse((out/'source-object-plan.json').exists())
