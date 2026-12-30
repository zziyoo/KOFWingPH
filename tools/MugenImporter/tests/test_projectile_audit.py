"""Audit the actual ZIP path with authored miniatures only."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile

from mugen_importer.projectile_audit import audit

FIX = Path(__file__).resolve().parents[3] / 'tests/fixtures/generic-import/interactions'
SOURCE = (FIX / 'sample.cns').read_text(encoding='utf8')
AIR = (FIX / 'sample.air').read_text(encoding='utf8')
DEF = '[Info]\nname=private-sentinel\n[Files]\ncmd=commands.cmd\nanim=boxes.air\n'


class AuditTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)

    def package(self, source=SOURCE, air=AIR, definition=DEF, **extra):
        path = self.root / 'private-sentinel.zip'
        with zipfile.ZipFile(path, 'w') as z:
            for name, body in {'root/demo.def': definition, 'root/commands.cmd': source,
                               'root/boxes.air': air, **extra}.items():
                z.writestr(name, body)
        return path

    def test_no_inferred_response_and_explicit_review_compiles(self):
        path = self.package()
        result = audit(path)
        self.assertEqual('parsed', result['status'])
        self.assertEqual(2, result['inventory']['commands'])
        self.assertEqual(3, result['inventory']['actions'])
        self.assertEqual(1, result['projectile']['sites'])
        self.assertEqual(1, result['projectile']['distinctPairedClsn2'])
        self.assertEqual(1, result['projectile']['pairedClsn2NeedsReview'])
        self.assertEqual(1, result['reversaldef']['exactProjectileMaskNeedsReview'])
        self.assertIsNone(result['review'])
        self.assertIsNone(result['nativeVerified'])
        self.assertFalse(result['releaseAccepted'])
        reviewed = audit(path, expected=hashlib.sha256(path.read_bytes()).hexdigest(), policy=FIX / 'policy.json')
        self.assertEqual({'linked': 2, 'gaps': 0, 'status': 'compiled'}, reviewed['review'])
        self.assertFalse(reviewed['releaseAccepted'])
        self.assertIsNone(reviewed['coreVerified'])

    def test_constant_only_state_is_not_a_creator_and_missing_reference_is_incomplete(self):
        path = self.package(definition=DEF + 'cns=config.cns\nstcommon=private-sentinel.cns\n',
                            **{'root/config.cns': '[Statedef 77]\n[State 77]\ntype=Helper\ntrigger1=1\nstateno=200'})
        result = audit(path, policy=FIX / 'policy.json')
        self.assertEqual('partial', result['status'])
        self.assertEqual(1, result['inventory']['excludedStates'])
        self.assertEqual(1, result['inventory']['missingDependencies'])
        self.assertEqual(0, result['helper']['sites'])
        self.assertEqual(1, result['projectile']['sites'])
        self.assertEqual('blocked', result['review']['status'])
        self.assertEqual(0, result['review']['linked'])

    def test_untrusted_order_duplicate_and_suppressed_sites(self):
        later = '[Statedef 200]\n[State 123]\ntype=Helper\ntrigger1=1\nstateno=200\n'
        path = self.package(source=later, definition=DEF + 'st=first.cns\n', **{'root/first.cns': SOURCE})
        result = audit(path)
        self.assertEqual(1, result['inventory']['suppressedStates'])
        self.assertEqual(0, result['helper']['sites'])
        self.assertEqual(1, result['projectile']['sites'])
        path = self.package(source=SOURCE + later)
        result = audit(path)
        self.assertEqual('partial', result['status'])
        self.assertEqual(2, result['inventory']['ambiguousStates'])
        self.assertEqual(1, result['projectile']['ambiguousOwner'])
        self.assertEqual(1, result['helper']['ambiguousEntry'])
        path = self.package(definition=DEF + 'st=a\nst0=b\n', **{'root/a': '', 'root/b': ''})
        self.assertEqual('partial', audit(path)['status'])

    def test_helper_graph_classifies_literal_replacement_without_owning_the_target(self):
        body = '''
[Statedef 45]
[State 987]
type=Helper
trigger1=1
stateno=46
[State 987]
type=Helper
trigger1=1
stateno=var(1)
[State 987]
type=Helper
trigger1=1
stateno=444
[Statedef 46]
[State 33]
type=ChangeState
trigger1=time=1
value=47
[State 99]
type=TargetState
trigger1=time=1
value=210
[Statedef 47]
[State 22]
type=ChangeState
trigger1=time=1
value=46
[State 33]
type=HitOverride
trigger1=1
attr=SCA,AP
stateno=200
[State 33]
type=HitDef
trigger1=1
attr=S,SP
'''
        r = audit(self.package(SOURCE + body))
        h = r['helper']
        self.assertEqual(3, h['sites'])
        for key in ('dynamicEntry', 'missingEntry', 'withHitDef', 'withHitOverride', 'overrideToProjectile'):
            self.assertEqual(1, h[key], key)
        self.assertNotIn('withReversalDef', h)
        self.assertNotIn('withProjectile', h)
        self.assertEqual(1, r['hitoverride']['exactProjectileMaskNeedsReview'])
        self.assertEqual(1, r['hitdef']['projectileAttribute'])
        self.assertIsNone(r['review'])

    def test_unknowns_mixed_masks_and_priority_are_never_normalized_into_success(self):
        source = SOURCE.replace('SCA, AP', 'SCA, AA, AP').replace('projhits = 1',
                    'projhits = 2\nprojpriority = 9\nprivate-sentinel = 7\np2stateno = 45')
        result = audit(self.package(source), policy=FIX / 'policy.json')
        self.assertEqual(1, result['reversaldef']['mixedMask'])
        for key in ('multiContact', 'sourcePriority', 'unsupportedFields', 'targetTransfer'):
            self.assertEqual(1, result['projectile'][key])
        self.assertEqual('rejected', result['review']['status'])
        self.assertEqual(0, result['review']['linked'])
        self.assertNotIn('private-sentinel', json.dumps(result))
        source = SOURCE.replace('type = Projectile', 'type = Helper\ntype = Projectile')
        result = audit(self.package(source))
        self.assertEqual(1, result['inventory']['ambiguousControllerTypes'])
        self.assertEqual(0, result['projectile']['sites'])
        self.assertEqual(0, result['helper']['sites'])

    def test_geometry_is_source_evidence_only(self):
        for key, source, air in [
            ('ambiguousAction', SOURCE, AIR + '\n[Begin Action 300]\n0,0,0,0,1'),
            ('dynamicAction', SOURCE.replace('projanim = 300', 'projanim = var(2)'), AIR),
            ('missingAction', SOURCE.replace('projanim = 300', 'projanim = 302'), AIR),
            ('invalidBoxes', SOURCE, AIR.replace('Clsn2: 1', 'Clsn2: 2')),
            ('unpairedClsn2', SOURCE, AIR.replace('Clsn2Default: 1\nClsn2[0] = -8, -8, 16, 8', '')),
            ('unsupportedAir', SOURCE, AIR.replace('0, 1, 0, 0, 80', '0, 1, 0, 0, 80, H')),
            ('lifetimeMismatch', SOURCE.replace('projremovetime = 90', 'projremovetime = 84'), AIR),
            ('differentSpawnClsn2', SOURCE, AIR.replace('0, 0, 0, 0, 10', '0, 0, 0, 0, 1')),
        ]:
            with self.subTest(key):
                r = audit(self.package(source, air))
                self.assertEqual(1, r['projectile'][key])
                self.assertIsNone(r['review'])

    def test_def_choice_digest_and_cli_fail_closed_without_source_text(self):
        path = self.package(**{'root/private-sentinel.def': DEF})
        self.assertEqual('archiveRejected', audit(path)['status'])
        self.assertEqual('parsed', audit(path, definition='root/demo.def')['status'])
        self.assertEqual('hashMismatch', audit(path, expected='a'*64)['status'])
        missing = self.root / 'private-sentinel-missing.zip'
        bad = self.root / 'private-sentinel-invalid.zip'
        bad.write_text('private-sentinel')
        good = self.root / 'private-sentinel-good.zip'
        path.rename(good)
        self.package(air=AIR + '\nprivate-sentinel,bad,frame')
        run = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.projectile_audit',
                              str(missing), str(bad), str(good), str(path)], text=True, capture_output=True)
        self.assertNotEqual(0, run.returncode)
        self.assertEqual('', run.stderr)
        self.assertNotIn('private-sentinel', run.stdout)
        self.assertNotIn(str(self.root), run.stdout)
        cases = json.loads(run.stdout)['archives']
        self.assertEqual(['unavailable', 'archiveRejected', 'archiveRejected', 'partial'],
                         [row['status'] for row in cases])
        for row in cases[:3]:
            self.assertIsNone(row['inventory'])
            self.assertIsNone(row['projectile'])

    def test_review_does_not_admit_constant_only_states_with_tab_separator(self):
        from mugen_importer.projectile_interactions import source_digest
        cmd, states = SOURCE.split('[Statedef 200]', 1)
        states = ('[Statedef 200]' + states).replace('Statedef ', 'Statedef\t')
        cfg = json.loads((FIX / 'policy.json').read_text(encoding='utf8'))
        cfg['projectileInteractions']['reviewedSourceSha256'] = source_digest({'cmd': cmd, 'cns': states}, AIR)
        policy = self.root / 'policy.json'
        policy.write_text(json.dumps(cfg), encoding='utf8')
        path = self.package(cmd, definition=DEF + 'cns=constants.cns\n', **{'root/constants.cns': states})
        result = audit(path, policy=policy)
        self.assertEqual(0, result['projectile']['sites'])
        self.assertEqual(2, result['inventory']['excludedStates'])
        self.assertEqual('rejected', result['review']['status'])
        self.assertEqual(0, result['review']['linked'])

    def test_matched_source_bounds_and_remaining_fields_are_counted_separately(self):
        from mugen_importer.projectile_interactions import source_digest
        pair = 'projedgebound = 40\nprojstagebound = 40'
        cfg = json.loads((FIX / 'policy.json').read_text(encoding='utf8'))
        rules = cfg['projectileInteractions']
        rules['projectiles'][0]['edgeBoundSource'] = 'matchedFixedBounds'
        policy = self.root / 'policy.json'
        for extra in ['', '\nprojpriority = 7']:
            source = SOURCE.replace('edgebound = 40', pair + extra)
            rules['reviewedSourceSha256'] = source_digest({'cmd': source}, AIR)
            policy.write_text(json.dumps(cfg), encoding='utf8')
            result = audit(self.package(source), policy=policy)
            self.assertEqual(1, result['projectile']['equalFixedBoundsNeedsReview'])
            self.assertEqual(int(bool(extra)), result['projectile'].get('otherUnsupportedFields', 0))
            self.assertEqual('rejected' if extra else 'compiled', result['review']['status'])

    def test_body_membership_and_hitoverride_targets_are_separate(self):
        source = SOURCE + '''
[Statedef 400]
[State creator]
type=Helper
trigger1=1
stateno=401
[Statedef 401]
[State child]
type=ChangeState
trigger1=!ishelper
value=200
[State redirect]
type=HitOverride
trigger1=1
attr=SCA,AP
stateno=200
[State redirect]
type=HitOverride
trigger1=1
attr=SCA,N
stateno=210
[State response]
type=ReversalDef
trigger1=1
reversal.attr=SCA,AP
numhits=0
'''
        result = audit(self.package(source))
        self.assertNotIn('withProjectile', result['helper'])
        self.assertEqual(1, result['hitoverride']['mixedMask'])
        self.assertEqual(1, result['projectile']['overrideDestination'])
        self.assertNotIn('helperPath', result['projectile'])
        self.assertEqual(1, result['reversaldef']['helperPath'])
        self.assertEqual(2, result['hitoverride']['helperPath'])
        self.assertEqual(1, result['reversaldef']['unsupportedTrigger'])

    def test_invalid_policy_never_echoes_contents(self):
        path = self.package()
        policy = self.root / 'private-sentinel.json'
        for body in ('null', '{', '{"projectileInteractions": [],"projectileInteractions": {}}',
                     '{"private-sentinel": "value"}'):
            policy.write_text(body, encoding='utf8')
            run = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.projectile_audit',
                                  str(path), '--policy', str(policy)], text=True, capture_output=True)
            self.assertNotEqual(0, run.returncode)
            self.assertEqual('', run.stderr)
            self.assertNotIn('private-sentinel', run.stdout)
            result = json.loads(run.stdout)['archives'][0]
            self.assertEqual('invalid', result['review']['status'])
            self.assertEqual(0, result['review']['linked'])

    def test_invalid_cli_option_never_echoes_arguments(self):
        run = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.projectile_audit',
                              str(self.package()), '--private-sentinel=path'], text=True, capture_output=True)
        self.assertEqual(2, run.returncode)
        self.assertNotIn('private-sentinel', run.stdout + run.stderr)
        self.assertNotIn(str(self.root), run.stdout + run.stderr)
