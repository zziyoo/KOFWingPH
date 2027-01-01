import unittest
from mugen_importer.action_bank import operands, _foreign_reaction_closure

def number(v):return {'kind':'number','value':str(v),'args':[]}
def string(v):return {'kind':'string','value':v,'args':[]}
def body(move,**extra):return {'header':{'movetype':string(move),'type':string('A'),'physics':string('N')},'controllers':list(extra.values())}
def site(kind,**values):return {'kind':kind,'barrier':None,'values':values}

class AddressedTargetState(unittest.TestCase):
    def test_literal_same_target_only(self):
        self.assertEqual(operands('targetstate',{'id':'1300','value':'1320'}),{'id':number(1300),'value':number(1320)})
        for values in ({'value':'1320'},{'id':'var(1)','value':'1320'},{'id':'1300','value':'1320','index':'0'}):
            with self.subTest(values=values), self.assertRaises(ValueError):
                operands('targetstate',dict(values))

    def test_only_same_body_hit_id_links_borrowed_receipt(self):
        target=body('H')
        action=body('A',hit=site('hitdef',attr=string('S,SA'),id=number(1300)),
                    transfer=site('targetstate',id=number(1300),value=number(1320)))
        self.assertIn(1320,_foreign_reaction_closure({1300:action,1320:target}))
        action['controllers'][1]['values']['id']=number(1301)
        self.assertNotIn(1320,_foreign_reaction_closure({1300:action,1320:target}))
