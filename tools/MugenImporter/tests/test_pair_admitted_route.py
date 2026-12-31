import json
import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from mugen_importer.admitted_route import archive_digest,compile_route,matching_profiles,PROFILE,ARCHIVE

ZERO='1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4'
KRIZ='f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'
PAIR='zero-krizalid-ground-contact'

class PairAdmissionTests(unittest.TestCase):
    def test_semantic_order_not_permutable(self):
        self.assertEqual([PAIR],matching_profiles(ZERO,KRIZ))
        self.assertEqual([],matching_profiles(KRIZ,ZERO))
        self.assertEqual([],matching_profiles(ZERO,ZERO))
        self.assertEqual([],matching_profiles(ZERO))
        self.assertEqual([PROFILE],matching_profiles(ARCHIVE))
        self.assertEqual([],matching_profiles(ARCHIVE,KRIZ))

    def test_unknown_pair_never_emits_package(self):
        with TemporaryDirectory() as d:
            p=Path(d);a=p/'a.zip';b=p/'b.zip'
            a.write_bytes(b'one');b.write_bytes(b'two')
            for profile in ('auto',PAIR):
                with self.assertRaises(ValueError):
                    compile_route(a,p,p/'out',profile,receiver_archive=b)
                self.assertFalse((p/'out').exists())

    @unittest.skipUnless(os.getenv('Q287_ARCHIVES') and os.getenv('Q287_ENGINE'),'private source fixtures missing')
    def test_actual_two_bank_compile_order_and_rejection(self):
        banks={archive_digest(p):p for p in Path(os.environ['Q287_ARCHIVES']).glob('*.zip')}
        engine=Path(os.environ['Q287_ENGINE'])
        with TemporaryDirectory() as d:
            p=Path(d);a,b=banks[ZERO],banks[KRIZ]
            for issuer,receiver in ((b,a),(a,a),(a,None)):
                with self.assertRaises(ValueError):
                    compile_route(issuer,engine,p/'bad',PAIR,receiver_archive=receiver)
                self.assertFalse((p/'bad').exists())
            digest=compile_route(a,engine,p/'one','auto',receiver_archive=b)
            manifest=json.loads((p/'one'/'manifest.json').read_bytes())
            self.assertEqual('source-admitted-route-v2',manifest['schema'])
            self.assertEqual(PAIR,manifest['profile'])
            self.assertEqual({'issuer':ZERO,'receiver':KRIZ},manifest['archives'])
            self.assertFalse(manifest['wholeRole'])
            self.assertFalse(manifest['formalRoster'])
            self.assertEqual(set(manifest['products'])|{'manifest.json'}, {f.name for f in (p/'one').iterdir()})
            self.assertEqual(digest,archive_digest(p/'one'/'manifest.json'))
            self.assertEqual(digest,compile_route(a,engine,p/'two',PAIR,receiver_archive=b))
            for f in (p/'one').iterdir():self.assertEqual(f.read_bytes(),(p/'two'/f.name).read_bytes())

if __name__=='__main__':unittest.main()
