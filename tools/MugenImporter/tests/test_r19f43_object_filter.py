"""All cases enter through the whole-character importer; reject without emitting a playable sidecar."""
import json, tempfile, unittest
from pathlib import Path
from unittest.mock import patch
from test_r19f38_full_combat import FullCombatImportTests as _Base

class ObjectFilterTests(unittest.TestCase):
    tool=_Base.tool
    def generate(self,out,text):
        tool=self.tool();old=tool.full_combat_sources
        def inject(*args):
            src,air=old(*args);site='[State 802, independent attack]'
            return src.replace(site,text+'\n'+site),air
        with patch.object(tool,'full_combat_sources',inject):
            return tool.generate(out,phase_exit=True,full_combat=True,object_hitdef=True)
    field='[State 802, guard window]\ntype=NotHitBy\ntrigger1=time=0\nvalue=C,NA\ntime=4'
    def test_generated_filter_and_qualified_root_payloads(self):
        with tempfile.TemporaryDirectory() as d:
            p=self.generate(Path(d)/'out',self.field)
            defs=json.loads((p/'source-object-plan.json').read_text())['definitions']
            phase=next(x['combat']['phases'][0] for x in defs if x['sourceId']==62)
            self.assertEqual(dict(start=0,duration=4,postures='C',classes=['NA']),phase['sourceNotHitBy'])
            graph=json.loads((p/'import-report.json').read_text())['objectGraph']
            edge=next(e for e in graph['edges'] if e['kind']=='qualifies-incoming-contact')
            node=next(n for n in graph['nodes'] if n['id']==edge['target'])
            self.assertEqual(802,node['ownerState']);self.assertEqual(phase['sourceNotHitBy'],node['window'])
            moves=json.loads((p/'fighter.json').read_text())['moves']
            self.assertEqual({'S,NA'},{a['sourceHitAttr'] for m in moves for a in m.get('attacks',[])})
    def test_does_not_ignore_ambiguous_or_dynamic_protection(self):
        for extra in ['\nslot=1','\nignorehitpause=1','\nredirectid=3','\nvalue2=S,NA','\n'+self.field]:
            with self.subTest(extra=extra),tempfile.TemporaryDirectory() as d:
                p=Path(d)/'out'
                with self.assertRaises(AssertionError):self.generate(p,self.field+extra)
                self.assertFalse((p/'generated/source-object-plan.json').exists())
del _Base
