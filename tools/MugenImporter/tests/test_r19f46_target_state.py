import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
from mugen_importer.source_ir import build_ir

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
import target_acceptance as owned


class TargetStateOwnershipTests(unittest.TestCase):
    def inspect(self, number, fields):
        source=f'[Statedef {number}]\n[State {number}, send]\ntype=TargetState\ntrigger1=1\n{fields}\n'
        return build_ir({'test.cns':source},'')['states'][0]['controllers'][0]['receiverStateTransfer']

    def test_issuer_phase_selects_state_library_not_receiver(self):
        for n,owner in [(0,'executingStateOwner'),(-1,'executingStateOwner'),(-2,'issuer'),(-4,'issuer')]:
            with self.subTest(n=n):
                transfer=self.inspect(n,'value=214')
                self.assertEqual({'receiver':'retainedTargets','library':owner,'state':214,
                                  'id':-1,'index':-1,'status':'literal','entry':'deferBody'},transfer)

    def test_id_index_keep_negative_and_zero_and_nonliteral_cannot_silently_become_all(self):
        for value,index in [(-7,-1),(0,0),(110,1)]:
            with self.subTest(value=value,index=index):
                t=self.inspect(40,f'value=21\nid={value}\nindex={index}')
                self.assertEqual((value,index,'literal'),(t['id'],t['index'],t['status']))
        for fields in ('value=var(0)','value=4\nid=var(0)','value=4\nindex=time',
                       'value=4\nvalue=7','value=4\nredirectID=2','value=2147483648',
                       'id=34'):
            with self.subTest(fields=fields): self.assertEqual('unresolved',self.inspect(20,fields)['status'])

    def test_unified_entry_never_closes_through_an_unrelated_same_number_local_state(self):
        orig=owned.sources
        def changed(**kw):
            source,air=orig(**kw)
            source=source.replace('[State 100, explicit release]',
                owned.controller(100,'borrow through target','TargetState','time=3 && NumTarget>1','value=801\nid=27\nindex=1')
                +'[State 100, explicit release]')
            return source,air
        with tempfile.TemporaryDirectory() as t,patch.object(owned,'sources',changed):
            out=Path(t)/'entry'
            with self.assertRaises(ValueError): owned.generate(out)
            report=json.loads((out/'generated/import-report.json').read_text())
            self.assertTrue(any('executingStateOwner' in g['reason'] and '801' in g['reason'] for g in report['gaps']),report['gaps'])
            self.assertEqual('incomplete',report['status'])
            self.assertEqual([],json.loads((out/'generated/fighter.json').read_text())['moves'])
            self.assertFalse((out/'generated/source-object-plan.json').exists())
