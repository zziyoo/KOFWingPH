import unittest
from mugen_importer.action_bank import operands
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections

class CandidateEffectOperands(unittest.TestCase):
    def test_positive_right_screen_and_zero_scale(self):
        x=operands('explod',dict(anim='4000',id='7',postype='right',pos='-5,45',bindtime='-1',scale='0,1'))
        self.assertEqual('RIGHT',x['postype']['value'])
        self.assertEqual('0',x['scalex']['value'])
        self.assertEqual('1',x['ignorehitpause']['value'])
        self.assertEqual('45',x['y']['value'])
    def test_redirect_commas_in_scale_and_absent_ignore_flag(self):
        x=operands('modifyexplod',dict(id='4002',scale='Root,var(12)/1200.0,1'))
        self.assertEqual('binary',x['scalex']['kind'])
        self.assertEqual('subject',x['scalex']['args'][0]['kind'])
        self.assertEqual('root',x['scalex']['args'][0]['value'])
        self.assertNotIn('ignorehitpause',x)
        x=operands('modifyexplod',dict(scale='0,1',ignorehitpause='1'))
        self.assertEqual('1',x['ignorehitpause']['value'])
    def test_unsupported_redirect_motion_and_rng_shape(self):
        for fields in (dict(anim='0',id='1',pos='random,0'),
                       dict(anim='0',id='1',postype='p2'),
                       dict(anim='0',id='1',vel='1,0')):
            with self.assertRaises(ValueError):operands('explod',fields)
    def test_negative_right_projection(self):
        s=read_sections('[State -2,source]\ntype=Explod\ntrigger1=1\nanim=1\nid=12\npostype=right\npos=-5,45\nbindtime=-1')[0]
        x=controller(s)['effect']
        self.assertEqual(('explod-root','right'),(x['kind'],x['postype']))
    def test_remove_explods_destruction_operand(self):
        self.assertEqual({},operands('destroyself',{}))
        self.assertEqual('1',operands('destroyself',{'removeexplods':'1'})['removeexplods']['value'])
        with self.assertRaises(ValueError):operands('destroyself',{'recursive':'1'})
