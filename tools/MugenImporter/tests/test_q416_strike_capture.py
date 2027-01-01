import unittest
from mugen_importer.action_bank import _borrowed_reaction_candidates, compile_site
from mugen_importer.source_ir import build_ir

SOURCE = """[Statedef 100]
type=S
movetype=A
physics=S
[State 100]
type=HitDef
trigger1=Time=3
attr=S,SA
damage=21,4
kill=0
[State 100]
type=ChangeState
trigger1=MoveHit=1
value=101
[Statedef 101]
type=S
movetype=A
physics=S
ctrl=0
[State 101]
type=TargetState
trigger1=Time=0
value=200
[State 101]
type=TargetState
trigger1=Time=22
value=201
[State 101]
type=TargetLifeAdd
trigger1=Time=20
value=-35
[State 101]
type=TargetBind
trigger1=Time<20
pos=30,-2
[State 101]
type=ChangeState
trigger1=AnimTime=0
value=0
ctrl=1
[Statedef 200]
type=A
movetype=H
physics=N
[State 200]
type=ChangeAnim2
trigger1=Time=0
value=200
[Statedef 201]
type=A
movetype=H
physics=N
[State 201]
type=ChangeAnim
trigger1=Time=0
value=5050
"""

def candidates(source):
    rows=build_ir({'actor':source},'')['states']
    return _borrowed_reaction_candidates({r['number']:[r] for r in rows})

class StrikeCaptureDiscovery(unittest.TestCase):
    def test_counted_strike_continuation_links_two_foreign_receivers(self):
        self.assertEqual({200,201},candidates(SOURCE))

    def test_unrelated_or_incomplete_capture_does_not_discover_receivers(self):
        for mutant in (SOURCE.replace('MoveHit=1','Time=1'),
                       SOURCE.replace('attr=S,SA','attr=S,SP'),
                       SOURCE.replace('kill=0','kill=1'),
                       SOURCE.replace('type=TargetBind','type=Null'),
                       SOURCE.replace('type=TargetLifeAdd','type=Null'),
                       SOURCE.replace('trigger1=Time=0\nvalue=200','trigger1=Time=1\nvalue=200'),
                       SOURCE.replace('value=201\n[State 101]','value=200\n[State 101]')):
            self.assertFalse(candidates(mutant))


class StrikeCapturePresentation(unittest.TestCase):
    @staticmethod
    def compile(body):
        row=build_ir({'actor':"[Statedef 200]\ntype=A\nmovetype=H\nphysics=N\n[State 200]\n"+body},'')['states'][0]
        return compile_site(row['controllers'][0],True,True,False)

    def test_explicit_single_tick_color_without_multiplication(self):
        c=self.compile("type=PalFX\ntrigger1=1\ntime=1\ncolor=1\nadd=110,0,160")
        self.assertIsNone(c['barrier'])
        self.assertEqual({'time','color','add','add.2','add.3'},set(c['values']))
        self.assertIsNotNone(self.compile("type=PalFX\ntrigger1=1\ntime=2\ncolor=1\nadd=110,0,160")['barrier'])

    def test_foreign_reaction_fightfx_keeps_shared_animation_and_boolean_pause(self):
        c=self.compile("type=Explod\ntrigger1=Pos Y>=20 && Vel Y>0\nanim=F4019\npostype=p1\npos=-30,3\nsupermove=2\nbindtime=1")
        self.assertIsNone(c['barrier'])
        self.assertEqual('fightfxexplod',c['kind'])
        self.assertEqual('4019',c['values']['anim']['value'])
        self.assertEqual('-',c['values']['supermovetime']['value'])
        self.assertEqual('1',c['values']['supermovetime']['args'][0]['value'])
        self.assertIsNotNone(self.compile("type=Explod\ntrigger1=1\nanim=F61\npostype=p2\nsupermove=2\nbindtime=1")['barrier'])
