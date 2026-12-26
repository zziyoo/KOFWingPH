"""Mutation checks for the independent behavior checks and the trace pin."""
import copy
import json
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gate


class State9001GateTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.trace = json.loads(gate.DOC.read_text(encoding='utf8'))

    def test_committed_native_trace(self):
        gate.validate(self.trace)

    def test_incomplete_or_stale(self):
        for key in ('seat', 'runtime', 'raw', 'trace'):
            with self.subTest(key=key):
                data = copy.deepcopy(self.trace)
                if key == 'seat':
                    del data['cases']['hit_p2']
                elif key == 'runtime':
                    data['runtime']['engineHash'] = 'a' * 64
                elif key == 'raw':
                    data['cases']['hit_p1']['traceSha256'] = 'b' * 64
                else:
                    data['cases']['hit_p2']['frames'][0][4][2] += 1
                with self.assertRaises(ValueError):
                    gate.validate(data)

    def test_wrong_observations_even_without_digest(self):
        for seat in (1, 2):
            for mode, tick, path, value in [
                ('hit', 25, (9, 0, 0), 60),       # incoming attributed to helper
                ('hit', 33, (9, 0, 2), 3 - seat), # wrong team
                ('hit', 34, (9, 0, 6), -12),      # reversed local speed
                ('hit', 35, (9, 0, 4), 0),        # impossible displacement
                ('hit', 44, (7, 6), 60),          # helper as damage source
                ('hit', 45, (5, 7), 0),           # missing meter
                ('hit', 45, (4, 7), 228),         # extra meter
                ('strike', 33, (6, 0, 3), 9001),  # false reflection
                ('strike_late', 39, (4, 6), 1500),
                ('pause', 36, (3,), 0),
                ('repeat', 26, (9, 1, 1), 8100),
                ('miss', 33, (9, 0, 8), 2),
            ]:
                with self.subTest(mode=mode, seat=seat, tick=tick):
                    case = copy.deepcopy(self.trace['cases'][f'{mode}_p{seat}'])
                    obj = case['frames'][tick]
                    for i in path[:-1]:
                        obj = obj[i]
                    self.assertNotEqual(obj[path[-1]], value)
                    obj[path[-1]] = value
                    with self.assertRaises(ValueError):
                        gate.check_case(case, mode, seat)

    def test_duplicate_or_missing_lifecycle(self):
        for mode in ('repeat', 'miss', 'pause'):
            with self.subTest(mode=mode):
                case = copy.deepcopy(self.trace['cases'][f'{mode}_p1'])
                if mode == 'repeat':
                    case['events'].append([32, 'state_change', 60, 5000, 9001])
                elif mode == 'pause':
                    case['events'] = [e for e in case['events'] if e[1] != 'char_remove']
                else:
                    case['frames'][-1][-1] = case['frames'][33][-1]
                    case['frames'][-1][7][4] = 1
                with self.assertRaises(ValueError):
                    gate.check_case(case, mode, 1)


if __name__ == '__main__':
    unittest.main()
