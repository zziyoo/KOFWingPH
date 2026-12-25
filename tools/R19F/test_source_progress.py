import json
from pathlib import Path
import sys
import unittest
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'));sys.path.insert(0,str(ROOT/'tools/MugenImporter/tests'))
from test_r19f23_component_closure import FIX,compile_owned
from mugen_importer.source_ir import build_ir
from source_progress import collect,compare


class SourceProgress(unittest.TestCase):
    def test_source_heads_and_local_fragments_do_not_turn_into_closed_or_played_characters(self):
        source=(FIX/'lantern.cns').read_text(encoding='utf-8')
        _,_,report=compile_owned(source)
        ir=build_ir({'lantern.cns':source},(FIX/'lantern.air').read_text(encoding='utf-8'))
        before=collect(ir,report,{'archive':'a'})
        self.assertEqual(5,before['counts']['distinctSourceStates'])
        self.assertEqual(5,before['counts']['completeStatePrograms'])
        self.assertEqual(0,before['counts']['finalLinkedCharacters']) # no resource export performed
        self.assertFalse(before['runtimeAcceptancePerformed'])
        report['nativeWinnerFragments']={'counts':{'locallyGeneratedControllers':4}}
        after=collect(ir,report,{'archive':'a'})
        self.assertEqual(5,after['counts']['completeStatePrograms'])
        self.assertEqual(4,after['counts']['localNativeControllers'])
        ir['states'].append(ir['states'][1])
        duplicate=collect(ir,report,{'archive':'a'})
        self.assertEqual(6,duplicate['counts']['sourceStateHeads'])
        self.assertEqual(5,duplicate['counts']['distinctSourceStates'])
        self.assertEqual(4,duplicate['counts']['conditionParsedUniqueStates'])
        with self.assertRaises(ValueError):compare(before,collect(ir,report,{'archive':'changed'}))
