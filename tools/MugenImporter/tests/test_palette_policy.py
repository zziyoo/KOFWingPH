import json
from pathlib import Path
import struct
import tempfile
import unittest
import zipfile
from PIL import Image
from mugen_importer.__main__ import run
from test_sff import fixture, pcx


class CharacterPaletteTests(unittest.TestCase):
    def import_images(self, sff):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        palette = bytearray(768)
        palette[762:765] = bytes([0, 0, 255])
        archive = root / 'input.zip'
        with zipfile.ZipFile(archive, 'w') as z:
            z.writestr('input.sff', sff)
            z.writestr('input.air', '[Begin Action 0]\n0,0,0,0,-1\n')
            z.writestr('input.def', '[Info]\nlocalcoord=320\n')
            z.writestr('input.act', palette)
        for policy in ['legacy', 'character']:
            run(archive, root/policy, 'sample', 'input.act', 32, palette_policy=policy)
        return root

    def pixel(self, root, policy, index):
        m = json.loads((root/policy/'manifest.json').read_text())
        r = m['sprites'][index]['region']
        with Image.open(root/policy/f'atlas-{r["page"]:03}.png') as image:
            return image.getpixel((r['x'] + 1, r['y']))

    def test_act_applies_to_independent_first_body_frame_and_link(self):
        data = bytearray(fixture())
        struct.pack_into('<HH', data, 524, 0, 0)
        root = self.import_images(data)
        self.assertEqual(self.pixel(root, 'legacy', 0), (255, 4, 9, 255))
        self.assertEqual(self.pixel(root, 'character', 0), (0, 0, 255, 255))
        self.assertEqual(self.pixel(root, 'character', 1), (0, 0, 255, 255))

    def test_independent_effect_palette_and_shared_effect_frames_keep_own_colors(self):
        body = pcx()
        effect = bytearray(pcx()); effect[-765:-762] = bytes([0, 255, 0])
        header = bytearray(fixture()[:512]); struct.pack_into('<IIII', header, 16, 2, 3, 512, 32)
        data = bytearray(header)
        for index, (group, image, payload, shared) in enumerate([
            (0, 0, body, 0), (7000, 0, bytes(effect), 0), (7000, 1, bytes(effect), 1)]):
            nxt = len(data)+32+len(payload) if index < 2 else 0
            data.extend(struct.pack('<IIhhHHHB13x', nxt, len(payload), 0, 0, group, image, 0, shared))
            data.extend(payload)
        root = self.import_images(data)
        self.assertEqual(self.pixel(root, 'character', 0), (0, 0, 255, 255))
        self.assertEqual(self.pixel(root, 'character', 1), (0, 255, 0, 255))
        self.assertEqual(self.pixel(root, 'character', 2), (0, 255, 0, 255))
        self.assertEqual(self.pixel(root, 'legacy', 2), (0, 0, 255, 255))
