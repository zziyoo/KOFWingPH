import unittest
from matrix import fps


class MatrixFpsTests(unittest.TestCase):
    def test_preserves_cold_warm_and_cross_phase_sample_labels(self):
        value=fps('''[MvpScreen] Battle
Project FPS: 48
[MvpRealtime] backlog=0 phase=True logic=0
Project FPS: 60
[MvpRealtime] backlog=0 phase=False logic=30
[MvpScreen] Battle
Project FPS: 60
[MvpRealtime] backlog=0 phase=True logic=0
Project FPS: 59
[MvpRealtime] backlog=0 phase=False logic=25
''')
        self.assertEqual(48,value['perEntry']['1']['opening']['min'])
        self.assertEqual(60,value['perEntry']['2']['opening']['min'])
        self.assertEqual([True,True,False,False],[r['coldProcessEntry'] for r in value['raw']])

    def test_missing_or_overwritten_pairs_are_not_silently_dropped(self):
        for text in ('','Project FPS: 60','Project FPS: 60\nProject FPS: 60\n[MvpRealtime] backlog=0 phase=True logic=0'):
            with self.subTest(text=text),self.assertRaises(ValueError):fps(text)

    def test_cumulative_drop_count_is_retained(self):
        value=fps('[MvpScreen] Battle\nProject FPS: 60\n[MvpRealtime] backlog=2 phase=False logic=100')
        self.assertEqual(2,value['maxBacklog'])


if __name__=='__main__':unittest.main()
