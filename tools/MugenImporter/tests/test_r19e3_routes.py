from copy import deepcopy
import json
from pathlib import Path
import unittest
from mugen_importer.whole_registry import compile_registered_character

FIX=Path(__file__).resolve().parents[3]/'tests/fixtures'
ROOT=FIX/'r19-e3'
SOURCE=(ROOT/'routes.cns').read_text()
AIR=(ROOT/'routes.air').read_text()
POLICY=json.loads((FIX/'generic-import/policy.json').read_text())
POLICY['fighter'].update(json.loads((ROOT/'native-policy.json').read_text()))
DOMAIN=json.loads((ROOT/'domain.json').read_text())


def convert(source=SOURCE, domain=DOMAIN):
    return compile_registered_character({'routes.cns':source},AIR,deepcopy(POLICY),domain,'RoutePilot','route-pilot')


class R19E3RouteTests(unittest.TestCase):
    def test_real_constants_source_order_and_closed_chain(self):
        f,_,r=convert()
        self.assertFalse(r['gaps'],r['gaps'])
        self.assertEqual([108,219,317,401,702,770],r['coverage']['dependencyClosed'])
        m={v['sourceProgram']['state']:v for v in f['moves']}
        self.assertLess(f['moves'].index(m[219]),f['moves'].index(m[108]))
        self.assertEqual(m[219]['commandId'],m[108]['commandId'])
        self.assertEqual({'numerator':2097151,'denominator':65536},m[219]['maximumStartBodyDistance'])
        self.assertFalse(m[108].get('maximumStartBodyDistance'))
        self.assertEqual([(4,6,True,False,2),(5,6,False,True,2)],[
            (x['windowFirstFrame'],x['windowLastFrame'],x['requiresHitConfirm'],x['requiresBlockConfirm'],x['maximumInputAge'])
            for x in m[219]['cancels']])
        self.assertEqual(['RoutePilotState317']*2,[x['targetMoveId'] for x in m[219]['cancels']])
        self.assertTrue(m[317]['isFollowUp'])
        self.assertTrue(m[401]['isFollowUp'])
        self.assertEqual('RoutePilotState401',m[317]['contactTransition']['targetMoveId'])
        self.assertEqual('routes.cns',r['characterConstants']['size.ground.front']['file'])

    def test_helper_missing_dependency_and_unknown_constant_are_blocked(self):
        for text,reason in [(SOURCE.replace('[Statedef 401]','[Statedef 402]'),'missing source state 401'),
            (SOURCE.replace('time>=4 && movehit','time>=4 && helper(917),var(3)>0'),'object-dependent'),
            (SOURCE.replace('const(size.ground.front)+22','const(size.unknown)+22'),'source constant')]:
            with self.subTest(reason=reason):
                _,_,r=convert(text)
                self.assertNotIn(219,r['coverage']['dependencyClosed'])
                self.assertTrue(any(reason in g['reason'] and g['line']>0 for g in r['gaps']),r['gaps'])

    def test_missing_branch_cannot_leave_competing_fallback_installed(self):
        _,_,r=convert(SOURCE.replace('[Statedef 401]','[Statedef 402]'))
        for n in (108,219,702):
            self.assertNotIn(n,r['coverage']['dependencyClosed'])

    def test_report_links_exact_constant_line_and_checked_in_fighter(self):
        f,_,r=convert()
        row=r['characterConstants']['size.ground.front']
        self.assertEqual('ground.front=10',SOURCE.splitlines()[row['line']-1])
        self.assertEqual(json.loads((ROOT/'fighter.json').read_text()),f)

    def test_real_movement_constant_is_reused_by_existing_loop_converter(self):
        fighter,_,report=convert()
        self.assertFalse(report['gaps'],report['gaps'])
        move=next(m for m in fighter['moves'] if m['sourceProgram']['state']==770)
        self.assertEqual('163840',move['sourceProgram']['controllers'][0]['values']['x']['value'])
        constant=report['characterConstants']['velocity.run.fwd.x']
        self.assertEqual('run.fwd=2.5,0',SOURCE.splitlines()[constant['line']-1])
        self.assertEqual({'numerator':5,'denominator':2},constant['value'])

    def test_ordered_loop_requires_a_budget_beyond_source_release_floor(self):
        for budget in (None,4,8):
            with self.subTest(budget=budget):
                domain={k:v for k,v in DOMAIN.items() if k!='maximumLoopFrames'}
                if budget is not None:domain['maximumLoopFrames']=budget
                f,_,r=convert(domain=domain)
                self.assertNotIn(770,r['coverage']['dependencyClosed'])
                self.assertTrue(any(g.get('state')==770 and 'loop budget' in g['reason']
                                    for g in r['gaps']),r['gaps'])
                self.assertTrue(any(m['sourceProgram']['state']==219 for m in f['moves']))

    def test_source_order_is_not_silently_rewritten(self):
        first=SOURCE.index('[State -1, narrow');mid=SOURCE.index('[State -1, fallback');end=SOURCE.index('[State -1, bridge')
        _,_,r=convert(SOURCE[:first]+SOURCE[mid:end]+SOURCE[first:mid]+SOURCE[end:])
        self.assertNotIn(219,r['coverage']['dependencyClosed'])
        self.assertTrue(any('source order' in g['reason'] for g in r['gaps']))


class R19E3NeutralRouteDiagnosticTests(unittest.TestCase):
    """Exercise both planner paths using real registered compilation."""
    DOMAIN = {**DOMAIN, 'sourceObjects': {'schemaVersion': 2}}
    GLOBAL = '\n[Statedef -2]\n[State -2, unconverted]\ntype=PrivateController\ntrigger1=1\n'

    def verify_diagnostic(self, source, reason, targets):
        fighter, _, report = convert(source + self.GLOBAL, self.DOMAIN)
        self.assertEqual('incomplete', report['status'])
        self.assertEqual([108, 219, 317, 401, 702, 770], report['coverage']['parsed'])
        self.assertEqual([], report['coverage']['dependencyClosed'])
        self.assertEqual([], report['coverage']['linked'])
        self.assertFalse(fighter['moves'])
        matching = {gap['state'] for gap in report['gaps']
                    if reason in gap['reason'] and gap.get('field') == 'ordered-route'}
        self.assertTrue(targets <= matching, report['gaps'])
        global_targets = {gap['state'] for gap in report['gaps']
                          if 'global behavior unresolved' in gap['reason']}
        self.assertTrue(targets <= global_targets, report['gaps'])
        self.assertNotIn(None, global_targets)
        self.assertTrue(all(type(n) is int for n in global_targets))

    def test_unresolved_neutral_command_remains_diagnostic_not_crash(self):
        source = SOURCE.replace('triggerall=command="directional"', 'triggerall=command="absent"')
        self.verify_diagnostic(source, 'unresolved literal CMD:', {702})

    def test_competing_neutral_commands_remain_diagnostic_not_crash(self):
        source = SOURCE.replace('command=/F+x', 'command=x')
        self.verify_diagnostic(source, 'unproved CMD competition:', {108, 219, 702})

    def test_non_neutral_invalid_command_still_blocks_integer_predecessor(self):
        source = SOURCE.replace('triggerall=command="bridge"', 'triggerall=command="absent"')
        fighter, _, report = convert(source, self.DOMAIN)
        self.assertTrue(any('unresolved literal CMD:' in gap['reason'] and gap.get('state') == 317
                            for gap in report['gaps']))
        self.assertTrue(any('invalid or ambiguous ordered route' in gap['reason'] and gap.get('state') == 219
                            for gap in report['gaps']))
        self.assertNotIn(219, report['coverage']['dependencyClosed'])
        self.assertNotIn(317, report['coverage']['dependencyClosed'])
        self.assertNotIn(108, report['coverage']['dependencyClosed'])

    def test_missing_route_targets_and_predecessors_do_not_become_parsed_states(self):
        for source, target, missing_target in (
            (SOURCE.replace('triggerall=command="directional"', 'triggerall=command="absent"')
             .replace('value=702', 'value=999'), 999, True),
            (SOURCE.replace('triggerall=command="bridge"', 'triggerall=command="absent"')
             .replace('stateno=219', 'stateno=999'), 317, False),
        ):
            with self.subTest(missing_target=missing_target):
                fighter, _, report = convert(source + self.GLOBAL, self.DOMAIN)
                self.assertEqual('incomplete', report['status'])
                self.assertEqual([108, 219, 317, 401, 702, 770], report['coverage']['parsed'])
                self.assertFalse(fighter['moves'])
                self.assertFalse(report['coverage']['linked'])
                self.assertTrue(any(gap.get('state') == target and 'unresolved literal CMD:' in gap['reason']
                                    for gap in report['gaps']))
                if missing_target:
                    self.assertTrue(any('entry route references missing source state 999' in gap['reason']
                                        for gap in report['gaps']))
                self.assertFalse(any(gap.get('state') == 999 and 'global behavior unresolved' in gap['reason']
                                     for gap in report['gaps']))

    def test_batch_preserves_measured_incomplete_and_archive_gap(self):
        import hashlib
        import subprocess
        import sys
        import tempfile
        import zipfile

        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            archive = root / 'owned-route.zip'
            source = SOURCE.replace('triggerall=command="directional"', 'triggerall=command="absent"')
            with zipfile.ZipFile(archive, 'w') as package:
                package.writestr('owned.def', '[Info]\nname=OwnedRoute\n[Files]\ncmd=routes.cns\nanim=routes.air\nstcommon=absent-common.cns\n')
                package.writestr('routes.cns', source + self.GLOBAL)
                package.writestr('routes.air', AIR)
            (root / 'policy.json').write_text(json.dumps(POLICY), encoding='utf-8')
            (root / 'domain.json').write_text(json.dumps(self.DOMAIN), encoding='utf-8')
            manifest = root / 'manifest.json'
            manifest.write_text(json.dumps({'schemaVersion': 1, 'cases': [{
                'caseId': 'OwnedRoute', 'archive': archive.name, 'defFile': 'owned.def',
                'archiveSha256': hashlib.sha256(archive.read_bytes()).hexdigest(),
                'policy': 'policy.json', 'sourceDomain': 'domain.json',
            }]}), encoding='utf-8')
            output = root / 'report.json'
            script = FIX.parents[1] / 'tools/R19E/batch_import_audit.py'
            proc = subprocess.run([sys.executable, '-B', str(script), '--manifest', str(manifest),
                                   '--output', str(output)], capture_output=True, text=True)
            self.assertEqual(0, proc.returncode, proc.stderr)
            result = json.loads(output.read_text(encoding='utf-8'))
            row = result['cases'][0]
            self.assertEqual('compiled', row['status'], row)
            self.assertEqual('incomplete', row['compileStatus'])
            self.assertEqual(6, row['phaseCounts']['parsed']['root'])
            self.assertEqual(0, row['phaseCounts']['finalLinked']['root'])
            self.assertGreater(row['gapsByLayer']['globalControllers'], 0)
            from mugen_importer.combat import archive_inputs, compile_character, apply_archive_gaps
            sources, air, missing, _ = archive_inputs(archive, 'owned.def')
            self.assertEqual(['stcommon'], [gap['field'] for gap in missing])
            fighter, binding, report = compile_character(sources, air, POLICY, 'OwnedRoute',
                                                         'ownedroute', source_domain=self.DOMAIN)
            pre_archive = len(report['gaps'])
            apply_archive_gaps(fighter, binding, report, missing)
            self.assertEqual(pre_archive + 1, row['gapCount'])
            self.assertEqual(len(report['gaps']), row['gapCount'])
            self.assertEqual([], report['coverage']['linked'])
            self.assertFalse(row['wholeSourceLinked'])
            self.assertFalse(row['releaseAccepted'])
