"""An acceptance run may delete only its own unchanged leaves in the two expected directories."""
import os, tempfile, unittest
from pathlib import Path
from windows_object_acceptance import OwnedLeaves

class OutputScopeTests(unittest.TestCase):
    def test_preview_preserves_unowned_files_and_cache_collisions(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d).resolve(); registry=OwnedLeaves(root,'r19f6-owned')
            src=root/'source';src.write_bytes(b'asset');registry.create_preview()
            cache=registry.cache_dir;cache.mkdir(parents=True);(cache/'atlas-000.png-a.ctex').write_text('preexisting')
            registry.copy(src,registry.preview/'manifest.json',registry.preview)
            with self.assertRaises(FileExistsError):registry.copy(src,cache/'atlas-000.png-a.ctex',cache)
            (registry.preview/'unowned.txt').write_text('keep')
            registry.cleanup()
            self.assertFalse((registry.preview/'manifest.json').exists())
            self.assertEqual('keep',(registry.preview/'unowned.txt').read_text())
            self.assertEqual('preexisting',(cache/'atlas-000.png-a.ctex').read_text())

    def test_outside_destination_and_replaced_paths_fail_closed(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d).resolve();reg=OwnedLeaves(root,'r19f6-owned');reg.create_preview()
            src=root/'source';src.write_text('source')
            with self.assertRaises(ValueError):reg.copy(src,root/'not-owned',reg.preview)
            with self.assertRaises(ValueError):reg.copy(src,reg.preview/'..'/'escape',reg.preview)
            owned=reg.preview/'a';reg.copy(src,owned,reg.preview)
            replacement=root/'foreign';replacement.write_text('keep');os.replace(replacement,owned)
            with self.assertRaises(ValueError):reg.cleanup()
            self.assertEqual('keep',owned.read_text())

    def test_symlinked_cache_ancestor_rejected(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d).resolve()/'workspace';root.mkdir();outside=root.parent/'other';outside.mkdir()
            try:(root/'.godot').symlink_to(outside,target_is_directory=True)
            except (OSError,NotImplementedError):self.skipTest('no directory symlink privilege')
            reg=OwnedLeaves(root,'r19f6-owned')
            with self.assertRaises(ValueError):reg.mkdir(reg.cache_dir)
            self.assertEqual([],list(outside.iterdir()))

if __name__=='__main__':unittest.main()
