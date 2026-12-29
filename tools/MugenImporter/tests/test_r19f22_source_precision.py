import importlib.util
import struct
import unittest
from test_r19f7_global_source import ROOT,AIR,POLICY,DOMAIN
from mugen_importer.combat import SourceInputs,compile_character
from mugen_importer.source_float import bits

spec=importlib.util.spec_from_file_location('precision_acceptance',ROOT/'tools/R19F/precision_acceptance.py')
fixture=importlib.util.module_from_spec(spec);spec.loader.exec_module(fixture)


class SourcePrecisionTests(unittest.TestCase):
    def test_whole_graph_selects_one_numeric_model_and_preserves_omission(self):
        f,_,r=compile_character(SourceInputs({'owned.cns':fixture.source()},info={'mugenversion':'1.0','localcoord':'320'}),AIR,POLICY,'Precision','precision',source_domain=DOMAIN)
        self.assertFalse(r['gaps'],r['gaps'])
        d=next(d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==73)
        states=[d,*d['states']]
        self.assertTrue(all(s['program']['sourceFloatMotion'] for s in states))
        inherited=next(s for s in states if s['program']['state']==804)['program']
        self.assertNotIn('initialSourceVelocity',inherited)
        landed=next(s for s in states if s['program']['state']==805)['program']
        self.assertEqual({'x':0,'y':0x80000000},landed['initialSourceVelocity'])
        self.assertIn('float32',str(d))
        self.assertEqual([181,188],r['coverage']['linked'])

    def test_source_literals_follow_binary32_boundary_and_reject_unproved_inputs(self):
        row={'entries':[]}
        for value in ('0.123456789123456789','-0.123456789123456789','+0.0','-0.0','.0000000000000000000000000000000000000000000014'):
            self.assertEqual(struct.unpack('<I',struct.pack('<f',float(value)))[0],bits(value,row,'x'))
        for value in ('NaN','inf','1/3','257.0','1e100','var(0)'):
            with self.assertRaises(ValueError):bits(value,row,'x')
        f,_,r=compile_character({'owned.cns':fixture.source()},AIR,POLICY,'Precision','precision',source_domain=DOMAIN)
        self.assertFalse(f['moves'])
        self.assertTrue(any('dialect' in g['reason'] for g in r['gaps']))
