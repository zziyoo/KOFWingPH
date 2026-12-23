"""Tests for the independent R19-C asset gap matrix (no source assets copied)."""
from __future__ import annotations

import json
import os
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import asset_gap_audit as audit  # noqa: E402

TERRY_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'


class SyntheticAnimReferenceTests(unittest.TestCase):
    def test_literal_and_dynamic_anim_bindings(self):
        text = '''
[Statedef 5900]
type = S
[Statedef 189]
type = S
anim = 9999
[State 3000, Super]
type = Explod
trigger1 = time = 0
anim = 8300+Helper(9900),var(41)
[State 3000, Literal]
type = ChangeAnim
trigger1 = time = 0
value = 5061
[Statedef 190]
type = S
anim = 190
[State 190, x]
type = ChangeAnim
value = ifelse(var(0),192,193)
'''
        parsed = audit.parse_state_anim_refs(text, 'test.cns')
        refs = {k: sorted(v) for k, v in parsed['literalRefs'].items()}
        self.assertEqual([189], refs[9999])
        self.assertEqual([190], refs[190])
        self.assertEqual([189], refs[5061])
        self.assertEqual([5900, 189, 190], [s['number'] for s in parsed['stateDefs']])
        dynamic = [b for b in parsed['dynamicBindings'] if b['state'] == 189]
        self.assertEqual(1, len(dynamic))
        self.assertEqual({'8300', '9900'}, {str(x) for x in dynamic[0]['numericLiterals']})
        self.assertEqual('explod', dynamic[0]['kind'])

    def test_def_file_order(self):
        sections = [{'name': 'files', 'entries': [
            ('st1', 'second.cns'), ('st10', 'ten.cns'), ('st', 'first.cns'),
            ('cmd', 'own.cmd'), ('stcommon', 'common.cns'), ('sprite', 'own.sff')]}]
        _, order = audit.def_files_order(sections)
        self.assertEqual(['first.cns', 'second.cns', 'ten.cns', 'own.cmd', 'common.cns'], order)


class DefPathResolutionTests(unittest.TestCase):
    def _parse_zip(self, files):
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / 'synthetic.zip'
            with zipfile.ZipFile(archive, 'w') as zf:
                for name, data in files.items():
                    zf.writestr(name, data)
            with zipfile.ZipFile(archive) as zf:
                sections = audit.source_audit.parse_definition(
                    zf.read('a/hero.def').decode('gbk', errors='replace'))
                return audit.parse_source_anims(zf, 'a/hero.def', sections)

    def test_def_relative_path_wins_over_same_named_other_directory(self):
        refs, dynamic, states, order, resolution, diagnostics = self._parse_zip({
            'a/hero.def': b'[Files]\nSt = logic.cns\n',
            'a/logic.cns': b'[Statedef 100]\ntype = S\nanim = 1234\n',
            'b/logic.cns': b'[Statedef 999]\ntype = S\nanim = 5678\n',
        })
        self.assertEqual([100], [s['number'] for s in states])
        self.assertEqual({1234: {100}}, {k: set(v) for k, v in refs.items()})
        self.assertEqual('a/logic.cns', resolution[0]['member'])
        self.assertEqual('def-relative', resolution[0]['method'])
        self.assertEqual([], diagnostics)

    def test_missing_and_ambiguous_def_files_are_diagnosed_without_guessing(self):
        refs, dynamic, states, order, resolution, diagnostics = self._parse_zip({
            'a/hero.def': b'[Files]\nSt = dup.cns\nSt1 = gone.cns\nStCommon = logic.cns\n',
            'x/dup.cns': b'[Statedef 501]\ntype = S\n',
            'y/dup.cns': b'[Statedef 502]\ntype = S\n',
            'z/logic.cns': b'[Statedef 703]\ntype = S\n',
        })
        self.assertEqual([703], [s['number'] for s in states])
        self.assertEqual({}, refs)
        by_item = {d['item']: d for d in diagnostics}
        self.assertEqual('ambiguous', by_item['dup.cns']['status'])
        self.assertEqual(['x/dup.cns', 'y/dup.cns'], by_item['dup.cns']['candidates'])
        self.assertEqual('missing', by_item['gone.cns']['status'])
        # Unique basename fallback is explicit in resolution rather than silent.
        self.assertEqual('unique-basename-fallback', resolution[2]['method'])
        self.assertEqual('z/logic.cns', resolution[2]['member'])
        by_item_unique = {r['item']: r for r in resolution}
        self.assertIsNone(by_item_unique['dup.cns']['member'])
        self.assertIsNone(by_item_unique['gone.cns']['member'])
        self.assertEqual(2, len(diagnostics))


class SelectedDefinitionTests(unittest.TestCase):
    def test_archive_audit_uses_explicit_def_and_its_declared_assets(self):
        # Reuse the project's own tiny synthetic SFF, never the private archive.
        sys.path.insert(0,str(audit.ROOT/'tools/R19F'))
        try:
            from component_acceptance import sff
        finally:
            sys.path.pop(0)
        with tempfile.TemporaryDirectory() as directory:
            archive=Path(directory)/'owned.zip'
            with zipfile.ZipFile(archive,'w') as zf:
                zf.writestr('nested/owned.def','[Info]\nname=Own\n[Files]\nsprite=declared.sff\nanim=declared.air\ncmd=own.cns\n')
                zf.writestr('nested/declared.sff',sff())
                zf.writestr('nested/declared.air','[Begin Action 1]\n1800,0,0,0,2\n')
                zf.writestr('nested/own.cns','[Statedef 11]\nanim=1\n')
                zf.writestr('declared.sff',b'wrong archive-root decoy')
                zf.writestr('Terry.sff',b'wrong legacy basename decoy')
                zf.writestr('Terry.air',b'wrong legacy basename decoy')
                zf.writestr('Terry-KOF98.def',b'[Files]\nsprite=wrong.sff\nanim=wrong.air\n')
            result=audit.analyze_archive(archive,def_leaf='owned.def')
            self.assertEqual('nested/owned.def',result['source']['members']['def'])
            self.assertEqual('nested/declared.sff',result['source']['members']['sff'])
            self.assertEqual('nested/declared.air',result['source']['members']['air'])
            self.assertEqual(0,result['summary']['missingKeys'])
            self.assertIsNone(result['source']['auditReceiptCheck'])


class CommittedMatrixTests(unittest.TestCase):
    def setUp(self):
        self.data = json.loads((HERE / 'asset_gap_matrix.json').read_text(encoding='utf-8'))

    def test_missing_key_counts_match_independent_audit_receipt(self):
        s = self.data['summary']
        self.assertEqual(TERRY_SHA256, s['archiveSha256'])
        self.assertEqual((10, 126, 113),
                         (s['missingKeys'], s['missingFrameRefs'], s['missingAssociatedActions']))
        receipt = self.data['source']['auditReceiptCheck']
        self.assertEqual((receipt['missingKeys'], receipt['missingCount'], receipt['missingActions']),
                         (10, 126, 113))
        rows = {r['sprite']: r for r in self.data['missingSpriteKeys']}
        self.assertEqual({'8300,99', '8220,99', '198,0', '198,1', '198,2', '198,3', '198,4',
                          '8210,30', '8240,99', '9999,0'}, set(rows))
        self.assertEqual((104, 104), (rows['8300,99']['frameRefs'], rows['8300,99']['actionCount']))
        self.assertEqual([8300, 8301, 8302], rows['8300,99']['actions'][:3])
        self.assertEqual(104, len(rows['8300,99']['actions']))
        self.assertEqual((5, 5), (rows['8220,99']['frameRefs'], rows['8220,99']['actionCount']))
        self.assertEqual([177], rows['198,3']['actions'])
        self.assertEqual((1, 1), (rows['8210,30']['frameRefs'], rows['8210,30']['actionCount']))
        self.assertEqual([189], rows['8210,30']['literalStateRefs'])
        self.assertEqual([189], rows['8240,99']['literalStateRefs'])
        self.assertEqual(14, sum(r['frameRefs'] for r in rows.values() if r['sprite'].startswith('198,')))
        self.assertIn(9999, [a for a in rows['9999,0']['actions']])
        self.assertIn(189, rows['9999,0']['literalStateRefs'])

    def test_duplicate_actions_and_sprites_are_direct_source_semantics(self):
        s = self.data['summary']
        self.assertEqual({'5061': 2, '5910': 2}, s['duplicateAirActionIds'])
        dups = {d['action']: d for d in self.data['duplicateAirActions']}
        for action in (5061, 5910):
            self.assertTrue(dups[action]['identicalFrames'])
            self.assertEqual('direct-source-semantics', dups[action]['classification'])
            self.assertIn('first-definition-wins', dups[action]['engineRule'])
            self.assertEqual(2, len(dups[action]['blocks']))
        self.assertEqual([5631], dups[5061]['literalStateRefs'])
        self.assertEqual([5700], dups[5910]['literalStateRefs'])
        self.assertEqual([4895, 4903], [b['line'] for b in dups[5061]['blocks']])
        self.assertEqual([5308, 5316], [b['line'] for b in dups[5910]['blocks']])

        self.assertEqual(1, len(self.data['duplicateSffKeys']))
        dup = self.data['duplicateSffKeys'][0]
        self.assertEqual(('30583,0', [2186, 2187]), (dup['sprite'], dup['indices']))
        self.assertFalse(dup['identicalPayload'])
        self.assertEqual([2133, 2122], [r['length'] for r in dup['records']])
        self.assertEqual([[57, 72], [57, 72]], [r['size'] for r in dup['records']])
        self.assertEqual([[23, 71], [23, 71]], [[r['x'], r['y']] for r in dup['records']])
        self.assertFalse(dup['airReferenced'])
        self.assertEqual('direct-source-semantics', dup['classification'])

    def test_held_and_blend_are_capability_gaps_not_missing_assets(self):
        s = self.data['summary']
        self.assertEqual((307, 307, 306, 0),
                         (s['heldFrames'], s['heldActionBlocks'],
                          s['heldDistinctActionIds'], s['heldNonFinalFrameActions']))
        self.assertEqual(307, len(self.data['heldFramesByAction']))
        self.assertTrue(all(h['finalFrameOnly'] for h in self.data['heldFramesByAction']))
        self.assertEqual((14, [8210]), (s['blendFrames'], s['blendActionIds']))
        blend = self.data['blendFramesByAction'][0]
        self.assertEqual(14, blend['frames'])
        self.assertEqual(14, len(blend['tokens']))
        self.assertEqual([189], blend['literalStateRefs'])
        self.assertIn('AS17D255', blend['tokens'])
        self.assertIn('AS238D255', blend['tokens'])

    def test_def_modes_and_legal_reference_files(self):
        modes = self.data['defPaletteModes']
        s = self.data['summary']
        self.assertEqual((12, 12, 4, 'act/act01.act'),
                         (s['defPalSlots'], s['defPalSlotsPresent'],
                          s['defPalDefaultSlot'], s['defPalDefaultPath']))
        self.assertEqual(18, s['archiveActMembers'])
        self.assertEqual(11, s['declaredActMembers'])
        self.assertEqual(['act/act02.act', 'act/act09.act', 'act/act13.act', 'act/act14.act',
                          'act/act16.act', 'act/act17.act', 'act/act18.act'],
                         s['unreferencedActMembers'])
        slots = {r['slot']: r for r in modes['slots']}
        self.assertEqual('act/act01.act', slots[1]['declaredPath'])
        self.assertEqual('act/act01.act', slots[4]['declaredPath'])
        self.assertEqual(slots[1]['sha256'], slots[4]['sha256'])
        self.assertTrue(all(r['present'] and r['bytes'] == 768 for r in modes['slots']))
        self.assertEqual(17, modes['uniqueActHashes'])  # 18 files; act01 shared by Pal1/Pal4
        self.assertTrue(all(r['bytes'] == 768 for r in modes['archiveActMembers']))
        self.assertEqual(11, sum(1 for r in modes['archiveActMembers'] if r['declaredByDef']))

    def test_no_local_absolute_paths_in_committed_metadata(self):
        text = (HERE / 'asset_gap_matrix.json').read_text(encoding='utf-8')
        for needle in ('C:/', 'Users/', 'Desktop'):
            self.assertNotIn(needle, text)


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP'), 'authorized Terry ZIP not provided')
class RealArchiveAssetGapTests(unittest.TestCase):
    def test_recompute_real_matrix(self):
        result = audit.analyze_archive(Path(os.environ['R19C_TERRY_ZIP']))
        s = result['summary']
        self.assertEqual(TERRY_SHA256, s['archiveSha256'])
        self.assertEqual((2276, 2275, 856, 3788),
                         (s['spriteRecords'], s['spriteKeys'], s['airActions'], s['airFrames']))
        self.assertEqual((10, 126, 113),
                         (s['missingKeys'], s['missingFrameRefs'], s['missingAssociatedActions']))
        self.assertEqual({'5061': 2, '5910': 2}, s['duplicateAirActionIds'])
        self.assertEqual(1, s['duplicateSpriteKeyCount'])
        self.assertEqual(307, s['heldFrames'])
        self.assertEqual(14, s['blendFrames'])
        self.assertEqual((12, 18, 11, 7),
                         (s['defPalSlots'], s['archiveActMembers'],
                          s['declaredActMembers'], len(s['unreferencedActMembers'])))
        self.assertEqual(s, json.loads((HERE / 'asset_gap_matrix.json').read_text(encoding='utf-8'))['summary'])


if __name__ == '__main__':
    unittest.main()
