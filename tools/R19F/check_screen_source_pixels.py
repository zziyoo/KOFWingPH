"""Independent pixel oracle for the original screen fixtures, not a private character asset loader."""
import argparse,hashlib,io,json,zipfile
from pathlib import Path
from PIL import Image
from mugen_importer.sff import read_sff

def check(archive,generated):
    image_dir=generated/'visual'; manifest=json.loads((image_dir/'manifest.json').read_text())
    pal=manifest['paletteSelection']
    with zipfile.ZipFile(archive) as z:
        assert pal['slot']==1 and pal['actMember']=='Neutral/warm.act'
        act=z.read('Neutral/warm.act')[:768]
        entries=read_sff(z.read('Neutral/lantern.sff'))
    # Reconstruct the bank of every original PCX. PIL is independent of the importer's pixel decoder.
    prior=None; banks=[];images=[]
    for i,s in enumerate(entries):
        if s.linked_to is not None:banks.append(banks[s.linked_to]);images.append(images[s.linked_to]);continue
        prior=prior if s.same_palette else i;banks.append(prior)
        with Image.open(io.BytesIO(s.pcx)) as original:
            im=original.copy();images.append(im)
    for_bank={banks[i] for i,s in enumerate(entries) if i==0 or (s.group,s.image) in ((0,0),(9000,0))}
    expected={};palette_by_bank={}
    for i,s in enumerate(entries):
        if not s.same_palette and s.linked_to is None:palette_by_bank[banks[i]]=images[i].getpalette()
        palette=palette_by_bank[banks[i]]
        if banks[i] in for_bank:palette=b''.join(act[n:n+3] for n in range(765,-1,-3))
        indices=images[i].tobytes()
        expected[(s.group,s.image)]=b''.join(bytes(palette[v*3:v*3+3])+bytes([255 if v else 0]) for v in indices)
    pages={}
    for number in (0,1,2,3,4):
        k=(1800,number);rec,=[s for s in manifest['sprites'] if (s['group'],s['image'])==k]
        r=rec['region'];p=r['page']
        if p not in pages:
            with Image.open(image_dir/f'atlas-{p:03d}.png') as src:pages[p]=src.convert('RGBA')
        patch=pages[p].crop((r['x'],r['y'],r['x']+r['w'],r['y']+r['h'])).tobytes()
        if expected[k]!=patch:raise ValueError(f'source pixels disagree for {k}')
        print(k,'matches source RGBA',hashlib.sha256(patch).hexdigest())
    assert expected[(1800,2)]!=expected[(1800,3)] and len(expected[(1800,2)])==len(expected[(1800,3)])
    print('5/5 original SFF/PCX frame pixels match selected atlas rectangles; equal-size alternate artwork differs.')
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--archive',required=True,type=Path);p.add_argument('--generated',required=True,type=Path)
    a=p.parse_args();check(a.archive,a.generated)
