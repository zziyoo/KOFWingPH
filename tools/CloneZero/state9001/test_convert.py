"""Local source provenance and rejection tests. No copied private CNS blocks."""
import copy
import json
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent)]
import convert  # noqa: E402


@unittest.skipUnless(convert.RAW_AIR.is_dir(), 'requires the local Clone Zero package')
class ReflectionSourceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.states, cls.actions = convert.read_package()

    def test_rebuild_matches_battle_fixture(self):
        doc = convert.lower(self.states, self.actions)
        self.assertEqual(json.loads(convert.FIXTURE.read_text(encoding='utf8')), doc)
        self.assertNotIn('var9Rule', doc)
        move, = doc['moves']
        self.assertEqual([], move['attacks'])
        shot, = move['projectiles']
        self.assertNotIn('reflectable', shot['interaction'])
        self.assertEqual([2, 6, 2, 2, 11],
                         [span['frames'] for span in shot['reflectionHelper']['sensorTimeline']])

    def change(self, state, index, key, value):
        st = copy.deepcopy({k: self.states[k] for k in (1000, 5000, 9000, 9001)})
        fields = st[state]['controllers'][index]['fields']
        for field in fields:
            if field['key'] == key:
                field['value'] = value
                break
        else:
            fields.append(dict(key=key, value=value))
        return st

    def test_reject_trigger_owner_and_projectile_drift(self):
        for mutation in (
            (9000, 0, 'value', 'SCA,AA'), (9000, 1, 'attr', 'SCA,AP,AT'),
            (9000, 1, 'stateno', '5000'), (9000, 2, 'trigger3', '0'),
            (5000, 0, 'trigger1', '1'), (9001, 0, 'time', '0'),
            (9001, 1, 'trigger2', '1'), (9001, 1, 'postype', 'P2'),
            (9001, 1, 'velocity', '10,1'), (9001, 1, 'projhits', '2'),
            (9001, 1, 'projremove', '0'), (9001, 1, 'projid', '9000'),
            (9001, 1, 'pausemovetime', '1'), (9001, 1, 'supermovetime', '3'),
            (9001, 1, 'accel', '1,0'), (9001, 1, 'damage', '111'),
            (9001, 2, 'trigger1', 'MoveHit'),
        ):
            with self.subTest(mutation=mutation), self.assertRaises(ValueError):
                convert.lower(self.change(*mutation), self.actions)

    def test_duplicate_trigger_and_noncoincident_expiry_reject(self):
        st = self.change(9000, 1, 'time', '2')
        fields = st[9000]['controllers'][1]['fields']
        fields.append(next(f for f in fields if f['key'] == 'trigger1'))
        with self.assertRaisesRegex(ValueError, 'duplicate'):
            convert.lower(st, self.actions)
        with self.assertRaisesRegex(ValueError, 'coincide'):
            convert.lower(self.change(9000, 2, 'trigger2', 'Parent,AnimElem=17'), self.actions)

    def test_values_follow_source_before_package_pin(self):
        for mutation, path, expected in (
            ((9001, 1, 'velocity', '9,0'), ('speedX', 'numerator'), 9),
            ((9001, 1, 'givepower', '8,7'), ('hit', 'givePowerHit'), 8),
            ((9001, 2, 'trigger1', 'Time=2'), ('reflectionHelper', 'returnFrames'), 2),
        ):
            shot = convert.lower(self.change(*mutation), self.actions)['moves'][0]['projectiles'][0]
            self.assertEqual(expected, shot[path[0]][path[1]])
