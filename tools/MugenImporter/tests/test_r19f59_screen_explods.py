"""F59C3B2: real original ZIP / merged whole-source CLI, never an installed character."""
import json,sys,tempfile,unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/'R19F'))
from root_palette_bootstrap_acceptance import generate

class ScreenEffects(unittest.TestCase):
    def compile(self,case):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'package','input-preintro-config-global-bars-retained-count-screen-'+case)
            read=lambda key:json.loads((out/key).read_text())
            r=read('import-report.json')
            if not (out/'source-object-plan.json').is_file():return r,[]
            p=[read('source-object-plan.json'),read('fighter.json')]
            def walk(obj):
                if isinstance(obj,list):
                    for item in obj:yield from walk(item)
                if isinstance(obj,dict):
                    if obj.get('kind')=='explod':
                        yield {k:int(v['value']) for k,v in obj['values'].items()}
                    for item in obj.values():yield from walk(item)
            return r,list(walk(p))
    def test_projected_root_and_helper_scales_are_source_derived(self):
        for case,x,y,n in [('projected',7680,2048,2),('wide',512000,10240,2),('small',512,2560,2),('one',1024,1024,2),('finite',7680,2048,1),('root-and-helper',7680,2048,3)]:
            with self.subTest(case=case):
                report,rows=self.compile(case);self.assertEqual([],report['gaps'][:3])
                self.assertEqual([410,411],report['coverage']['linked'])
                screen=[r for r in rows if r['target']==3];self.assertEqual(n,len(screen))
                self.assertTrue(all((e['screenscalex'],e['screenscaley'],e['x'],e['y'],e['bindtime'])==(x,y,0,0,-1) for e in screen))
                self.assertTrue(all('screenscalex' not in e for e in rows if e['target']!=3))
    def test_unsupported_camera_layer_scale_flip_or_authored_air_not_projected(self):
        for case in ('no-top','actor-space','dynamic-scale','zero-scale','negative-scale','fraction-unproved','layer-aux','position-unproved','wrong-facing','nonstatic-bind','dynamic-render-order','air-extra','air-flip','air-interpolate','helper-pause'):
            with self.subTest(case=case):
                r,rows=self.compile(case);self.assertTrue(r['gaps']);self.assertEqual([],rows);self.assertEqual([],r['coverage']['linked'])

    def test_explicit_screen_loop_markers_reject_first_middle_and_trailing_in_actual_air(self):
        for clock in ('finite','held'):
            for position in ('first','second','end'):
                with self.subTest(clock=clock,position=position):
                    r,rows=self.compile(f'air-loop-{clock}-{position}')
                    self.assertTrue(r['gaps']);self.assertEqual([],rows);self.assertEqual([],r['coverage']['linked'])

    def test_shared_placement_wraps_row_then_page_without_moving_previous_pixels(self):
        from mugen_importer.atlas import Shelf,Atlas
        from mugen_importer.pcx import Image as Rgba
        from PIL import Image
        with tempfile.TemporaryDirectory() as d:
            path=Path(d);source=Shelf(32);writer=Atlas(path,32)
            cases=[(20,8,0,0,0),(12,8,0,20,0),(32,24,0,0,8),(8,10,1,0,0),(24,4,1,8,0)]
            for i,(w,h,page,x,y) in enumerate(cases):
                color=bytes([20+i,31,42,255]);logical=source.place(w,h)
                self.assertEqual(dict(page=page,x=x,y=y,w=w,h=h),logical)
                self.assertEqual(logical,writer.add(Rgba(w,h,color*w*h,b'')))
            writer.flush()
            for i,(w,h,page,x,y) in enumerate(cases):
                with Image.open(path/f'atlas-{page:03d}.png') as png:
                    self.assertEqual(bytes([20+i,31,42,255])*w*h,png.crop((x,y,x+w,y+h)).tobytes())
