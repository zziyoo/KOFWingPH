"""Aggregate checks on committed observations and controller excerpts only."""
from collections import Counter
import json
from pathlib import Path
import unittest

from mugen_importer.expressions import trigger_expression


DOCS = Path(__file__).parents[3] / 'docs'


class ProjectileCountHistoryTests(unittest.TestCase):
    def test_root_numproj_matches_before_command_ownership(self):
        path, = DOCS.glob('*/state9001-native.json')
        history = json.loads(path.read_text(encoding='utf8'))
        schema = history['schema']
        observe = schema['frame'].index('observer')
        helper = schema['frame'].index('helperObserver')
        bodies = schema['frame'].index('helpers')
        body_id = schema['helpers'].index('id')
        parent_id = schema['helpers'].index('parentId')
        observed_id = schema['helperObserver'].index('id')
        shots = schema['frame'].index('projectiles')
        owner = schema['projectiles'].index('ownerId')
        helper_count = schema['helperObserver'].index('numProj')
        # Each root's count is paired with its observer ID, independent of seat.
        columns = [(schema['observer'].index(key.removesuffix('NumProj') + 'Id'), i)
                   for i, key in enumerate(schema['observer']) if key.endswith('NumProj')]
        self.assertEqual(2, len(columns))

        population = Counter()
        mismatches = Counter()
        helper_samples = helper_nonzero = matched_parent = helper_with_root_shot = 0
        for case in history['cases'].values():
            frames = case['frames']
            by_owner = [Counter(p[owner] for p in f[shots]) for f in frames]
            for i, frame in enumerate(frames):
                observer = frame[observe]
                observed = {observer[identity]: observer[count] for identity, count in columns}
                population[len(frame[shots])] += 1
                for shift in (-1, 0, 1):
                    if 0 <= i + shift < len(frames):
                        expected = by_owner[i + shift]
                        mismatches[shift] += int(len(observed) != 2 or
                            any(expected[root] != n for root, n in observed.items()) or
                            sum(observed.values()) != sum(expected.values()))
                if frame[helper]:
                    helper_samples += 1
                    helper_nonzero += int(frame[helper][helper_count] != 0)
                    # The two sampling phases do not always include the same bodies.
                    parents = [body[parent_id] for body in frame[bodies]
                               if body[body_id] == frame[helper][observed_id]]
                    if len(parents) == 1 and parents[0] in observed:
                        matched_parent += 1
                        helper_with_root_shot += int(observed[parents[0]] > 0)

        self.assertEqual((12, 1284), (len(history['cases']), sum(population.values())))
        self.assertEqual({0: 1074, 1: 180, 2: 30}, population)
        # Adjacent frames are negative controls, never crossing case boundaries.
        self.assertEqual({-1: 36, 0: 0, 1: 36}, mismatches)
        self.assertEqual((272, 0), (helper_samples, helper_nonzero))
        self.assertEqual((260, 24), (matched_parent, helper_with_root_shot))

    def test_count_terms_classify_syntax_only(self):
        from mugen_importer.projectile_timing import count_terms

        results = Counter()
        for path in sorted((DOCS / 'r17/contracts').glob('*.json')):
            for item in json.loads(path.read_text(encoding='utf8'))['mechanismControllers']:
                pairs = [(v['key'].lower(), v['value']) for v in item['fields']]
                row = dict(pairs)
                if row['type'].lower() != 'projectile':
                    continue
                if not any(n.kind in ('call', 'symbol') and n.value in ('numprojid', 'numproj')
                           for n in trigger_expression(pairs).walk()):
                    continue
                projectile_id = int(row['projid'])
                try:
                    _, rule = count_terms(pairs, projectile_id)
                except ValueError:
                    results['rejected'] += 1
                else:
                    results[rule] += 1

        # Excerpts cannot establish full AIR timing, eligibility or import success.
        self.assertEqual(24, sum(results.values()))
        self.assertEqual({'SameIdUntilExit': 3, 'rejected': 21}, results)
