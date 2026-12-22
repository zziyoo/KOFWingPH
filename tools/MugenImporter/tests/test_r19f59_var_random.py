"""VarRandom is an ordered write and never a constant or another stream."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from var_random_acceptance import generate
from mugen_importer.native_random import literal_var_random
from mugen_importer.whole_registry import _variables,SourceGap
from mugen_importer.combat_profile import runtime_document


class NativeVarRandomImport(unittest.TestCase):
    def test_unified_zip_keeps_default_reversed_and_one_argument_ranges(self):
        with tempfile.TemporaryDirectory() as d:
            dest,report=generate(Path(d)/'source')
            self.assertEqual([],report['gaps'])
            fighter=json.loads((dest/'fighter.json').read_text(encoding='utf-8'))
            plan=json.loads((dest/'source-object-plan.json').read_text(encoding='utf-8'))
            move=next(m for m in fighter['moves'] if m['sourceProgram']['state']==410)
            writes={k:v for c in move['sourceProgram']['controllers'] for k,v in c['values'].items() if v['kind']=='randomrange'}
            self.assertEqual({'var(8)':('0','1000'),'var(9)':('19','-13')},
                {k:tuple(a['value'] for a in v['args']) for k,v in writes.items()})
            for obj in plan['definitions']:
                programs=[obj['program'],*[s['program'] for s in obj.get('states',[])]]
                if not any(p['state']==701 for p in programs):continue
                self.assertTrue(all(p['initialVariables']=={'var(3)':0} for p in programs))
                samples=[v for p in programs for c in p['controllers'] for v in c['values'].values() if v['kind']=='randomrange']
                self.assertEqual(1,len(samples));self.assertEqual(('0','37'),tuple(a['value'] for a in samples[0]['args']))
            self.assertEqual({'root':[410,411],'object':[701,702,703]},report['phaseCoverage']['finalLinked'])

    def test_unified_archive_rejects_unproved_leading_plus_on_root_and_object(self):
        for name,params in [('root',{'root_slot':'+8'}),('object',{'helper_range':'+37'})]:
            with self.subTest(owner=name),tempfile.TemporaryDirectory() as d:
                _,report=generate(Path(d)/'source',allow_gaps=True,**params)
                self.assertTrue(report['gaps'],msg='must not link unproved unary plus')
                self.assertIn('requires a proved literal integer',str(report['gaps']))
                self.assertFalse(report['phaseCoverage']['finalLinked']['root'])

    def test_literal_endpoints_cover_all_integer_slots_and_do_not_draw_during_compilation(self):
        for slot in range(60):
            for raw,expected in [(None,(0,1000)),('7',(0,7)),('19,-13',(-13,19)),
                                 ('7,7',(7,7)),('-2147483648,2147483647',(-2147483648,2147483647))]:
                key,expr,span=literal_var_random({'v':str(slot),**({} if raw is None else {'range':raw})})
                self.assertEqual(f'var({slot})',key);self.assertEqual(expected,span)
                doc,bounds=runtime_document(expr,{},return_bounds=True)
                self.assertEqual('randomrange',doc['kind']);self.assertEqual(span,bounds)

    def test_unproved_operands_and_incoming_reads_fail_closed(self):
        for row in [{'v':'60'},{'v':'-1'},{'v':'var(2)'},{'v':'1','range':'Random'},
                    {'v':'1','range':'1,2,3'},{'v':'1','range':'2147483648'},
                    {'v':'1','redirectid':'23'},{'fv':'1'},{'v':'1','range':'1.5'}]:
            with self.subTest(row=row),self.assertRaises(ValueError):literal_var_random(row)
        def state(condition):return {'controllers':[{'type':'varrandom','file':'owned','line':1,
            'entries':[('v','27'),('trigger1',condition)]}]}
        self.assertEqual({'var(27)':0},_variables(state('1')))
        with self.assertRaises(SourceGap):_variables(state('var(27)>0'))
        with self.assertRaises(SourceGap):_variables(state('1'),root_slots=['var(27)'])


if __name__=='__main__':unittest.main()
