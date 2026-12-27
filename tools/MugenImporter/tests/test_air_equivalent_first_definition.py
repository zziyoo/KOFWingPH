"""Identical authored AIR blocks select the same first definition in both paths."""
import hashlib
import json
import re
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

from mugen_importer.__main__ import run as decode_assets

ROOT=Path(__file__).resolve().parents[3]
FIX=ROOT/'tests/fixtures/r19-f23'
sys.path.insert(0,str(ROOT/'tools/R19F'))
from component_acceptance import sff


class AirEquivalentFirstDefinitionTests(unittest.TestCase):
    def setUp(self):
        self.air=(FIX/'lantern.air').read_text()
        self.sprite=sff()

    def block(self,number):
        match=re.search(rf'(?ms)^\[Begin Action {number}\]\n.*?(?=^\[Begin Action |\Z)',self.air)
        self.assertIsNotNone(match)
        return match.group(0)

    def archive(self,root,label,air):
        path=root/(label+'.zip')
        with zipfile.ZipFile(path,'w') as z:
            z.writestr('owned/lantern.def',(FIX/'lantern.def').read_text())
            z.writestr('owned/lantern.cns',(FIX/'lantern.cns').read_text())
            z.writestr('owned/lantern.air',air)
            z.writestr('owned/lantern.sff',self.sprite)
        return path

    def convert(self,root,label,air):
        path=self.archive(root,label,air);out=root/label
        cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(path),
            '--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),
            '--fighter-id','LanternPilot','--visual-id','lantern-pilot-component','--load-resources',
            '--emit-source-ir','--output',str(out)],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
        self.assertEqual(0,cp.returncode,cp.stderr+cp.stdout)
        return out

    @staticmethod
    def read(out,name):
        return json.loads((out/name).read_text())

    def duplicate(self):
        # Same full logic rows including collision declarations/loop, with
        # inconsequential spacing/case/comments changed in the later copy.
        attack=self.block(1810).lower().replace(',',' , ')
        return self.air+'\n; equivalent authored later block\n'+attack+self.block(2201)

    def test_selection_closes_real_archive_visual_and_object_resource_paths(self):
        duplicate=self.duplicate()
        with tempfile.TemporaryDirectory() as t:
            original=self.convert(Path(t),'single',self.air)
            out=self.convert(Path(t),'duplicate',duplicate)
            baseline=self.read(original,'import-report.json')
            report=self.read(out,'import-report.json')
            self.assertEqual([],baseline['gaps']);self.assertEqual([],report['gaps'])
            fighter=self.read(out,'fighter.json')
            self.assertEqual(self.read(original,'fighter.json'),fighter)
            self.assertEqual(self.read(original,'binding.json'),self.read(out,'binding.json'))
            component,=report['objectComponents']['components']
            self.assertTrue(component['dependencyClosed'] and component['finalLinked'])
            self.assertTrue((out/'source-object-plan.json').is_file())
            manifest=self.read(out,'visual/manifest.json')
            original_manifest=self.read(original,'visual/manifest.json')
            self.assertEqual(original_manifest['actions'],manifest['actions'])
            self.assertEqual(original_manifest['sprites'],manifest['sprites'])
            self.assertFalse(manifest['diagnostics'])
            self.assertEqual(hashlib.sha256(duplicate.encode()).hexdigest(),manifest['sources']['air_sha256'])
            self.assertEqual(baseline['resourceDelivery']['pageSha256'],report['resourceDelivery']['pageSha256'])
            proof=report['sourceAirSelection']
            self.assertEqual('equivalent-first-air-definition',proof['rule'])
            self.assertEqual(proof,manifest['sourceAirSelection'])
            self.assertEqual([1810,2201],[r['action'] for r in proof['actions']])
            raw=self.read(out,'source-ir.json')
            for action in (1810,2201):
                self.assertEqual(2,sum(a['action']==action for a in raw['actions']))
                self.assertTrue(any(f'duplicate action {action}' in gap for gap in raw['airDiagnostics']))

    def test_equal_frames_but_different_collisions_remain_unproved(self):
        later=self.block(1810).replace('-17,-83,17,0','-19,-83,17,0')
        with tempfile.TemporaryDirectory() as t:
            out=self.convert(Path(t),'conflict',self.air+'\n'+later)
            report=self.read(out,'import-report.json')
            self.assertNotIn('sourceAirSelection',report)
            self.assertTrue(any('duplicate action 1810' in g['reason'] or
                                'duplicated AIR action 1810' in g['reason'] for g in report['gaps']),report['gaps'])
            self.assertFalse((out/'visual/manifest.json').exists())

    def test_copy_unknown_empty_and_malformed_duplicate_blocks_are_not_erased(self):
        variants=(
            '[Begin Action 8765]\nCopy Action 1810\n',
            '[Begin Action 8765]\nInterpolate Offset\n1800,0,0,0,2\n',
            '[Begin Action 8765]\n',
            '[Begin Action 8765]\nClsn2Default:2\nClsn2[0]=-1,-1,1,1\n1800,0,0,0,2\n',
        )
        for body in variants:
            with self.subTest(body=body),tempfile.TemporaryDirectory() as t:
                out=self.convert(Path(t),'bad',self.air+'\n'+body+body)
                report=self.read(out,'import-report.json')
                self.assertNotIn('sourceAirSelection',report)
                self.assertTrue(any('duplicate action 8765' in g['reason'] for g in report['gaps']),report['gaps'])
                self.assertFalse((out/'visual/manifest.json').exists())

    def test_resource_decoder_rejects_unmatched_selection_receipt(self):
        with tempfile.TemporaryDirectory() as t:
            root=Path(t);archive=self.archive(root,'source',self.duplicate())
            bad={'rule':'equivalent-first-air-definition','actions':[]}
            with self.assertRaisesRegex(ValueError,'AIR selection receipt'):
                decode_assets(archive,root/'wrong','lantern-pilot-component',act='',
                              proved_air_selection=bad)

if __name__=='__main__':unittest.main()
