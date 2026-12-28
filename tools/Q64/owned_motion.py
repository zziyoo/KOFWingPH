"""Compile a bounded, owner-authored common standing/walking program.
This is source inventory, not a global-execution or playable-role certificate.
Private generated documents must not be committed.
"""
import argparse,json,re,sys
from pathlib import Path
from hashlib import sha256
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.expressions import parse_expression
from mugen_importer.common_states import PIN,require
from mugen_importer.source_float import bits
from mugen_importer.state200 import collision_boxes
PACKS={
 'Terry98':'299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698',
 'CloneZero2000':'1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4',
 'Rugal2002':'1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'}
PINS={**PIN,'src/bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8',
 'src/anim.go':'6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2',
 'src/input.go':'8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37',
 'src/common.go':'1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b'}
# Q65 v1 authenticates bytes, not merely JSON values. A new canonical
# digest needs explicit version review. Do not overwrite an old product.
Q65 = {
    'Terry98': '8163d9a00cff010c3a34383b9a7f575b9e61783b5022f15fd67d84fbe0510509',
    'CloneZero2000': '923b50bad8ee0109aa17b8f3c6d9e54019a94a8f96319bbedd9713a2fb426ca4',
    'Rugal2002': '931eb626e759487fea3afb00f3d747e090c682181af054dbf91627379aad3e34',
}


# Q69 reviewed the only difference in Terry v1: state 0 VelSet keys.
# Readers admit both. New generation must always emit the canonical XY order.
CANONICAL = {**Q65, 'Terry98': '0164eaf6b954228a020de766001514c5e0c3a2c1838079bd57325328bd814d83'}


def q65_bytes(name,product,*,legacy=False):
    raw=json.dumps(product,ensure_ascii=False,separators=(',',':')).encode('utf8')
    digest=sha256(raw).hexdigest()
    expected = Q65[name] if legacy else CANONICAL[name]
    require(digest==expected,f'{name} requires wire version review: {digest}, canonical {CANONICAL[name]}, Q65 {Q65[name]}')
    return raw

def compile_owned(s,air,prov,engine):
    root=Path(engine).resolve()
    for name,digest in PINS.items():
        p=root/name;require(p.resolve().is_relative_to(root) and p.is_file() and sha256(p.read_bytes()).hexdigest()==digest,'native owner proof '+name)
    ir=build_ir(s,air);info=ir['sourceInfo'];owner=prov['dependencies'].get('stcommon')
    require(owner in s and owner in info.get('stateCompilerMembers',[]) and not info.get('coordinateScopeError'),'explicit owned common source')
    require(info.get('localcoord','320').replace(' ','') in ('320','320,240') and not info.get('ikemenversion'),'owner coordinate domain')
    rows=[]
    for n in (0,20):
        found=[row for row in ir['states'] if row['number']==n]
        require(len(found)==1 and found[0]['file']==owner,'unique owned common body')
        r=found[0];header=dict(r['entries'])
        require(len(header)==len(r['entries']) and set(header)<={'type','physics','sprpriority','velset'} and header.get('type')=='S' and header.get('physics')=='S' and header.get('sprpriority')=='0','owned standing header')
        if 'velset' in header:require(n==0 and header['velset'].replace(' ','')=='0,0','owned entry velocity')
        controllers=[]
        for c in r['controllers']:
            all_=[];groups={};params={}
            for k,v in c['entries']:
                if k.startswith('trigger'):
                    e=parse_expression(v).document()
                    if k=='triggerall':all_.append(e)
                    else:
                        require(re.fullmatch(r'trigger[1-9][0-9]*',k) is not None,'owner trigger group')
                        groups.setdefault(int(k[7:]),[]).append(e)
                else:
                    require(k not in params,'owner duplicate parameter');params[k]=v
            kind=c['type'];keys=set(params)-{'type','persistent','ignorehitpause'}
            require(groups and sorted(groups)==list(range(1,len(groups)+1)) and params.get('persistent','1')=='1' and params.get('ignorehitpause','0') in ('0','1'),'owner controller order')
            required={'changeanim':{'value'},'velset':{'x','y'},'changestate':{'value','ctrl'},'destroyself':set(),'afterimage':{'time'},'turn':set(),'nothitby':{'value','time'}}
            require(kind in required and keys<=required[kind],'unproved owner effect fields')
            effect={}
            # Q65 authenticates the bytes. Never serialize set iteration order.
            for k in sorted(keys):
                if kind=='nothitby' and k=='value':require(params[k]=='SCA','unsupported owner immunity mask');effect[k]=params[k]
                else:effect[k]=parse_expression(params[k]).document()
            controllers.append(dict(line=c['line'],kind=kind,all=all_,groups=[groups[i] for i in sorted(groups)],effect=effect,ignoreHitPause=params.get('ignorehitpause','0')=='1'))
        rows.append(dict(state=n,line=r['line'],header=header,controllers=controllers))
    cns=info['characterCnsMember'];constants={}
    for title,key in (('velocity','walk.fwd'),('velocity','walk.back'),('movement','stand.friction')):
        found=[row for row in ir['otherSections'] if row['file']==cns and row['title']==title];require(len(found)==1,'owner constant table')
        row=found[0];vals=[v for k,v in row['entries'] if k==key];require(len(vals)==1,'owner motion constant')
        constants[key]=bits(vals[0],row,key)
    actions=[]
    for n in ((0,1,5,20,21) if prov['zipSha256']==PACKS['Terry98'] else (0,5,20,21)):
        found=[a for a in ir['actions'] if a['action']==n];require(len(found)==1,'owner animation')
        a=found[0];dur=[f['time'] for f in a['frames']]
        require(all(v>0 for v in dur) and not any(collision_boxes(a,1,normalize_edges=True)),'unproved nonattacking finite AIR')
        actions.append(dict(action=n,durations=dur,loopStart=a['loop_start']))
    return dict(format=1,archiveSha256=prov['zipSha256'],definitionSha256=prov['definitionSha256'],ownerFile=owner,ownerSha256=ir['sourceFiles'][owner],nativeSources=PINS,
                states=rows,animations=actions,constants=constants,dependencyClosed=False,finalLinked=False)

def main():
    a=argparse.ArgumentParser();a.add_argument('--archives',type=Path,required=True);a.add_argument('--engine',type=Path,required=True);a.add_argument('--out',type=Path,required=True);args=a.parse_args()
    args.out.mkdir(exist_ok=True,parents=True)
    for name,digest in PACKS.items():
        source=next(p for p in args.archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==digest)
        s,air,gaps,prov=archive_inputs(source);require(not gaps,'unresolved owned common dependency')
        result=compile_owned(s,air,prov,args.engine)
        f=args.out/(name+'.json');f.write_bytes(q65_bytes(name,result))
        print(name,len(result['states']),sum(len(r['controllers']) for r in result['states']),len(result['animations']),sha256(f.read_bytes()).hexdigest())

if __name__=='__main__':main()
