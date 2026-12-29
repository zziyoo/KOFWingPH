"""Native CNS controller labels are descriptive, including an empty label."""
import json,re,unittest
from mugen_importer.source_ir import build_ir,source_sections
from test_r19f23_component_closure import FIX,compile_owned

RAW=(FIX/'lantern.cns').read_text()

class NativeUnlabeledControllerTests(unittest.TestCase):
    def test_native_space_header_keeps_owner_line_and_order(self):
        code='''[Statedef -2]
[State ]
type=VarSet
trigger1=1
var(3)=2
[Statedef 31]
type=S
[StAtE  ] ; empty label
type=ChangeState
trigger1=time=0
value=32
[State 99, decorative mismatched label]
type=Null
trigger1=1
'''
        ir=build_ir({'original.cns':code},'')
        global_state,body=ir['states']
        self.assertEqual(['varset'],[c['type'] for c in global_state['controllers']])
        self.assertEqual(['changestate','null'],[c['type'] for c in body['controllers']])
        self.assertEqual([2,8,12],[global_state['controllers'][0]['line'],*[c['line'] for c in body['controllers']]])
        self.assertEqual([32],body['controllers'][0]['stateDependencies'])
        sections=[section for _,section in source_sections(json.loads(json.dumps(ir)))]
        self.assertEqual(3,len([s for s in sections if s.title.startswith('state ')]))

    def test_movement_object_and_cmd_entry_labels_do_not_change_program(self):
        f,b,r=compile_owned();self.assertEqual([],r['gaps'])
        labels=['[State -1, first authored action]','[State 410, move before the creation element]',
                '[State 701, source acceleration]']
        for label in labels:
            with self.subTest(label=label):
                code=RAW.replace(label,'[State ]')
                self.assertNotEqual(RAW,code)
                ff,bb,rr=compile_owned(code=code)
                self.assertEqual([],rr['gaps'])
                self.assertEqual(f,ff)
                self.assertEqual(b,bb)
                self.assertEqual(r['sourceObjectPlan'],rr['sourceObjectPlan'])

    def test_unlabeled_active_unsupported_palette_controller_cannot_be_dropped(self):
        insertion='[State ]\ntype=PalFX\ntrigger1=time=0\ntime=1\nadd=9,0,0\n'
        raw=RAW.replace('[State 410, source offset bank]',insertion+'[State 410, source offset bank]')
        f,_,r=compile_owned(code=raw)
        self.assertTrue(r['gaps'])
        self.assertIn('palfx',json.dumps(r['gaps']).lower())
        self.assertFalse(f['moves'])
        self.assertNotIn('sourceObjectPlan',r)

    def test_spaceless_or_wrong_prefix_is_not_native_empty_controller(self):
        for header in ('[State]','[State\t]','[ state ]'):
            with self.subTest(header=header):
                ir=build_ir({'original.cns':'[Statedef 33]\n'+header+'\ntype=PalFX\ntrigger1=1\ntime=1\n'},'')
                self.assertFalse(ir['states'][0]['controllers'])

if __name__=='__main__':unittest.main()
