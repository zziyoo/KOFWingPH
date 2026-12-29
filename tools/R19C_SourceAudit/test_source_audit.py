"""Synthetic-package tests for the independent source audit (no original assets)."""
import json
import os
import struct
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import source_audit as audit  # noqa: E402

TERRY_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'


def make_pcx(width, height, palette=None, marker=0):
    header = bytearray(128)
    header[0:4] = bytes([10, 5, 1, 8])
    struct.pack_into('<HHHH', header, 4, 0, 0, width - 1, height - 1)
    header[65] = 1
    struct.pack_into('<H', header, 66, width)
    body = bytearray()
    for _ in range(height):
        body.extend(bytes([(marker + i) & 191 for i in range(width)]))
    if palette is not None:
        body.extend(b'\x0c')
        body.extend(palette)
    return bytes(header + body)


def palette(fill):
    return bytes([fill, (fill + 1) % 256, (fill + 2) % 256]) * 256


def make_sff(entries):
    """entries: list of dicts {g,i,x,y,same,pcx or link}."""
    header = bytearray(512)
    header[0:12] = b'ElecbyteSpr\0'
    header[12:16] = bytes([0, 1, 0, 1])
    records = []
    cursor = 512
    for index, entry in enumerate(entries):
        payload = entry.get('pcx', b'')
        records.append((cursor, entry.get('next_marker'), payload))
        cursor += 32 + len(payload)
    total = cursor
    out = bytearray(header)
    struct.pack_into('<IIII', out, 16, len({e['g'] for e in entries}), len(entries), 512, 32)
    for index, entry in enumerate(entries):
        offset = records[index][0]
        payload = records[index][2]
        nxt = total if index == len(entries) - 1 else records[index + 1][0]
        if 'force_next' in entry:
            nxt = entry['force_next']
        previous = entry.get('link', 0)
        same = 1 if entry.get('same', False) else 0
        block = bytearray(32)
        struct.pack_into('<IIhhHHHB', block, 0, nxt, len(payload), entry.get('x', 0),
                         entry.get('y', 0), entry['g'], entry['i'], previous, same)
        out.extend(block)
        out.extend(payload)
    while len(out) < total:
        out.append(0)
    return bytes(out)


def build_zip(folder, air_text, entries, palette_slots=('act/act01.act',), extra_files=None):
    sff_bytes = make_sff(entries)
    files = {
        'pkg/chars/hero.def': ('[Info]\nlocalcoord = 320\nPal.Defaults = 1\n\n[Files]\n'
                               'Sprite = hero.sff\nAnim = hero.air\n'
                               + ''.join(f'Pal{i + 1} = {p}\n' for i, p in enumerate(palette_slots))).encode(),
        'pkg/chars/hero.sff': sff_bytes,
        'pkg/chars/hero.air': air_text.encode('latin1'),
    }
    for name in palette_slots:
        files['pkg/chars/' + name] = bytes(range(256)) * 3
    for name, data in (extra_files or {}).items():
        files['pkg/chars/' + name] = data
    archive = folder / 'hero.zip'
    with zipfile.ZipFile(archive, 'w') as zf:
        for name, data in files.items():
            zf.writestr(name, data)
    return archive


class SyntheticPackageTests(unittest.TestCase):
    def make_standard(self):
        pal_a, pal_b = palette(1), palette(20)
        sff = [
            {'g': 0, 'i': 0, 'same': False, 'pcx': make_pcx(4, 4, pal_a, 1)},
            {'g': 0, 'i': 1, 'same': True, 'pcx': make_pcx(2, 3, None, 2)},
            {'g': 1, 'i': 0, 'same': True, 'link': 0},
            {'g': 2, 'i': 0, 'same': False, 'pcx': make_pcx(3, 2, pal_b, 3)},
            {'g': 2, 'i': 1, 'same': True, 'pcx': make_pcx(3, 2, None, 4)},
            {'g': 2, 'i': 0, 'same': False, 'pcx': make_pcx(3, 2, pal_b, 5)},
        ]
        air = '\n'.join([
            '[Begin Action 0]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-2,3,4',
            '0,0,0,0,2,,',
            '0,1,1,-1,3,H,',
            '1,0,0,0,-1,V,',
            '-1,0,0,0,2,,',
            '2,0,0,0,3,,AS238D255',
            'LoopStart',
            '0,0,0,0,1,,',
            '[Begin Action 1]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-2,1,2',
            '9,9,0,0,1,,',
            '[Begin Action 1]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-2,1,2',
            '0,0,0,0,1,,',
            '[Begin Action 2]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-2,1,2',
            'Interpolate Offset',
            '0,0,0,0,4,,',
            '[Begin Action 3]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-2,1,2',
            'LoopStart',
            '2,0,0,0,2,,',
        ]) + '\n'
        return air, sff

    def test_classifies_every_bucket_without_importing_shared_parser(self):
        with tempfile.TemporaryDirectory() as tmp:
            air, sff = self.make_standard()
            archive = build_zip(Path(tmp), air, sff)
            report = audit.audit_archive(archive, 'hero.def')
            inv = report['inventory']
            self.assertEqual(6, inv['sff']['count'])
            self.assertEqual(5, inv['sff']['payload'])
            self.assertEqual(3, inv['sff']['ownPalette'])
            self.assertEqual(2, inv['sff']['sharedPalette'])
            self.assertEqual(1, inv['sff']['linked'])
            self.assertEqual([], inv['sff']['decodeErrors'])
            self.assertEqual({'actions': 5, 'uniqueActionIds': 4,
                              'duplicateActionIds': {'1': 2}, 'frames': 10,
                              'collisionLines': 10, 'clsn2HurtboxActions': 5,
                              'malformedClsnActions': 0, 'noHurtboxActions': 0,
                              'emptyActions': 0, 'diagnostics': []},
                             {k: inv['air'][k] for k in inv['air']})
            frames = inv['frames']
            self.assertEqual(10, frames['total'])
            self.assertEqual(8, frames['resolved'])
            self.assertEqual(0, frames['damaged'])
            self.assertEqual(1, frames['blank'])
            self.assertEqual(1, frames['missing'])
            self.assertEqual(2, frames['flipped'])
            self.assertEqual(1, frames['blend'])
            self.assertEqual(1, frames['held'])
            self.assertEqual(2, inv['features']['loops']['actions'])
            self.assertEqual(1, inv['features']['interpolateDirectives'])
            self.assertEqual(1, inv['features']['duplicateSpriteKeys'])

            buckets = report['classifications']
            convertible = {e['id']: e for e in buckets['convertible']}
            self.assertEqual(5, convertible['sff.payload.pcx']['count'])
            self.assertEqual(2, convertible['air.flip']['count'])
            self.assertEqual(1, convertible['air.frame.blank']['count'])
            needs = {e['id']: e for e in buckets['needsExtension']}
            self.assertEqual(1, needs['air.blend']['count'])
            self.assertEqual([0], needs['air.blend']['actions'])
            self.assertEqual(1, needs['air.interpolate']['count'])
            self.assertEqual([2], needs['air.interpolate']['actions'])
            self.assertEqual(1, needs['air.heldFrames']['count'])
            self.assertEqual(1, needs['air.duplicateAction']['count'])
            self.assertEqual({'1': 2}, needs['air.duplicateAction']['values'])
            self.assertEqual(1, needs['sff.duplicateSpriteKey']['count'])
            unprovable = {e['id']: e for e in buckets['unprovable']}
            self.assertEqual(1, unprovable['air.missingSprites']['count'])
            self.assertEqual(1, unprovable['air.missingSprites']['keys'])
            self.assertEqual([1], unprovable['air.missingSprites']['values'][0]['actions'])

            self.assertEqual(1, sum(1 for row in report['actions'] if row['status'] == 'unprovable'))
            self.assertEqual(3, sum(1 for row in report['actions'] if row['status'] == 'needsExtension'))
            self.assertEqual(1, sum(1 for row in report['actions'] if row['status'] == 'convertible'))

    def test_strict_gate_rejects_damaged_pcx_empty_action_and_malformed_clsn(self):
        pal = palette(3)
        valid = make_pcx(2, 2, pal, 1)
        damaged = b'\x0a\x05\x01\x08' + b'\x00' * 40  # truncated PCX, no palette/RLE
        sff = [
            {'g': 0, 'i': 0, 'same': False, 'pcx': valid},
            {'g': 1, 'i': 0, 'same': False, 'pcx': damaged},
        ]
        air = '\n'.join([
            '[Begin Action 10]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-1,1,1',
            '0,0,0,0,2,,',
            '[Begin Action 11]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-1,1,1',
            '1,0,0,0,2,,',
            '[Begin Action 12]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-1,1,1',
            '[Begin Action 13]',
            'Clsn2Default:2',
            '0,0,0,0,2,,',
            '[Begin Action 14]',
            '0,0,0,0,2,,',
            '[Begin Action 15]',
            'Clsn2:0',
            '0,0,0,0,2,,',
            '[Begin Action 16]',
            'Clsn2Default:3',
            '  Clsn2[0] = -1,-1,1,1',
            '  Clsn2[1] = 0,0,2,2',
            '0,0,0,0,2,,',
            '[Begin Action 17]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-1,1,1',
            '0,0,0,0,2,,',
            'Clsn2:1',
            '  Clsn2[0] = -2,-2,2,2',
            '0,0,0,0,2,,',
            '[Begin Action 18]',
            'Clsn2Default:1',
            '  Clsn2[0] = -1,-1,1,1',
            '0,0,0,0,2,,',
            'Clsn2:0',
            '0,0,0,0,2,,',
            '0,0,0,0,2,,',
        ]) + '\n'
        with tempfile.TemporaryDirectory() as tmp:
            report = audit.audit_archive(build_zip(Path(tmp), air, sff), 'hero.def')
        self.assertEqual([1], report['inventory']['sff']['invalidSprites'])
        self.assertTrue(report['inventory']['sff']['decodeErrors'])
        self.assertEqual(10, report['inventory']['frames']['resolved'])
        self.assertEqual(1, report['inventory']['frames']['damaged'])
        self.assertEqual({'convertible': 3, 'noCollisionBox': 2, 'unprovable': 4},
                         report['actionStatus'])
        gate = report['strictGate']
        self.assertEqual(3, gate['strictConvertible'])
        self.assertEqual(9, gate['preliminaryCandidates'])
        self.assertEqual({'damagedSprite': 1, 'emptyAction': 1, 'malformedClsnDeclaration': 2},
                         gate['strictFailureCounts'])
        rows = {row['action']: row for row in report['actions']}
        self.assertEqual([], rows[10]['strictFailures'])
        self.assertEqual('convertible', rows[10]['status'])
        self.assertEqual(1, rows[10]['clsn2Frames'])
        self.assertIn('damagedSprite', rows[11]['strictFailures'])
        self.assertIn('emptyAction', rows[12]['strictFailures'])
        # Declared 2 boxes but none are present: never convertible, and never counted as declared.
        self.assertIn('malformedClsnDeclaration', rows[13]['strictFailures'])
        self.assertEqual(0, rows[13]['clsn2Boxes'])
        self.assertFalse(rows[13]['hasHurtbox'])
        self.assertTrue(any('declared 2 Clsn2 boxes but found 0' in issue
                            for issue in rows[13]['clsnIssues']))
        self.assertEqual('unprovable', rows[13]['status'])
        # Pure visual/explicit-zero actions are listed separately, not marked damaged.
        self.assertEqual('noCollisionBox', rows[14]['status'])
        self.assertEqual([], rows[14]['strictFailures'])
        self.assertFalse(rows[14]['hasHurtbox'])
        self.assertEqual('noCollisionBox', rows[15]['status'])
        self.assertEqual([], rows[15]['clsnIssues'])
        self.assertEqual('unprovable', rows[16]['status'])
        self.assertTrue(any('declared 3 Clsn2 boxes but found 2' in issue
                            for issue in rows[16]['clsnIssues']))
        # Explicit block applies to the next frame; Default resumes after a frame.
        self.assertEqual(2, rows[17]['clsn2Frames'])
        self.assertEqual('convertible', rows[17]['status'])
        self.assertEqual(2, rows[18]['clsn2Frames'])
        self.assertEqual('convertible', rows[18]['status'])
        buckets = report['classifications']
        no_box = buckets['noCollisionBox'][0]
        self.assertEqual('air.noCollisionBox', no_box['id'])
        self.assertEqual([14, 15], no_box['values'])
        self.assertEqual([14, 15], no_box['withoutClsn2Block'] + no_box['explicitZeroClsn2'])
        self.assertNotIn('air.missingClsn2Declaration',
                         {e['id'] for e in buckets['unprovable']})
        malformed = next(e for e in buckets['unprovable']
                         if e['id'] == 'air.malformedClsnDeclarations')
        self.assertEqual([13, 16], [row['action'] for row in malformed['values']])

    def test_rejects_broken_sff_inputs(self):
        with self.assertRaisesRegex(ValueError, 'signature'):
            audit.parse_sff(b'not an sff' + b'\0' * 504)
        pal = palette(2)
        good = make_sff([{'g': 0, 'i': 0, 'same': False, 'pcx': make_pcx(2, 2, pal)}])
        self.assertEqual(1, audit.parse_sff(good)['count'])
        bad_link = make_sff([
            {'g': 0, 'i': 0, 'same': False, 'pcx': make_pcx(2, 2, pal)},
            {'g': 0, 'i': 1, 'same': True, 'link': 1},
        ])
        with self.assertRaisesRegex(ValueError, 'invalid sprite link'):
            audit.parse_sff(bad_link)
        chain = make_sff([
            {'g': 0, 'i': 0, 'same': False, 'pcx': make_pcx(2, 2, pal)},
            {'g': 0, 'i': 1, 'same': False, 'pcx': make_pcx(2, 2, pal)},
        ])
        chain = bytearray(chain)
        struct.pack_into('<I', chain, 512, 0)  # premature chain end
        with self.assertRaisesRegex(ValueError, 'premature end'):
            audit.parse_sff(bytes(chain))

    def test_missing_own_palette_is_reported_not_silently_decoded(self):
        no_palette = make_sff([{'g': 0, 'i': 0, 'same': False,
                                'pcx': make_pcx(2, 2, None)}])
        parsed = audit.parse_sff(no_palette)
        self.assertTrue(parsed['decodeErrors'])
        self.assertIn('own-palette', parsed['decodeErrors'][0])

    def test_cli_output_is_metadata_only_and_deterministic(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            air, sff = self.make_standard()
            marker = b'UNIQUE_PIXEL_MARKER'
            archive = build_zip(folder, air, sff, extra_files={'hero.cns': marker})
            out1, out2 = folder / 'one.json', folder / 'two.json'
            self.assertEqual(0, audit.main(['--archive', str(archive), '--def-file', 'hero.def',
                                            '--out', str(out1)]))
            self.assertEqual(0, audit.main(['--archive', str(archive), '--def-file', 'hero.def',
                                            '--out', str(out2)]))
            self.assertEqual(out1.read_bytes(), out2.read_bytes())
            text = out1.read_text(encoding='utf-8')
            self.assertNotIn('UNIQUE_PIXEL_MARKER', text)
            data = json.loads(text)
            self.assertEqual(1, data['schemaVersion'])
            self.assertEqual(64, len(data['source']['archiveSha256']))

    def test_physical_lines_do_not_split_legacy_byte(self):
        self.assertEqual(['a\x85b', 'c', 'd'], audit.physical_lines('a\x85b\r\nc\rd'))

    def test_missing_def_member_is_unprovable(self):
        with tempfile.TemporaryDirectory() as tmp:
            air, sff = self.make_standard()
            archive = build_zip(Path(tmp), air, sff)
            # Rebuild the archive without the DEF-declared ACT member.
            broken = Path(tmp) / 'broken.zip'
            with zipfile.ZipFile(archive) as src, zipfile.ZipFile(broken, 'w') as dst:
                for info in src.infolist():
                    if not info.filename.endswith('.act'):
                        dst.writestr(info.filename, src.read(info.filename))
            report = audit.audit_archive(broken, 'hero.def')
            ids = {e['id'] for e in report['classifications']['unprovable']}
            self.assertIn('def.missingMembers', ids)


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP'), 'private Terry archive not provided')
class RealTerryAuditTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.report = audit.audit_archive(Path(os.environ['R19C_TERRY_ZIP']))

    def test_published_terry_inventory(self):
        r = self.report
        self.assertEqual(TERRY_SHA256, r['source']['archiveSha256'])
        inv = r['inventory']
        self.assertEqual((2276, 611), (inv['sff']['count'], inv['sff']['groups']))
        self.assertEqual((856, 854, 3788), (inv['air']['actions'], inv['air']['uniqueActionIds'],
                                            inv['air']['frames']))
        self.assertEqual({'resolved': 3658, 'blank': 4, 'missing': 126, 'damaged': 0, 'flipped': 42,
                          'blend': 14, 'held': 307},
                         {k: inv['frames'][k] for k in inv['frames'] if k != 'total'})
        self.assertEqual([], inv['sff']['decodeErrors'])
        self.assertEqual(12, inv['palette']['validDefSlots'])
        self.assertEqual(231, inv['palette']['banks'])
        self.assertEqual(194, inv['palette']['distinctPalettes'])

    def test_terry_buckets(self):
        buckets = self.report['classifications']
        self.assertEqual({'convertible': 165, 'needsExtension': 309,
                          'noCollisionBox': 269, 'unprovable': 113},
                         self.report['actionStatus'])
        self.assertEqual({'convertible': 434, 'needsExtension': 309, 'unprovable': 113},
                         self.report['preliminaryActionStatus'])
        gate = self.report['strictGate']
        self.assertEqual((434, 165), (gate['preliminaryCandidates'], gate['strictConvertible']))
        self.assertEqual({'missingSprite': 113}, gate['strictFailureCounts'])
        self.assertEqual(269, gate['noCollisionBoxActions'])
        self.assertEqual(226, gate['hurtboxActions'])
        self.assertEqual(0, self.report['inventory']['frames']['damaged'])
        air = self.report['inventory']['air']
        self.assertEqual((226, 0, 630), (air['clsn2HurtboxActions'],
                                         air['malformedClsnActions'],
                                         air['noHurtboxActions']))
        self.assertEqual(3295, air['collisionLines'])
        missing = next(e for e in buckets['unprovable'] if e['id'] == 'air.missingSprites')
        self.assertEqual((126, 10), (missing['count'], missing['keys']))
        self.assertEqual('8300,99', missing['values'][0]['sprite'])
        self.assertEqual(104, missing['values'][0]['frameRefs'])
        self.assertEqual([], next(e for e in buckets['unprovable']
                                  if e['id'] == 'air.malformedClsnDeclarations')['values'])
        no_box = buckets['noCollisionBox'][0]
        self.assertEqual(269, no_box['count'])
        self.assertEqual(269, len(no_box['values']))
        self.assertEqual(269, len(no_box['withoutClsn2Block']))
        self.assertEqual([], no_box['explicitZeroClsn2'])
        self.assertEqual(no_box['count'], len(no_box['withoutClsn2Block']) + len(no_box['explicitZeroClsn2']))
        for row in self.report['actions']:
            self.assertTrue(row['clsnDeclarationValid'], row['action'])
            if row['status'] == 'noCollisionBox':
                self.assertFalse(row['hasHurtbox'], row['action'])
            if row['status'] == 'convertible':
                self.assertTrue(row['hasHurtbox'], row['action'])
        blend = next(e for e in buckets['needsExtension'] if e['id'] == 'air.blend')
        self.assertEqual((14, [8210]), (blend['count'], blend['actions']))
        self.assertEqual(buckets['convertible'],
                         [e for e in buckets['convertible'] if e['count'] >= 0])


if __name__ == '__main__':
    unittest.main()
