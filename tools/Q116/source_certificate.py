"""Source anchors for the bounded standing 230/235 two-hit paths, not a whole duel."""
import argparse,json,sys
from pathlib import Path
from hashlib import sha256
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'Q113'))
from reaction_geometry import RUGAL,PINS,require

def run(archives,engine,normal,global_):
    def pinned(path,hash_):
        b=path.read_bytes();require(sha256(b).hexdigest()==hash_,'exact source pin: '+path.name);return b
    bytecode=pinned(engine/'bytecode.go','919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8').decode()
    char=pinned(engine/'char.go',PINS['char.go']).decode()
    n=json.loads(pinned(normal,'6c4713409ba94e293a6bc39b2b87cf51d7d3c283d1b843f6a411a8529d71a37d'))
    g=json.loads(pinned(global_,'1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780'))
    p,=[x for x in archives.glob('*.zip') if sha256(x.read_bytes()).hexdigest()==RUGAL]
    s,a,missing,pr=archive_inputs(p);require(not missing,'original package scope');ir=build_ir(s,a)
    data,=[dict(x['entries']) for x in ir['otherSections'] if x['title']=='data' and x['file']==ir['sourceInfo']['characterCnsMember']]
    require(data['airjuggle']=='15' and data['attack']=='100' and data['power']=='5000','source juggle/attack constants')
    for state,first,second,base,first_ground in ((230,12,15,142,'High'),(235,6,24,98,'Low')):
        row,=[x for x in n['states'] if x['state']==state]
        require(row['header']['juggle']=='15' and row['header']['type']=='S','source attack header')
        sites=[(i,x) for i,x in enumerate(row['controllers']) if x['kind']=='hitdef']
        require([i for i,_ in sites]==[2,3],'two actual activations')
        for i,x in sites:
            h=x['params'];require(h['attr']=='S,NA' and h['hitflag']=='MAF' and 'hitonce' not in h and 'fall' not in h and 'p2stateno' not in h and h['ground.velocity']=='-9.5/0.85' and h['pausetime']=='11,12' and h['ground.hittime']=='17','ordinary grounded source fields')
            require(h['ground.slidetime']==('0' if i==2 else '17') and h['ground.type']==(first_ground if i==2 else 'High'),'independent source reaction')
            e=x['groups'][0][0];require(e['kind']=='legacy-animelem' and e['value']=='=','actual element trigger')
            element,offset=(int(v['value']) for v in e['args'])
            require(sum(row['durations'][:element-1])+offset==(first if i==2 else second),'exact body activation tick')
            require(h['damage']==f'Ceil({base}*var(50)/100*fvar(10)*fvar(20)*fvar(35)/100)','exact original damage')
    require('crun.hitdef.reset(crun, nil)' in bytecode and 'c.hitdefTargets = c.hitdefTargets[:0]' in char and 'c.hasTargetOfHitdef(getter.id)' in char,'fresh HitDef identity and consumed-target exclusion')
    require('getter.prevfallflag || getter.ghv.fallflag' in char and 'c.juggle <= getter.ghv.getJuggle(c.id, c.gi().data.airjuggle)' in char,'nonfall juggle identity and conditional cost')
    require('ghv.hitcount++' in char and 'getterInCombo := (getter.ss.moveType == MT_H || getter.csf(CSF_gethit)) && !getter.ghv.guarded' in char,'combo count source')
    require('ghd.hitflag&int32(HF_MNS) != 0 && c.hittmp > 0' in char and 'ghd.hitflag&int32(HF_PLS) != 0' in char,'native hitflag conditions')
    for i in range(34,39):require(g['rows'][i]['effect']['slot']==20 and g['rows'][i]['effect']['bank']=='fvar','source reduction bank')
    require(g['rows'][36]['effect']['value']['value']=='0.5' and g['rows'][38]['effect']['value']['value']=='1.0','source target reduction/reset')
    print('Q116: actual authored 230/235 sites 2/3, ground nonfall 15/15 juggle, native HitDef target reset/hitcount and shared source reduction anchors matched')
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for k in ('archives','engine','normal','global'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();run(a.archives,a.engine,a.normal,getattr(a,"global"))
