import unittest
from test_r19f7_global_source import compile_owned
from test_r19f8_bank import SOURCE

def prefix(body):
    return SOURCE.replace('[State 801, arm genuine edge]',body+'[State 801, arm genuine edge]')
def step(kind,slot,amount):
    return f'[State 801, transfer]\ntype={kind}\ntrigger1=1\nvar({slot})={amount}\n'
class ParentWrites(unittest.TestCase):
    def test_exact_declared_root_bank_and_paired_add(self):
        f,_,r=compile_owned(prefix(step('ParentVarSet',7,1)+step('ParentVarAdd',7,1)+step('VarSet',5,20)+step('VarSet',5,15)))
        self.assertFalse(r['gaps'])
        ops=next(d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==61)['program']
        self.assertEqual(['parentvarset','parentvaradd','varset','varset'],[c['kind'] for c in ops['controllers'][:4]])
        self.assertEqual(0,ops['initialVariables']['var(5)'])
        self.assertTrue(any(e['kind']=='writes-exact-root-parent' for e in r['objectGraph']['edges']))

    def test_unbounded_add_missing_root_or_out_of_interval_refuse_link(self):
        for steps in [[('ParentVarAdd',7,1)],[('ParentVarSet',15,1)],[('ParentVarSet',7,2),('ParentVarAdd',7,1)]]:
            _,_,r=compile_owned(prefix(''.join(step(*a) for a in steps)))
            self.assertNotIn('sourceObjectPlan',r)
            self.assertTrue(any(g.get('stage')=='parent-dependency' for g in r['gaps']),r['gaps'])

    def test_unlowered_nested_creator_and_presentation_dependencies_are_not_discarded(self):
        _,_,r=compile_owned(prefix('[State 801, conditional child]\ntype=Helper\ntrigger1=enemy,time=7\nid=912\nstateno=910\n'
                                  '[State 801, flash]\ntype=Explod\ntrigger1=1\nanim=1803\n'
                                  '[State 801, exit after effect]\ntype=DestroySelf\ntrigger1=numexplod(18)=0\n'))
        self.assertNotIn('sourceObjectPlan',r)
        self.assertNotIn(801,r['coverage']['objectGenerated'])
        inventory=r['objectProgramInventory']['801']
        self.assertIn(('explod','presentation'),[(x['kind'],x['role']) for x in inventory])
        self.assertIn(('destroyself','behavior-depends-on-presentation'),[(x['kind'],x['role']) for x in inventory])

    def test_parent_read_in_root_created_helper_uses_live_typed_slot_not_constant(self):
        _,_,r=compile_owned(prefix(step('VarSet',5,'parent,var(8)')))
        self.assertFalse(r['gaps'])
        d=next(d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==61)
        expr=next(c['values']['var(5)'] for c in d['program']['controllers'] if 'var(5)' in c['values'])
        self.assertEqual('parentvar',expr['kind'])
        self.assertEqual(['8','4','7'],[a['value'] for a in expr['args']])
        _,_,r=compile_owned(prefix(step('VarSet',5,'parent,var(33)')))
        self.assertNotIn('sourceObjectPlan',r)
