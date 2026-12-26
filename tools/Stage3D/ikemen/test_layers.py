"""Synthetic SFFv2 coverage. No installed game, editor or sample artwork required."""

import io
import json
import struct
import sys
import tempfile
import unittest
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
try:
    from MvpAImport.import_stage import parse_sections
    from Stage3D.ikemen.layers import convert_layers
finally:
    sys.path.pop(0)


def _sff(*sprites):
    """PNG32 fixture with a real SFFv2 table and an independent axis per entry."""
    offset = 512 + 28 * len(sprites)
    data = bytearray(offset)
    data[:12] = b'ElecbyteSpr\0'
    data[15] = 2
    struct.pack_into('<7I', data, 36, 512, len(sprites), 512, 0, offset, 0, 0)
    for index, (group, number, ox, oy) in enumerate(sprites):
        image = Image.new('RGBA', (8, 5), (index + 1, 64, 88, 110))
        stream = io.BytesIO()
        image.save(stream, format='PNG')
        png = struct.pack('<I', 8 * 5 * 4) + stream.getvalue()
        struct.pack_into('<HHHHhhHBBIIHH', data, 512 + index * 28,
                         group, number, 8, 5, ox, oy, 0, 12, 32, len(data) - offset, len(png), 0, 0)
        data.extend(png)
    struct.pack_into('<I', data, 56, len(data) - offset)
    return data


def _indexed(version, linked=False):
    """PNG8 with a short SFF palette at EOF and deliberately different PNG colours."""
    image = Image.new('P', (3, 1))
    image.putpalette([255, 255, 255] * 3)
    image.putdata([0, 1, 2])
    stream = io.BytesIO()
    image.save(stream, format='PNG')
    png = struct.pack('<I', 3) + stream.getvalue()
    palette = bytes((9, 8, 7, 128, 60, 50, 40, 0, 11, 22, 33, 81))
    count = 2 if linked else 1
    offset = 512 + 28 + 16 * count
    data = bytearray(offset)
    data[:16] = b'ElecbyteSpr\0' + bytes((0, version, 0, 2))
    struct.pack_into('<7I', data, 36, 512, 1, 540, count, offset, len(png) + len(palette), 0)
    struct.pack_into('<HHHHhhHBBIIHH', data, 512,
                     0, 0, 3, 1, 0, 0, 0, 10, 8, 0, len(png), count - 1, 0)
    struct.pack_into('<4H2I', data, 540, 1, 0, 3, 0, len(png), len(palette))
    if linked:
        struct.pack_into('<4H2I', data, 556, 1, 1, 3, 0, 0, 0)
    return data + png + palette


class LayerTests(unittest.TestCase):
    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.folder = Path(work.name)
        self.sff = self.folder / 'sample.sff'
        self.sff.write_bytes(_sff((9000, 1, 0, 0), (0, 0, 4, 2), (0, 1, -2, 3)))
        self.prefix = 'res://data/stage3d/test'

    def convert(self, text):
        return convert_layers(parse_sections(text), self.sff, self.folder, self.prefix,
                              [1280, 720], 660.0)

    def test_portrait_only_is_not_scenery(self):
        layers, report, errors = self.convert('[BGdef]\nspr=sample.sff\n[Begin Action 9000]\n9000,1,0,0,-1')
        self.assertEqual((layers, errors), ([], []))
        self.assertEqual(report['version'], 2)
        self.assertEqual(report['spriteCount'], 3)
        self.assertEqual([s['spriteno'] for s in report['portraits']], [[9000, 1]])
        self.assertEqual(report['portraits'][0]['size'], [8, 5])
        self.assertEqual((report['backgroundCount'], report['foregroundCount']), (0, 0))
        self.assertNotIn('/', json.dumps(report))
        self.assertNotIn('\\', json.dumps(report))
        self.assertFalse(list(self.folder.glob('*.png')))

    def test_bg_and_foreground_use_their_axes_and_share_one_texture(self):
        layers, report, errors = self.convert("""
            [BG cloud]
            type=normal
            spriteno=0,0
            start=-24,42
            delta=.25,0
            scalestart=2,.5
            [BG cloud]
            spriteno=0,0
            layerno=1
        """)
        self.assertEqual(errors, [])
        self.assertEqual(layers[0]['start'], [608, 41])
        self.assertEqual(layers[0]['delta'], [.25, 0])
        self.assertEqual(layers[0]['scale'], [2, .5])
        self.assertEqual(layers[1]['start'], [636, -2])
        self.assertEqual(layers[0]['sprite'], self.prefix + '/sff-0-0.png')
        self.assertEqual([r['placement'] for r in report['layers']], ['background', 'foreground'])
        self.assertEqual((report['backgroundCount'], report['foregroundCount']), (1, 1))
        [path] = self.folder.glob('*.png')
        with Image.open(path) as image:
            self.assertEqual(image.getpixel((1, 2)), (2, 64, 88, 255))

    def test_png8_legacy_palette_ignores_reserved_alpha(self):
        self.sff.write_bytes(_indexed(0))
        layers, _, errors = self.convert('[BG]\ntype=normal\nspriteno=0,0\nmask=1')
        self.assertEqual(errors, [])
        with Image.open(self.folder / Path(layers[0]['sprite']).name) as image:
            self.assertEqual([image.getpixel((x, 0)) for x in range(3)],
                             [(9, 8, 7, 0), (60, 50, 40, 255), (11, 22, 33, 255)])

    def test_png8_linked_palette_alpha_and_mask_variants(self):
        self.sff.write_bytes(_indexed(1, linked=True))
        layers, _, errors = self.convert("""
            [BG opaque]
            type=normal
            spriteno=0,0
            [BG transparent]
            type=normal
            spriteno=0,0
            mask=1
            [BG animated]
            type=anim
            actionno=1
            [Begin Action 1]
            0,0,0,0,-1
        """)
        self.assertEqual(errors, [])
        opaque, transparent, animated = layers
        self.assertNotEqual(opaque['sprite'], transparent['sprite'])
        self.assertEqual(transparent['sprite'], animated['frames'][0]['sprite'])
        self.assertEqual(len(list(self.folder.glob('*.png'))), 2)
        for layer, alpha in [(opaque, (255, 255, 255)), (transparent, (128, 0, 81))]:
            with Image.open(self.folder / Path(layer['sprite']).name) as image:
                self.assertEqual(tuple(image.getpixel((x, 0))[3] for x in range(3)), alpha)

    def test_invalid_palette_size_link_or_reference_skips_layer(self):
        for offset, fmt, value in [(552, 'I', 16), (552, 'I', 11),
                                   (562, 'H', 1), (536, 'H', 2)]:
            with self.subTest(offset=offset, value=value):
                data = _indexed(1, linked=True)
                struct.pack_into('<' + fmt, data, offset, value)
                self.sff.write_bytes(data)
                layers, _, errors = self.convert('[BG]\ntype=normal\nspriteno=0,0')
                self.assertFalse(layers)
                self.assertTrue(errors)
                self.assertFalse(list(self.folder.glob('*.png')))

    def test_anim_top_left_and_displacements_account_for_each_axis(self):
        layers, _, errors = self.convert("""
            [BG kite]
            type=anim
            actionno=7
            start=0,20
            scale=.5,2
            [Begin Action 7]
            0,0,2,3,6
            0,1,4,0,7
        """)
        self.assertEqual(errors, [])
        [layer] = layers
        self.assertEqual(layer['start'], [639, 22])
        self.assertEqual([(f['x'], f['y'], f['time']) for f in layer['frames']],
                         [(0, 0, 6), (4, -8, 7)])
        self.assertEqual(len(list(self.folder.glob('*.png'))), 2)

    def test_missing_frame_does_not_leave_partial_layers_or_textures(self):
        for row in ('0,2,0,0,3', '0,1,0,0,2,H', 'LoopStart', '0,1,0,0,-1'):
            with self.subTest(row=row):
                layers, _, errors = self.convert(
                    '[BG]\ntype=anim\nactionno=1\n[Begin Action 1]\n0,0,0,0,2\n' + row)
                self.assertFalse(layers)
                self.assertTrue(errors)
                self.assertFalse(list(self.folder.glob('*.png')))

    def test_unsupported_layers_are_diagnosed_and_skipped(self):
        for value in ('type=parallax', 'tile=1,0', 'start=nan,5', 'velocity=0,1',
                      'trans=add', 'spriteno=9000,1', 'spriteno=9,0'):
            with self.subTest(value=value):
                layers, _, errors = self.convert('[BG test]\nspriteno=0,0\n' + value)
                self.assertFalse(layers)
                self.assertTrue(errors)
        self.assertFalse(list(self.folder.glob('*.png')))

    def test_non_png_link_and_mismatched_dimensions_are_rejected(self):
        for offset, fmt, value in [(14, 'B', 2), (20, 'I', 0), (4, 'H', 11)]:
            with self.subTest(offset=offset):
                payload = _sff((0, 0, 0, 0))
                struct.pack_into('<' + fmt, payload, 512 + offset, value)
                self.sff.write_bytes(payload)
                layers, _, errors = self.convert('[BG]\nspriteno=0,0')
                self.assertFalse(layers)
                self.assertTrue(errors)
        self.assertFalse(list(self.folder.glob('*.png')))

    def test_optional_file_and_corruption(self):
        self.sff.write_bytes(b'truncated')
        self.assertTrue(self.convert('[BG]\nspriteno=0,0')[2])
        self.sff = None
        self.assertFalse(self.convert('[Model]\nscale=1,1,1')[2])
        self.assertTrue(self.convert('[BG]\nspriteno=0,0')[2])


if __name__ == '__main__':
    unittest.main()
