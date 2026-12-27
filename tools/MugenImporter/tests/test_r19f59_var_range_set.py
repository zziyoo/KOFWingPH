import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from var_range_set_acceptance import generate
class NativeRangeSet(unittest.TestCase):
    def test_unified_archive_uses_one_ordered_range_instruction_per_source_row(self):
        with tempfile.TemporaryDirectory() as td:
            dst,report=generate(Path(td)/'s')
            fighter=json.loads((dst/'fighter.json').read_text());mo=next(m['sourceProgram'] for m in fighter['moves'] if m['sourceProgram']['state']==410)
            ops=mo['controllers'];self.assertEqual(['varrangeset']*6+['varset'],[c['kind'] for c in ops[:7]])
            self.assertEqual([('value',0,59,0),('fvalue',0,59,0),('value',7,9,13),('fvalue',8,8,5)],[(next(k for k in c['values'] if k in ('value','fvalue')),int(c['values']['first']['value']),int(c['values']['last']['value']),int(c['values'].get('value',c['values'].get('fvalue'))['value'])) for c in ops[2:6]])
            self.assertIn('fvar(59)',mo['initialVariables']);self.assertIn('var(59)',mo['initialVariables'])
            self.assertEqual([410,411],report['phaseCoverage']['finalLinked']['root'])

    def test_local_rows_do_not_certify_a_state_entry_or_invert_guard(self):
        from mugen_importer.source_ir import build_ir
        from mugen_importer.native_range_set import inspect_local_ranges
        s='[Statedef 742]\ntype=S\n[State 742, a]\ntype=VarRangeSet\ntrigger1=RoundsExisted=0\nvalue=0\n[State 742, b]\ntype=VarRangeSet\ntrigger1=RoundsExisted=0\nfvalue=0\n[State 742, c]\ntype=VarRangeSet\ntrigger1=Time%2=0\nvalue=3\n[State 742, another scope]\ntype=UnprovenBehavior\ntrigger1=1\n'
        result=inspect_local_ranges(build_ir({'owned.cns':s},''))
        self.assertEqual([(742,0,60,'int'),(742,1,60,'exact-integral-float')],[(x['state'],x['controller'],x['cardinality'],x['bank']) for x in result['products']])
        self.assertTrue(all(x['guard']=='teamSideRoundsExisted=0' and not x['entryVerified'] and not x['runtimeVerified'] for x in result['products']))
        self.assertEqual(1,len(result['rejected']))

    def test_unified_rejects_unknown_or_out_of_bank_and_padded_intersection(self):
        for lane,src in [('root', 'value=1\nfirst=59\nlast=60'),('root','value=var(3)'),('root','fvalue=0.125'),('helper','value=1\nfirst=59\nlast=60'),('helper','value=3\nfvalue=0'),('helper','value=3\nredirectid=3')]:
            with self.subTest(lane=lane,src=src),tempfile.TemporaryDirectory() as td:
                _,report=generate(Path(td)/'s',allow_gaps=True,**{lane+'_rows':'[State 4, invalid range]\ntype=VarRangeSet\ntrigger1=1\n'+src+'\n'})
                self.assertTrue(report['gaps'])
        with tempfile.TemporaryDirectory() as td:
            _,report=generate(Path(td)/'s',allow_gaps=True,root_rows='[State 4,x]\ntype=VarRangeSet\ntrigger1=1\nfirst=3\nlast=3\nvalue=5\n[State 4,y]\ntype=VarSet\ntrigger1=1\nvar(03)=9\n')
            self.assertTrue(report['gaps'])

    def test_separate_moves_cannot_silently_create_a_121st_slot(self):
        with tempfile.TemporaryDirectory() as td:
            _,r=generate(Path(td)/'s',allow_gaps=True,second_root_rows='[State 2, alias]\ntype=VarSet\ntrigger1=1\nvar(03)=9\n')
            self.assertTrue(any('cross-action padded variable alias' in g['reason'] for g in r['gaps']))
            self.assertFalse(r['phaseCoverage']['finalLinked']['root'])
