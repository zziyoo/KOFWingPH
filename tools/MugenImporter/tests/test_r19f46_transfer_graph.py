import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
from test_r19f46_target_state import owned
from mugen_importer.source_ir import build_ir


def fixture(extra=''):
    return '''
[Statedef 100]
[State 100, send]
type=TargetState
trigger1=NumTarget
value=410
[Statedef 410]
type=S
movetype=H
physics=N
[State 410, marker]
type=VarSet
trigger1=Time=0
var(0)=91
[State 410, next]
type=ChangeState
trigger1=Time=1
value=411
[Statedef 411]
type=S
movetype=H
physics=N
[State 411, exit]
type=SelfState
trigger1=Time=1
value=801
[Statedef 801]
[State 801, deliberately wrong if followed]
type=ChangeState
trigger1=1
value=99999
'''+extra


class TransferGraphTests(unittest.TestCase):
    def inspect(self,source=None):
        from mugen_importer.source_transfer_graph import inventory
        return inventory(build_ir({'issuer.cns': source or fixture()},''))[0]

    def test_change_follows_borrowed_owner_but_self_requires_receivers_own_definition(self):
        graph=self.inspect()
        self.assertEqual([410,411],[s['state'] for s in graph['issuerStates']])
        self.assertEqual([('changeState','issuer',411),('selfState','receiver',801)],
                         [(e['kind'],e['library'],e['state']) for e in graph['edges']])
        self.assertEqual([801],graph['receiverRequirements'])
        self.assertFalse(graph['pairLinked'])
        self.assertEqual([],graph['issues'])
        self.assertEqual('receiverBindingRequired',graph['status'])

    def test_collision_missing_dynamic_redirection_and_duplicate_definition_are_not_swallowed(self):
        for change,reason in [
              (fixture().replace('value=411','value=777'),'missingIssuerState'),
              (fixture().replace('value=411','value=var(1)'),'dynamicState'),
              (fixture().replace('value=801','value=801\nreadplayerid=7'),'unprovedParameter'),
              (fixture().replace('type=VarSet','type=TargetBind'),'unsupportedController'),
              (fixture('[Statedef 410]\n'),'ambiguousIssuerState')]:
            with self.subTest(reason=reason):
                graph=self.inspect(change)
                self.assertIn(reason,[x['kind'] for x in graph['issues']])
                self.assertEqual('unresolved',graph['status']);self.assertFalse(graph['pairLinked'])

    def test_unified_archive_reports_borrowed_graph_and_does_not_install_it_as_playable(self):
        orig=owned.sources
        def altered(**opts):
            s,a=orig(**opts)
            send=owned.controller(100,'send target','TargetState','time=3 && NumTarget(27)>1','id=27\nindex=1\nvalue=410')
            s=s.replace('[State 100, explicit release]',send+'[State 100, explicit release]')
            graph=fixture().split('[Statedef 410]',1)[1].split('[Statedef 801]',1)[0]
            return s+'[Statedef 410]'+graph,a
        with tempfile.TemporaryDirectory() as root,patch.object(owned,'sources',altered):
            out=Path(root)/'rejected'
            with self.assertRaises(ValueError): owned.generate(out)
            report=json.loads((out/'generated/import-report.json').read_text())
            graph=report['targetStateTransfers'][0]
            self.assertEqual([410,411],[s['state'] for s in graph['issuerStates']])
            self.assertEqual([801],graph['receiverRequirements']);self.assertFalse(graph['pairLinked'])
            self.assertEqual([],json.loads((out/'generated/fighter.json').read_text())['moves'])
