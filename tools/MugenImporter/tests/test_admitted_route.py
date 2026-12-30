import hashlib
import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import zipfile

from mugen_importer.admitted_route import compile_route, PROFILE, PRODUCTS, ROOT

class AdmittedRouteTests(unittest.TestCase):
    def test_unknown_source_and_profile_leave_no_output(self):
        with TemporaryDirectory() as d:
            root=Path(d)
            archive=root/'unknown.zip'
            with zipfile.ZipFile(archive,'w') as z:
                z.writestr('unknown.def','[Info]\nname=Unknown\n')
            for route in (PROFILE,'unproved','auto'):
                with self.assertRaises(ValueError):
                    compile_route(archive,root,root/'out',route)
                self.assertFalse((root/'out').exists())

    def test_output_must_be_new_and_private(self):
        with TemporaryDirectory() as d:
            root=Path(d)
            for out in (root,ROOT/'tools/Q283/refused-output'):
                with self.assertRaisesRegex(ValueError,'private new'):
                    compile_route(root/'unused.zip',root,out,PROFILE)

    @unittest.skipUnless(os.environ.get('Q283_ARCHIVE') and os.environ.get('Q283_ENGINE'),'private source fixture not selected')
    def test_real_package_recompiled_and_unsupported_engine_refused(self):
        archive=Path(os.environ['Q283_ARCHIVE']);engine=Path(os.environ['Q283_ENGINE'])
        with TemporaryDirectory() as d:
            root=Path(d)
            first=compile_route(archive,engine,root/'one',PROFILE)
            second=compile_route(archive,engine,root/'two',PROFILE)
            self.assertEqual(first,second)
            self.assertEqual(set(p.name for p in (root/'one').iterdir()),set(PRODUCTS)|{'manifest.json'})
            for p in (root/'one').iterdir():
                self.assertEqual(p.read_bytes(),(root/'two'/p.name).read_bytes())
                if p.name in PRODUCTS:
                    self.assertEqual(hashlib.sha256(p.read_bytes()).hexdigest(),PRODUCTS[p.name])
            with self.assertRaises(ValueError):
                compile_route(archive,root,root/'bad',PROFILE)
            self.assertFalse((root/'bad').exists())

if __name__=='__main__':
    unittest.main()
