import unittest
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from mow_source import ROOT,compile_archive

class MowSource(unittest.TestCase):
    @classmethod
    def setUpClass(cls):cls.result=compile_archive(ROOT/'local-mugen/terry.zip')
    def test_both_root_commands_and_no_shortcut(self):
        rows=self.result['states']
        self.assertEqual(set(rows),{1550,1551,1552,1560,1561})
        for a,b,input_name in [(1550,1551,'B'),(1560,1561,'D')]:
            self.assertEqual(rows[a]['entry']['notation'],'41236'+input_name)
            self.assertEqual(rows[a]['entry']['cmdTicks'],20)
            self.assertEqual(rows[a]['follow']['target'],b)
            self.assertEqual(rows[b]['follow']['target'],1552)
            self.assertEqual(rows[b]['follow']['command'],'66'+input_name)
        self.assertNotIn('entry',rows[1551]);self.assertNotIn('entry',rows[1561]);self.assertNotIn('entry',rows[1552])
    def test_latch_open_close_and_freeze(self):
        for state,cap,exe in [(1550,[2,14],[10,14]),(1560,[3,21],[17,21]),(1551,[1,11],[10,11]),(1561,[1,11],[10,11])]:
            with self.subTest(state=state):
                f=self.result['states'][state]['follow']
                self.assertEqual(f['capture'],cap);self.assertEqual(f['execute'],exe)
                self.assertEqual(f['cmdTicks'],10);self.assertTrue(f['requiresPlayerPress'])
                self.assertTrue(f['acceptsFrozenInput'])
        self.assertEqual(self.result['states'][1551]['follow']['aiRequires'],'hit')
        self.assertEqual(self.result['states'][1561]['follow']['aiRequires'],'contact')
    def test_finisher_special_target_no_wall_rebound(self):
        v=self.result['forcedTarget']
        self.assertEqual([5620,5621,5622],v['states'])
        self.assertTrue(v['shakeProtectAll'] and v['flightProtectAll']);self.assertFalse(v['wallRebound'])
        self.assertEqual((20,32,5120,5150),(v['stopTick'],v['selfStateTick'],v['aliveExit'],v['deadExit']))
        self.assertEqual([s for s,r in self.result['states'].items() if r['foeForcedState']==5620],[1552])
    def test_assets_cover_all_clock_ticks(self):
        for s,r in self.result['states'].items():
            self.assertEqual(len(r['positionStepsQ16']),sum(r['elementTicks']))
            self.assertEqual(r['hurtboxElements'],len(r['elementTicks']))
            self.assertEqual(len(r['sounds']),2)
            self.assertEqual(r['action'],1551 if s==1561 else s)
