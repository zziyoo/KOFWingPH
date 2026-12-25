from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'R18C'))
from build_charges import wing426_aliases


class Wing426GenerationTests(unittest.TestCase):
    def setUp(self):
        self.command={'commandId':'Example','directions':['Back','DownBack','Down','DownForward','Forward'],
            'buttons':['LightKick'],'maxSequenceFrames':20,'bufferPolicy':{'helperTicks':12},
            'matchHeldMotion':True,'matchCompletedMotion':True,'reserveGroundInput':True}

    def test_preserves_source_command_and_grants_only_aliases_the_new_window(self):
        before=deepcopy(self.command);aliases=list(wing426_aliases(self.command))
        self.assertEqual(before,self.command)
        self.assertEqual([28]*3,[a['maxSequenceFrames'] for a in aliases])
        self.assertEqual([5]*3,[a['buttonToleranceFrames'] for a in aliases])
        self.assertEqual(['Example']*3,[a['aliasOf'] for a in aliases])
        self.assertEqual([['LightKick']]*3,[a['buttons'] for a in aliases])
        self.assertEqual([True,False,False],[a.get('keyboardWing426',False) for a in aliases])

    def test_exact_button_edges_and_no_inherited_held_motion_contract(self):
        for alias in wing426_aliases(self.command):
            self.assertTrue(alias['exactButtons'])
            self.assertTrue(alias['keyboardOverlapDirections'])
            self.assertEqual(4,alias['keyboardNeutralGapFrames'])
            for key in ('matchHeldMotion','matchCompletedMotion','reserveGroundInput'):
                self.assertNotIn(key,alias)

    def test_independent_nested_data_and_explicit_cardinal_routes(self):
        aliases=list(wing426_aliases(self.command))
        self.assertEqual([['Back','Down','Forward'],['Back','DownBack','Down','Forward'],
            ['Back','Down','DownForward','Forward']],[a['directions'] for a in aliases])
        aliases[0]['bufferPolicy']['helperTicks']=99
        self.assertEqual(12,self.command['bufferPolicy']['helperTicks'])
        self.assertEqual(12,aliases[1]['bufferPolicy']['helperTicks'])


if __name__=='__main__':unittest.main()
