import hashlib
import os
import sys
import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/Q272'),str(ROOT/'tools/Q273')]
from corpus import load,canonical
from compile_body import compile_body,checked
from mugen_importer.ground_body_product import expr

KYO='f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb'
RUGAL='1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
ZERO='1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4'
KRIZ='f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'

class PeerBodyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        root=Path(os.environ['Q288_ARCHIVES']);engine=Path(os.environ['Q288_ENGINE'])
        cls.banks={b.archive:b for b in (load(p,engine) for p in root.glob('*.zip'))}
    def test_kyo_receiver_current_peer_only_context(self):
        row=compile_body(self.banks[KYO],self.banks[RUGAL],1420)
        self.assertEqual('borrowed-body-v2',row['schema'])
        self.assertEqual({'enemyState':True,'screenBound':True},row['context'])
        self.assertEqual([5100],row['returns'])
        self.assertEqual([1420],[r['state'] for r in row['states']])
        self.assertEqual(['screenbound','changeanim2','selfstate'],[c['kind'] for c in row['states'][0]['controllers']])
        self.assertEqual(KYO,row['issuer']);self.assertEqual(RUGAL,row['receiver'])
    def test_same_peer_state_redirect_requires_explicit_context(self):
        self.assertEqual(expr('Enemy,Stateno != 1415'),checked(expr('Enemy,Stateno != 1415'),allow_peer=True))
        for text in ('Enemy,Vel X','Target,StateNo','Enemy,Life','EnemyNear,StateNo'):
            with self.assertRaises(ValueError):checked(expr(text),allow_peer=True)
        with self.assertRaises(ValueError):checked(expr('Enemy,StateNo'))
    def test_existing_pinned_body_stays_byte_identical(self):
        row=compile_body(self.banks[ZERO],self.banks[KRIZ],231)
        self.assertEqual('borrowed-body-v1',row['schema'])
        self.assertEqual('373d3b88af0dd7c96753998dcbb189d92a359a758d33e8b837c0938793abe5da',hashlib.sha256(canonical(row)).hexdigest())

if __name__=='__main__':unittest.main()
