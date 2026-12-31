import json,hashlib,unittest
from mugen_importer import unified_root
from mugen_importer.command_bank import ENGINE

class UnifiedRootManifestTest(unittest.TestCase):
    def products(self):
        b=dict(schema='source-command-bank-v1',archive='a'*64,commandSource='b'*64,engine=ENGINE)
        def wire(x):return json.dumps(x,sort_keys=True).encode()
        cmd=wire(b);pin=hashlib.sha256(cmd).hexdigest()
        s=dict(schema='source-ordered-selection-v1',archive=b['archive'],source=b['commandSource'],commandBank=pin,engine=ENGINE)
        n=dict(schema='source-ordered-negative-v1',archive=b['archive'],commandSource=b['commandSource'],commandBank=pin,engine=ENGINE)
        a=dict(schema='source-action-bank-v1',archive=b['archive'],commandSource=b['commandSource'],definition='left/a.def',definitionSource='c'*64,engine=ENGINE)
        return (cmd,wire(s),wire(n),wire(a)),dict(zipSha256=b['archive'],definition=a['definition'],definitionSha256=a['definitionSource'])
    def test_binds_all_products_and_def_path(self):
        files,prov=self.products();m=unified_root.compile_manifest(*files,prov)
        self.assertEqual(prov['definition'],m['definition']);self.assertEqual(len(m['products']),4)
        self.assertEqual(set(m['products'].values()),{hashlib.sha256(b).hexdigest() for b in files});self.assertFalse(m['battleAdmitted'])
    def test_same_bytes_sibling_def_not_equivalent(self):
        files,prov=self.products();prov['definition']='right/a.def'
        with self.assertRaises(ValueError):unified_root.compile_manifest(*files,prov)
    def test_wrong_command_bank_even_same_archive_refused(self):
        files,prov=self.products();cmd=json.loads(files[0]);cmd['extra']=1
        with self.assertRaises(ValueError):unified_root.compile_manifest(json.dumps(cmd).encode(),*files[1:],prov)

    def test_bound_authored_identity_not_display_alias(self):
        files,prov=self.products();m=unified_root.compile_manifest(*files,prov,root_identity={'name':'Root','authorName':'Author'})
        self.assertEqual({'name':'Root','authorName':'Author'},m['rootIdentity'])
        with self.assertRaises(ValueError):unified_root.compile_manifest(*files,prov,root_identity={'name':'bad\\alias','authorName':'Author'})
