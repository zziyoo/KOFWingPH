from pathlib import Path
from types import SimpleNamespace
import unittest
from mugen_importer.source_cmd_hold import resolve_live
from mugen_importer.source_objects import ObjectGap

class ScopedClocks(unittest.TestCase):
    def load(self,defaults=(),fields=(),info=None):
        def r(title,entries,member='own.cmd'):return dict(file=member,line=1,title=title,entries=list(entries))
        row=r('state -2, write',[])
        l=SimpleNamespace(original=dict(sourceInfo=dict(commandMember='own.cmd',mugenversion='1.0',sourceCommandHitPause='1',
              sourceCommandConstantMember='own.cns') if info is None else info,sourceFiles={'own.cmd':'h'},
            commands=[r('command',[('name','"focus"'),('command','a'),('time','1'),('buffer.time','3'),*fields])],
            otherSections=[r('defaults',defaults),r('defaults',[('command.buffer.hitpause','0')],'foreign.cmd')]),site=lambda d,k:dict(file=d['file'],field=k))
        return resolve_live(l,row,'focus',dict(buttons={'a':'LightKick'}))
    def test_scoped_defaults_and_overrides(self):
        for defaults,fields,flags in [([],[],3),([('command.buffer.hitpause','0')],[],2),([('command.buffer.pauseend','0')],[],1),
                ([('command.buffer.hitpause','0')],[('buffer.hitpause','1')],3)]:
            with self.subTest(defaults=defaults,fields=fields):
                k,b,w,_,_,policy=self.load(defaults,fields);self.assertEqual(('rootclockedge','B',3,(flags,1)),(k,b,w,policy))
    def test_missing_constant_and_old_dialect_refused(self):
        for ver,hp in [('1.0',None),('1.0','?'),('WinMugen','1')]:
            info=dict(commandMember='own.cmd',mugenversion=ver)
            if hp is not None:info['sourceCommandHitPause']=hp
            with self.subTest(info=info),self.assertRaises(ObjectGap):self.load(info=info)
    def test_duplicate_and_non_boolean_refused(self):
        for d,f in [([('command.buffer.hitpause','1')]*2,[]),([],[('buffer.pauseend','no')])]:
            with self.assertRaises(ObjectGap):self.load(d,f)

    def test_whole_import_cross_scope_and_unproven_common_block(self):
        import json,tempfile
        from unittest.mock import patch
        from test_r19f38_full_combat import FullCombatImportTests
        tool=FullCombatImportTests().tool()
        for mode in ('ok','constant-in-cmd-not-cns','unsafe-shared-default'):
            with self.subTest(mode=mode), tempfile.TemporaryDirectory() as td:
                original=tool.archive_write
                def write(z,name,text):
                    if name=='Owned/input.cns' and mode=='constant-in-cmd-not-cns':text='[Constants]\nother=1\n'
                    if name=='Owned/lantern.cns' and mode=='constant-in-cmd-not-cns':text='[Constants]\ninput.pauseonhitpause=1\n'+text
                    if name=='Owned/lantern.cns' and mode=='unsafe-shared-default':text=text.replace('command.buffer.hitpause=1','command.buffer.hitpause=0',1)
                    return original(z,name,text)
                dest=Path(td)/'case'
                with patch.object(tool,'archive_write',write):
                    if mode=='ok':
                        out=tool.generate(dest,phase_exit=True,full_combat=True,object_hitdef=True,root_clock=True)
                        report=json.loads((out/'import-report.json').read_text())
                        node,=[n for n in report['objectGraph']['nodes'] if n.get('clockFlags')]
                        self.assertEqual((3,1,'Owned/input.cns'),(node['clockFlags'],node['inputPauseOnHitPause'],node['constantMember']))
                    else:
                        with self.assertRaises(AssertionError):tool.generate(dest,phase_exit=True,full_combat=True,object_hitdef=True,root_clock=True)
                        self.assertFalse((dest/'generated/source-object-plan.json').exists())
