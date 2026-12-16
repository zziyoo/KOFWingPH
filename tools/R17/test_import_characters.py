import struct
import unittest
from zipfile import ZipInfo
from import_characters import archive_name, sections, sound_samples
from build_profiles import boxes_by_frame, number


class R17ImportTests(unittest.TestCase):
    def test_archive_paths_reject_parent_absolute_and_drive_paths(self):
        for name in ('../escape', 'safe/../../escape', '/escape', 'C:\\escape', 'safe/C:escape'):
            with self.subTest(name=name), self.assertRaises(ValueError):
                archive_name(ZipInfo(name))

    def test_legacy_zip_names_decode_to_chinese_without_touching_ascii(self):
        raw = '克隆Zero/蹲防.gif'.encode('gb18030').decode('cp437')
        self.assertEqual(str(archive_name(ZipInfo(raw))), '克隆Zero/蹲防.gif')
        self.assertEqual(str(archive_name(ZipInfo('Krizalid/a.cns'))), 'Krizalid/a.cns')

    def test_mugen_duplicate_trigger_keys_and_line_numbers_are_preserved(self):
        source = '[State -1, normal]\ntype=ChangeState\ntriggerall=command="x"\ntriggerall=ctrl\nvalue=200\n'
        result = sections(source)[0]
        self.assertEqual([f['key'] for f in result['fields']].count('triggerall'), 2)
        self.assertEqual(result['fields'][-1]['line'], 5)

    def test_numeric_constants_are_rational_and_never_execute_source(self):
        self.assertEqual(str(number('-5/0.85')), '-100/17')
        for expression in ('var(5)', '__import__("os")', '2**1000', 'foo.bar'):
            with self.subTest(expression=expression), self.assertRaises(ValueError): number(expression)

    def test_air_defaults_and_one_frame_overrides_follow_source_order(self):
        action = {'frames': [{}, {}, {}], 'collisions': [
            {'before_frame': 0, 'source': 'Clsn2Default: 1'},
            {'before_frame': 0, 'source': 'Clsn2[0] = -5,-20,5,0'},
            {'before_frame': 1, 'source': 'Clsn2: 1'},
            {'before_frame': 1, 'source': 'Clsn2[0] = -3,-10,3,0'}]}
        frames = boxes_by_frame(action)
        self.assertEqual(frames[0][2], [(-5,5,0,20)])
        self.assertEqual(frames[1][2], [(-3,3,0,10)])
        self.assertEqual(frames[2][2], frames[0][2])

    def test_sound_reader_preserves_riff_payload_and_identity(self):
        header = bytearray(24); header[:12] = b'ElecbyteSnd\0'
        struct.pack_into('<II', header, 16, 1, 24)
        payload = b'RIFF'+struct.pack('<I',4)+b'WAVE'
        data = header+struct.pack('<IIII',0,len(payload),4,2)+payload
        self.assertEqual(sound_samples(data), [(4,2,payload)])
        with self.assertRaises(ValueError): sound_samples(data[:-1])

    def test_sound_reader_rejects_invalid_and_cyclic_lists(self):
        with self.assertRaises(ValueError): sound_samples(b'not a sound bank')
        header = bytearray(24); header[:12] = b'ElecbyteSnd\0'
        struct.pack_into('<II', header, 16, 2, 24)
        payload = b'RIFF'+struct.pack('<I',4)+b'WAVE'
        with self.assertRaises(ValueError):
            sound_samples(header+struct.pack('<IIII',24,len(payload),0,0)+payload)


if __name__ == '__main__': unittest.main()
