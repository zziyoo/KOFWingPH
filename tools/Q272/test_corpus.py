"""Private five-role cross-owner regression; exact source archives supplied externally."""
import hashlib
import json
import os
from pathlib import Path
import unittest
import tempfile
import shutil

from corpus import build,load,summary,check_engine,NATIVE_PINS
from mugen_importer.contact_ownership_graph import inventory,verify

ZERO="1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4"
KRIZ="f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2"
KYO="f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb"
RUGAL="1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390"
TERRY="299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698"

@unittest.skipUnless(os.getenv('Q272_PRIVATE') and os.getenv('Q272_ENGINE'),'private original archives')
class RealCorpusTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.p=Path(os.environ['Q272_PRIVATE'])
        cls.engine=Path(os.environ['Q272_ENGINE'])
        cls.banks={}
        for path in cls.p.joinpath('archives').glob('*.zip'):
            bank=load(path,cls.engine);cls.banks[bank.archive]=bank
        cls.report=build(cls.p/'archives',cls.engine)
        cls.pairs={(r['issuer'],r['receiver']):r for r in cls.report['pairs']}

    def test_original_five_bank_matrix(self):
        self.assertEqual(set(self.banks),{ZERO,KRIZ,KYO,RUGAL,TERRY})
        s=summary(self.report)
        self.assertEqual((s['sources'],s['orderedPairs']),(5,25))
        self.assertEqual(sum(b['sourceTransferSites'] for b in s['banks']),168)
        self.assertEqual(sum(len(p['routes']) for p in self.report['pairs']),840)
        self.assertEqual(sum(b['pairReferenceCandidates']['resolved'] for b in s['banks']),388)
        self.assertEqual(s['wholeRolesCertified'],0)
        self.assertFalse(any(g['runtimeComplete'] for p in self.report['pairs'] for g in p['routes']))

    def test_same_real_state_different_actor_and_sprite_bank(self):
        # A real hit request proved in Q271A/B. In this generic graph both
        # living and dead returns are dependency requirements, not grants.
        r,=[r for r in self.pairs[ZERO,KRIZ]['routes'] if r['origin']['state']==230 and r['dispatch']['field']=='p2stateno']
        self.assertEqual([s['number'] for s in r['borrowedStates']],[231,232])
        self.assertEqual(sorted(s['number'] for s in r['receiverReturns']),[5120,5150])
        self.assertTrue(all(s['status']=='externalCommonDeclared' for s in r['receiverReturns']))
        actual=(self.p/'evidence'/'borrow-0.json').read_bytes()
        self.assertEqual(hashlib.sha256(actual).hexdigest(),"ef1af45bbfcb71790d8331b99db10216806b7e5b400dc93d7d92a64d952b7665")
        q=json.loads(actual)
        self.assertEqual(q['owner'],ZERO);self.assertEqual(q['target'],KRIZ)
        self.assertEqual(r['origin']['line'],next(x['line'] for x in q['attack']['controllers'] if x['kind']=='hitdef'))
        for animation,body in zip(r['animations'],q['borrowed'],strict=True):
            with self.subTest(action=animation['action']):
                self.assertEqual(animation['action'],body['state'])
                self.assertEqual((animation['animationLibrary'],animation['spriteLibrary']),('issuer','receiver'))
                self.assertEqual(animation['status'],'resolved')
                self.assertEqual({tuple(v) for v in animation['requiredSprites']},{tuple(v) for v in body['track']['sprites']})
                self.assertEqual(animation['frameCount'],len(body['track']['durations']))
        # This route has a different receiver's state/common requirements
        # on the mirror pairing, without changing the issuer's route.
        m,=[r for r in self.pairs[ZERO,ZERO]['routes'] if r['origin']['state']==230 and r['dispatch']['field']=='p2stateno']
        self.assertEqual(r['dispatch'],m['dispatch'])
        self.assertNotEqual(r['receiverReturns'],m['receiverReturns'])
        self.assertFalse(r['runtimeComplete'] or m['runtimeComplete'])

    def test_native_owner_semantics_pin_rejects_modified_compiler(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            for name in NATIVE_PINS:
                q=root/name;q.parent.mkdir(parents=True,exist_ok=True)
                shutil.copyfile(self.engine/name,q)
            check_engine(root)
            with (root/'src/compiler_functions.go').open('ab') as f:f.write(b'\n// changed')
            with self.assertRaises(ValueError):check_engine(root)

    def test_real_conditional_throw_choices_and_pair_binding(self):
        for owner,other,expected in ((KRIZ,ZERO,{820,822}),(KYO,KRIZ,{820,840})):
            r,=[r for r in self.pairs[owner,other]['routes'] if r['origin']['state']==800 and r['dispatch']['field']=='p2stateno']
            self.assertEqual(set(r['dispatch']['destinations']),expected)
            self.assertFalse(r['runtimeComplete'])
            verify(self.banks[owner],self.banks[other],self.pairs[owner,other])
            with self.assertRaises(ValueError):
                verify(self.banks[other],self.banks[owner],self.pairs[owner,other])

if __name__=='__main__':unittest.main()
