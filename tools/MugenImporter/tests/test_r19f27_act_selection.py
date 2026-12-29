"""End-to-end ACT requests through real source and actual atlas pixels."""
import hashlib
from pathlib import Path
import sys
import tempfile
import unittest
from test_r19f23_component_closure import FIX

sys.path.insert(0,str(FIX.parents[2]/'tools/R19F'))
from act_selection_acceptance import build,command,report,sprite_pixels


class ActSelectionTests(unittest.TestCase):
    def test_actual_selected_palettes_differ_for_two_seats_and_keep_independent_banks(self):
        with tempfile.TemporaryDirectory() as d:
            folder=Path(d); source=build(folder)
            p1,p2=folder/'p1',folder/'p2'
            for dest,args,expected in [(p1,('def-default',),4),(p2,('def-default','--act-occupied','4'),2)]:
                result=command(source,dest,'--act-selection',*args)
                self.assertEqual(0,result.returncode,result.stderr)
                r=report(dest)
                self.assertEqual([],r['gaps'])
                self.assertEqual(expected,r['resourceDelivery']['paletteSelection']['slot'])
                self.assertTrue(r['winnerOutroLifecycle']['finalLinked'])
            for key in ((9000,0),(0,0),(1800,2),(8000,0)):
                a,b=sprite_pixels(p1,key),sprite_pixels(p2,key)
                self.assertIn((13,71,203,255),a)
                self.assertIn((231,15,23,255),b)
                self.assertTrue(any(p[3]==0 for p in a))
                self.assertTrue(any(p[3]==0 for p in b))
            for key in ((1800,5),(1800,6)):
                self.assertEqual(sprite_pixels(p1,key),sprite_pixels(p2,key))
            explicit=folder/'p3'
            run=command(source,explicit,'--act-selection','2')
            self.assertEqual(0,run.returncode,run.stderr)
            r=report(explicit)['resourceDelivery']['paletteSelection']
            self.assertEqual(('caller',2),(r['selection'],r['slot']))
            self.assertEqual(hashlib.sha256(bytes((231,15,23))*255+bytes((17,201,2))).hexdigest(),r['actSha256'])

    def test_unresolved_selection_and_palette_writes_do_not_allow_runtime_bundle(self):
        with tempfile.TemporaryDirectory() as d:
            folder=Path(d); source=build(folder,missing=True)
            run=command(source,folder/'missing','--act-selection','4')
            self.assertNotEqual(0,run.returncode)
            self.assertIn('DEF-relative',run.stderr)
            self.assertFalse((folder/'missing'/'source-object-plan.json').exists())
        with tempfile.TemporaryDirectory() as d:
            folder=Path(d); source=build(folder,mutate=True)
            run=command(source,folder/'dynamic','--act-selection','2')
            self.assertEqual(0,run.returncode,run.stderr)
            self.assertTrue(any(g.get('field')=='ownpal' and 'palfx' in g['reason'] for g in report(folder/'dynamic')['gaps']))
            self.assertFalse((folder/'dynamic'/'source-object-plan.json').exists())
