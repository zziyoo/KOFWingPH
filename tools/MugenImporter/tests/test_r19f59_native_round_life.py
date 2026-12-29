import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_life_acceptance import generate

class NativeOpeningLife(unittest.TestCase):
 def test_ordered_life_instructions_remain_between_the_actual_animation_sites(self):
  with tempfile.TemporaryDirectory() as t:
   p=generate(Path(t)/'case');r=json.loads((p/'import-report.json').read_text())
   self.assertFalse(r['gaps'],r['gaps'])
   entry=json.loads((p/'source-object-plan.json').read_text())['nativeRoundEntry']
   self.assertEqual([dict(beforeWrite=0,beforeAnimation=1,value='zero'),
                     dict(beforeWrite=0,beforeAnimation=2,value='maximum')],entry['lifeSteps'])
   self.assertEqual(0,entry['animationSteps'][1]['lifeEquals'])
   self.assertTrue(entry['animationSteps'][1]['aliveEquals'])
 def test_unproved_life_and_identity_are_still_blockers(self):
  for case in ('or','time','duplicate','dynamic','redirect','pause','persistent','float','identity'):
   with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
    p=generate(Path(t)/'case',case);r=json.loads((p/'import-report.json').read_text())
    self.assertTrue(r['gaps']);self.assertFalse((p/'source-object-plan.json').exists())

if __name__=='__main__':unittest.main()
