import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_animation_acceptance import generate
class NativeRootAnimation(unittest.TestCase):
 def test_ordered_own_animation_requires_source_and_stays_at_exact_writer_position(self):
  for case,at in [('before',0),('after',2),('reset',0),('new',0)]:
   with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
    p=generate(Path(t)/'case',case);r=json.loads((p/'import-report.json').read_text())
    self.assertFalse(r['gaps'],r['gaps'])
    plan=json.loads((p/'source-object-plan.json').read_text())['nativeRoundEntry']
    animation=9183 if case=='new' else 9901
    self.assertEqual([dict(beforeWrite=at,slot=23,equals=7,animation=animation)],plan['animationSteps'])
    info=r['nativeRoundHostEvidence']['ownedAnimationEvidence'][0]
    self.assertTrue(info['literalAIRBodySupported']);self.assertEqual(animation,info['changeTo']);self.assertFalse(info['sourceStateExecuted'])
 def test_no_unsafe_provider_or_unproved_expression(self):
  for case in ('unresolved','redirect','external','emptyguard','duplicate','copy','missing-image','interpolate','blend','scale','numeric'):
   with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
    p=generate(Path(t)/'case',case);r=json.loads((p/'import-report.json').read_text())
    self.assertTrue(r['gaps']);self.assertFalse((p/'source-object-plan.json').exists())
