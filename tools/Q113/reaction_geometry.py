"""Build a private geometry product from the authorized original AIR actions.
This certifies displayed action/element rectangles only, not hit eligibility,
reaction state progression, or the presence/absence of a hit in a duel.
"""
import argparse,json,re,zipfile
from pathlib import Path
from hashlib import sha256
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.state200 import collision_boxes
RUGAL='1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
KRIZ='f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'
PINS={'anim.go':'6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2','common.go':'1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b','system.go':'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1','char.go':'57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed'}
ATTACK=(200,205,210,215,220,225,230,235,400,410,420,430)
REACTION=(0,5000,5001,5002,5005,5006,5007,5010,5011,5012,5015,5016,5017,5020,5021,5022,5025,5026,5027,5030,5040,5050,5051,5052,5061,5062,5070,5080,5081,5082,5090,5100,5101,5102,5110,5111,5112,5120,5121,5122,5150,5160,5170,5171,5172,5200,5210)
def require(ok,msg):
    if not ok:raise ValueError(msg)
def digest(b):return sha256(b).hexdigest()
def encode(obj):return json.dumps(obj,sort_keys=True,separators=(',',':')).encode()
def boxes(a,n):
    # The standard importer deliberately fences zero-area boxes. For these two
    # actual actions only, retain the exact native point(s), no general relaxation.
    if (a['action'],n) not in ((215,1),(5040,2)):
        return collision_boxes(a,n,normalize_edges=True)
    copied={**a,'collisions':[dict(e) for e in a['collisions']]}
    points=[]
    for e in copied['collisions']:
        m=re.fullmatch(rf'Clsn{n}\[\s*(\d+)\s*\]\s*=\s*(.*)',e['source'],re.I)
        if not m:continue
        r=[int(x.strip()) for x in m[2].split(',')]
        if r[0]==r[2] or r[1]==r[3]:
            i=e['before_frame'];idx=int(m[1]);key=(i,idx,r)
            if n==1:require(6<=i<=10 and r==[159,-41,159,-41],'unexpected attack point')
            else:require(key==(0,4,[179,-110,179,-110]),'unexpected hurt point')
            points.append(key)
            # Use a temporary valid area for strict parser validation of block order.
            e['source']=f'Clsn{n}[{idx}] = {r[0]}, {r[1]}, {r[2]+1}, {r[3]+1}'
    result=collision_boxes(copied,n,normalize_edges=True)
    require(len(points)==(5 if n==1 else 1),'point count')
    for i,idx,r in points:require(result[i][idx]==[r[0],r[1],r[2]+1,r[3]+1],'point block order');result[i]=list(result[i]);result[i][idx]=r
    return result
def generate(archive_dir,engine):
    for file,expected in PINS.items():require(digest((engine/file).read_bytes())==expected,'native pin '+file)
    def read(expected,actions,n):
        paths=[p for p in archive_dir.glob('*.zip') if digest(p.read_bytes())==expected]
        require(len(paths)==1,'exact authorized original')
        s,a,g,pr=archive_inputs(paths[0]);ir=build_ir(s,a)
        size,=[dict(x['entries']) for x in ir['otherSections'] if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='size']
        require(size['xscale']==size['yscale']=='1','unit animation owner scale')
        with zipfile.ZipFile(paths[0]) as z:
            definition=z.read(pr['definition'])
            require(not re.search(rb'(?im)^\s*localcoord\s*=',definition),'default local coordinate scope')
        rows=[]
        for action in actions:
            row,=[x for x in ir['actions'] if x['action']==action]
            require(row['loop_start'] is None and all(f['x']==f['y']==0 and not f['flip'] for f in row['frames']),'zero sprite offsets/flip scope')
            times=[f['time'] for f in row['frames']];require(all(v>0 for v in times[:-1]) and (times[-1]>0 or times[-1]==-1),'display duration scope')
            rows.append(dict(action=action,boxes=boxes(row,n),durations=times))
        return rows
    return encode(dict(format=1,attackerArchive=RUGAL,receiverArchive=KRIZ,native=PINS,attack=read(RUGAL,ATTACK,1),reaction=read(KRIZ,REACTION,2)))
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for k in ('archives','engine','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();b=generate(a.archives,a.engine);a.out.write_bytes(b);print('private reaction geometry',len(b),digest(b))
