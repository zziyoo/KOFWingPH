import pathlib
import tempfile
import unittest
from test_check_windows_package import pack
from ci_package import stage_assets, verify_pck

class CiPackageTests(unittest.TestCase):
    def test_stage_only_approved_converted_assets(self):
        with tempfile.TemporaryDirectory() as t:
            root = pathlib.Path(t)
            a, s = root/'assets', root/'source'
            p = a/'data/characters/terry98-mvp-d-default/atlas-000.png'
            p.parent.mkdir(parents=True); p.write_bytes(b'converted')
            s.mkdir()
            paths = stage_assets(a, s)
            self.assertEqual(paths, ['data/characters/terry98-mvp-d-default/atlas-000.png'])
            self.assertEqual((s/paths[0]).read_bytes(), b'converted')
            self.assertEqual(stage_assets(a,s), paths)

    def test_collision_or_raw_archive_is_refused_without_copying(self):
        with tempfile.TemporaryDirectory() as t:
            root = pathlib.Path(t); a=root/'assets'; s=root/'source'
            p=a/'data/characters/terry98-mvp-d-default/atlas-000.png'
            p.parent.mkdir(parents=True); p.write_bytes(b'converted')
            s.mkdir(); (a/'data/characters/terry98-mvp-d-default/source.zip').write_bytes(b'raw')
            with self.assertRaisesRegex(ValueError, 'Unexpected asset'):
                stage_assets(a,s)
            self.assertFalse((s/'data').exists())
            (a/'data/characters/terry98-mvp-d-default/source.zip').unlink()
            target=s/p.relative_to(a);target.parent.mkdir(parents=True);target.write_bytes(b'current')
            with self.assertRaisesRegex(ValueError,'collision'):stage_assets(a,s)
            self.assertEqual(target.read_bytes(),b'current')

    def test_bgm_and_asset_remaps_must_exist_and_mods_stay_out(self):
        bgm='data/audio/bgm/menu.mp3'; atlas='data/characters/terry98-mvp-d-default/atlas-000.png'
        target='.godot/imported/menu.mp3-fixture.mp3str'; texture='.godot/imported/atlas-fixture.ctex'
        entries={'project.binary':b'ECFG','data/roster.json':{},bgm+'.import':f'path="res://{target}"\n'.encode(),
                 target:b'BGM',atlas+'.import':f'path="res://{texture}"\n'.encode(),texture:b'GST2'}
        self.assertEqual(verify_pck(pack(entries),[bgm,atlas]),len(entries))
        for key in (target,texture):
            bad=dict(entries);del bad[key]
            with self.assertRaisesRegex(ValueError,'missing'):verify_pck(pack(bad),[bgm,atlas])
        entries['mods/unwanted/pack.json']={}
        with self.assertRaisesRegex(ValueError,'Unexpected packaged'):verify_pck(pack(entries),[bgm,atlas])

if __name__=='__main__':unittest.main()
