"""Offline, synthetic clock and load checks for rollback_l9_paired."""
import unittest

from rollback_l9_paired import (assign_load, causal, check_guard, collapse, compare, detail,
                                end_wait, expected, forward_tick)


class PairedTests(unittest.TestCase):
    def test_cannot_use_input_window_or_empty_span_as_verification_guard(self):
        entry = dict(round=1, next=130, entryVerified=1, entries=2, pollEndSpanMs=16)
        seat = dict(verifiedBeforeReliableRx=0, hashGuards=[entry])
        check_guard(seat)
        for changed in (dict(next=9), dict(entries=1), dict(entryVerified=2), dict(pollEndSpanMs=None)):
            with self.assertRaises(ValueError):
                check_guard(dict(seat, hashGuards=[dict(entry, **changed)]))

    def test_forward_reference_not_replay_or_row_number(self):
        lane = [dict(round=1, advanceCount=n) for n in (1122, 0, 2, 26)]
        lane.append(dict(round=2, advanceCount=1))
        for frame in (1122, 1123):
            self.assertIs(forward_tick(lane, 1, frame), lane[2])
        self.assertIs(forward_tick(lane, 2, 0), lane[4])
        for rd, frame in ((2, 1), (0, 0), (1, 1150)):
            with self.assertRaises(ValueError):
                forward_tick(lane, rd, frame)

    def test_intervals_cover_both_samples(self):
        # No claim about the exact throttle instant within a one-second bin.
        samples = [{'endNs': t, 'throttles': int(t == 300), 'peers': 2} for t in (100, 200, 300, 400)]
        data = [{'qpc': n, 'updateMs': 20 / 1e6} for n in (120, 180, 190, 320)]
        assign_load(data, samples)
        self.assertEqual([False, False, True, False], [t['nearThrottle'] for t in data])

    def test_missing_or_backwards_clock(self):
        for bins in ([100, 200, 200, 300], [100, 200]):
            with self.assertRaises(ValueError):
                assign_load([{'qpc': 190, 'updateMs': 30 / 1e6}],
                            [{'endNs': t, 'throttles': 0, 'peers': 2} for t in bins])

    def test_terminal_does_not_charge_seal_wait_as_cpu(self):
        events = [
            dict(qpc=10, op='Hash', dir='tx', frame=1149),
            dict(qpc=20, op='HashCopy', dir='rx', frame=1149),
            dict(qpc=21, op='HashCopy', dir='rx', frame=1149),
            dict(qpc=90, op='Hash', dir='rx', frame=1149),
            dict(qpc=95, op='Seal', dir='tx', frame=0)]
        observed = end_wait(events)
        self.assertEqual((85, 75, 5), tuple(round(observed[k] * 1e6)
                         for k in ('localHashToSealMs', 'firstCopyToSealMs', 'originalToSealMs')))
        for wrong in (events[:-1], events[:-2] + events[-1:], events + [events[-1]]):
            with self.assertRaises(ValueError):
                end_wait(wrong)
        events[-1]['qpc'] = 40
        with self.assertRaises(ValueError):
            end_wait(events)

    def test_children_cannot_inflate_parent(self):
        probe = {key + suffix: 0 for key in ('Scene', 'Publish', 'Movement', 'Feedback', 'Hud',
                  'Status', 'Drain', 'SyncView', 'Events') for suffix in ('Ns', 'CpuNs', 'Calls')}
        probe.update(MovementNs=7, SceneNs=9, HudNs=2, PublishCpuNs=3, EventsCpuNs=3)
        self.assertEqual(detail(probe)['Movement'], 7 / 1e6)
        for key in ('HudNs', 'EventsCpuNs'):
            with self.assertRaises(ValueError):
                detail(dict(probe, **{key: probe[key] + 1}))

    def test_worst_overlaps_and_edge_flags_remain_visible(self):
        def tick(**overrides):
            return dict(dict(updateMs=25, cpu=18, wait=2, residual=5, edge=0, skew=0, nearThrottle=False,
                             jitMs=0, gcMs=0, batchMs=0, voluntary=0, involuntary=1, major=0), **overrides)
        counts = causal([tick(), tick(updateMs=100, edge=3), tick(cpu=1, wait=18, nearThrottle=True),
                         tick(updateMs=3), tick(jitMs=1, gcMs=2)])
        self.assertEqual((4, 1, 2, 1, 1), tuple(counts[k] for k in
                         ('over', 'uncertain', 'cpuOver', 'waitOver', 'nearThrottle')))
        self.assertEqual(2, counts['noJitGcReplay'])

    def test_pooled_nearest_rank_and_failed_gate(self):
        runs = [{'label': 'A', 'idle': True, 'times': [1, 2]}, {'label': 'A', 'idle': False, 'times': [30]}]
        self.assertEqual((2, 1), tuple(collapse(runs)[k] for k in ('p50', 'over')))
        self.assertFalse(compare(runs, list(reversed(runs)))['allIdle'])

    def test_unmatched_or_concurrent_evidence(self):
        def run(label, begin, end):
            return dict(label=label, start=begin, stop=end, version='x', cores=4, idle=True, times=[10])
        abba = [run(label, n * 10, n * 10 + 8) for n, label in enumerate('ABBA')]
        expected(abba, 'ABBA')
        for bad in (abba[:-1], [*abba[:2], abba[1], abba[3]], [*abba[:3], dict(abba[3], cores=2)],
                    [*abba[:3], dict(abba[3], version='y')], [*abba[:3], dict(abba[3], start=27)]):
            with self.assertRaises(ValueError):
                expected(bad, 'ABBA')


if __name__ == '__main__':
    unittest.main()
