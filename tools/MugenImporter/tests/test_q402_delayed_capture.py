import unittest
from mugen_importer.action_bank import _borrowed_reaction_candidates, compile_site
from mugen_importer.source_ir import build_ir

SOURCE = '''[Statedef 100]
type=S
movetype=A
physics=N
[State 100]
type=HitDef
trigger1=Time=10
attr=S,SA
id=7
priority=7,Miss
fall=1
[State 100]
type=TargetState
trigger1=MoveHit=1
id=7
value=200
ignorehitpause=1
[State 100]
type=ChangeState
trigger1=MoveHit
trigger1=P2StateNo=200
value=101
[Statedef 101]
type=S
movetype=A
physics=N
[State 101]
type=TargetBind
trigger1=Time=0
time=-1
pos=-16,-70
[State 101]
type=ChangeState
trigger1=FrontEdgeBodyDist<=0
value=102
[Statedef 102]
type=S
movetype=A
physics=N
[State 102]
type=TargetBind
trigger1=Time=0
time=1
pos=68,-71
[State 102]
type=TargetLifeAdd
trigger1=Time=1
value=-100
[State 102]
type=TargetState
trigger1=Time=0
value=201
[Statedef 200]
type=S
movetype=H
physics=N
[State 200]
type=ChangeAnim2
trigger1=Time=0
value=200
[Statedef 201]
type=S
movetype=H
physics=N
[State 201]
type=ChangeAnim2
trigger1=Time=0
value=201
'''
def candidates(source):
    rows=build_ir({'actor':source},'')['states']
    return _borrowed_reaction_candidates({r['number']:[r] for r in rows})

class DelayedCapture(unittest.TestCase):
    def test_exact_linked_capture(self):
        self.assertEqual({200,201},candidates(SOURCE))
    def test_mismatched_id_or_target_state_does_not_link_later_receiver(self):
        self.assertNotIn(201,candidates(SOURCE.replace('id=7\nvalue=200','id=8\nvalue=200')))
        self.assertNotIn(201,candidates(SOURCE.replace('P2StateNo=200','P2StateNo=999')))
