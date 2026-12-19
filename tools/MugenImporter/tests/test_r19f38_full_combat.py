import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
from test_r19f23_component_closure import FIX

class FullCombatImportTests(unittest.TestCase):
    def tool(self):
        path=str(FIX.parents[2]/'tools/R19F')
        if path not in sys.path:sys.path.insert(0,path)
        import runtime_acceptance
        return runtime_acceptance

    def test_one_deterministic_source_generates_every_runtime_dependency_and_combat_origin(self):
        tool=self.tool()
        with tempfile.TemporaryDirectory() as directory:
            a=tool.generate(Path(directory)/'a',phase_exit=True,full_combat=True)
            b=tool.generate(Path(directory)/'b',phase_exit=True,full_combat=True)
            for leaf in ('fighter.json','binding.json','source-object-plan.json','visual/atlas-000.png'):
                self.assertEqual((a/leaf).read_bytes(),(b/leaf).read_bytes(),leaf)
            self.assertEqual((a.parent/'original-runtime.zip').read_bytes(),(b.parent/'original-runtime.zip').read_bytes())
            report=json.loads((a/'import-report.json').read_text());fighter=json.loads((a/'fighter.json').read_text())
            self.assertEqual({181,188,410,411},set(report['installedInFighter']))
            self.assertEqual(7,len(report['objectComponents']['components']))
            self.assertTrue(all(c['dependencyClosed'] and c['finalLinked'] for c in report['objectComponents']['components']))
            plan=report['sourceObjectPlan'];body=next(d for d in plan['definitions'] if d['sourceId']==62)
            site=next(r for r in plan['spawnRules'] if r['targetDefinitionId']==body['id'])
            self.assertEqual('RootController',site['phase']);self.assertNotIn('pauseClock',site)
            self.assertEqual(0,body['combat']['spawnX']['numerator'])
            root=next(m for m in fighter['moves'] if m['sourceProgram']['state']==181)
            self.assertEqual('53',root['sourceProgram']['controllers'][0]['values']['x']['value'])
            cancel=next(m for m in fighter['moves'] if m['sourceProgram']['state']==410)['cancels'][0]
            self.assertFalse(cancel['allowWhiff']);self.assertTrue(cancel['requiresHitConfirm']);self.assertTrue(cancel['requiresBlockConfirm'])

    def test_unproved_effect_fields_in_source_cannot_emit_a_final_plan(self):
        tool=self.tool();original=tool.full_combat_sources
        def bad(*args):
            source,air=original(*args)
            return source.replace('id=88\npos=4,-20','id=88\nscale=2,2\npos=4,-20'),air
        with tempfile.TemporaryDirectory() as directory,patch.object(tool,'full_combat_sources',bad):
            out=Path(directory)/'bad'
            with self.assertRaises(AssertionError):tool.generate(out,phase_exit=True,full_combat=True)
            self.assertFalse((out/'generated/source-object-plan.json').exists())
            self.assertFalse(json.loads((out/'generated/fighter.json').read_text())['moves'])
