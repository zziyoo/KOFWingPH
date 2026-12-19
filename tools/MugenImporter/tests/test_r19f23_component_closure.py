import importlib.util,json,tempfile,unittest
from pathlib import Path
from test_r19f7_global_source import ROOT
from mugen_importer.combat import SourceInputs,compile_character,apply_archive_gaps
from mugen_importer.__main__ import run

spec=importlib.util.spec_from_file_location('component_acceptance',ROOT/'tools/R19F/component_acceptance.py')
fixture=importlib.util.module_from_spec(spec);spec.loader.exec_module(fixture)
FIX=ROOT/'tests/fixtures/r19-f23'


def compile_owned(code=None,sprites=None):
    return compile_character(SourceInputs({'lantern.cns':code or (FIX/'lantern.cns').read_text()},
        info={'mugenversion':'1.0','localcoord':'320,240'},sprite_source=('lantern.sff',sprites or fixture.sff())),
        (FIX/'lantern.air').read_text(),json.loads((FIX/'policy.json').read_text()),'LanternPilot','lantern-pilot-component',
        source_domain=json.loads((FIX/'domain.json').read_text()))


class ComponentClosureTests(unittest.TestCase):
    def test_multiple_entries_keep_all_predecessors_and_real_runtime_connections(self):
        f,b,r=compile_owned();self.assertFalse(r['gaps'],r['gaps'])
        component,=r['objectComponents']['components']
        self.assertEqual([701,702,703],component['states']);self.assertTrue(component['dependencyClosed'])
        self.assertEqual(3,len(component['creators']));self.assertEqual([],component['unloweredCreationSites'])
        self.assertEqual({701,702},{d['program']['state'] for d in r['sourceObjectPlan']['definitions']})
        self.assertTrue(all(d['presentation'] for d in r['sourceObjectPlan']['definitions']))
        self.assertEqual(3,sum(c['kind']=='helper' for m in f['moves'] for c in m['sourceProgram']['controllers']))
        self.assertEqual({2201,2202},{c['action'] for key,c in b['clips'].items() if key.startswith('sourceObject_')})

    def test_missing_predecessor_missing_sprite_and_missing_def_dependency_revoke_linkage(self):
        code=(FIX/'lantern.cns').read_text();broken=code[:code.index('[Statedef 701]')]+code[code.index('[Statedef 702]'):]
        f,_,r=compile_owned(broken);self.assertFalse(f['moves']);self.assertNotIn('sourceObjectPlan',r)
        raw=bytearray(fixture.sff())
        import struct
        # Replace the actual source sprite key of the first wing pose, keeping its source pixels.
        pos=512
        for _ in range(2):pos=struct.unpack_from('<I',raw,pos)[0]
        struct.pack_into('<H',raw,pos+14,99)
        _,_,r=compile_owned(sprites=bytes(raw));component,=r['objectComponents']['components']
        self.assertFalse(component['dependencyClosed']);self.assertFalse(component['finalLinked'])
        f,b,r=compile_owned();apply_archive_gaps(f,b,r,[{'field':'st','reason':'missing real source dependency'}])
        component,=r['objectComponents']['components'];self.assertFalse(component['finalLinked'])
        self.assertNotIn('sourceObjectPlan',r)
