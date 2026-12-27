"""Offline camera instrumentation must leave the frozen S2 record byte-for-byte intact."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from optics import detach, unpack


class CameraTests(unittest.TestCase):
    def test_supplement_preserves_signed_zero_and_original_json_bytes(self):
        expected = b'{"End":{"Combo":[0,0],"X":-0},"Frame":7}'
        data = b'{"End":{"Camera":[-2147483648,1065353216,-1022296064,1125187584],"Combo":[0,0],"X":-0},"Frame":7}'
        packed = detach(data, expected)
        self.assertEqual(-2147483648, unpack(packed)[0])
        with self.assertRaises(ValueError):
            detach(data.replace(b'"X":-0', b'"X":0'), expected)
        with self.assertRaises(ValueError):
            detach(data, expected.replace(b"7", b"8"))
        with self.assertRaises(ValueError):
            detach(expected, expected)
        with self.assertRaises(ValueError):
            unpack(packed[:-1])
