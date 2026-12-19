"""Generate real source-selected red/blue ACT variants and measure atlas colors."""
import argparse
import json
import os
from pathlib import Path
import struct
import subprocess
import sys
import zipfile
from PIL import Image
from component_acceptance import ROOT, FIX, sff
from mugen_importer.sff import read_sff

WIN=FIX.parent/'r19-f26'


def indexed_source():
    original=read_sff(sff())
    base=original[0].pcx
    common=base[-768:]
    # Insert two live character-reference sprites without renumbering authored AIR.
    rows=[(9000,0,base,False,None),(0,0,base[:-769],True,None)]
    for i,s in enumerate(original):
        if i==5: rows.append((s.group,s.image,s.pcx[:-768]+common,False,None))
        else: rows.append((s.group,s.image,s.pcx[:-769],True,None))
    rows.append((8000,0,None,True,2))
    out=bytearray(512);out[:12]=b'ElecbyteSpr\0';out[15]=1
    struct.pack_into('<IIII',out,16,3,len(rows),512,32)
    for i,(group,image,pixels,shared,link) in enumerate(rows):
        body=pixels or b''
        end=len(out)+32+len(body) if i+1<len(rows) else 0
        header=bytearray(32)
        struct.pack_into('<IIhhHHHB',header,0,end,len(body),0,0,group,image,link or 0,int(shared))
        out.extend(header+body)
    return bytes(out)


def build(dir, *, missing=False, mutate=False):
    p=dir/'original.zip'
    raw=(WIN/'winner.cns').read_text().replace('id=83','name="Original victory lantern"\nownpal=1\nid=83')
    if mutate: raw += '''
[Statedef -2]
[State -2, mutable palette]
type=PalFX
trigger1=1
time=4
add=4,0,0
'''
    base=(FIX/'lantern.def').read_text().replace('[Files]','pal.defaults=4,2\n[Files]')
    with zipfile.ZipFile(p,'x') as z:
        z.writestr('actor/main.def',base+'\nst=winner.cns\npal2=pal/red.act\npal4=pal/blue.act\n')
        z.write(FIX/'lantern.cns','actor/lantern.cns')
        z.writestr('actor/winner.cns',raw)
        z.writestr('actor/lantern.air',(FIX/'lantern.air').read_text()+'\n'+(WIN/'winner.air').read_text())
        z.writestr('actor/lantern.sff',indexed_source())
        z.writestr('actor/pal/red.act',bytes((231,15,23))*255+bytes((17,201,2)))
        if not missing:z.writestr('actor/pal/blue.act',bytes((13,71,203))*255+bytes((112,61,5)))
        # Not a DEF-relative member; suffix matching would be incorrect.
        z.writestr('decoy/actor/pal/blue.act',bytes((1,3,5))*256)
    return p


def command(p, target, *selector):
    env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter'),'PYTHONDONTWRITEBYTECODE':'1'}
    return subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(p),
        '--def-file','actor/main.def','--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),
        '--fighter-id','LanternPilot','--visual-id',target.name,'--output',str(target),'--load-resources',*selector],
        cwd=ROOT,env=env,capture_output=True,text=True)


def report(target):
    return json.loads((target/'import-report.json').read_text())


def sprite_pixels(out,key):
    visual=out/'visual'
    m=json.loads((visual/'manifest.json').read_text())
    s=next(s for s in m['sprites'] if (s['group'],s['image'])==key)
    r=s['region']
    with Image.open(visual/f"atlas-{r['page']:03}.png") as t:
        data=t.crop((r['x'],r['y'],r['x']+r['w'],r['y']+r['h'])).tobytes()
        return {tuple(data[i:i+4]) for i in range(0,len(data),4)}


def generate(out):
    out.mkdir(parents=True,exist_ok=False)
    source=build(out)
    p1,p2=out/'p1',out/'p2'
    for dest,args,slot,rgba in [(p1,('def-default',),4,(13,71,203,255)),
                               (p2,('def-default','--act-occupied','4'),2,(231,15,23,255))]:
        result=command(source,dest,'--act-selection',*args)
        result.check_returncode()
        r=report(dest)
        assert not r['gaps'] and r['resourceDelivery']['paletteSelection']['slot']==slot
        assert r['winnerOutroLifecycle']['finalLinked'] and all(
            rgba in sprite_pixels(dest,key) for key in ((9000,0),(0,0),(1800,2),(8000,0)))
    assert all(sprite_pixels(p1,key)==sprite_pixels(p2,key) for key in ((1800,5),(1800,6)))
    return p1,p2


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out',type=Path,required=True)
    print(*generate(parser.parse_args().out))
