import hashlib
import json
import pathlib
import tempfile
import unittest
from test_check_windows_package import pack
from ci_package import stage_assets, verify_pck, stage_imports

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

    def test_source_assets_are_distinct_from_external_import_catalog(self):
        def put(root, rel, data):
            p=root/rel;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
            return hashlib.sha256(data).hexdigest()
        def json_bytes(data):return json.dumps(data).encode()
        with tempfile.TemporaryDirectory() as t:
            root=pathlib.Path(t);a=root/'assets';s=root/'source';out=root/'package'
            s.mkdir();out.mkdir()
            put(a,'.gitattributes',b'wingph-imports/** -text\n')
            put(a,'data/effects/kofxi-super-sparks/gold.png',b'spark')
            catalog=[]
            for i in range(6):
                role=str(i); bank=f'wingph-imports/banks/{role}/';art=f'wingph-imports/art/{role}/'
                products={n:put(a,bank+n,b'bank') for n in ('source-action-bank.json','source-command-bank.json','source-ordered-negative.json','source-ordered-selection.json')}
                archive='a'*64;definition='b'*64
                manifest=put(a,bank+'source-unified-root.json',json_bytes({'archive':archive,'definitionSource':definition,'products':products}))
                visual=put(a,art+'manifest.json',json_bytes({'sources':{'zip_sha256':archive,'def_sha256':definition}}))
                atlas=put(a,art+'atlas-000.png',b'png')
                catalog.append({'id':role,'archive':archive,'definitionSource':definition,'bankManifestSha256':manifest,'artManifestSha256':visual,'atlases':{'atlas-000.png':atlas}})
            put(a,'wingph-imports/imported-roster.json',json_bytes({'schema':'wingph-imported-roster-v1','characters':catalog}))
            self.assertEqual(stage_assets(a,s),['data/effects/kofxi-super-sparks/gold.png'])
            self.assertFalse((s/'wingph-imports').exists())
            self.assertEqual(stage_imports(a,out),6)
            self.assertTrue((out/'wingph-imports/imported-roster.json').is_file())
            (a/'wingph-imports/art/0/atlas-000.png').write_bytes(b'changed')
            with self.assertRaisesRegex(ValueError,'digest mismatch'):stage_imports(a,root/'other')
            self.assertFalse((root/'other').exists())

if __name__=='__main__':unittest.main()
