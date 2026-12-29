"""F24 audit contracts: distinct source linkage, decoding and runtime receipts."""
import sys
import unittest
import json
import tempfile
from pathlib import Path
from copy import deepcopy
from test_r19e2_source_physics import SOURCE, AIR, POLICY
from test_r19f23_component_closure import FIX, compile_owned, fixture
from mugen_importer.source_motion import compile_motion_profile
from mugen_importer.source_ir import build_ir
from mugen_importer.combat_profile import constant
sys.path.insert(0, str(FIX.parents[2] / 'tools/R19E'))
from compare_whole_coverage import counts


class CoverageTests(unittest.TestCase):
    def test_only_action_creator_motion_opts_into_new_clock(self):
        spawn = '[State 73, helper]\ntype=Helper\ntrigger1=animelem=2\nid=77\nstateno=700\n'
        profile = dict(terminalStates={'0':'Standing'}, entryCommand='slide',
                       entryContext={'command':'slide','ctrl':1,'statetype':'S'},
                       stableContext={}, maximumFrames=60)
        air = AIR.replace('LoopStart', '200,0,0,0,3\nLoopStart')
        def compile_program(source, config):
            f, _, r = compile_motion_profile(build_ir({'owned.cns':source},air), air, POLICY,
                                             config, 73, 'Owned', 'owned')
            self.assertFalse(r['gaps'], r['gaps'])
            return f['moves'][0]['sourceProgram']
        old = compile_program(SOURCE, profile)
        self.assertNotIn('animationLoop', old)
        self.assertEqual([0,2],old['frameStarts'])
        # Adapter unit test: the integrated F21/F23 fixtures establish actual
        # creation-rule linkage; this test isolates the loop-clock output contract.
        p = dict(profile, objectCreationLowerer=lambda c,v:{'site':constant(1).document()})
        new = compile_program(SOURCE.replace('[State 73, exit]',spawn+'[State 73, exit]'),p)
        self.assertEqual({'firstTick':3,'length':7},new['animationLoop'])
        self.assertEqual([0,3,5],new['frameStarts'])

    def test_resource_receipt_is_not_implied_by_semantic_link(self):
        _, _, r = compile_owned()
        c = counts(r)
        self.assertEqual({'root':2,'object':3},c['stateCounts']['dependencyClosed'])
        self.assertEqual({'root':0,'object':0},c['stateCounts']['windowsVerified'])
        self.assertEqual(1,c['closedObjectGraphs'])
        self.assertEqual(0,c['resourceDeliveredGraphs'])
        self.assertIsNone(c['decodedAtlasPages'])
        self.assertEqual(0,c['coreObjectStatesVerified'])
        broken = deepcopy(r)
        broken['objectComponents']['components'][0]['missingActions']=[123]
        with self.assertRaisesRegex(ValueError,'incomplete'):
            counts(broken)
        broken=deepcopy(r)
        broken['phaseCoverage']['dependencyClosed']['object']=[]
        with self.assertRaisesRegex(ValueError,'closed'):
            counts(broken)

    def test_ordinary_cli_atlas_decode_has_its_own_receipt_not_a_render_receipt(self):
        with tempfile.TemporaryDirectory() as parent:
            out = fixture.generate(Path(parent) / 'pristine')
            r = json.loads((out/'import-report.json').read_text())
        c = counts(r)
        self.assertEqual(1, c['resourceDeliveredGraphs'])
        self.assertEqual(1, c['decodedAtlasPages'])
        self.assertIsNone(c['runtimeLoadedAtlasPages'])
        blank = deepcopy(r)
        blank['resourceDelivery'].update(decodedPages=0, pageSha256={}, resolvedFrameReferences=0)
        # A receipt with no pages cannot cover these visible AIR actions.
        with self.assertRaisesRegex(ValueError, 'atlas'):
            counts(blank)
        # A fully invisible object needs no atlas page; don't invent delivery.
        for action in blank['objectComponents']['animations'].values():
            for frame in action['frames']:
                frame['blank'] = True
        self.assertEqual(0, counts(blank)['resourceDeliveredGraphs'])
        self.assertEqual(0, counts(blank)['decodedAtlasPages'])
        r['resourceDelivery']['sourceArchiveSha256']='0'*64
        with self.assertRaisesRegex(ValueError,'archive'):
            counts(r)

    def test_rejected_creator_does_not_misdiagnose_a_real_object_as_missing(self):
        code = (FIX / 'lantern.cns').read_text().replace('id=76','ownpal=1\nid=76')
        _, _, report = compile_owned(code=code)
        self.assertNotIn('sourceObjectPlan', report)
        self.assertTrue(any('ownpal' in str(g['reason']) for g in report['objectGraph']['unresolved']))
        self.assertTrue(any('authored object state 701' in g['reason']
                            for g in report['gaps']))
        self.assertFalse(any('missing source state 701' in g['reason']
                             for g in report['gaps']))
