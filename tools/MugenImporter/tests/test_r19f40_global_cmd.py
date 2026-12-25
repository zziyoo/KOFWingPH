"""Only explicitly unbuffered, unambiguous physical holds can be read by -2."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
from test_r19f38_full_combat import FullCombatImportTests as _Base

class RootHoldTests(unittest.TestCase):
    tool=_Base.tool

    def test_link_source_to_seat_hold_before_cmd(self):
        tool=self.tool();original=tool.full_combat_sources
        def fixture(*args):
            s,air=original(*args);return tool.root_cmd_source(tool.object_hitdef_source(s)),air
        with tempfile.TemporaryDirectory() as d,patch.object(tool,'full_combat_sources',fixture):
            dest=tool.generate(Path(d)/'gen',phase_exit=True,full_combat=True)
            p=json.loads((dest/'source-object-plan.json').read_text())
            writes=[w for w in p['globalControllers'] if w['slot']=='var(41)']
            self.assertEqual([('5','number'),('6','binary')],[(w['value']['value'],w['condition']['kind']) for w in writes])
            self.assertEqual({'kind':'rootheld','value':'B','args':[]},writes[-1]['condition']['args'][-1])
            report=json.loads((dest/'import-report.json').read_text())
            graph=report['objectGraph']
            edge,=[e for e in graph['edges'] if e['kind']=='reads-live-root-CMD']
            node,=[n for n in graph['nodes'] if n['id']==edge['target']]
            self.assertEqual(('power focus','B','pre-CMD/same-seat-live-input'),(node['name'],node['button'],edge['phase']))
            self.assertGreater(node['site']['fieldLine'],node['site']['line'])

    def test_unproven_command_rejects_whole_link(self):
        for old,new in [('buffer.hitpause=0','buffer.hitpause=1'),('buffer.pauseend=0',''),('buffer.time=1\nbuffer.hitpause','buffer.time=2\nbuffer.hitpause'),('command=/$a','command=~y'),('trigger1=alive && command="power focus"','ignorehitpause=1\ntrigger1=alive && command="power focus"')]:
            tool=self.tool();original=tool.full_combat_sources
            def fixture(*args):
                s,air=original(*args);return tool.root_cmd_source(tool.object_hitdef_source(s)).replace(old,new,1),air
            with self.subTest(new=new),tempfile.TemporaryDirectory() as d,patch.object(tool,'full_combat_sources',fixture):
                out=Path(d)/'bad'
                with self.assertRaises(AssertionError):tool.generate(out,phase_exit=True,full_combat=True)
                self.assertFalse((out/'generated/source-object-plan.json').exists())
                self.assertTrue(json.loads((out/'generated/import-report.json').read_text())['gaps'])
del _Base
