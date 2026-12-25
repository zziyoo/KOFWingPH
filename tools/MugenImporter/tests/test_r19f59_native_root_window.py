import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_window_acceptance import generate
class NativePersistentWindow(unittest.TestCase):
 def test_authored_full_and_sparse_are_not_the_same_admission(self):
  for case,expected in [('full',60),('sparse',4)]:
   with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
    p=generate(Path(t)/'case',case);r=json.loads((p/'import-report.json').read_text())
    self.assertFalse(r['gaps'],r['gaps']);j=json.loads((p/'source-object-plan.json').read_text())
    self.assertEqual((expected,30),(len(j['rootNativeIntegers']['floatSlots']),j['rootNativeIntegers']['floatPersistFrom']))
    self.assertEqual(60,len(j['rootNativeIntegers']['slots']))
    host=r['nativeRoundHostEvidence'];spans=host['ownedRangeStorageEvidence']
    self.assertEqual(1+(case=='full'),len(spans))
    for span in spans:
      threshold=30 if span['bank']=='exact-integral-float' else 9
      self.assertEqual((0,59,threshold,60-threshold),(span['first'],span['last'],span['resettable'],span['retainedIfSameActor']))
      self.assertFalse(span['sourceStateExecuted'] or span['linkedFromThisEvidence'])

 def test_unproved_source_indices_cannot_be_normalized_into_native_slots(self):
  for case in ('nonascii-high','nonascii-low','unknown-high','raw-alias','integer-unicode-dest','indexed-unicode-dest','unicode-value','unicode-predicate'):
   with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
    p=generate(Path(t)/'case',case);r=json.loads((p/'import-report.json').read_text())
    self.assertTrue(r['gaps']);self.assertFalse((p/'source-object-plan.json').exists())
