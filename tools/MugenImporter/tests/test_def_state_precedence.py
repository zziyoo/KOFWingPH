"""DEF state precedence regressions, using repository-owned CNS and AIR."""
import json
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

from mugen_importer.combat import archive_inputs, compile_character
from mugen_importer.source_ir import build_ir, select_archive_positive_states

ROOT = Path(__file__).resolve().parents[3]
FIX = ROOT / 'tests/fixtures/whole-import'
MOD = ROOT / 'tools/MugenImporter'


class DefStatePrecedenceTests(unittest.TestCase):
    def setUp(self):
        self.source = (FIX/'owned.cns').read_text()
        self.air = (FIX/'owned.air').read_text()
        self.policy = json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())
        self.domain = json.loads((FIX/'domain.json').read_text())
        self.prefix, self.body = self.source.split('[Statedef 73]', 1)
        self.body = '[Statedef 73]' + self.body
        self.first = self.body.split('[Statedef ', 2)[1]
        self.loser = '[Statedef ' + self.first.replace('damage=20+9,3','damage=81,3')
        self.names = {'cmd':'commands.cmd','st':'z-first.cns','st2':'z-two.cns',
                      'st10':'a-ten.cns','st0':'zero.cns','stcommon':'common.cns'}

    def archive(self, directory, winner, loser, *, same_member=False, bad_trigger=False, bad_winner=False,
                missing_member=False, zss=False, alias=False, bad_kind=False):
        files = {'cmd': self.prefix}
        files[winner] = files.get(winner,'') + (self.body.replace('anim=901','anim=888888',1) if bad_winner else self.body)
        shadow = self.loser.replace('trigger1=time=0','trigger1=???',1) if bad_trigger else self.loser
        if bad_kind:shadow=shadow.replace('type=VarSet','type=NotANativeController',1)
        files[loser] = files.get(loser,'') + shadow
        if same_member:files[winner] += self.loser
        if alias:files['st0'] = '; equal native numeric sort key'
        # Deliberately reverse native order in the DEF and choose different lexical basenames.
        rows = sorted(files, key=lambda k: {'st':0,'st0':0,'st2':2,'st10':10,'cmd':100,'stcommon':101}[k],reverse=True)
        names = dict(self.names)
        if zss:names[loser] = 'shadow.zss'
        path = Path(directory)/'owned.zip'
        with zipfile.ZipFile(path,'w') as zipf:
            zipf.writestr('fighter/owned.def','[Info]\nmugenversion=1.0\n[Files]\nanim=owned.air\n'+
                ''.join(k+'='+names[k]+'\n' for k in rows) +
                ('st3=missing.cns\n' if missing_member else ''))
            zipf.writestr('fighter/owned.air', self.air)
            for role, text in files.items():zipf.writestr('fighter/'+names[role],text)
        return path, names

    def run_cli(self,path,directory):
        out=Path(directory)/'out'
        cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat',
            '--archive',str(path),'--source-domain',str(FIX/'domain.json'),
            '--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),
            '--fighter-id','OwnPrecedence','--visual-id','own-precedence',
            '--output',str(out),'--emit-source-ir'],cwd=MOD,capture_output=True,text=True)
        self.assertEqual(0,cp.returncode,cp.stderr+cp.stdout)
        return tuple(json.loads((out/name).read_text()) for name in
                     ('fighter.json','binding.json','import-report.json','source-ir.json'))

    def test_proved_file_order_selects_exact_winner_not_def_or_basename_order(self):
        expected_f, expected_b, _ = compile_character({'owned.cns':self.source}, self.air,
            self.policy,'OwnPrecedence','own-precedence',source_domain=self.domain)
        for winner,loser in [('st','st2'),('st2','st10'),('st10','cmd'),('cmd','stcommon')]:
            with self.subTest(winner=winner,loser=loser), tempfile.TemporaryDirectory() as t:
                path,names=self.archive(t,winner,loser)
                f,b,r,ir=self.run_cli(path,t)
                self.assertEqual([],r['gaps'])
                self.assertEqual([73,77,88,164],r['coverage']['dependencyClosed'])
                self.assertEqual(expected_f,f)
                self.assertEqual(expected_b,b)
                self.assertEqual([],r['coverage']['coreVerified'])
                self.assertFalse(r['releaseAccepted'])
                collision=[s for s in ir['states'] if s['number']==73]
                self.assertEqual(2,len(collision))       # Raw IR remains lossless.
                self.assertEqual({'fighter/'+names[winner],'fighter/'+names[loser]},{s['file'] for s in collision})
                selected,=r['sourceStateSelection']['suppressedDefinitions']
                chosen=next(s for s in collision if s['file']=='fighter/'+names[winner])
                shadowed=next(s for s in collision if s['file']=='fighter/'+names[loser])
                self.assertEqual({'state':73,'selected':{'file':chosen['file'],'line':chosen['line']},
                    'suppressed':[{'file':shadowed['file'],'line':shadowed['line']}]},selected)
                row=next(s for s in r['states'] if s['state']==73)
                self.assertEqual(chosen['file'],row['file'])

    def test_failed_first_definition_never_falls_back_to_supported_loser(self):
        with tempfile.TemporaryDirectory() as t:
            path,names=self.archive(t,'st2','st10',bad_winner=True)
            _,_,r,_=self.run_cli(path,t)
            self.assertNotIn(73,r['coverage']['generated'])
            self.assertTrue(any('888888' in g['reason'] and g['file']=='fighter/'+names['st2'] for g in r['gaps']),r['gaps'])
            selected,=r['sourceStateSelection']['suppressedDefinitions']
            self.assertEqual('fighter/'+names['st2'],selected['selected']['file'])

    def test_unproved_duplicate_groups_do_not_claim_a_winner(self):
        for options in ({'same_member':True},{'zss':True},{'missing_member':True},{'alias':True}):
            with self.subTest(options=options),tempfile.TemporaryDirectory() as t:
                path,_=self.archive(t,'st','st2',**options)
                _,_,r,_=self.run_cli(path,t)
                self.assertNotIn(73,r['coverage']['generated'])
                self.assertTrue(any('ambiguous duplicate source state 73' in g['reason'] for g in r['gaps']),r['gaps'])
                self.assertFalse(r.get('sourceStateSelection',{}).get('suppressedDefinitions'))

    def test_later_unknown_controller_does_not_hide_native_compilation_error(self):
        with tempfile.TemporaryDirectory() as t:
            path,_=self.archive(t,'st2','st10',bad_kind=True)
            _,_,r,_=self.run_cli(path,t)
            self.assertNotIn(73,r['coverage']['generated'])
            self.assertTrue(any('ambiguous duplicate source state 73' in g['reason'] for g in r['gaps']))
            self.assertFalse(r.get('sourceStateSelection',{}).get('suppressedDefinitions'))

    def test_bare_sources_do_not_claim_archive_precedence(self):
        _,_,r=compile_character({'one.cmd':self.prefix,'one.cns':self.body,'two.cns':self.loser},
                self.air,self.policy,'OwnPrecedence','own-precedence',source_domain=self.domain)
        self.assertNotIn(73,r['coverage']['generated'])
        self.assertTrue(any('ambiguous duplicate source state 73' in g['reason'] for g in r['gaps']))

    def test_loser_parse_issue_is_not_silently_approved(self):
        with tempfile.TemporaryDirectory() as t:
            path,names=self.archive(t,'st2','st10',bad_trigger=True)
            _,_,r,ir=self.run_cli(path,t)
            self.assertTrue(any(g['file']=='fighter/'+names['st10'] for g in ir['parseIssues']))
            self.assertTrue(any(g['file']=='fighter/'+names['st10'] and g['field']=='condition' for g in r['gaps']))
            self.assertNotIn(73,r['coverage']['generated'])
            self.assertEqual('incomplete',r['status'])

    def test_negative_states_and_raw_dependencies_are_not_collapsed(self):
        with tempfile.TemporaryDirectory() as t:
            arc=Path(t)/'mixed.zip'
            with zipfile.ZipFile(arc,'w') as z:
                z.writestr('own.def','[Files]\ncmd=command.cns\nst=first.cns\nanim=own.air\n')
                z.writestr('own.air',self.air)
                z.writestr('first.cns','[Statedef -2]\n[State -2, first]\ntype=Null\ntrigger1=1\n'
                    '[Statedef 418]\nanim=901\n[State 418, first return]\ntype=ChangeState\ntrigger1=1\nvalue=17\n')
                z.writestr('command.cns','[Statedef -2]\n[State -2, later]\ntype=Null\ntrigger1=1\n'
                    '[Statedef 418]\nanim=901\n[State 418, later return]\ntype=ChangeState\ntrigger1=1\nvalue=18\n')
            sources,air,gaps,_=archive_inputs(arc)
            self.assertEqual([],gaps)
            raw=build_ir(sources,air)
            original=json.dumps(raw,sort_keys=True)
            effective,_=select_archive_positive_states(raw)
            self.assertEqual(original,json.dumps(raw,sort_keys=True))
            self.assertEqual([row for row in raw['states'] if row['number']<0],
                             [row for row in effective['states'] if row['number']<0])
            self.assertEqual([17],effective['stateDependencies']['418'])

    def test_object_body_selection_is_used_before_graph_analysis(self):
        # The same selection must feed Helper creation, all its state transitions,
        # and resource closure, not just the root move adapter.
        fixtures=ROOT/'tests/fixtures/r19-f23'
        sys.path.insert(0,str(ROOT/'tools/R19F'))
        try:
            from component_acceptance import sff
        finally:
            sys.path.pop(0)
        with tempfile.TemporaryDirectory() as t:
            source=(fixtures/'lantern.cns').read_text()
            air=(fixtures/'lantern.air').read_text()
            arc=Path(t)/'object.zip'
            with zipfile.ZipFile(arc,'w') as z:
                z.writestr('pilot/lantern.def',(fixtures/'lantern.def').read_text().replace(
                    'cmd=lantern.cns','stcommon=shadow.cns\ncmd=lantern.cns'))
                z.writestr('pilot/lantern.cns',source)
                z.writestr('pilot/lantern.air',air)
                z.writestr('pilot/lantern.sff',sff())
                # Authored alternate file is a valid state but not the selected program.
                # It points to an unavailable action and must not pollute the component.
                z.writestr('pilot/shadow.cns','[Statedef 701]\ntype=A\nmovetype=I\nphysics=N\nanim=876543\n')
            out=Path(t)/'out'
            cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat',
                '--archive',str(arc),'--source-domain',str(fixtures/'domain.json'),
                '--policy',str(fixtures/'policy.json'),'--fighter-id','LanternPilot',
                '--visual-id','lantern-pilot-component','--load-resources',
                '--output',str(out),'--emit-source-ir'],cwd=MOD,capture_output=True,text=True)
            self.assertEqual(0,cp.returncode,cp.stderr+cp.stdout)
            report=json.loads((out/'import-report.json').read_text())
            self.assertEqual([],report['gaps'])
            component,=report['objectComponents']['components']
            self.assertEqual([701,702,703],component['states'])
            self.assertTrue(component['dependencyClosed'] and component['finalLinked'])
            self.assertTrue((out/'source-object-plan.json').is_file())
            selected,=report['sourceStateSelection']['suppressedDefinitions']
            self.assertEqual('pilot/lantern.cns',selected['selected']['file'])
            self.assertEqual(701,selected['state'])


if __name__=='__main__':unittest.main()

