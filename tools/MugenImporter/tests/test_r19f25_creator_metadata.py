"""Bounded literal Helper names and static independent palette from the unified entry."""
import json
from pathlib import Path
import tempfile
import unittest
import zipfile
from test_r19f23_component_closure import FIX, compile_owned, fixture
from mugen_importer.combat import archive_inputs, compile_character
from mugen_importer.component_assets import export


class CreatorMetadataTests(unittest.TestCase):
    def prepare_archive(self, directory, code, *, extras=''):
        archive=directory/'original.zip'
        with zipfile.ZipFile(archive,'x') as z:
            z.writestr('lantern.def',(FIX/'lantern.def').read_text()+extras)
            z.writestr('lantern.cns',code)
            z.write(FIX/'lantern.air','lantern.air')
            z.writestr('lantern.sff',fixture.sff())
            if extras:
                z.writestr('variant.act',bytes([0,0,0])*256)
        sources,air,missing,prov=archive_inputs(archive,'lantern.def')
        self.assertEqual([],missing)
        def read(name):
            return json.loads((FIX/name).read_text())
        fighter,binding,report=compile_character(sources,air,read('policy.json'),'LanternPilot','lantern-pilot-component',
                                               source_domain=read('domain.json'))
        return archive,sources,prov,fighter,binding,report

    def test_named_independent_palettes_keep_all_actual_creator_sites_and_decode(self):
        code=(FIX/'lantern.cns').read_text().replace('id=76','name="Wing Lantern"\nownpal=1\nid=76')
        with tempfile.TemporaryDirectory() as parent:
            directory=Path(parent)
            archive,sources,prov,f,b,r=self.prepare_archive(directory,code)
            self.assertFalse(r['gaps'],r['gaps'])
            graph,=r['objectComponents']['components']
            self.assertEqual(3,len(graph['creators']))
            self.assertTrue(graph['finalLinked'])
            metadata=[site['presentationMetadata'] for site in graph['creators']]
            self.assertTrue(all(m['sourceName']=='Wing Lantern' and m['paletteMode']=='independent' and
                                m['paletteProof']=='embedded-static-sff-v1' for m in metadata))
            receipt=export(archive,directory/'visual',sources,prov,f,b,r)
            self.assertEqual(1,receipt['decodedPages'])

    def test_bad_creator_cannot_piggyback_on_the_same_source_id(self):
        code=(FIX/'lantern.cns').read_text().replace('id=76','name=var(4)\nid=76',1)
        _,_,r=compile_owned(code=code)
        graph,=r['objectComponents']['components']
        self.assertEqual(1,len(graph['unloweredCreationSites']))
        self.assertTrue(any(g.get('field')=='name' for g in r['gaps']))
        self.assertNotIn('sourceObjectPlan',r)

    def test_external_palette_and_runtime_name_read_each_block(self):
        raw=(FIX/'lantern.cns').read_text()
        code=raw.replace('id=76','name="Wing Lantern"\nownpal=1\nid=76')
        with tempfile.TemporaryDirectory() as parent:
            _,_,_,_,_,r=self.prepare_archive(Path(parent),code,extras='pal1=variant.act\n')
            self.assertTrue(any(g.get('field')=='ownpal' and 'external' in g['reason'] for g in r['gaps']))
            self.assertNotIn('sourceObjectPlan',r)
        # This syntax is an observable Ikemen name read, not ordinary const(name).
        code=raw.replace('id=76','ownpal=1\nid=76').replace('trigger1=animelem=2',
                       'trigger1=animelem=2 && helpervar(ownpal)')
        with tempfile.TemporaryDirectory() as parent:
            _,_,_,_,_,r=self.prepare_archive(Path(parent),code)
            self.assertTrue(any(g.get('field')=='ownpal' and 'HelperVar(OwnPal)' in g['reason'] for g in r['gaps']))
            self.assertNotIn('sourceObjectPlan',r)
        code=raw.replace('id=76','name="Wing Lantern"\nid=76').replace('trigger1=animelem=2',
                       'trigger1=animelem=2 && helpername = "Wing Lantern"')
        _,_,r=compile_owned(code=code)
        self.assertTrue(any(g.get('field')=='name' and 'HelperName' in g['reason'] for g in r['gaps']))
        self.assertNotIn('sourceObjectPlan',r)

    def test_palette_writes_are_not_collapsed_into_an_embedded_static_atlas(self):
        raw=(FIX/'lantern.cns').read_text()
        code=raw.replace('id=76','ownpal=1\nid=76').replace('[State 410, move before', '''[State 410, mutable palette]
type=PalFX
trigger1=time=1
time=5
add=32,0,0
[State 410, move before''')
        with tempfile.TemporaryDirectory() as parent:
            _,_,_,_,_,r=self.prepare_archive(Path(parent),code)
            self.assertTrue(any(g.get('field')=='ownpal' and 'palfx' in g['reason'] for g in r['gaps']))
            self.assertNotIn('sourceObjectPlan',r)
