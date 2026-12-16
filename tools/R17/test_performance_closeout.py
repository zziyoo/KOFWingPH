"""R17-P performance evidence must never turn a missing sample into a pass."""
import unittest

from performance_closeout import distribution, analyse


def frames(entry, stage, *ms):
    return f'[R17Frames] entry={entry} stage={stage} hz=1000 ticks=' + ','.join(map(str, ms))


def sample(fps, paused, logic):
    return [f'Project FPS: {fps}', f'[MvpRealtime] backlog=0 phase={paused} logic={logic}']


def valid_entry(n=1):
    return ['[MvpScreen] Battle',
            frames(n, 'transition', 201),
            frames(n, 'opening', 16, 17, 21),
            *sample(50, True, 0), *sample(59, False, 1),
            *sample(60, False, 61), *sample(60, False, 121),
            frames(n, 'active', 16, 16, 19),
            f'[R17Frames] entry={n} count=7']


class PerformanceCloseoutTests(unittest.TestCase):
    def test_nearest_rank_tail_and_actual_budget(self):
        values = list(range(100, 0, -1))
        stats = distribution(values)
        self.assertEqual((stats['p95Ms'], stats['p99Ms'], stats['maxMs']), (95, 99, 100))
        self.assertEqual(stats['overBudgetFrames'], 84)
        self.assertEqual(sum(stats['bins'].values()), len(values))
        self.assertEqual(distribution([1000 / 60])['overBudgetFrames'], 0)
        self.assertIsNone(distribution([]))

    def test_transition_is_separate_not_dropped(self):
        result = analyse(valid_entry(), 1)
        self.assertEqual(result['problems'], [])
        self.assertEqual(result['frames']['all']['count'], 7)
        self.assertEqual(result['frames']['transition']['maxMs'], 201)
        self.assertEqual(result['frames']['active']['maxMs'], 19)
        self.assertEqual(result['fps']['active']['median'], 60)
        self.assertEqual(result['fps']['opening']['min'], 50)

    def test_other_pauses_still_count_and_logic_zero_is_not_active(self):
        result = analyse(valid_entry() + sample(49, True, 590) + sample(56, False, 0), 1)
        self.assertEqual(result['fps']['other']['count'], 2)
        self.assertEqual(result['fps']['active']['count'], 3)
        self.assertTrue(result['problems'])

    def test_fps_gates_and_broken_or_partial_trace_fail(self):
        for rows in [[], valid_entry()[:-1], valid_entry()[1:],
                     valid_entry() + ['Project FPS: 23'],
                     valid_entry() + sample(58, False, 100),
                     valid_entry() + sample(49, True, 0),
                     valid_entry() + sample(59, False, 10) * 4,
                     [r for r in valid_entry() if 'stage=transition' not in r],
                     [r for r in valid_entry() if 'stage=active' not in r],
                     [r for r in valid_entry() if 'phase=True' not in r and r != 'Project FPS: 50'],
                     valid_entry() + ['[R17Frames] entry=1 stage=active hz=0 ticks=8']]:
            with self.subTest(rows=rows):
                self.assertTrue(analyse(rows, 1)['problems'])

    def test_each_entry_requires_its_own_fps_pairs(self):
        for missing in (sample(50, True, 0), sample(59, False, 1) + sample(60, False, 61) + sample(60, False, 121)):
            middle = [line for line in valid_entry(2) if line not in missing]
            self.assertTrue(analyse(valid_entry() + middle + valid_entry(3), 3)['problems'])
        self.assertTrue(analyse(valid_entry() + ['[MvpRealtime] phase=unknown'], 1)['problems'])

    def test_unselected_atlas_or_incomplete_binding_fails(self):
        from performance_closeout import first_entry_resources
        rows = ['[PerfProbe] phase=sprite-bind-parse ms=0.01 dir=a clips=1',
                '[PerfProbe] phase=atlas-texture-load ms=0.1 path=res://data/characters/a/atlas-000.png',
                '[PerfProbe] phase=warmup-request ms=1 path=res://data/characters/a/atlas-000.png',
                '[PerfProbe] phase=battle-entry-total ms=110']
        self.assertEqual(first_entry_resources(rows, {'a'})['problems'], [])
        self.assertTrue(first_entry_resources(rows[:-1], {'a'})['problems'])
        self.assertTrue(first_entry_resources(rows, {'a', 'b'})['problems'])
        for row in rows[:-1]:
            extra = row.replace('dir=a ', 'dir=b ').replace('/a/', '/b/')
            self.assertTrue(first_entry_resources([extra] + rows, {'a'})['problems'])

    def test_all_reentries_are_checked_not_only_first_or_last(self):
        three = valid_entry() + valid_entry(2) + valid_entry(3)
        report = analyse(three, 3)
        self.assertEqual(report['problems'], [])
        self.assertEqual(len(report['entries']), 3)
        self.assertEqual(report['frames']['all']['count'], 21)
        self.assertTrue(analyse(valid_entry() + valid_entry(3), 3)['problems'])
        self.assertTrue(analyse(three + valid_entry(3), 3)['problems'])


if __name__ == '__main__':
    unittest.main()
