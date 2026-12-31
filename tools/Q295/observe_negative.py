"""Private original native -3/-2 observation; never publish traces or source copies."""
from pathlib import Path
import json,runpy,sys,re
ROOT=Path(__file__).resolve().parents[2]
Q293=runpy.run_path(str(ROOT/'tools/Q293/observe_native.py'))
from mugen_importer.state200 import read_sections
from mugen_importer.source_text import source_lines

# Pure additional native reads; do not observe Random, which would mutate the battle.
INTS=Q293['INTS']+['p2stateno','roundno','gametime','teamside','numexplod']
FLOATS=Q293['FLOATS'];AXES=Q293['AXES']

def query_requests(rows):
    found={k:(t,expr) for k,t,expr in Q293['fact_requests']({'controllers':rows})}
    def walk(n):
        if n['kind']=='redirect':return
        args=n['args'];key=n['value']
        if n['kind']=='call' and key in ('numexplod','projcontacttime','projhittime','projguardedtime') and len(args)==1 and args[0]['kind']=='number' and args[0]['value'].isdigit():
            k=f'{key}({args[0]["value"]})';found[k]=('i',k)
        if n['kind']=='symbol' and not args and (m:=re.fullmatch(r'(projcontact|projhit|projguarded)([0-9]*)',key)):
            k=f'{m[1]}time({int(m[2] or 0)})';found[k]=('i',k)
        for a in args:walk(a)
    for row in rows:
        for n in row['all']+[n for g in row['groups'] for n in g]:walk(n)
        for n in row['effect'].values():
            if isinstance(n,dict) and 'kind' in n:walk(n)
    return sorted((k,*v) for k,v in found.items())

def printer(phase,label,exprs):
    return Q293['printer']('Q295 '+label,exprs).replace('[State -1, Q293 observer]',f'[State {phase}, Q295 observer]')

def instrument(blob,phases,requests,names):
    try:raw=blob.decode('utf-8');encoding='utf-8'
    except UnicodeDecodeError:raw=blob.decode('latin1');encoding='latin1'
    lines=source_lines(raw,True);sections=read_sections(raw);inserts=[]
    for phase in phases:
        start,=[i for i,s in enumerate(sections) if s.title==f'statedef {phase}']
        first=next(s.line-1 for s in sections[start+1:] if s.title.startswith('state '))
        end=next((s.line-1 for s in sections[start+1:] if s.title.startswith('statedef ')),len(lines))
        text=printer(phase,f'PRE{phase}',INTS+FLOATS+[f'{a} = {v}' for a in AXES for v in ('SCAL' if 'statetype' in a else 'IAH')])
        text+=printer(phase,f'VAR{phase}',[f'var({i})' for i in range(60)])
        text+=printer(phase,f'ANIM{phase}',[f'AnimElemTime({i})' for i in range(1,25)])
        for i in range(0,len(names),40):text+=printer(phase,f'CMD{phase}:{i}',[f'(Command = "{n}")' for n in names[i:i+40]])
        for i in range(0,len(requests),35):text+=printer(phase,f'FACT{phase}:{i}',[p for _,_,p in requests[i:i+35]])
        inserts.extend([(first,text),(end,printer(phase,f'POST{phase}',[f'var({i})' for i in range(60)]))])
    # If the end of one phase is exactly the first insertion of another,
    # source line order is preserved by building the distinct index blocks.
    for i,text in sorted(inserts,reverse=True):lines.insert(i,text)
    return ''.join(lines).encode(encoding)

def pair(root,products,role,target,seat,gap,inputs,label):
    roles=json.loads((root/'roles-full.json').read_text());archive=roles[role]['archive']
    plan=json.loads((products/(archive+'.negative.json')).read_bytes());bank=json.loads((products/(archive+'.bank.json')).read_bytes())
    names=list(dict.fromkeys(c['name'] for c in bank['commands']));requests=query_requests([r for p in plan['phases'] for r in p['controllers']])
    by_file={}
    for p in plan['phases']:
        if p['member'] is not None:by_file.setdefault(root/'chars'/role/p['member'],[]).append(p['state'])
    tape=root/(label+'.tape');tape.write_text(''.join(f'{v} 0\n' for v in inputs))
    plain,_=Q293['run'](root,role,target,seat,gap,tape,label)
    saved={f:f.read_bytes() for f in by_file}
    try:
        for f,phases in by_file.items():f.write_bytes(instrument(saved[f],phases,requests,names))
        observed,raw=Q293['run'](root,role,target,seat,gap,tape,label,True)
    finally:
        for f,blob in saved.items():f.write_bytes(blob)
    if plain!=observed:raise ValueError('observer changed native battle trace: '+label)
    return read_rows(raw,names,requests)

def read_rows(raw,names,requests):
    contexts={};frames=[];last_facing=None
    for line in raw.splitlines():
        if line.startswith(b'Q295 '):
            p=line.decode('ascii').split();match=re.fullmatch(r'(PRE|VAR|POST|ANIM|CMD|FACT)(-\d+)(?::(\d+))?',p[1]);assert match,p[:2]
            tag,number,off=match.groups();phase=int(number);values=p[2:]
            if tag=='PRE':
                ints={n:int(v) for n,v in zip(INTS,values) if v!='(Undefined)'};offset=len(INTS)
                floats={n:float(v) for n,v in zip(FLOATS,values[offset:]) if v!='(Undefined)'};offset+=len(FLOATS);strings={}
                for n in AXES:
                    opts='SCAL' if 'statetype' in n else 'IAH';match=[v for v,b in zip(opts,values[offset:]) if b=='1'];offset+=len(opts)
                    if len(match)==1:strings[n]=match[0]
                assert len(values)==offset
                contexts[phase]=dict(integers=ints,floats=floats,strings=strings,active=[])
            elif tag=='VAR':contexts[phase]['integers'].update({f'var({i})':int(v) for i,v in enumerate(values)})
            elif tag=='POST':contexts[phase]['postVars']=[int(v) for v in values]
            elif tag=='ANIM':contexts[phase]['integers'].update({f'animelemtime({i})':int(v) for i,v in enumerate(values,1) if v!='(Undefined)'})
            elif tag=='CMD':contexts[phase]['active'].extend(n for n,v in zip(names[int(off):],values) if v=='1')
            elif tag=='FACT':
                for (key,typ,_),v in zip(requests[int(off):],values):
                    if v!='(Undefined)':contexts[phase][{'i':'integers','f':'floats','s':'strings'}[typ]][key]=int(v) if typ=='i' else float(v) if typ=='f' else v.upper()
        elif line.startswith(b'Q80 '):
            fields=dict(x.decode('ascii').split('=',1) for x in line.split()[2:]);a=fields['A'].split('/');face=int(float(a[9]));tick=int(line.split()[1]);sample=last_facing or face;last_facing=face
            frames.append(dict(tick=tick,held=int(fields['input'].split('/')[0]),facing=sample,own=fields['owners'].split('/')[0]=='true',contexts=contexts));contexts={}
    return frames

if __name__=='__main__':
    root,products=map(Path,sys.argv[1:3]);role=sys.argv[3];seat=int(sys.argv[4]);label=sys.argv[5] if len(sys.argv)>5 else f'{role}-{seat}-negative';keys=[int(x) for x in sys.argv[6].split(',')] if len(sys.argv)>6 else [16];gap=int(sys.argv[7]) if len(sys.argv)>7 else 65
    frames=pair(root,products,role,'rugal' if role=='kyo' else 'kyo',seat,gap,[0]*650+keys+[0]*150,label)
    (root/(label+'.json')).write_text(json.dumps(frames,separators=(',',':')))
    print(label,len(frames),'trace exact',sum(-3 in f['contexts'] and -2 in f['contexts'] for f in frames),'paired actual phase contexts')
