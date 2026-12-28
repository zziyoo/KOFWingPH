"""Private one-source owner contact geometry and actual Krizalid public receiver."""
import argparse,sys,json
from hashlib import sha256
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q76'))
from normal import generate as normal_product,ARCHIVE,archive_inputs,build_ir,encode,require,collision_boxes,split_values,expr
from mugen_importer.common_states import compile_ground_hit
KRIZ='f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'
def generate(archives,engine):
    nb=normal_product(archives);normal=json.loads(nb)
    def archive(d):
        p=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==d)
        return archive_inputs(p,ikemen_root=engine) if d==KRIZ else archive_inputs(p)
    s,a,g,p=archive(KRIZ);require(not g,'receiver gap');ir=build_ir(s,a)
    data,=[dict(x['entries']) for x in ir['otherSections'] if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='data']
    movement,=[dict(x['entries']) for x in ir['otherSections'] if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='movement']
    size,=[dict(x['entries']) for x in ir['otherSections'] if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='size']
    neutral,=[x for x in ir['actions'] if x['action']==0]
    hurt=collision_boxes(neutral,2,normalize_edges=True)
    require(neutral['loop_start'] is None and all(f['time']>0 and f['x']==f['y']==0 and not f['flip'] for f in neutral['frames']) and all(h==hurt[0] for h in hurt),'quiet peer AIR')
    require(all(size[k]=='1' for k in ('xscale','yscale')) and data['defence']=='100' and data['life']=='1200','receiver base')
    ats,aa,_,ap=archive(ARCHIVE);actor=build_ir(ats,aa)
    own,=[dict(x['entries']) for x in actor['otherSections'] if x['file']==actor['sourceInfo']['characterCnsMember'] and x['title']=='data']
    require(own['attack']=='100' and own['life']=='1000','attacker base')
    h=normal['controllers'][2]['effect']
    require(h['attr']=='S,NA' and h['guardflag']=='M' and h['hitflag']=='MAF' and h['ground.type']=='Low' and h['animtype']=='Light' and h['ground.velocity']=='-5/0.85' and 'fall' not in h,'ground-only receipt')
    body=compile_ground_hit(s,a,engine)
    char=sha256((engine/'src/char.go').read_bytes()).hexdigest();system=sha256((engine/'src/system.go').read_bytes()).hexdigest()
    require(char=='57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed' and system=='cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1','native collision/clock provenance')
    return encode(dict(format=1,normalSha256=sha256(nb).hexdigest(),receiverArchive=KRIZ,receiverLife=int(data['life']),receiverDefence=int(data['defence']),attackerAttack=int(own['attack']),attackerPowerMax=int(own['power']),standingWidth=int(size['ground.front']),standFriction=movement['stand.friction'],crouchFriction=movement['crouch.friction'],hurt=hurt,durations=[f['time'] for f in neutral['frames']],groundHit=body,groundType=2,animType=0,velocity=expr(h['ground.velocity']),pause=[int(x) for x in split_values(h['pausetime'])],slide=int(h['ground.slidetime']),hitTime=int(h['ground.hittime'])+1,native=dict(char=char,system=system)))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args();b=generate(a.archives,a.engine);a.out.write_bytes(b);print(len(b),sha256(b).hexdigest())
