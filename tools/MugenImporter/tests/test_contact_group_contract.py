"""Check the HitDef identities and diagnostics supplied to BattleCore."""
import json
from pathlib import Path
import unittest

from mugen_importer.action_profile import compile_action_profile
from mugen_importer.combat import compile_character
from mugen_importer.combat_profile import ast_document
from mugen_importer.expressions import evaluate


FIXTURES = Path(__file__).resolve().parents[3] / 'tests/fixtures'
SAMPLE = (FIXTURES / 'combat-import/owned-a.cns').read_text(encoding='utf-8')
HEADER = SAMPLE[:SAMPLE.index('[State 73, initialize]')]
EXIT = SAMPLE[SAMPLE.index('[State 73, end]'):]
HIT = SAMPLE[SAMPLE.index('[State 73, attack]'):SAMPLE.index('[State 73, confirmed]')]
HIT = HIT.replace('triggerall=var(0)=1\n', '')
RESET = '[State 73, reset]\ntype=MoveHitReset\ntrigger1=time=3\n'
PROGRAM_PATHS = ('action', 'domain')
ALL_PATHS = (*PROGRAM_PATHS, 'legacy')

# State ticks 1,2 each have two boxes. Tick 3 is empty. Ticks 4,5 have a
# different box. Positions are chosen to distinguish the boxes after lowering.
SPLIT_AIR = """[Begin Action 901]
Clsn2Default:1
Clsn2[0]=-10,-60,10,0
0,0,0,0,1
Clsn1:2
Clsn1[0]=0,-50,20,-30
Clsn1[1]=10,-30,30,-10
0,1,0,0,2
0,2,0,0,1
Clsn1:1
Clsn1[0]=20,-50,40,-30
0,3,0,0,2
0,4,0,0,2
"""


def hit(trigger):
    return HIT.replace('AnimElem=2', trigger)


def numbered_hits(count):
    body = ''.join(hit(f'time={i}') for i in range(1, count + 1))
    air = f"""[Begin Action 901]
Clsn2Default: 1
Clsn2[0]=-10,-60,10,0
0,0,0,0,1
Clsn1:1
Clsn1[0]=4,-88,59,-73
0,1,0,0,{count}
0,2,0,0,2
"""
    return body, air


def compile_source(path, body, air=SPLIT_AIR):
    sources = {'sample.cns': HEADER + body + EXIT}
    policy = json.loads((FIXTURES / 'generic-import/policy.json').read_text(encoding='utf-8'))
    if path == 'action':
        profile = {'name': 'original', 'entryCommand': 'jab',
                   'entryContext': {'command': 'jab', 'ctrl': 1, 'statetype': 'S', 'stateno': 0},
                   'stableContext': {}, 'initialVariables': {}, 'terminalStates': {'0': 'Standing'}}
        return compile_action_profile(sources, air, policy, profile, 73, 'Origin', 'origin')
    domain = None
    if path == 'domain':
        domain = json.loads((FIXTURES / 'whole-import/domain.json').read_text(encoding='utf-8'))
    return compile_character(sources, air, policy, 'Origin', 'origin', source_domain=domain)


class ContactGroupContractTests(unittest.TestCase):
    def move(self, path, body, air=SPLIT_AIR):
        fighter, _, report = compile_source(path, body, air)
        self.assertEqual([], report['gaps'])
        move, = fighter['moves']
        return move

    def test_one_hitdef_spans_multiple_ticks_boxes_and_a_gap(self):
        for path in ALL_PATHS:
            with self.subTest(path=path):
                move = self.move(path, hit('time=1'))
                self.assertEqual((1, 5), (move['startupFrames'], move['activeFrames']))
                self.assertCountEqual(
                    [(t, t, x, 1) for t, x in [(0, 10), (0, 20), (1, 10), (1, 20), (3, 30), (4, 30)]],
                    [(a['firstActiveFrame'], a['lastActiveFrame'], a['offsetForward']['numerator'],
                      a['contactGroup']) for a in move['attacks']])
                if path in PROGRAM_PATHS:
                    self.assertEqual([0] * 6, move['sourceProgram']['attackOwners'])

    def test_identical_hitdefs_share_neither_group_nor_owner_but_reexecution_reuses_both(self):
        # Same source id and values. At tick 5 the first controller runs again.
        body = hit('time=1 || time=5') + 'id=71\n' + hit('time=4') + 'id=71\n'
        for path in PROGRAM_PATHS:
            with self.subTest(path=path):
                move = self.move(path, body)
                program = move['sourceProgram']
                self.assertEqual(['hitdef', 'hitdef', 'null'], [c['kind'] for c in program['controllers']])
                self.assertEqual([71, 71], [int(c['values']['id']['value']) for c in program['controllers'][:2]])
                self.assertCountEqual(
                    [(0, 1, 0)] * 2 + [(1, 1, 0)] * 2 + [(3, 2, 1), (4, 1, 0)],
                    [(a['firstActiveFrame'], a['contactGroup'], owner)
                     for a, owner in zip(move['attacks'], program['attackOwners'], strict=True)])

    def test_reset_is_an_epoch_controller_not_a_new_payload_or_group(self):
        for path in PROGRAM_PATHS:
            for second in (False, True):
                with self.subTest(path=path, second=second):
                    body = hit('time=1') + RESET + (hit('time=4') if second else '')
                    move = self.move(path, body)
                    program = move['sourceProgram']
                    reset, = [c for c in program['controllers'] if c['kind'] == 'movehitreset']
                    condition = ast_document(reset['condition'])
                    self.assertEqual([3], [t for t in range(8) if evaluate(condition, {'time': t})])
                    self.assertEqual([1] * 4 + [2 if second else 1] * 2,
                                     [a['contactGroup'] for a in move['attacks']])
                    self.assertEqual([0] * 4 + [2 if second else 0] * 2, program['attackOwners'])

    def test_disabled_hitdef_closes_window_without_consuming_a_group(self):
        disable = '[State 73, disable]\ntype=HitDef\ntrigger1=time=2\n'
        for path in PROGRAM_PATHS:
            with self.subTest(path=path):
                move = self.move(path, hit('time=1') + disable + hit('time=4'))
                self.assertEqual([(0, 1), (0, 1), (3, 2), (4, 2)],
                                 [(a['firstActiveFrame'], a['contactGroup']) for a in move['attacks']])
                self.assertEqual([0, 0, 2, 2], move['sourceProgram']['attackOwners'])

    def test_legacy_path_reports_unsupported_reset(self):
        _, _, report = compile_source('legacy', hit('time=1') + RESET)
        self.assertTrue(any('movehitreset' in gap['reason'].lower() for gap in report['gaps']))

    def test_all_31_explicit_groups_are_usable(self):
        for path in ALL_PATHS:
            with self.subTest(path=path):
                move = self.move(path, *numbered_hits(31))
                self.assertEqual(list(range(1, 32)), [a['contactGroup'] for a in move['attacks']])

    def test_group_32_is_rejected_before_export(self):
        # AttackDefinition reserves 0 for implicit whole-move contact and caps explicit groups at 31.
        body, air = numbered_hits(32)
        before_last_hit = (HEADER + body).rsplit('[State 73, attack]', 1)[0]
        expected_line = before_last_hit.count('\n') + 1
        for path in ALL_PATHS:
            with self.subTest(path=path):
                fighter, _, report = compile_source(path, body, air)
                self.assertTrue(any(gap['file'] == 'sample.cns' and gap['line'] == expected_line
                                    and 'contact group' in gap['reason'].lower() and '31' in gap['reason']
                                    for gap in report['gaps']), report['gaps'])
                self.assertFalse(fighter['moves'])
