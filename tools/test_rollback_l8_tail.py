"""Unit tests for interval accounting, independent of a Godot installation."""
import unittest

from rollback_l8_tail import BUCKETS, account, boundary_sample, describe, overlaps, stage
from rollback_l8_load import HZ, measure


class TailTests(unittest.TestCase):
    def setUp(self):
        self.tick = dict(qpc=100, qpcHz=10**9, updateMs=18.0, commits=1, round=1, entryNext=0)
        self.probe = dict(qpc=100, endNs=18000100, waitNs=2000000, slices=1, edgeNs=500)
        for key in BUCKETS:
            self.probe.update({key + suffix: 0 for suffix in ('Ns', 'CpuNs', 'Calls')})
        self.probe.update(SimulateNs=15_000_000, SimulateCpuNs=12_000_000, SimulateCalls=1,
                          HashNs=3_000_000, HashCpuNs=2_000_000, HashCalls=1)

    def test_residual_is_signed_and_wait_is_not_all_off_cpu(self):
        values = account(self.tick, self.probe)
        self.assertEqual((14, 2, 2), tuple(values[k] for k in ('cpu', 'wait', 'residual')))
        self.probe['waitNs'] = 4_000_100
        self.assertLess(account(self.tick, self.probe)['residual'], 0)

    def test_reject_misalignment_or_double_accounting(self):
        for bad in [dict(qpc=101), dict(HashCalls=0), dict(OtherNs=600), dict(waitNs=-1), dict(endNs=17000100)]:
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                account(self.tick, dict(self.probe, **bad))

    def test_both_rounds_keep_their_first_ticks(self):
        for rd in (1, 2):
            self.assertEqual(f'R{rd}.start', stage(dict(round=rd, entryNext=129)))
            self.assertEqual(f'R{rd}.rest', stage(dict(round=rd, entryNext=130)))

    def test_nearest_rank_all_updates_and_empty_sample(self):
        self.assertEqual({'n': 0}, describe([]))
        data = describe([1.0] * 98 + [1000 / 60, 200])
        self.assertEqual((100, 1, 1, 16.6667, 200, 1), tuple(data[k] for k in ('n','p50','p95','p99','max','over')))

    def test_large_probe_edge_is_flagged_without_clamping(self):
        values = account(self.tick, dict(self.probe, edgeNs=12_000_000))
        self.assertTrue(boundary_sample(values))
        self.assertEqual(18.0, values['span'])

    def test_non_overlapping_ticks_do_not_share_a_spike(self):
        self.assertEqual({'pairs': 0}, overlaps([dict(self.tick, seat='p1'),
                                                 dict(self.tick, seat='p2', qpc=18_000_100)]))

    def test_load_accounts_for_cpu_quota_and_retains_throttle_events(self):
        previous = (0, 100, 3, {('a', '1'): HZ}, [0, 0])
        current = (10**9, 3_000_100, 5, {('a', '1'): 2*HZ, ('b', '1'): HZ}, [0, 1])
        sample = measure(previous, current, 4, 'pair')
        self.assertEqual((75, 50, 25, 0, 1, 2, 2), sample[4:])

    def test_clock_and_quota_units_are_independent(self):
        with self.assertRaises(ValueError):
            account(dict(self.tick, qpcHz=10**7), self.probe)


if __name__ == '__main__':
    unittest.main()
