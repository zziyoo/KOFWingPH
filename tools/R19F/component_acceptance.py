"""Build the original LanternPilot source archive and use the unified whole-character CLI.
All authored behavior lives in the fixture CNS/AIR. No output plan is patched.
"""
import argparse,hashlib,json,re,struct,subprocess,sys,zipfile
from pathlib import Path
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]
FIX=ROOT/'tests/fixtures/r19-f23'


def sff():
    art=Image.open(ROOT/'tools/R19F/art/atlas-000.png').convert('RGBA')
    rectangles=[(0,88,20,83),(88,88,20,83),(176,54,15,38),(230,54,15,38),(284,88,20,83),(372,88,20,83),(460,88,20,83)]
    result=bytearray(512);result[:12]=b'ElecbyteSpr\0';result[15]=1
    struct.pack_into('<IIII',result,16,1,len(rectangles),512,32)
    for i,(left,width,ox,oy) in enumerate(rectangles):
        image=art.crop((left,0,left+width,88))
        palette=image.convert('RGB').quantize(colors=255,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE)
        colors=bytes([0,0,0]+palette.getpalette()[:765]).ljust(768,b'\0')
        pixels=bytes(0 if alpha<128 else p+1 for p,alpha in zip(palette.tobytes(),image.getchannel('A').tobytes()))
        pcx=bytearray(128);pcx[:4]=bytes([10,5,1,8]);pcx[65]=1
        struct.pack_into('<HHHH',pcx,4,0,0,width-1,87);struct.pack_into('<H',pcx,66,width)
        # A one-byte run is enough to escape high palette indices, with exact scanline bytes.
        for value in pixels:pcx.extend(bytes([193,value]) if value>=192 else bytes([value]))
        pcx.extend(bytes([12])+colors)
        record=bytearray(32);following=len(result)+32+len(pcx) if i+1<len(rectangles) else 0
        struct.pack_into('<IIhhHHHB',record,0,following,len(pcx),ox,oy,1800,i,0,0)
        result.extend(record+pcx)
    return bytes(result)


def generate(out,visual_id='lantern-pilot-component',*,static_creator_presentation=False,explods=False,held_explods=False):
    out.mkdir(parents=True,exist_ok=False)
    archive=out/'lantern-pilot-owned.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        for path in sorted(FIX.glob('*')):
            if held_explods and path.name=='lantern.cns':
                code=path.read_text()
                def effect(action):
                    return f'[State 0, original spark]\ntype=Explod\ntrigger1=time=0\nanim={action}\nid=46\npostype=p1\nownpal=1\n'
                def remove():
                    return '[State 0, original release]\ntype=RemoveExplod\ntrigger1=time=0\nid=46\n'
                for marker,ops in [('[State 410, source offset bank]',effect(3311)+effect(3312)),
                                   ('[State 411, move during action]',remove()),
                                   ('[State 701, source acceleration]',effect(3312)),
                                   ('[State 703, source floor placement]',remove())]:
                    code=code.replace(marker,ops+marker)
                z.writestr('LanternPilot/'+path.name,code)
            elif held_explods and path.name=='lantern.air':
                z.writestr('LanternPilot/'+path.name,path.read_text()+'\n[Begin Action 3311]\n1800,0,0,0,2\n1800,1,0,0,3\n'+
                    '[Begin Action 3312]\n1800,3,0,0,3\n1800,2,0,0,2\n1800,4,0,0,-1\n')
            elif explods and path.name=='lantern.cns':
                code=path.read_text()
                fx='[State {state}, original source effect]\ntype=Explod\ntrigger1=time=0\nanim=3300\nid=88\npos=4,-20\nbindtime=2\nremovetime=5\nownpal=1\n'
                for state,marker in [(410,'[State 410, source offset bank]'),(701,'[State 701, source acceleration]'),(702,'[State 702, different source acceleration]')]:
                    code=code.replace(marker,fx.format(state=state)+marker)
                code=code.replace('[State 410, actual root strike]','[State 410, count source effects]\ntype=Null\ntrigger1=NumExplod(88)=1\n[State 410, actual root strike]')
                code=code.replace('trigger1=time>=5 && animtime=0','trigger1=time>=5 && animtime=0 && NumExplod(88)=0')
                z.writestr('LanternPilot/'+path.name,code)
            elif explods and path.name=='lantern.air':
                z.writestr('LanternPilot/'+path.name,path.read_text()+'\n[Begin Action 3300]\n1800,2,0,0,2\nLoopStart\n1800,3,0,0,2\n')
            elif static_creator_presentation and path.name=='lantern.cns':
                code=path.read_text()
                labels=iter(('Launch lantern','Second lantern','Reverse lantern'))
                code,n=re.subn(r'^id=76$',lambda _: f'name="{next(labels)}"\nownpal=1\nid=76',code,flags=re.MULTILINE)
                assert n==3
                z.writestr('LanternPilot/'+path.name,code)
            elif path.suffix in ('.def','.cns','.air'):
                z.write(path,'LanternPilot/'+path.name)
        z.writestr('LanternPilot/lantern.sff',sff())
    generated=out/'generated'
    env=__import__('os').environ.copy();env['PYTHONPATH']=str(ROOT/'tools/MugenImporter')
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),
        '--fighter-id','LanternPilot','--visual-id',visual_id,'--load-resources','--output',str(generated)],cwd=ROOT,env=env,check=True)
    report=json.loads((generated/'import-report.json').read_text())
    assert not report['gaps'],report['gaps']
    component,=report['objectComponents']['components']
    assert component['states']==[701,702,703] and component['dependencyClosed'] and component['finalLinked'],component
    assert report['resourceDelivery']['decodedPages']>0
    (out/'input-sha256.json').write_text(json.dumps({p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in [archive,*FIX.glob('*'),ROOT/'tools/R19F/art/atlas-000.png'] if p.is_file()},indent=2))
    return generated

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--static-creator-presentation',action='store_true',help='author distinct Helper labels with independent embedded palettes before import')
    p.add_argument('--explods',action='store_true')
    p.add_argument('--held-explods',action='store_true')
    a=p.parse_args();print(generate(a.out,visual_id='visual' if a.held_explods else 'lantern-pilot-component',static_creator_presentation=a.static_creator_presentation,explods=a.explods,held_explods=a.held_explods))
