import unittest
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_mow import ROOT,build,migrate,read_source,mid,mode_path
from build_charges import read_json,sha

class MowBuild(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.audit,cls.assets,_=read_source(ROOT/'local-mugen/terry.zip')
        d=ROOT/mode_path
        cls.paths=(d/'mode2.fighter.json',d/'binding.json')
        cls.f,cls.b=map(read_json,cls.paths)

    def test_idempotent_and_original_files_untouched_by_dry_run(self):
        f,b=build(self.f,self.b,self.audit,self.assets)
        self.assertEqual((f,b),(self.f,self.b))
        self.assertEqual(self.b['clips']['launch_slide_flight']['action'],5620)
        before=[sha(p.read_bytes()) for p in self.paths]
        result=migrate()
        # Public editor snapshots may use compact JSON. The dry-run serializer
        # has its own byte format; semantic idempotence is checked above.
        self.assertEqual(result['outputs'],migrate()['outputs'])
        self.assertEqual([sha(p.read_bytes()) for p in self.paths],before)

    def test_derived_rows_cannot_match_a_standalone_command(self):
        ids={c['commandId'] for c in self.f['commands']}
        self.assertEqual(ids & {mid(n) for n in self.audit['states']},{mid(1550),mid(1560)})
        by_id={m['moveId']:m for m in self.f['moves']}
        self.assertEqual([by_id[mid(n)]['actionBufferFrames'] for n in [1550,1560,1551,1561,1552]],[5,5,0,0,0])
        for n in [1551,1561,1552]:self.assertTrue(by_id[mid(n)]['isFollowUp'])
        for n in [1550,1560,1551,1561]:
            r=by_id[mid(n)]['inputFollowUp'];expect=self.audit['states'][n]['follow']
            self.assertEqual((r['captureFirst'],r['executeFirst'],r['last']),(expect['capture'][0],*expect['execute']))
        self.assertEqual(self.b['moves'][mid(1551)],self.b['moves'][mid(1561)])
        self.assertNotIn('groundTech',by_id[mid(1552)]['attacks'][0]['launchReaction'])
        self.assertFalse(by_id[mid(1552)]['attacks'][0]['launchReaction']['slide']['protectsSlide'])
