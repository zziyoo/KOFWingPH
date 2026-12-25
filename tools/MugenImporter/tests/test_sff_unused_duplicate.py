"""Unreferenced duplicate keys keep their physical records and native selection proof."""
import hashlib,json,struct,subprocess,sys,tempfile,unittest,zipfile
from pathlib import Path
from mugen_importer.__main__ import run as decode_assets
from mugen_importer.sff import Sprite,read_sff

ROOT=Path(__file__).resolve().parents[3]
FIX=ROOT/'tests/fixtures/r19-f23'
sys.path.insert(0,str(ROOT/'tools/R19F'))
from component_acceptance import sff


def sff_with_duplicate(*, referenced=False, invalid=False):
    # Preserve all original physical rows. Two extra independently decoded
    # PCX payloads have the same unreferenced key, but distinct actual pixels.
    rows=list(read_sff(sff()))
    key=(1800,0) if referenced else (4910,11)
    first=len(rows)
    rows += [Sprite(*key,2,3,None,False,rows[0].pcx),
             Sprite(*key,4,5,None,False,b'bad' if invalid else rows[2].pcx),
             Sprite(4911,11,6,7,first+1,True,None)]
    header=bytearray(512);header[:12]=b'ElecbyteSpr\0';header[15]=1
    struct.pack_into('<IIII',header,16,1,len(rows),512,32)
    for i,s in enumerate(rows):
        payload=s.pcx or b''
        following=len(header)+32+len(payload) if i+1<len(rows) else 0
        header.extend(struct.pack('<IIhhHHHB13x',following,len(payload),s.x,s.y,s.group,s.image,s.linked_to or 0,int(s.same_palette)))
        header.extend(payload)
    return bytes(header),first


class SffUnusedDuplicateTests(unittest.TestCase):
    def archive(self, root, label, payload, extra_air=''):
        path=root/(label+'.zip')
        with zipfile.ZipFile(path,'w') as z:
            z.writestr('owned/lantern.def',(FIX/'lantern.def').read_text())
            z.writestr('owned/lantern.cns',(FIX/'lantern.cns').read_text())
            z.writestr('owned/lantern.air',(FIX/'lantern.air').read_text()+extra_air)
            z.writestr('owned/lantern.sff',payload)
        return path

    def convert(self,root,label,payload,extra_air=''):
        archive=self.archive(root,label,payload,extra_air);out=root/label
        cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),
            '--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),
            '--fighter-id','LanternPilot','--visual-id','lantern-pilot-component','--load-resources',
            '--output',str(out)],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
        self.assertEqual(0,cp.returncode,cp.stderr+cp.stdout)
        return out,json.loads((out/'import-report.json').read_text())

    def test_unreferenced_duplicate_does_not_erase_physical_linked_sprite(self):
        payload,first=sff_with_duplicate()
        extra='\n[Begin Action 8910]\n4911,11,0,0,2\n'
        with tempfile.TemporaryDirectory() as t:
            root=Path(t);baseline,base_report=self.convert(root,'single',sff())
            out,report=self.convert(root,'duplicate',payload,extra)
            self.assertEqual([],report['gaps'])
            self.assertEqual([],base_report['gaps'])
            self.assertEqual((baseline/'fighter.json').read_bytes(),(out/'fighter.json').read_bytes())
            self.assertEqual((baseline/'binding.json').read_bytes(),(out/'binding.json').read_bytes())
            manifest=json.loads((out/'visual/manifest.json').read_text())
            self.assertFalse(manifest['diagnostics'])
            self.assertEqual(hashlib.sha256(payload).hexdigest(),manifest['sources']['sff_sha256'])
            records=manifest['sprites']
            self.assertEqual(first+3,len(records))
            self.assertEqual([first,first+1,first+2],[r['index'] for r in records[first:]])
            self.assertNotEqual(records[first]['region'],records[first+1]['region'])
            self.assertEqual(first+1,records[first+2]['link'])
            self.assertEqual(records[first+1]['region'],records[first+2]['region'])
            proof=manifest['sourceSffSelection']
            self.assertEqual(proof,report['resourceDelivery']['sourceSffSelection'])
            self.assertEqual('unreferenced-sff-first-key',proof['rule'])
            self.assertEqual([{'group':4910,'image':11,'firstIndex':first,'laterIndices':[first+1]}],proof['keys'])
            action=next(a for a in manifest['actions'] if a['action']==8910)
            self.assertEqual(first+2,action['frames'][0]['sprite_index'])

    def test_duplicate_referenced_in_any_air_stays_rejected(self):
        payload,first=sff_with_duplicate()
        with tempfile.TemporaryDirectory() as t:
            out,report=self.convert(Path(t),'referenced',payload,'\n[Begin Action 8910]\n4910,11,0,0,2\n')
            self.assertTrue(report['gaps'])
            self.assertIn('source resource diagnostics',json.dumps(report['gaps']))
            manifest=json.loads((out/'visual/manifest.json').read_text())
            self.assertNotIn('sourceSffSelection',manifest)
            self.assertTrue(any('duplicate sprite 4910,11' in d for d in manifest['diagnostics']))

    def test_receipt_is_recomputed_and_combines_with_equivalent_air_selection(self):
        import re
        payload,first=sff_with_duplicate()
        air=(FIX/'lantern.air').read_text()
        repeat=re.search(r'(?ms)^\[Begin Action 2201\]\n.*?(?=^\[Begin Action |\Z)',air).group(0)
        with tempfile.TemporaryDirectory() as t:
            root=Path(t)
            out,report=self.convert(root,'combined',payload,'\n'+repeat)
            self.assertEqual([],report['gaps'])
            manifest=json.loads((out/'visual/manifest.json').read_text())
            self.assertEqual(report['sourceAirSelection'],manifest['sourceAirSelection'])
            self.assertEqual(report['resourceDelivery']['sourceSffSelection'],manifest['sourceSffSelection'])
            archive=self.archive(root,'forged',payload)
            bad={'rule':'unreferenced-sff-first-key','keys':[]}
            with self.assertRaisesRegex(ValueError,'SFF selection receipt'):
                decode_assets(archive,root/'forged-out','lantern-pilot-component',act='',proved_sff_selection=bad)

    def test_no_proof_for_special_keys_empty_or_malformed_air(self):
        from mugen_importer.sff import prove_unreferenced_first_keys
        base=read_sff(sff())
        for key in ((0,0),(9000,3)):
            rows=base+[Sprite(*key,0,0,None,False,base[0].pcx)]*2
            self.assertIsNone(prove_unreferenced_first_keys(rows,(FIX/'lantern.air').read_text()))
        rows=read_sff(sff_with_duplicate()[0])
        for air in ('','[Begin Action 0]\ninvalid,0,0,0,2'):
            self.assertIsNone(prove_unreferenced_first_keys(rows,air))

    def test_corrupt_later_pcx_still_rejects_and_legacy_warning_remains(self):
        with tempfile.TemporaryDirectory() as t:
            root=Path(t)
            _,bad=self.convert(root,'corrupt',sff_with_duplicate(invalid=True)[0])
            self.assertTrue(bad['gaps']);self.assertFalse(bad.get('resourceDelivery'))
            payload,_=sff_with_duplicate()
            archive=self.archive(root,'legacy',payload)
            decode_assets(archive,root/'legacy-out','lantern-pilot-component',act='')
            manifest=json.loads((root/'legacy-out/manifest.json').read_text())
            self.assertNotIn('sourceSffSelection',manifest)
            self.assertTrue(any('duplicate sprite 4910,11' in d for d in manifest['diagnostics']))

if __name__=='__main__':unittest.main()
