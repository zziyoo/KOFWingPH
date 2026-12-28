"""Generate private source-backed live Trip parameters (no trace or source assets)."""
import argparse,json,re,sys,zipfile
from pathlib import Path
from hashlib import sha256
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.common_states import compile_library,FILE
from mugen_importer.source_float import bits
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q113'))
from reaction_geometry import RUGAL,KRIZ,PINS,require,encode
COMMON='d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0'
def generate(archives,engine,normal):
    native=engine/'src/char.go';require(sha256(native.read_bytes()).hexdigest()==PINS['char.go'],'native char pin')
    common=engine/FILE;require(sha256(common.read_bytes()).hexdigest()==COMMON,'native common pin')
    raw=normal.read_bytes();require(sha256(raw).hexdigest()=='6c4713409ba94e293a6bc39b2b87cf51d7d3c283d1b843f6a411a8529d71a37d','original attack pin')
    source,=[r for r in json.loads(raw)['states'] if r['state']==430];sites=[(n,x) for n,x in enumerate(source['controllers']) if x['kind']=='hitdef'];(site,hit),=sites
    p=hit['params'];require(site==2 and source['header']['juggle']=='15' and p['ground.type']=='Trip' and p['attr']=='C,NA' and p['hitflag']=='M' and p['fall']=='1' and p['fall.recover']=='0' and p['ground.velocity']=='-1,-7' and p['yaccel']=='.55' and p['pausetime']=='11,12' and p['ground.hittime']=='20' and p['ground.slidetime']=='20','actual Trip parameters')
    require(not any(k in p for k in ('fall.damage','fall.yvelocity','fall.envshake.time','down.recovertime','p2stateno')),'unproved independent override')
    root_archive,=[v for v in archives.glob('*.zip') if sha256(v.read_bytes()).hexdigest()==RUGAL]
    with zipfile.ZipFile(root_archive) as z:
        name,=[n for n in z.namelist() if n.endswith('/Rugal_-2.cns')]
        neg=z.read(name).decode('latin1').splitlines()
        require([v.strip() for v in neg[129:134]]==['type = NotHitBy','trigger1 = P2StateNo = 5120','trigger1 = EnemyNear(var(2)),AnimTime = -1','value = SCA','time = 4'] and [v.strip() for v in neg[136:141]]==['type = NotHitBy','trigger1 = P2StateNo = 5120','trigger1 = EnemyNear(var(2)),AnimTime = -1','value = ,AT','time = 13'],'source wake immunity requests')
    archive,=[v for v in archives.glob('*.zip') if sha256(v.read_bytes()).hexdigest()==KRIZ]
    s,a,g,pr=archive_inputs(archive,ikemen_root=engine);require(not g,'exact native receiver source');ir=build_ir(s,a);lib=compile_library(s,a,ir,standing_only=True)
    cns=ir['sourceInfo']['characterCnsMember'];sect=lambda name:dict(next(r['entries'] for r in ir['otherSections'] if r['file']==cns and r['title']==name))
    data=sect('data');mov=sect('movement');size=sect('size');require(data['liedown.time']=='30' and data['fall.defence_up']=='60' and size['xscale']==size['yscale']=='1' and size['draw.offset'].replace(' ','')=='0,0' and not any(k.startswith(('air.gethit.trip','down.')) for k in mov),'actual recipient constants/defaults')
    require(ir['sourceInfo']['mugenversion']=='06,14,2003b','original Mugen scope')
    states=(5070,5071,5110,5120);require(all(n in lib['selected'] for n in states),'shadowed trip body')
    lines=common.read_text().splitlines();headers=[]
    for n in states:
        line=lib['declarations'][str(n)];require(lines[line-1].startswith(f'[StateDef {n};'),'native trip header');headers.append(dict(state=n,line=line))
    def exact(n,current):require(lines[n-1].strip()==current,'native source anchor '+str(n))
    exact(657,'changeAnim{value: 5070}');exact(659,'changeState{value: 5071}')
    exact(670,'hitVelSet{x: 1; y: 1}');exact(672,'velAdd{y: getHitVar(yAccel)}');exact(675,'changeState{value: 5110}')
    exact(826,'velMul{x: .85}');exact(845,'velSet{x: 0}');exact(852,'changeState{value: 0; ctrl: 1}')
    code=native.read_text();require('c.changeStateEx(5070, pn, -1, 0, "")' in code and 'c.ss.no == 5110 && c.ss.time >= 1 && c.ghv.down_recovertime <= 0' in code and 'c.ghv.down_recovertime--' in code and 'cm.air.gethit.trip.groundlevel = 15.0' in code and 'cm.down.friction_threshold = 0.05' in code and 'fall_yvelocity:      -4.5 / originLs' in code,'native trip host/defaults')
    tracks=[]
    for n,expected in ((0,None),(5070,[6,6,-1]),(5170,[3]),(5110,[1]),(5120,[5,6,6])):
        act,=[v for v in ir['actions'] if v['action']==n];dur=[f['time'] for f in act['frames']];require((expected is None or dur==expected) and act['loop_start'] is None and all(not f['x'] and not f['y'] and not f['flip'] for f in act['frames']),'original Trip AIR');tracks.append(dict(action=n,durations=dur))
    return encode(dict(format=1,attackerArchive=RUGAL,receiverArchive=KRIZ,common=COMMON,native=PINS['char.go'],state=430,site=site,headers=headers,animations=tracks,pause=11,shake=12,hit=21,down=30,velocityX=bits('-1',{},'trip'),velocityY=bits('-7',{},'trip'),accel=bits('.55',{},'trip'),ground=bits('15',{},'trip'),friction=bits('.85',{},'trip'),threshold=bits('.05',{},'trip'),fallDefence=bits('1.6',{},'trip')))
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for k in ('archives','engine','normal','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();b=generate(a.archives,a.engine,a.normal);a.out.write_bytes(b);print('Trip private source',len(b),sha256(b).hexdigest())
