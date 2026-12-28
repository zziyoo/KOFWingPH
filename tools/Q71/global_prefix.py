"""Exact contiguous authored -2 prefix through command-helper creator."""
import argparse,json,re,sys,zipfile
from pathlib import Path
from hashlib import sha256
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q68'))
from command_slice import generate_slice,encode,ARCHIVE,require
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.expressions import parse_expression
from mugen_importer.native_random import literal_var_random
from mugen_importer.combat_profile import split_values
from mugen_importer.state200 import read_sections
def expr(s):return parse_expression(s).document()
def generate(archives,engine,full=False,globals_=False):
    require(not globals_ or full,"full globals require full -2")
    sl=generate_slice(archives,engine);src=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE)
    s,a,g,prov=archive_inputs(src);ir=build_ir(s,a);r,=[x for x in ir['states'] if x['number']==-2]
    end=json.loads(sl)['creator']['ordinal']
    require(end==152 and len(r['controllers'])==249,'prefix scope')
    def compile_rows(controllers,state):
        rows=[]
        for j,c in enumerate(controllers):
            all_=[];groups={};p={}
            for k,v in c['entries']:
                if k=='triggerall':all_.append(expr(v))
                elif k.startswith('trigger'):
                    require(re.fullmatch(r'trigger[1-9][0-9]*',k) is not None,'trigger')
                    groups.setdefault(int(k[7:]),[]).append(expr(v))
                else:
                    require(k not in p or p[k]==v,'conflicting duplicate parameter');p[k]=v
            require(groups and sorted(groups)==list(range(1,len(groups)+1)),'ordered groups')
            kind=c['type'];effect=None;args={k:v for k,v in p.items() if k not in ('type','persistent','ignorehitpause')}
            if kind in ('varset','varadd') and len(args)==1:
                k,v=next(iter(args.items()));m=re.fullmatch(r'(f?var)\((\d+)\)',k)
                if m:effect=dict(bank=m[1],slot=int(m[2]),value=expr(v))
            elif kind=='varrandom':
                slot,_,ends=literal_var_random(p);effect=dict(slot=int(slot[4:-1]),range=ends)
            elif kind=='assertspecial' and set(args)=={'flag'}:effect=dict(flag=args['flag'].lower())
            elif kind=='stopsnd' and set(args)=={'channel'}:effect=dict(channel=expr(args['channel']))
            elif kind=='explod':
                # Only bind exact known persistent HUD request fields. Other
                # explod forms can still have their original guards evaluated.
                required={'id','anim','bindtime','removetime','pos','postype','facing','ownpal','pausemovetime','supermovetime'}
                if required<=set(args)<=required|{'ontop','sprpriority'} and args.get('postype') in ('left','right') and args['bindtime']==args['removetime']=='-1':
                    effect=dict(id=expr(args['id']),animation=expr(args['anim']),position=[expr(x) for x in split_values(args['pos'])],
                        anchor=args['postype'],facing=int(args['facing']),ownPal=int(args['ownpal']),priority=int(args.get('sprpriority','0')),onTop=int(args.get('ontop','0')),
                        pause=int(args['pausemovetime']),superPause=int(args['supermovetime']),removeTime=-1,bindTime=-1)
            elif kind=='modifyexplod' and set(args)=={'id','scale'}:
                effect=dict(id=expr(args['id']),scale=[expr(x) for x in split_values(args['scale'])])
            elif kind=='removeexplod' and set(args)=={'id'}:effect=dict(id=expr(args['id']))
            elif kind=='helper' and state==-2 and j==end:effect=dict(site=json.loads(sl)['creator']['site'],id=expr(args['id']),target=int(args['stateno']))
            elif full and kind=='displaytoclipboard' and set(args)=={'text','params'}:
                effect=dict(format=args['text'],params=[expr(x) for x in split_values(args['params'])])
            elif full and kind=='null':effect={}

            rows.append(dict(index=j,kind=kind,all=all_,groups=[groups[i] for i in sorted(groups)],ignoreHitPause=p.get('ignorehitpause','0')=='1',effect=effect))
        return rows
    rows=compile_rows(r['controllers'] if full else r['controllers'][:end+1],-2)
    data,=[x for x in ir['otherSections'] if x['title']=='data' and x['file']==ir['sourceInfo']['characterCnsMember']]
    life=int(dict(data['entries'])['life']);require(life>0,'owner source life')
    result=dict(format=1,ownerLife=life,ownerArchive=ARCHIVE,sliceSha256=sha256(sl).hexdigest(),rows=rows,fullGlobalCount=len(r['controllers']),wholeGlobalProven=False)
    if full:
        result['format']=2;peers=[]
        for archiveSha in (ARCHIVE,'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'):
            candidate=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==archiveSha]
            require(len(candidate)==1,'missing pinned peer facts')
            sources,air,missing,provenance=archive_inputs(candidate[0]);owner=build_ir(sources,air)
            sections={n:dict(x['entries']) for n in ('data','movement') for x in owner['otherSections'] if x['file']==owner['sourceInfo']['characterCnsMember'] and x['title']==n}
            with zipfile.ZipFile(candidate[0]) as z:
                info,=[x for x in read_sections(z.read(provenance['definition']).decode('cp932',errors='replace')) if x.title=='info']
            identity=dict(info.entries)
            peers.append(dict(archive=archiveSha,name=identity['name'].strip('"'),author=identity['author'].strip('"'),
                              yaccel=sections['movement']['yaccel'],life=int(sections['data']['life'])))
        result['peers']=peers
    if globals_:
        result['format']=3
        for state,n,count in [(-3,'minusThree',166),(-1,'minusOne',57)]:
            negative,=[x for x in ir['states'] if x['number']==state]
            require(len(negative['controllers'])==count,'negative source scope')
            result[n]=compile_rows(negative['controllers'],state)
    return encode(result)
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);p.add_argument('--full',action='store_true');p.add_argument('--globals',action='store_true');a=p.parse_args();b=generate(a.archives,a.engine,a.full or a.globals,a.globals);a.out.write_bytes(b);print('actual contiguous private prefix',len(b),sha256(b).hexdigest())
