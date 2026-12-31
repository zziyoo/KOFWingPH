import os,sys,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/Q272'),str(ROOT/'tools/Q273')]
from corpus import load
from capture_schedule import compile_capture
from test_peer_body import KYO,RUGAL

class CaptureScheduleTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        p=Path(os.environ['Q288_ARCHIVES']);e=Path(os.environ['Q288_ENGINE'])
        cls.banks={b.archive:b for b in (load(x,e) for x in p.glob('*.zip'))}
    def test_ordered_overlap_and_terminal_hit_from_original_air(self):
        result=compile_capture(self.banks[KYO],self.banks[RUGAL],1410,1415,1420)
        self.assertEqual(53,result['contactAge'])
        self.assertEqual(54,len(result['frames']))
        self.assertEqual(['posadd','targetbind'],[r['kind'] for r in result['frames'][0]['ops']])
        overlap=result['frames'][3]['ops']
        self.assertEqual([[42,-90],[42,-122]],[r['pos'] for r in overlap])
        self.assertEqual(['targetbind','hitdef'],[r['kind'] for r in result['frames'][53]['ops']])
        self.assertEqual(100,result['frames'][53]['ops'][-1]['damage'])
        self.assertEqual([22,-139,60,-93],result['frames'][53]['strike'][0])
        self.assertEqual([-20,-23,19,22],result['frames'][53]['hurt'][0])
        self.assertEqual(100,result['attack']);self.assertEqual(200,result['defense'])
    def test_wrong_contact_owner_or_entry_refused(self):
        for entry in (1405,1400):
            with self.assertRaises(ValueError):compile_capture(self.banks[KYO],self.banks[RUGAL],entry,1415,1420)

if __name__=='__main__':unittest.main()
