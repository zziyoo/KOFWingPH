import os,sys,unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q272'))
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q273'))
from corpus import load,canonical
from contact_binding import contact_binding

class ActualBinding(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        root=Path(os.environ['Q275_ARCHIVES'])
        cls.bank=load(root/'terry.zip',Path(os.environ['Q275_ENGINE']))
    def test_real_terry_mirror_contact(self):
        b=contact_binding(self.bank,self.bank,1552,5620)
        self.assertEqual(b['entry'],5620)
        self.assertEqual(b['receiverPause'],13)
        self.assertEqual(b['owner'],b['receiver'])
        self.assertEqual(b['dispatch'],'issuer')
        self.assertFalse(b['hostAdmitted'])
    def test_wrong_source_state_or_entry_rejected(self):
        for state,entry in ((1551,5620),(1552,5622),(999999,5620)):
            with self.assertRaises(ValueError):contact_binding(self.bank,self.bank,state,entry)
