import json
import os
from pathlib import Path
import tempfile
import unittest

from mugen_importer.action_assets import verify_action_assets
from mugen_importer.combat import archive_inputs
from mugen_importer.air import parse_air


@unittest.skipUnless(os.environ.get('NEWKOF_TERRY_AUDIT'),'requires authorized real resources')
class RealActionAssetsTests(unittest.TestCase):
    def setUp(self):
        self.root=Path(__file__).resolve().parents[3]
        self.archive=Path(os.environ['NEWKOF_TERRY_AUDIT'])/'local-mugen/terry.zip'
        self.generated=self.root/'tests/fixtures/real-action/generated'
        self.visual=self.root/'data/characters/terry98-mvp-d-mode2'
        _,air,_,self.provenance=archive_inputs(Path(os.environ['NEWKOF_TERRY_AUDIT'])/'local-mugen/terry.zip','Terry-KOF98.def')
        self.action=next(a for a in parse_air(air)[0] if a['action']==160)

    def test_real_air_sprite_indexes_textures_and_original_sound_resolve(self):
        report=verify_action_assets(self.generated,self.visual,self.root,self.action,self.provenance,archive_path=self.archive)
        self.assertEqual(5,report['sourceFrames'])
        self.assertEqual(1,report['sounds'])
        self.assertEqual('passed',report['status'])

    def test_missing_voice_is_a_failure_not_an_optional_default_sound(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder=Path(tmp)
            for name in ('fighter.json','binding.json','import-report.json'):
                (folder/name).write_bytes((self.generated/name).read_bytes())
            path=folder/'binding.json';binding=json.loads(path.read_text(encoding='utf-8'))
            next(iter(binding['moveSounds'].values()))[0]['sound']='res://data/audio/definitely-missing.wav'
            path.write_text(json.dumps(binding),encoding='utf-8')
            with self.assertRaisesRegex(ValueError,'sound'):
                verify_action_assets(folder,self.visual,self.root,self.action,self.provenance,archive_path=self.archive)

    def test_unrelated_authorized_archive_cannot_supply_mismatched_frames(self):
        provenance={**self.provenance,'zipSha256':'0'*64}
        with self.assertRaisesRegex(ValueError,'source'):
            verify_action_assets(self.generated,self.visual,self.root,self.action,provenance,archive_path=self.archive)

    def test_voice_identity_cannot_be_deleted_or_replaced_by_another_existing_sample(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder=Path(tmp)
            for name in ('fighter.json','binding.json','import-report.json'):
                (folder/name).write_bytes((self.generated/name).read_bytes())
            binding=json.loads((folder/'binding.json').read_text(encoding='utf-8'))
            move_id=next(iter(binding['moveSounds']))
            original=json.loads(json.dumps(binding))
            for changed in ('delete','replace'):
                if changed=='delete':binding['moveSounds']={}
                else:
                    binding=json.loads(json.dumps(original))
                    binding['moveSounds'][move_id][0]['sound']='res://data/characters/terry98-mvp-d-mode1/sounds/4-0.wav'
                (folder/'binding.json').write_text(json.dumps(binding),encoding='utf-8')
                with self.subTest(change=changed),self.assertRaises(ValueError):
                    verify_action_assets(folder,self.visual,self.root,self.action,self.provenance,archive_path=self.archive)


if __name__=='__main__':unittest.main()
