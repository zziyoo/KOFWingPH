"""Opt-in external State 50 on a real NewKOF free-jump/landing chain."""
import os
from pathlib import Path
import tempfile
import unittest
from archive import CASES, domain, landing_inputs, package, policy
from mugen_importer.combat import archive_inputs, compile_character, apply_archive_gaps

HOST='controlled-standing-air-v1'
def air_domain():return {**domain(),'commonRootHost':HOST}

def air_inputs(label):
    files=landing_inputs(label)
    for aid in (41,42,43):
        old=f'[Begin Action {aid}]\n7,0,0,0,-1\n'
        new=f'[Begin Action {aid}]\nClsn2Default:1\nClsn2[0]=-12,-48,12,0\n7,0,0,0,2\n7,0,0,1,-1\n'
        assert old in files['art.air'];files['art.air']=files['art.air'].replace(old,new)
    return files

class CommonAirTests(unittest.TestCase):
    def compile(self,files,label='Amber',scope=None,rules=None):
        with tempfile.TemporaryDirectory() as d:
            path=Path(d)/'actor.zip';package(path,files)
            src,air,gaps,_=archive_inputs(path,ikemen_root=Path(os.environ['Q8_IKEMEN']))
            self.assertFalse(gaps)
            return compile_character(src,air,rules or policy(),label,label.lower(),source_domain=scope or air_domain())

    def test_explicit_common_flight_program_and_real_authored_landing(self):
        for label,(state, *_rest) in CASES.items():
            with self.subTest(label=label):
                f,b,r=self.compile(air_inputs(label),label)
                self.assertEqual([],r['gaps'])
                self.assertEqual([0,50,52,state],r['phaseCoverage']['finalLinked']['root'])
                self.assertEqual(50,f['sourceNeutral']['commonFlight']['state'])
                self.assertEqual(52,f['sourceNeutral']['commonLanding']['state'])
                self.assertEqual({41,42,43},{a['animation'] for a in f['sourceNeutral']['animations'] if a['held']})
                self.assertEqual([state],[m['sourceProgram']['state'] for m in f['moves']])
                self.assertFalse(r['nativeCommon']['dispatch']['wholeLibraryLinked'])
                edges={e['source']:e for e in r['nativeCommon']['dispatch']['edges']}
                self.assertEqual(50,edges['free-jump-takeoff']['target'])
                self.assertTrue(edges['free-jump-takeoff']['finalLinked'] and edges[50]['finalLinked'])

    def test_late_missing_archive_dependency_revokes_all_flight_credit(self):
        fighter,binding,report=self.compile(air_inputs('Amber'))
        apply_archive_gaps(fighter,binding,report,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertFalse(fighter.get('sourceNeutral'))
        self.assertFalse(report['nativeCommon']['dispatch']['finalLinked'])
        self.assertFalse(any(p['finalLinked'] or p['dependencyClosed'] for p in report['nativeCommon']['products']))
        self.assertEqual([],report['phaseCoverage']['finalLinked']['root'])

    def test_no_implicit_flight_or_missing_competing_airs(self):
        files=air_inputs('Amber')
        _,_,r=self.compile(files,scope=domain());self.assertNotIn(50,r['phaseCoverage']['finalLinked']['root'])
        for old,new in (('[Begin Action 42]','[Begin Action 99]'),('7,0,0,1,-1','7,0,0,1,3')):
            f=dict(files);f['art.air']=f['art.air'].replace(old,new)
            with self.assertRaisesRegex(ValueError,'AIR'):
                self.compile(f)
        f=dict(files);f['body.cns']=f['body.cns'].split('[Statedef 52]')[0]
        fighter,_,report=self.compile(f)
        self.assertTrue(report['gaps']);self.assertFalse(fighter.get('sourceNeutral'))

if __name__=='__main__':unittest.main()
