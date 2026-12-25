"""A real CMD edge + source lifetime, not the level or a gameplay candidate."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
from test_r19f38_full_combat import FullCombatImportTests as _Base

class RootEdgeTests(unittest.TestCase):
    tool=_Base.tool

    def link(self,d,button='a',width='3',extra=''):
        tool=self.tool();orig=tool.full_combat_sources
        def fixture(*args):
            s,air=orig(*args)
            text=tool.root_cmd_source(tool.object_hitdef_source(s))
            text=text.replace('command=/$a\ntime=1\nbuffer.time=1',
                              f'command={button}\ntime=1\nbuffer.time={width}{extra}',1)
            return text,air
        with patch.object(tool,'full_combat_sources',fixture):
            return tool.generate(d,phase_exit=True,full_combat=True)

    def test_generated_named_edge_carries_actual_button_and_source_lifetime(self):
        with tempfile.TemporaryDirectory() as d:
            out=self.link(Path(d)/'edge')
            p=json.loads((out/'source-object-plan.json').read_text())
            expr=[w for w in p['globalControllers'] if w['slot']=='var(41)'][-1]['condition']['args'][-1]
            self.assertEqual({'kind':'rootedge','value':'B','args':[{'kind':'number','value':'3','args':[]}]},expr)
            graph=json.loads((out/'import-report.json').read_text())['objectGraph']
            node,=[n for n in graph['nodes'] if n.get('kind')=='root-buffered-edge-command']
            self.assertEqual(('B',3),(node['button'],node['bufferFrames']))

    def test_rejects_unproved_operators_and_unbounded_or_duplicate_window(self):
        for button,width,extra in [('~a','3',''),('a+b','3',''),('D, a','3',''),('a','8',''),('a','0',''),('a','3','\nbuffer.time=4')]:
            with self.subTest(button=button,width=width,extra=extra),tempfile.TemporaryDirectory() as d:
                folder=Path(d)/'bad'
                with self.assertRaises(AssertionError): self.link(folder,button,width,extra)
                self.assertFalse((folder/'generated/source-object-plan.json').exists())
del _Base
