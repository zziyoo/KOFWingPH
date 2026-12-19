"""Source-owned tests: separately authored finite airborne attacks and a ground loop."""
from copy import deepcopy
import json
from pathlib import Path
import unittest

from mugen_importer.whole_registry import compile_registered_character

FIXTURES = Path(__file__).resolve().parents[3] / 'tests/fixtures'
ROOT = FIXTURES/'r19-e2'
POLICY = json.loads((FIXTURES/'generic-import/policy.json').read_text())
POLICY['sourceStandFriction']={'retention':'0.5','stopBelow':'1'}
DOMAIN = dict(schemaVersion=1,entryPostures=['S','A'],nativeTerminals={'57':'Landing','0':'Standing'},
              maximumLoopFrames=60)
SOURCE=(ROOT/'pilot.cns').read_text()
AIR=(ROOT/'pilot.air').read_text()


def lower(source=SOURCE, air=AIR):
    return compile_registered_character({'pilot.cns':source},air,deepcopy(POLICY),DOMAIN,
                                        'FlightPilot','flight-pilot')


class SourcePhysicsTests(unittest.TestCase):
    def test_registry_closes_two_air_attacks_and_ground_loop(self):
        fighter,_,report=lower()
        self.assertEqual([],report['gaps'],report['gaps'])
        moves={m['sourceProgram']['state']:m for m in fighter['moves']}
        self.assertEqual({73,813,827},set(moves))
        inherit,brake,ground=[moves[i]['sourceProgram'] for i in (813,827,73)]
        self.assertEqual('Airborne',moves[813]['allowedFrom'])
        self.assertEqual('A',inherit['initialPhysics'])
        self.assertEqual(57,inherit['landingState'])
        self.assertNotIn('initialVelocity',inherit)
        self.assertEqual({'x':0,'y':0},brake['initialVelocity'])
        self.assertEqual(['posset','posadd','hitdef'],[c['kind'] for c in brake['controllers']])
        self.assertEqual({'retention':32768,'stopBelow':65536},ground['standingFriction'])
        self.assertEqual('assertspecial',ground['controllers'][0]['kind'])

    def test_air_attack_preserves_last_real_air_tick_without_synthetic_recovery(self):
        last_band=AIR.replace('Clsn1:1','Clsn1Default:1')
        fighter,_,report=lower(air=last_band)
        self.assertEqual([],report['gaps'])
        air_moves=[m for m in fighter['moves'] if m['allowedFrom']=='Airborne']
        self.assertEqual([0,0],[m['recoveryFrames'] for m in air_moves])

    def test_checked_in_core_fixture_is_generated_by_the_shared_entry(self):
        self.assertEqual(json.loads((ROOT/'fighter.json').read_text()), lower()[0])

    def test_no_unknown_camera_or_flag_is_silently_mapped(self):
        for old,new,missing in [('y=-24','x=9','camera'),('NoAutoTurn','NoWalk','NoWalk'),
                                ('pos y>=0 && vel y>=0','pos y>=6','landing')]:
            with self.subTest(new=new):
                _,_,r=lower(SOURCE.replace(old,new))
                self.assertTrue(any(missing.lower() in g['reason'].lower() for g in r['gaps']),r['gaps'])
