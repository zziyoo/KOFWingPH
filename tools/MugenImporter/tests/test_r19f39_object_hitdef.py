import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
from test_r19f38_full_combat import FullCombatImportTests as _Base

class ObjectHitDefTests(unittest.TestCase):
    tool=_Base.tool

    def test_object_instruction_keeps_own_slot_and_source_order(self):
        tool=self.tool();original=tool.full_combat_sources
        def change(*args):
            source,air=original(*args)
            before='[State 802, independent attack]'
            source=source.replace(before,'[State 802, before]\ntype=VarSet\ntrigger1=time=2\nv=0\nvalue=11\n'+before)
            source=source.replace('damage=18,2','damage=8+var(0),var(0)-0')
            return source,air
        with tempfile.TemporaryDirectory() as directory,patch.object(tool,'full_combat_sources',change):
            generated=tool.generate(Path(directory)/'gen',phase_exit=True,full_combat=True)
            plan=json.loads((generated/'source-object-plan.json').read_text())
            body=next(d for d in plan['definitions'] if d['sourceId']==62)
            controllers=body['program']['controllers']
            i=next(i for i,c in enumerate(controllers) if c['kind']=='hitdef')
            self.assertEqual('varset',controllers[i-1]['kind'])
            self.assertEqual('var(0)',controllers[i]['values']['damage']['args'][1]['args'][0]['value'])
            self.assertTrue(all(c['sourceHitDefController']==i for c in body['combat']['phases']))

    def test_unsupported_actor_data_vetoes_the_entire_link(self):
        tool=self.tool(); original=tool.full_combat_sources
        for name,replacement in [('unproved slot','damage=2+var(59),1'),
            ('object-relative selector','damage=(helper(61),var(2)),1'),
            ('unproved pause','damage=18,2\npausetime=1,2'),
            ('unbounded negative field','damage=var(0)-1,2')]:
            with self.subTest(name=name),tempfile.TemporaryDirectory() as directory:
                def change(*args):
                    source,air=original(*args)
                    return source.replace('damage=18,2',replacement),air
                out=Path(directory)/'bad'
                with patch.object(tool,'full_combat_sources',change),self.assertRaises(AssertionError):
                    tool.generate(out,phase_exit=True,full_combat=True)
                self.assertFalse((out/'generated/source-object-plan.json').exists())
                report=json.loads((out/'generated/import-report.json').read_text())
                self.assertTrue(any(g.get('objectState')==802 for g in report['gaps']))

del _Base
