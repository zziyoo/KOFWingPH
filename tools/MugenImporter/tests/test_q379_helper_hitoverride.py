import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir

def site(text):
    row, = build_ir({'actor':'[Statedef 9000]\n[State 9000]\n'+text},'')['states'][0]['controllers']
    return compile_site(row)

class HelperHitOverride(unittest.TestCase):
    def test_finite_projectile_override(self):
        row=site('type=HitOverride\ntrigger1=1\ntime=2\nattr=SCA,AP\nstateno=9001\nignorehitpause=1')
        self.assertIsNone(row['barrier'])
        self.assertEqual({'attr':'SCA,AP','slot':'0','stateno':'9001','time':'2'}, {k:v['value'] for k,v in row['values'].items()})
    def test_unsupported_variants(self):
        for extra in ['slot=1','forceair=1','keepstate=1','forceguard=1','time=-1','time=0','stateno=var(0)','attr=SCA,AA']:
            fields={'attr':'SCA,AP','stateno':'9001','time':'2'}
            k,v=extra.split('=',1); fields[k]=v
            self.assertIsNotNone(site('type=HitOverride\ntrigger1=1\n'+'\n'.join(k+'='+v for k,v in fields.items()))['barrier'],extra)
    def test_parent_element_gate(self):
        row=site('type=DestroySelf\ntrigger1=Parent,AnimElem = 19')
        self.assertIsNone(row['barrier'])
        self.assertEqual('parent-animelem',row['condition']['kind'])
    def test_single_literal_nochain_id_is_retained(self):
        row=site('type=HitDef\ntrigger1=1\nattr=S,SA\nid=1005\nnochainid=1005')
        self.assertIsNone(row['barrier'])
        self.assertEqual('1005',row['values']['nochainid']['value'])
        self.assertIsNotNone(site('type=HitDef\ntrigger1=1\nattr=S,SA\nnochainid=1,2')['barrier'])
