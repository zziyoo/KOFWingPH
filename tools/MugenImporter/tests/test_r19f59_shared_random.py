"""Real original ZIPs retain independent runtime Random expressions and one object bank."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from shared_random_acceptance import generate
from mugen_importer.whole_registry import _variables,SourceGap


class SharedRandomImport(unittest.TestCase):
    def test_unified_zip_preserves_root_and_object_samples_and_shared_state_bank(self):
        with tempfile.TemporaryDirectory() as d:
            dest,report=generate(Path(d)/'source')
            self.assertEqual([],report['gaps'])
            fighter=json.loads((dest/'fighter.json').read_text(encoding='utf-8'))
            plan=json.loads((dest/'source-object-plan.json').read_text(encoding='utf-8'))
            move=next(m for m in fighter['moves'] if m['sourceProgram']['state']==410)
            samples=[c for c in move['sourceProgram']['controllers'] if c['kind']=='varset' and
                     any(v=={'kind':'symbol','value':'random','args':[]} for v in c['values'].values())]
            self.assertEqual(2,len(samples))
            for obj in plan['definitions']:
                programs=[obj['program'],*[s['program'] for s in obj.get('states',[])]]
                if not any(p['state']==701 for p in programs):continue
                self.assertTrue(all(p['initialVariables']=={'var(3)':0} for p in programs))
                self.assertEqual(1,sum(c['kind']=='varset' for p in programs for c in p['controllers']))
            self.assertEqual({'root':[410,411],'object':[701,702,703]},report['phaseCoverage']['finalLinked'])
            self.assertGreater(report['resourceDelivery']['decodedPages'],0)

    def test_index_form_writes_do_not_hide_incoming_reads_or_persistent_bank_aliases(self):
        def state(*controls):return {'controllers':[{'type':kind,'file':'owned','line':i+1,'entries':entries}
            for i,(kind,entries) in enumerate(controls)]}
        for index,slot in [('v','var(8)'),('fv','fvar(8)')]:
            good=state(('varset',[(index,'8'),('value','Random'),('trigger1','1')]),
                       ('varset',[(slot,'1'),('trigger1',slot+'>0')]))
            self.assertEqual({slot:0},_variables(good))
            with self.assertRaises(SourceGap):_variables(good,root_slots=[slot])
            bad=state(('varset',[(index,'8'),('value',slot+'+1'),('trigger1','1')]))
            with self.assertRaises(SourceGap):_variables(bad)


if __name__=='__main__':unittest.main()
