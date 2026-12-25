import unittest
from mugen_importer.source_ir import build_ir, summarize_gaps


class SourceIRTests(unittest.TestCase):
    def test_ir_sections_roundtrip_preserves_file_order_duplicates_and_state_selection(self):
        import json
        from mugen_importer import source_ir
        self.assertTrue(callable(getattr(source_ir,'source_sections',None)), 'IR must supply the shared lowering input')
        source_sections,selected_state=source_ir.source_sections,source_ir.selected_state
        ir=build_ir({'z.cmd':'[Command]\nname="x"\ncommand=x\n',
                     'a.cns':'[Statedef 73]\nanim=2\n[State 73, body]\ntype=Null\ntrigger1=1\ntrigger1=2\n'},'')
        ir=json.loads(json.dumps(ir,sort_keys=True))
        rows=list(source_sections(ir))
        self.assertEqual(['z.cmd','a.cns','a.cns'],[name for name,_ in rows])
        self.assertEqual([('type','Null'),('trigger1','1'),('trigger1','2')],rows[-1][1].entries)
        body=selected_state(ir,73)
        self.assertEqual(3,body['controllers'][0]['line'])
        with self.assertRaisesRegex(ValueError,'exactly one'):selected_state(ir,999)
        ir['states'].append(body)
        with self.assertRaisesRegex(ValueError,'exactly one'):selected_state(ir,73)

    def test_keeps_repeated_keys_globals_source_locations_and_dependencies(self):
        text='''[Statedef -2]
[State -2, global]
type=VarSet
trigger1=1
var(2)=3
[Statedef 713]
type=S
physics=N
anim=62
[State 713, next]
type=ChangeState
triggerall=ctrl
trigger1=time=2
trigger1=var(2)>0
trigger2=stateno=7
value=714
'''
        ir=build_ir({'owned.cns':text},'[Begin Action 62]\n0,0,0,0,3\nLoopStart\n0,1,0,0,-1')
        self.assertEqual([-2,713],[s['number'] for s in ir['states']])
        c=ir['states'][1]['controllers'][0]
        self.assertEqual(10,c['line'])
        self.assertEqual(2,sum(k=='trigger1' for k,v in c['entries']))
        self.assertEqual('&&',c['condition']['value'])
        self.assertEqual([714],c['stateDependencies'])
        self.assertEqual('source-parsed',ir['status'])
        self.assertFalse(ir['runtimeComplete'])
        self.assertEqual(1,ir['actions'][0]['loop_start'])
        self.assertEqual(-1,ir['actions'][0]['frames'][1]['time'])

    def test_unparsed_conditions_and_duplicate_commands_are_never_lost(self):
        text='''[Command]
name="x"
command=x
[Command]
name="x"
command=~x
[Statedef 7]
anim=7
[State 7, unparsed]
type=Null
trigger1=some???syntax
'''
        ir=build_ir({'a.cmd':text},'')
        self.assertEqual(2,len(ir['commands']))
        self.assertEqual('~x',ir['commands'][1]['entries'][1][1])
        c=ir['states'][0]['controllers'][0]
        self.assertIsNone(c['condition'])
        self.assertIn('some???syntax',str(c['entries']))
        self.assertTrue(ir['parseIssues'])

    def test_gap_summary_separates_repeats_and_upstream_failures(self):
        gaps=[{'file':'a','line':1,'field':'controller','reason':'unmapped controller: helper'},
              {'file':'b','line':2,'field':'controller','reason':'unmapped controller: helper'},
              {'file':'a','line':3,'field':'route','reason':'route target state not compiled'},
              {'file':'a','line':4,'field':'state','reason':'unmapped dynamic expression: var(2)'}]
        summary=summarize_gaps(gaps)
        self.assertEqual(4,summary['occurrences'])
        self.assertEqual(1,summary['upstreamConsequences'])
        self.assertEqual(1,summary['repeatedRootOccurrences'])
        self.assertEqual(2,summary['independentRootGroups'])


if __name__=='__main__':unittest.main()
