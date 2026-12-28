"""Compile actual four bank writers, one dynamic creator and full 12000 body.
This is a selected source slice, not the full negative-state/root scheduler.
"""
import argparse,json,re,sys,zipfile
from hashlib import sha256
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q67'))
from dynamic_helper_ids import generate,encode,ARCHIVE,require,PINS
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.expressions import parse_expression
from mugen_importer.state200 import read_sections
COMPILER='34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb'
def compiled(c,ordinal):
    all_=[];groups={};params={}
    for k,v in c['entries']:
        if k=='triggerall':all_.append(parse_expression(v).document())
        elif k.startswith('trigger'):
            require(re.fullmatch(r'trigger[1-9][0-9]*',k) is not None,'bad trigger')
            groups.setdefault(int(k[7:]),[]).append(parse_expression(v).document())
        else:
            require(k not in params,'duplicate parameter');params[k]=v
    require(groups and sorted(groups)==list(range(1,len(groups)+1)),'trigger order')
    effect={}
    if c['type'] in ('varset','varadd','parentvarset'):
        keys=[k for k in params if re.fullmatch(r'var\(\d+\)',k)]
        require(len(keys)==1,'unknown write destination')
        key=keys[0];effect={'slot':int(key[4:-1]),'value':parse_expression(params[key]).document()}
        require(set(params)<=set(('type','persistent','ignorehitpause',key)),'unknown variable fields')
    return dict(ordinal=ordinal,kind=c['type'],all=all_,groups=[groups[i] for i in sorted(groups)],effect=effect,
        ignoreHitPause=params.get('ignorehitpause','0')=='1')
def generate_slice(archives,engine):
    identity=generate(archives,engine)
    require(sha256((engine/'src/compiler.go').read_bytes()).hexdigest()==COMPILER,'negative-state persistence pin')
    source=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE)
    s,a,g,prov=archive_inputs(source);ir=build_ir(s,a)
    roots=[n for n in ir['states'] if n['number']==-2];children=[n for n in ir['states'] if n['number']==12000]
    require(len(roots)==len(children)==1 and not g,'unique selected bodies')
    root,=roots;child,=children
    init=[];creator=None
    for i,c in enumerate(root['controllers']):
        fields=dict(c['entries'])
        if c['type']=='varset' and 'var(27)' in fields:init.append(compiled(c,i))
        if c['type']=='helper' and fields.get('stateno')=='12000':
            require(creator is None and fields.get('persistent')=='0' and fields.get('ignorehitpause')=='1' and fields.get('keyctrl')=='1','actual creator cadence')
            creator=compiled(c,i)
            id_sites=[x for x in json.loads(identity)['sites'] if x['creatorState']==-2 and x['targetState']==12000]
            require(len(id_sites)==1,'identity owner site')
            creator.update(site=id_sites[0]['index'],siteHash=id_sites[0]['siteHash'])
    require(len(init)==4 and creator and all(x['ordinal']<creator['ordinal'] for x in init) and not any(x['ignoreHitPause'] for x in init),'actual source order')
    body=[compiled(c,i) for i,c in enumerate(child['controllers'])]
    require(len(body)==27 and set(x['kind'] for x in body)=={'destroyself','varset','varadd','parentvarset'},'unexpected child controller corpus')
    require(all(not x['ignoreHitPause'] for x in body),'unexpected child hitpause')
    with zipfile.ZipFile(source) as z:
        data=z.read(prov['definition']);info=[s for s in read_sections(data.decode('cp932',errors='replace')) if s.title=='info']
    require(len(info)==1,'DEF identity')
    facts=dict(info[0].entries)
    commands=sorted({str(n['value']) for c in body for group in c['groups'] for e in group for n in walk(e) if n['kind']=='string'} & {dict(x['entries']).get('name','').strip('"') for x in ir['commands']})
    require(len(commands)>=20,'actual child command declaration')
    return encode(dict(format=1,ownerArchiveSha256=ARCHIVE,identitySha256=sha256(identity).hexdigest(),
        nativeSources={**PINS,'src/compiler.go':COMPILER},ownerName=facts['name'].strip('"'),ownerAuthor=facts['author'].strip('"'),
        initializer=init,creator=creator,body=body,commands=commands,negativeControllerCount=len(root['controllers']),
        wholeGlobalProven=False,finalLinked=False))
def walk(e):
    yield e
    for c in e['args']:yield from walk(c)
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args();b=generate_slice(a.archives,a.engine);a.out.write_bytes(b);print('private source',len(b),sha256(b).hexdigest())
