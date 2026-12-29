"""Prove a bounded authored first-tick reset; do not fabricate inherited AIR."""
import json
import re
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

from mugen_importer.combat import compile_character

ROOT=Path(__file__).resolve().parents[3]
FIX=ROOT/'tests/fixtures/whole-import'


class EntryAnimationResetTests(unittest.TestCase):
    def setUp(self):
        self.source=(FIX/'owned.cns').read_text()
        self.air=(FIX/'owned.air').read_text()
        self.policy=json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())
        self.domain=json.loads((FIX/'domain.json').read_text())

    def authored_reset(self,source,state,*,sentinel='omitted',condition='trigger1=Time=0',
                      value=None,prefix='',extra=''):
        pattern=rf'(?ms)^\[Statedef {state}\]\n(.*?)(?=^\[State {state},)'
        match=re.search(pattern,source)
        self.assertIsNotNone(match)
        header=match.group(0)
        animation=re.search(r'(?m)^anim=(\d+)$',header).group(1)
        new_header=header.replace('anim='+animation+'\n',
                          '' if sentinel=='omitted' else 'anim='+sentinel+'\n')
        authored=f'[State {state}, actual first animation reset]\ntype=ChangeAnim\n{condition}\nvalue={value or animation}\n'+extra
        return source[:match.start()]+new_header+prefix+authored+source[match.end():]

    def cli(self,source,root,label):
        archive=root/(label+'.zip');out=root/label
        with zipfile.ZipFile(archive,'w') as z:
            z.writestr('owned/main.def','[Files]\ncmd=owned.cns\nanim=owned.air\n')
            z.writestr('owned/owned.cns',source)
            z.writestr('owned/owned.air',self.air)
        proc=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat',
            '--archive',str(archive),'--source-domain',str(FIX/'domain.json'),
            '--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),
            '--fighter-id','OwnReset','--visual-id','owned-reset','--emit-source-ir',
            '--output',str(out)],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
        self.assertEqual(0,proc.returncode,proc.stderr+proc.stdout)
        return tuple(json.loads((out/name).read_text()) for name in
                      ('fighter.json','binding.json','import-report.json','source-ir.json'))

    def compile(self,source,domain=None):
        return compile_character({'owned.cns':source},self.air,self.policy,
                   'OwnReset','owned-reset',source_domain=domain or self.domain)

    def test_proved_first_reset_reuses_three_existing_adapters_and_keeps_raw_ir(self):
        src=self.source
        values={73:901,88:903,77:904,164:925}
        for state in values:
            src=self.authored_reset(src,state,sentinel='-1' if state in (88,164) else 'omitted')
        with tempfile.TemporaryDirectory() as t:
            f0,b0,r0,_=self.cli(self.source,Path(t),'explicit')
            f,b,r,ir=self.cli(src,Path(t),'authored')
            self.assertEqual([],r0['gaps'])
            self.assertEqual([],r['gaps'])
            self.assertEqual([73,77,88,164],r['coverage']['dependencyClosed'])
            self.assertEqual(f0,f);self.assertEqual(b0,b)
            self.assertEqual([],r['coverage']['coreVerified'])
            self.assertFalse(r['releaseAccepted'])
            for row in r['states']:
                number=row['state'];proof=row['entryAnimation']
                self.assertEqual(values[number],proof['action'])
                self.assertEqual('first-local-time-zero-changeanim',proof['rule'])
                raw=next(s for s in ir['states'] if s['number']==number)
                self.assertEqual('-1' if number in (88,164) else None,dict(raw['entries']).get('anim'))
                self.assertEqual('changeanim',raw['controllers'][0]['type'])
                self.assertEqual(raw['controllers'][0]['line'],proof['line'])

    def test_unproved_reset_shapes_remain_unlinked(self):
        variants=(
            {'condition':'trigger1=Time=1'},
            {'condition':'triggerall=Anim=9000\ntrigger1=Time=0'},
            {'prefix':'[State 164, observes before reset]\ntype=Null\ntrigger1=Anim=925\n'},
            {'extra':'elem=1\n'},
            {'extra':'ignorehitpause=1\n'},
            {'value':'ifelse(var(1)=0,925,926)'},
            {'sentinel':'-2'},
        )
        for opts in variants:
            with self.subTest(opts=opts):
                src=self.authored_reset(self.source,164,**opts)
                _,_,report=self.compile(src)
                self.assertNotIn(164,report['coverage']['generated'])
                self.assertNotIn(164,report['coverage']['dependencyClosed'])
                row=next(s for s in report['states'] if s['state']==164)
                self.assertNotIn('entryAnimation',row)

    def test_source_owned_neutral_domain_does_not_reuse_unproved_action_entry(self):
        source=self.authored_reset(self.source,164)+'\n[Statedef 0]\ntype=S\nmovetype=I\nphysics=N\nanim=925\n'
        domain={**self.domain,'rootNeutralState':0}
        _,_,report=self.compile(source,domain)
        self.assertNotIn(164,report['coverage']['dependencyClosed'])
        row=next(s for s in report['states'] if s['state']==164)
        self.assertNotIn('entryAnimation',row)

    def test_negative_header_is_not_a_playable_air_even_if_defined(self):
        source=self.source.replace('anim=925','anim=-2')
        air=self.air+self.air[self.air.index('[Begin Action 925]'):].replace('[Begin Action 925]','\n[Begin Action -2]',1)
        _,_,report=compile_character({'owned.cns':source},air,self.policy,'OwnReset','owned-reset',source_domain=self.domain)
        self.assertNotIn(164,report['coverage']['generated'])
        self.assertTrue(any(n['state']==164 and n['reason']=='negative AIR header requires explicit native animation semantics'
                            for n in report['gaps'] if 'state' in n))

    def test_action_predecessor_or_frozen_entry_is_not_neutral_reset_proof(self):
        source=self.authored_reset(self.source,164)
        predecessor=source+'\n[Statedef 1738]\ntype=S\nmovetype=I\nphysics=N\nanim=925\n[State 1738, other entry]\ntype=ChangeState\ntrigger1=Time=0\nvalue=164\n'
        frozen=source.replace('value=164\n\n[Statedef 73]','value=164\nignorehitpause=1\n\n[Statedef 73]')
        self.assertNotEqual(source,frozen)
        for src in (predecessor,frozen):
            _,_,report=self.compile(src)
            self.assertNotIn(164,report['coverage']['generated'])
            row=next(s for s in report['states'] if s['state']==164)
            self.assertNotIn('entryAnimation',row)

if __name__=='__main__':unittest.main()
