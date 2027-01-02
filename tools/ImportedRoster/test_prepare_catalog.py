import unittest, tempfile, json, struct
from pathlib import Path
from prepare_catalog import build,digest,PRODUCTS,supersede_catalog
class CatalogTests(unittest.TestCase):
 def setUp(self):
  self.tmp=tempfile.TemporaryDirectory();self.base=Path(self.tmp.name)
  self.b=self.base/'banks'/'a';self.a=self.base/'art'/'a';self.b.mkdir(parents=True);self.a.mkdir(parents=True)
  self.labels=[dict(id='a',displayName='A',displayNameZh='甲')]
  self.bank={'schema':'source-unified-root-v1','archive':'1'*64,'definitionSource':'2'*64,'products':{}}
  for n in PRODUCTS:
   (self.b/n).write_bytes(b'{}');self.bank['products'][n]=digest(b'{}')
  self.art={'sources':{'zip_sha256':'1'*64,'def_sha256':'2'*64},'sprites':[{'region':{'page':0,'x':0,'y':0,'w':4,'h':3}}]}
  (self.a/'atlas-000.png').write_bytes(b'\x89PNG\r\n\x1a\n'+struct.pack('>I',13)+b'IHDR'+struct.pack('>II',4,3))
  self.save()
 def tearDown(self):self.tmp.cleanup()
 def save(self):
  (self.b/'source-unified-root.json').write_text(json.dumps(self.bank));(self.a/'manifest.json').write_text(json.dumps(self.art))
 def test_good(self):
  self.assertEqual(1,len(build(self.base,self.labels)['characters']))
 def test_exact_prior_upgrade_and_custom_roster_rejected(self):
  old=build(self.base,self.labels)
  wire=json.dumps(old).encode()
  upgraded=build(self.base,self.labels)
  upgraded['characters'][0]['bankManifestSha256']='f'*64
  self.assertEqual([digest(wire)],supersede_catalog(upgraded,wire)['supersedesCatalogSha256'])
  upgraded['characters'][0]['displayName']='Different'
  with self.assertRaisesRegex(ValueError,'roster mismatch'):supersede_catalog(upgraded,wire)
 def test_wrong_product(self):
  (self.b/PRODUCTS[0]).write_bytes(b'changed')
  with self.assertRaisesRegex(ValueError,'product mismatch'):build(self.base,self.labels)
 def test_wrong_definition(self):
  self.art['sources']['def_sha256']='3'*64;self.save()
  with self.assertRaisesRegex(ValueError,'different source'):build(self.base,self.labels)
 def test_atlas_extent(self):
  self.art['sprites'][0]['region']['w']=5;self.save()
  with self.assertRaisesRegex(ValueError,'outside atlas'):build(self.base,self.labels)
 def test_path_and_duplicate(self):
  for labels in ([self.labels[0],self.labels[0]],[dict(self.labels[0],id='../a')]):
   with self.assertRaisesRegex(ValueError,'roster ID'):build(self.base,labels)
if __name__=='__main__':unittest.main()
