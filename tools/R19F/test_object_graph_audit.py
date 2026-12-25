import sys
import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
sys.path.insert(0,str(ROOT/'tools/MugenImporter/tests'))
from test_r19f23_component_closure import FIX,compile_owned
from object_graph_audit import audit,public_markdown,redirect_scope

class GraphAuditTests(unittest.TestCase):
    def test_parameter_tuples_are_not_reported_as_source_redirections(self):
        node=lambda k,v:{'kind':'redirect','args':[{'kind':k,'value':v},{}]}
        for kind,value in [('number','0'),('symbol','S'),('symbol','s6002'),('unary','-')]:
            self.assertIsNone(redirect_scope(node(kind,value)))
        self.assertEqual('root',redirect_scope(node('symbol','root')))
        self.assertEqual('helper',redirect_scope(node('call','helper')))

    def test_all_component_dependencies_are_reported_without_source_text(self):
        source=(FIX/'lantern.cns').read_text().replace('; Original LanternPilot component.', '; PRIVATE-SOURCE-SENTINEL')
        _,_,report=compile_owned(source)
        result=audit({'lantern.cns':source},(FIX/'lantern.air').read_text(),report)
        self.assertEqual((1,1,1),(result['totalGraphs'],result['completeGraphs'],result['finalLinkedGraphs']))
        graph=result['graphs'][0]
        self.assertEqual([701,702,703],graph['states'])
        self.assertEqual(3,len(graph['creationEntries']))
        self.assertEqual([],graph['unsupportedControllerKinds'])
        text=public_markdown(result)
        self.assertNotIn('PRIVATE-SOURCE-SENTINEL',text)
        self.assertNotIn('trigger1=',text)

    def test_implemented_family_does_not_make_an_unclosed_source_graph_complete(self):
        source=(FIX/'lantern.cns').read_text().replace('[State 701, source acceleration]',
            '[State 701, unsupported animation write]\ntype=ChangeAnim\ntrigger1=time=0\nvalue=2202\n[State 701, source acceleration]')
        _,_,report=compile_owned(source)
        result=audit({'lantern.cns':source},(FIX/'lantern.air').read_text(),report)
        graph=result['graphs'][0]
        self.assertIn('changeanim',graph['unsupportedControllerKinds'])
        self.assertFalse(graph['dependencyClosed']);self.assertFalse(graph['finalLinked'])
        self.assertIn('veladd',graph['boundedImplementedControllerFamilies'])

if __name__=='__main__':unittest.main()
