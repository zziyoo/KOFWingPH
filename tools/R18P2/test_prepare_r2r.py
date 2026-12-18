import tempfile,unittest
from pathlib import Path
from prepare_r2r import target_version,allfiles,read_pe
def dep(rid,version):
  return {'runtimeTarget':{'name':'.NETCoreApp,Version=v8.0/'+rid},'libraries':{'runtimepack.Microsoft.NETCore.App.Runtime.'+rid+'/'+version:{}}}
class Build(unittest.TestCase):
 def test_runtime_native(self):self.assertEqual(target_version(dep('win-x64','8.0.34')),('windows','8.0.34'))
 def test_runtime_linux(self):self.assertEqual(target_version(dep('linux-x64','8.0.34')),('linux','8.0.34'))
 def test_runtime_arch(self):self.assertRaises(ValueError,target_version,dep('win-arm64','8.0.34'))
 def test_runtime_nonrelease(self):self.assertRaises(ValueError,target_version,dep('win-x64','8.0.34-preview'))
 def test_absent_runtimepack(self):
    a=dep('win-x64','8.0.34');a['libraries'].clear();self.assertRaises(ValueError,target_version,a)
 def test_library_extra_version_ambiguity(self):
    a=dep('win-x64','8.0.34');a['libraries'].update(dep('win-x64','8.0.33')['libraries']);self.assertRaises(ValueError,target_version,a)
 def test_native_nonpe(self):
    with tempfile.TemporaryDirectory() as d:
       f=Path(d)/'plain';f.write_text('not managed');self.assertIsNone(read_pe(f))
 def test_unlisted_file_fingerprinted(self):
    with tempfile.TemporaryDirectory() as d:
       p=Path(d);(p/'a').write_bytes(b'x');self.assertEqual(list(allfiles(p)),['a'])
if __name__=='__main__':unittest.main()
