import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile
import json
from mugen_importer.source_text import source_lines
from mugen_importer.state200 import read_sections
from mugen_importer.source_ir import build_ir
from mugen_importer.object_evidence import locations

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from component_acceptance import generate,FIX


class SourceText(unittest.TestCase):
    def test_legacy_byte_and_unicode_separators_inside_names_do_not_split_source_lines(self):
        for name in ('legacy\x83\x85tail','unicode\u2028tail','unicode\u2029tail','legacy\x0btail','legacy\x0ctail'):
            src=f'[Command]\r\nname="{name}"\r\ncommand=x\r\n[Statedef 671]\r\n[State 0, literal]\r\ntype=Null\r\ntrigger1=command="{name}"\r\n'
            ir=build_ir({'owned.cns':src},'')
            self.assertEqual([],ir['parseIssues'])
            self.assertEqual(5,ir['states'][0]['controllers'][0]['line'])
            self.assertEqual(('name','"'+name+'"'),ir['commands'][0]['entries'][0])
            self.assertEqual(list(range(1,8)),list(locations(src)[0].values()))
            self.assertEqual(7,len(source_lines(src)))

    def test_nonphysical_separator_cannot_fabricate_a_state_or_controller(self):
        for separator in ('\x85','\x0b','\x0c','\x1c','\x1d','\x1e','\u2028','\u2029'):
            source='; original comment'+separator+'[Statedef 666]\n[Statedef 671]\n'
            self.assertEqual(['statedef 671'],[s.title for s in read_sections(source)])
        self.assertEqual(['a','b','c'],source_lines('a\rb\r\nc\n'))

    def test_actual_legacy_byte_zip_keeps_command_definition_and_route_connected(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d);generate(root/'base');archive=root/'legacy.zip'
            with zipfile.ZipFile(root/'base/lantern-pilot-owned.zip') as z,zipfile.ZipFile(archive,'w') as w:
                for name in z.namelist():
                    data=z.read(name)
                    if name.endswith('lantern.cns'):data=data.replace(b'release lantern',b'owned\x83\x85choice')
                    w.writestr(name,data)
            dest=root/'generated'
            cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
                '--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),'--fighter-id','LegacyBytes',
                '--visual-id','legacy-bytes','--load-resources','--output',str(dest)],cwd=ROOT,
                env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
            self.assertEqual(0,cp.returncode,cp.stdout+cp.stderr)
            report=json.loads((dest/'import-report.json').read_text(encoding='utf-8'))
            self.assertEqual([],report['gaps']);self.assertEqual([410,411],report['installedInFighter'])
