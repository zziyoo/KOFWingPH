import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
import re


class TargetUnifiedImportTests(unittest.TestCase):
    def tool(self):
        root=Path(__file__).resolve().parents[3]
        sys.path.insert(0,str(root/'tools/R19F'))
        import target_acceptance
        return target_acceptance

    def test_original_receiver_graph_and_consumers_are_linked_without_output_patches(self):
        with tempfile.TemporaryDirectory() as tmp:
            dest=self.tool().generate(Path(tmp)/'receiver')
            fighter=json.loads((dest/'fighter.json').read_text())
            program=fighter['moves'][0]['sourceProgram']
            self.assertEqual('27',next(c for c in program['controllers'] if c['kind']=='hitdef')['values']['id']['value'])
            plan=json.loads((dest/'source-object-plan.json').read_text())
            body=next(d for d in plan['definitions'] if d['sourceId']==711)
            self.assertEqual({150,152,154,5000,5010,5020,801},{s['program']['state'] for s in body['states']})
            self.assertEqual('Persistent',body['lifetime']);self.assertEqual(40,body['combat']['maxHealth'])

    def test_original_independent_actor_has_live_reads_and_drop_in_its_own_program(self):
        with tempfile.TemporaryDirectory() as tmp:
            dest=self.tool().generate(Path(tmp)/'actor',actor=True)
            plan=json.loads((dest/'source-object-plan.json').read_text())
            body=next(d for d in plan['definitions'] if d['sourceId']==711)
            self.assertIn('targetdrop',{c['kind'] for c in body['program']['controllers']})
            hit=next(c for c in body['program']['controllers'] if c['kind']=='hitdef')
            self.assertEqual('37',hit['values']['id']['value'])
            self.assertIsInstance(body['combat']['phases'][0]['sourceHitDefController'],int)

    def test_missing_or_unproved_local_hit_library_cannot_publish_a_playable_plan(self):
        tool=self.tool();original=tool.sources
        for mutation in ('missing', 'foreign', 'physics', 'rebirth-life-reset'):
            def changed(**options):
                source,air=original(**options)
                if mutation=='missing':source=re.sub(r'\[Statedef 5000\].*?(?=\[Statedef)', '', source, flags=re.S)
                elif mutation=='foreign':source=source.replace('value=801','value=0')
                elif mutation=='physics':source=source.replace('movetype=H\nphysics=N','movetype=H\nphysics=A')
                else:
                    source=source.replace('value=801','value=800')
                    source=re.sub(r'\[Statedef 801\].*$', '', source, flags=re.S)
                return source,air
            with self.subTest(mutation=mutation),tempfile.TemporaryDirectory() as tmp,patch.object(tool,'sources',changed):
                output=Path(tmp)/'rejected'
                with self.assertRaises(ValueError):tool.generate(output)
                self.assertFalse((output/'generated/source-object-plan.json').exists())

    def test_original_archive_and_generated_contract_are_deterministic(self):
        with tempfile.TemporaryDirectory() as tmp:
            a=self.tool().generate(Path(tmp)/'a');b=self.tool().generate(Path(tmp)/'b')
            for leaf in ('fighter.json','binding.json','source-object-plan.json','visual/atlas-000.png'):
                self.assertEqual((a/leaf).read_bytes(),(b/leaf).read_bytes(),leaf)
            self.assertEqual((a.parent/'target-workshop-owned.zip').read_bytes(),(b.parent/'target-workshop-owned.zip').read_bytes())
