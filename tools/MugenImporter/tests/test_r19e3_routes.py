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
