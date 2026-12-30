import copy
import unittest

from mugen_importer.source_ir import build_ir
from mugen_importer.contact_ownership_graph import Bank, finite_values, inventory, verify

ISSUER = """
[Statedef 230]
type=S
movetype=A
physics=S
[State 230, throw]
type=HitDef
trigger1=Time=0
p2stateno=231
[Statedef 231]
type=A
movetype=H
physics=N
[State 231, borrow]
type=ChangeAnim2
trigger1=Time=0
value=231
[State 231, land]
type=ChangeState
trigger1=Time=10
value=232
[Statedef 232]
type=L
movetype=H
physics=N
[State 232, own]
type=ChangeAnim
trigger1=Time=0
value=5
[State 232, exit]
type=SelfState
trigger1=Time=10
value=5120
"""
RECEIVER = """
[Statedef 231]
type=S
movetype=A
[Statedef 5120]
type=L
movetype=I
"""
AIR_I = "[Begin Action 231]\n5000,1,0,0,4\n"
AIR_R = "[Begin Action 5]\n0,0,0,0,4\n[Begin Action 231]\n80,0,0,0,4\n"

def bank(id, source, air, sprites, common=()):
    return Bank(id*64,build_ir({id+'.cns':source},air),sprites,common)

def graph(source=ISSUER,receiver=RECEIVER,rs=((5000,1),(0,0),(80,0)),common=()):
    a=bank('a',source,AIR_I,((5000,1),))
    b=bank('b',receiver,AIR_R,rs,common)
    return a,b,inventory(a,b)

class ContactOwnershipGraphTests(unittest.TestCase):
    def test_owner_distinct_from_numeric_state_and_sprite_owner(self):
        a,b,report=graph()
        route=report['routes'][0]
        self.assertEqual(route['dispatch']['stateLibrary'],'issuer')
        self.assertEqual([s['number'] for s in route['borrowedStates']],[231,232])
        self.assertEqual([r['number'] for r in route['receiverReturns']],[5120])
        self.assertEqual([(r['action'],r['animationLibrary'],r['spriteLibrary']) for r in route['animations']],
                         [(231,'issuer','receiver'),(5,'receiver','receiver')])
        self.assertEqual(route['referenceStatus'],'resolved')
        self.assertFalse(route['runtimeComplete'])
        self.assertFalse(report['runtimeComplete'])

    def test_missing_sprite_is_receiver_requirement_not_issuer_asset(self):
        _,_,r=graph(rs=((0,0),(80,0)))
        route=r['routes'][0]
        self.assertIn('missingSprite',[i['kind'] for i in route['issues']])
        self.assertEqual(route['referenceStatus'],'unresolved')

    def test_receiver_own_p2state_not_borrowed(self):
        _,_,r=graph(ISSUER.replace('p2stateno=231','p2stateno=231\np2getp1state=0'))
        route=r['routes'][0]
        self.assertEqual(route['dispatch']['stateLibrary'],'receiver')
        self.assertEqual(route['borrowedStates'],[])
        self.assertEqual(route['entry'][0]['number'],231)

    def test_finite_ifelse_branches_and_dynamic_fail_closed(self):
        self.assertEqual(finite_values('ifelse(command="b",231,232)'),(231,232))
        self.assertEqual(finite_values('ifelse(var(0),-1,ifelse(var(1),231,231))'),(-1,231))
        for s in ('var(0)','1.0','2147483648','ifelse(var(0),231,var(1))','1+2'):
            self.assertIsNone(finite_values(s),s)
        _,_,r=graph(ISSUER.replace('p2stateno=231','p2stateno=ifelse(var(0),231,232)'))
        self.assertEqual(r['routes'][0]['dispatch']['destinations'],[231,232])

    def test_malformed_air_never_credits_remaining_valid_frames(self):
        a=bank('a',ISSUER,AIR_I+'bad,1,0,0,4\n',((5000,1),))
        b=bank('b',RECEIVER,AIR_R,((5000,1),(0,0),(80,0)))
        route=inventory(a,b)['routes'][0]
        self.assertIn('airSyntaxUnproved',[i['kind'] for i in route['issues']])
        self.assertEqual(route['referenceStatus'],'unresolved')

    def test_duplicate_dynamic_or_redirection_refused(self):
        for added in ('p2getp1state=var(0)','p2stateno=232','redirectid=7'):
            _,_,r=graph(ISSUER.replace('p2stateno=231','p2stateno=231\n'+added))
            self.assertEqual(r['routes'][0]['referenceStatus'],'unresolved')
        _,_,r=graph(ISSUER.replace('value=5120','value=5120\nreadplayerid=7'))
        self.assertIn('unprovedOwner',[i['kind'] for i in r['routes'][0]['issues']])

    def test_finite_guarded_animation_routes_keep_conditional_asset_gaps(self):
        src=ISSUER.replace('trigger1=Time=0\nvalue=5','trigger1=Anim=[0,1]\ntrigger1=SelfAnimExist(anim+5)\nvalue=anim+5')
        _,_,r=graph(src)
        route=r['routes'][0]
        records=[a for a in route['animations'] if a['animationLibrary']=='receiver']
        self.assertEqual([r['action'] for r in records],[5,6])
        self.assertTrue(all(r['receiverPresenceGuarded'] for r in records))
        self.assertIn('guardedMissingAnimation',[i['kind'] for i in route['issues']])
        self.assertFalse(route['runtimeComplete'])

    def test_common_return_declaration_not_body_or_runtime(self):
        _,_,r=graph(receiver=RECEIVER.split('[Statedef 5120]')[0],common=(5120,))
        route=r['routes'][0]
        self.assertEqual(route['receiverReturns'][0]['status'],'externalCommonDeclared')
        self.assertFalse(route['runtimeComplete'])
        self.assertNotEqual(route['referenceStatus'],'resolved')

    def test_tamper_and_mirror_preserve_role_slots(self):
        a,b,r=graph()
        verify(a,b,r)
        for field,value in [('stateLibrary','receiver'),('destinations',[232])]:
            bad=copy.deepcopy(r)
            bad['routes'][0]['dispatch'][field]=value
            with self.assertRaises(ValueError):verify(a,b,bad)
        with self.assertRaises(ValueError):verify(b,a,r)
        mirror=inventory(a,a)
        self.assertEqual(mirror['issuer'],mirror['receiver'])
        self.assertEqual(mirror['routes'][0]['dispatch']['stateLibrary'],'issuer')
        self.assertTrue(all(r['spriteLibrary']=='receiver' for r in mirror['routes'][0]['animations']))

    def test_tampered_source_bank_cannot_reissue_same_identity(self):
        a,b,r=graph()
        a.ir['sourceFiles']['a.cns']='wrong-source-digest'
        with self.assertRaises(ValueError):verify(a,b,r)

    def test_ambiguous_borrowed_definition_never_chooses_first_by_guess(self):
        _,_,r=graph(ISSUER+'\n[Statedef 231]\ntype=S\n')
        route=r['routes'][0]
        self.assertEqual(route['entry'][0]['status'],'ambiguousState')
        self.assertEqual(route['borrowedStates'],[])

    def test_targetstate_and_p1state_separate_routes(self):
        src=ISSUER.replace('p2stateno=231','p2stateno=231\np1stateno=230')
        src+='\n[Statedef 300]\n[State 300, send]\ntype=TargetState\ntrigger1=NumTarget\nid=-1\nvalue=231\n'
        _,_,r=graph(src)
        self.assertEqual([x['dispatch']['field'] for x in r['routes']],['p1stateno','p2stateno','value'])
        self.assertEqual(r['routes'][2]['dispatch']['controller'],'targetstate')
        self.assertEqual(r['routes'][2]['dispatch']['stateLibrary'],'issuer')

if __name__=='__main__':unittest.main()
