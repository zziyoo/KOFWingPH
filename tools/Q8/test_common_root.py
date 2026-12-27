"""Run with Q8_IKEMEN pointing at the three Q7-pinned engine files."""
import os
from pathlib import Path
import tempfile
import unittest

from archive import CASES, domain, generate, inputs, landing_inputs, package, policy
from mugen_importer.combat import archive_inputs, compile_character, apply_archive_gaps
from mugen_importer.common_states import FILE


class CommonRootTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = Path(os.environ['Q8_IKEMEN']).resolve()

    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.serial = 0

    def read(self, files, *, engine=True):
        self.serial += 1
        path = self.root / f'{self.serial}.zip'
        package(path, files)
        return archive_inputs(path, ikemen_root=self.engine if engine else None)

    def compile(self, files, *, scope=None, rules=None):
        s, a, missing, _ = self.read(files)
        self.assertFalse(missing)
        return compile_character(s, a, rules or policy(), 'Example', 'example', source_domain=scope or domain())

    def blocked(self, f, b, r):
        self.assertEqual('incomplete', r['status'])
        self.assertTrue(r['gaps'])
        self.assertFalse(f['commands'] or f['moves'] or f.get('sourceNeutral') or b['moves'] or
                         r.get('sourceObjectPlan') or r['installedInFighter'] or r['convertedStates'])
        self.assertFalse(any(x['closed'] for x in r['states']))
        if 'nativeCommon' in r:
            lib = r['nativeCommon']
            self.assertFalse(lib['dispatch']['finalLinked'])
            self.assertFalse(any(p['finalLinked'] or p['dependencyClosed'] for p in lib['products']))
            self.assertFalse(any(e['finalLinked'] for e in lib['dispatch']['edges']))
        for key in ('dependencyClosed', 'finalLinked'):
            self.assertEqual([], r['phaseCoverage'][key]['root'])

    def test_two_archives_load_exact_program_geometry_and_return(self):
        for label, (entry, action, *_rest) in CASES.items():
            with self.subTest(label=label):
                f, b, r = generate(self.root / label, self.engine, label)
                self.assertFalse(r['gaps'] or r['releaseAccepted'] or r.get('sourceObjectPlan'))
                self.assertEqual([f'{label}State{entry}'], list(b['moves']))
                self.assertEqual([entry], [m['sourceProgram']['state'] for m in f['moves']])
                self.assertEqual(0, f['moves'][0]['sourceProgram']['rootNeutralReturn'])
                self.assertEqual([0, 5, action], r['resourceDelivery']['actions'])
                self.assertEqual(6, r['resourceDelivery']['resolvedFrameReferences'])
                self.assertEqual(1, r['resourceDelivery']['decodedPages'])
                self.assertEqual([], r['unroutedStates'])
                for key in ('parsed', 'locallyGenerated', 'dependencyClosed', 'finalLinked'):
                    self.assertEqual([0, entry], r['phaseCoverage'][key]['root'])
                for key in ('coreVerified', 'windowsVerified'):
                    self.assertEqual([], r['phaseCoverage'][key]['root'])
                lib = r['nativeCommon']
                self.assertEqual(53, len(lib['selected']))
                product, = lib['products']
                self.assertEqual(product['program'], f['sourceNeutral']['commonProgram'])
                self.assertTrue(product['finalLinked'] and product['dependencyClosed'])
                self.assertEqual(label, f['sourceNeutral']['commonOwner'])
                self.assertFalse(lib['dispatch']['wholeLibraryLinked'])
                edge, death = lib['dispatch']['edges']
                self.assertEqual((entry, 0, FILE, 23, True),
                                 (edge['source'], edge['target'], edge['destination']['file'],
                                  edge['destination']['line'], edge['finalLinked']))
                self.assertEqual((0, 5050, False, 'live-standing-only'),
                                 (death['source'], death['target'], death['finalLinked'], death['excludedByHost']))

    def test_no_invented_default_and_old_v2_still_refuses_the_same_inputs(self):
        for label in CASES:
            files = inputs(label)
            s, a, missing, _ = self.read(files, engine=False)
            self.assertEqual(['stcommon'], [m['field'] for m in missing])
            with self.assertRaisesRegex(ValueError, 'verified external state library'):
                compile_character(s, a, policy(), label, label.lower(), source_domain=domain())
            scope = domain()
            scope.pop('commonRootHost')
            scope['sourceObjects'] = {'schemaVersion': 2}
            f, b, r = self.compile(files, scope=scope)
            self.blocked(f, b, r)
            self.assertEqual([0, 50], r['phaseCoverage']['locallyGenerated']['root'])
            self.assertTrue(any(g['field'] == 'commonStateLink' for g in r['gaps']))

    def test_late_archive_and_sprite_gaps_revoke_every_link(self):
        f, b, r = self.compile(inputs('Amber'))
        apply_archive_gaps(f, b, r, [dict(file='actor.def', line=6, field='st', reason='unseen definition')])
        self.blocked(f, b, r)
        self.assertFalse(any(k.startswith('sourceNeutral_') for k in b['clips']))
        files = inputs('Slate')
        files['art.air'] = files['art.air'].replace('7,0,0,-1', '7,9,0,-1')
        f, b, r = generate(self.root / 'broken', self.engine, 'Slate', files=files)
        self.blocked(f, b, r)
        self.assertEqual('resourceClosure', r['gaps'][-1]['field'])

    def test_control_authority_and_invalid_owners(self):
        for file, old, new in (
            ('entry.cmd', 'ctrl && ', ''), ('entry.cmd', 'statetype=S', 'statetype!=A'),
            ('entry.cmd', 'time=1', 'time=3'), ('entry.cmd', 'command=x', 'command=x+y'),
            ('entry.cmd', 'value=310', 'value=0'), ('entry.cmd', 'value=310', 'value=310\nredirectid=4'),
            ('body.cns', 'ctrl=0', 'ctrl=1'), ('body.cns', 'ctrl=1', 'ctrl=0'),
            ('body.cns', 'ChangeState', 'SelfState'), ('body.cns', 'ChangeState', 'TargetState'),
            ('body.cns', 'ChangeState', 'Helper'), ('body.cns', 'value=0', 'value=var(1)'),
            ('body.cns', 'value=0', 'value=50'), ('body.cns', 'animtime=0', 'time=4'),
            ('body.cns', 'ctrl=1', 'ctrl=1\n[StateDef -2]\n[State -2, other]\ntype=Null\ntrigger1=1'),
            ('body.cns', 'ctrl=1', 'ctrl=1\n[StateDef 0]\ntype=S\nphysics=S\nanim=0'),
            ('body.cns', 'ctrl=1', 'ctrl=1\n[StateDef 310]\ntype=S\nphysics=N\nanim=0'),
        ):
            with self.subTest(file=file, change=(old, new)):
                files = inputs('Amber')
                self.assertIn(old, files[file])
                files[file] = files[file].replace(old, new)
                self.blocked(*self.compile(files))

    def test_order_suppression_and_repeated_reads_do_not_install_a_later_body(self):
        files = inputs('Amber')
        files['actor.def'] = files['actor.def'].replace('st=body.cns', 'st10=loser.cns\nst2=body.cns\nst3=body.cns')
        files['loser.cns'] = '[Statedef 310]\ntype=S\nphysics=N\nanim=901\n'
        f, _, r = self.compile(files)
        self.assertFalse(r['gaps'])
        self.assertEqual(1, r['nativeCommon']['repeatedPositiveDefinitions'])
        self.assertEqual(1310, f['moves'][0]['sourceProgram']['animation'])
        self.assertEqual('actor/body.cns', r['sourceStateSelection']['suppressedDefinitions'][0]['selected']['file'])
        files['actor.def'] = files['actor.def'].replace('st10=', 'st1=')
        self.blocked(*self.compile(files))
        files['actor.def'] = files['actor.def'].replace('st1=', 'st02=')
        with self.assertRaisesRegex(ValueError, 'ambiguous state-file ordering'):
            self.compile(files)

    def test_real_landing_is_host_only_and_never_a_move(self):
        for label, (entry, action, *_rest) in CASES.items():
            files = landing_inputs(label)
            f, b, r = self.compile(files)
            self.assertFalse(r['gaps'])
            self.assertEqual([0, 52, entry], r['phaseCoverage']['finalLinked']['root'])
            self.assertEqual([entry], [m['sourceProgram']['state'] for m in f['moves']])
            self.assertEqual(1, len(f['commands']))
            self.assertEqual(47, f['sourceNeutral']['commonLanding']['animation'])
            self.assertEqual(47, b['clips']['sourceNeutral_47']['action'])
            by_source = {e['source']: e for e in r['nativeCommon']['dispatch']['edges']}
            self.assertEqual(52, by_source['free-jump-landing']['target'])
            self.assertEqual(0, by_source[52]['target'])
            self.assertTrue(by_source[52]['finalLinked'])
            self.assertNotIn(50, r['phaseCoverage']['finalLinked']['root'])
            for old, new in (('velset=0,0', 'velset=1,0'), ('physics=S', 'physics=A'),
                             ('AnimTime=0', 'Time=3'), ('anim=47', 'anim=46'),
                             ('[State 52,', '[State 52, early]\ntype=CtrlSet\ntrigger1=time=1\nvalue=1\n[State 52,')):
                with self.subTest(case=label, change=old):
                    self.blocked(*self.compile({**files, 'body.cns': files['body.cns'].replace(old, new)}))

    def test_external_50_has_implicit_landing_even_without_a_change_state_instruction(self):
        files = inputs('Amber')
        files['body.cns'] += """
[Statedef 40]
type=S
physics=S
anim=40
[State 40, leave]
type=ChangeState
trigger1=AnimTime=0
value=50
ctrl=1
[Statedef 52]
type=S
physics=S
anim=47
[State 52, return]
type=ChangeState
trigger1=AnimTime=0
value=0
ctrl=1
"""
        scope = dict(schemaVersion=1, entryPostures=['S', 'C', 'A'], nativeTerminals={}, sourceObjects={'schemaVersion': 2})
        for shadow in (False, True):
            if shadow:
                files['body.cns'] += '\n[Statedef 0]\ntype=S\nphysics=N\nanim=0\n'
            f, b, r = self.compile(files, scope=scope)
            self.blocked(f, b, r)
            by_source = {e['source']: e for e in r['nativeCommon']['dispatch']['edges']}
            self.assertEqual(50, by_source[40]['target'])
            self.assertEqual(145, by_source[40]['destination']['line'])
            self.assertEqual(('after-posUpdate', 52, 'actor/body.cns'),
                             (by_source[50]['kind'], by_source[50]['target'], by_source[50]['destination']['file']))
            self.assertEqual('archive' if shadow else 'ikemen-common-zss', by_source[52]['destination']['provider'])
            self.assertFalse(any(e['finalLinked'] for e in by_source.values()))

    def test_changed_source_and_competing_hosts_are_denied(self):
        s, a, _, _ = self.read(inputs('Slate'))
        s['actor/body.cns'] += '\n'
        with self.assertRaisesRegex(ValueError, 'source changed'):
            compile_character(s, a, policy(), 'Slate', 'slate', source_domain=domain())
        for other in ({'routeModel': 'E3'}, {'sourceObjects': {'schemaVersion': 2}}, {'commonRootHost': True}):
            with self.subTest(other=other), self.assertRaises(ValueError):
                self.compile(inputs('Amber'), scope={**domain(), **other})


if __name__ == '__main__':
    unittest.main()
