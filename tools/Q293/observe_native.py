"""Read-only instrumentation of private copies; compare original native traces exactly.

The original executable is reused from the verified Q288 native build. The
observer adds only PrintToConsole controllers to the private CMD copy. No
source input bank is populated from its expected destination or command flags.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json,os,re,runpy,shutil,subprocess,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.state200 import read_sections
from mugen_importer.source_text import source_lines
Q288=runpy.run_path(str(ROOT/'tools/Q288/native_capture.py'))
ROLES={'kyo':Q288['KYO'],'rugal':Q288['RUGAL'],
       'zero':'1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4',
       'kriz':'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2',
       'terry':'299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'}
def require(ok,msg):
    if not ok:raise ValueError(msg)

def printer(label,exprs):
    return '\n[State -1, Q293 observer]\ntype = PrintToConsole\ntriggerall = RoundState = 2\ntrigger1 = !IsHelper\nignorehitpause = 1\ntext = "'+label+' '+(' '.join('%v' for _ in exprs))+'"\nparams = '+', '.join(exprs)+'\n'

INTS=['ctrl','roundstate','stateno','prevstateno','anim','animtime','time','power','powermax','life','lifemax','palno',
      'numproj','movecontact','movehit','moveguarded','movereversed','facing','hitpausetime','hitshakeover','canrecover','inguarddist','ishelper','numprojid(1000)']
FLOATS=['p2bodydist x','p2bodydist y','p2dist x','p2dist y','vel x','vel y','pos x','pos y']
AXES=['statetype','movetype','p2statetype','p2movetype']
def fact_requests(selector):
    """Only query pure, statically named reads; dynamic/unsupported stay absent."""
    facts={}
    def literal(n):
        return int(n['value']) if n['kind']=='number' and n['value'].isdigit() else None
    def direct(n):
        name=n['value'];args=n['args']
        if n['kind']=='symbol' and name in INTS:return name,'i'
        if n['kind']=='symbol' and name in FLOATS:return name,'f'
        if n['kind']=='symbol' and name in ('numhelper','numenemy'):return name,'i'
        if n['kind']=='symbol' and name in AXES:return name,'s'
        if n['kind']=='call' and len(args)==1 and (v:=literal(args[0])) is not None:
            if name in ('var','fvar','numhelper','numprojid','animelemtime','selfanimexist'):
                return f'{name}({v})','f' if name=='fvar' else 'i'
        return None
    def walk(n,inside=False):
        if n['kind']=='redirect' and len(n['args'])==2:
            a,b=n['args'];subject=a['value'];args=a['args']
            if subject in ('enemynear','enemy','helper') and len(args)<=1:
                v=literal(args[0]) if args else 0
                selectors=[v] if v is not None else [0,1] if subject in ('enemynear','enemy') else []
                if subject!='helper' or args:
                    item=direct(b)
                    if item:
                        key,typ=item
                        for index in selectors:
                            full=f'{subject}({index}),{key}'
                            facts[full]=(typ,'('+full+')')
            # Do not treat the member as a root read.
            return
        item=direct(n)
        if item:
            key,typ=item
            if key not in INTS+FLOATS+AXES and not re.fullmatch(r'(?:var\([0-9]+\)|animelemtime\((?:[1-9]|1[0-9]|2[0-4])\))',key):
                facts[key]=(typ,key)
        for child in n['args']:walk(child)
    for row in selector['controllers']:
        for n in row['all']+[n for group in row['groups'] for n in group]:walk(n)
        for key,n in row['effect'].items():
            if isinstance(n,dict) and 'kind' in n:walk(n)
    return sorted((key,*val) for key,val in facts.items())

def observe_copy(source,names,requests):
    # Preserve all original controller content; normalize physical line breaks only.
    try:decoded=source.decode('utf-8');encoding='utf-8'
    except UnicodeDecodeError:decoded=source.decode('latin1');encoding='latin1'
    sections=read_sections(decoded)
    starts=[i for i,s in enumerate(sections) if s.title=='statedef -1']
    require(len(starts)==1,'ambiguous observer state -1')
    start=starts[0];after=next((s.line-1 for s in sections[start+1:] if s.title.startswith('statedef ')),None)
    raw=source_lines(decoded,True)
    # Insert before the first actual controller, after all StateDef fields.
    first=next(s.line-1 for s in sections[start+1:] if s.title.startswith('state '))
    lines=printer('Q293 PRE',INTS+FLOATS+[f'{a} = {v}' for a in AXES for v in ('SCAL' if 'statetype' in a else 'IAH')])
    lines+=printer('Q293 VAR',[f'var({i})' for i in range(60)])
    lines+=printer('Q293 ANIM',[f'AnimElemTime({i})' for i in range(1,25)])
    for i in range(0,len(names),40):
        lines+=printer(f'Q293 CMD{i}',[f'(Command = "{name}")' for name in names[i:i+40]])
    for i in range(0,len(requests),35):
        lines+=printer(f'Q293 FACT{i}',[q for _,_,q in requests[i:i+35]])
    tail=printer('Q293 NONE',['StateNo'])+printer('Q293 POSTVAR',[f'var({i})' for i in range(60)])
    # source_lines normalizes CRLF; preserve behavior via exact uninstrumented trace check.
    end=len(raw) if after is None else after
    return (''.join(raw[:first])+lines+''.join(raw[first:end])+'\n'+tail+''.join(raw[end:])).encode(encoding)

def install(root,engine,archives,resume):
    root.mkdir(mode=0o700)
    (root/'data').mkdir()
    sys.path.insert(0,str(ROOT/'tools/Q272'));from corpus import check_engine;check_engine(engine)
    for n in Q288['Q271']['Q92']['Q86']['SOURCES']['COMMON']:shutil.copy2(engine/'data'/n,root/'data'/n)
    binary=resume/'Q288Native.test'
    require(sha256(binary.read_bytes()).hexdigest()=='819d748f8c3622b1c57c299be328c4dfd6dbf20cdc0bf3f7b6f0882208706918','unproved prior native binary')
    for n in ('Q288Native.test','libxmp.so.4'):shutil.copy2(resume/n,root/n)
    (root/'Q288Native.test').chmod(0o700)
    archives_by_hash={sha256(f.read_bytes()).hexdigest():f for f in archives.glob('*.zip')}
    roles={}
    for role,dig in ROLES.items():
        file=archives_by_hash[dig];src,_,_,prov=archive_inputs(file)
        definition=Q288['install'](file,root,role,dig,engine)
        roles[role]={'definition':definition,'archive':file.name,'cmd':str(Path('chars')/role/src.source_info['commandMember'])}
    (root/'roles-full.json').write_text(json.dumps(roles,ensure_ascii=False))
    return roles

def run(root,issuer,receiver,seat,gap,tape,label,obs=False):
    roles=json.loads((root/'roles-full.json').read_text())
    env=dict(os.environ,Q288_ISSUER=roles[issuer]['definition'],Q288_RECEIVER=roles[receiver]['definition'],
             SWAP=str(1-seat),Q92GAP=str(gap),Q92ACTOR='zero',Q270WAKE='1',NOEXTRA='0',GOMAXPROCS='1',
             Q288_TAPE=str(tape.resolve()),LD_LIBRARY_PATH=str(root.resolve()))
    result=subprocess.run([str(root/'Q288Native.test'),'-test.run','^TestQ92$','-test.v'],cwd=root,env=env,capture_output=True)
    path=root/(label+('-observer' if obs else '-plain')+'.log')
    path.write_bytes(result.stdout+result.stderr)
    require(result.returncode==0 and b'PASS' in result.stdout.splitlines(),'native run failed: '+path.name)
    return [l for l in result.stdout.splitlines() if l.startswith(b'Q80 ')],result.stdout

def pair(root,products,issuer,receiver,seat,gap,inputs,label):
    roles=json.loads((root/'roles-full.json').read_text())
    tape=root/(label+'.tape');tape.write_text(''.join(f'{v} 0\n' for v in inputs))
    plain,_=run(root,issuer,receiver,seat,gap,tape,label)
    cmd=root/roles[issuer]['cmd'];old=cmd.read_bytes()
    bank=json.loads((products/(roles[issuer]['archive']+'.bank.json')).read_bytes())
    names=list(dict.fromkeys(c['name'] for c in bank['commands']))
    selector=json.loads((products/(roles[issuer]['archive']+'.selection.json')).read_bytes())
    requests=fact_requests(selector)
    try:
        cmd.write_bytes(observe_copy(old,names,requests))
        observed,raw=run(root,issuer,receiver,seat,gap,tape,label,True)
    finally:cmd.write_bytes(old)
    require(plain==observed,'observer changed native battle trace: '+label)
    return raw

if __name__=='__main__':
    p=ArgumentParser();p.add_argument('--root',type=Path,required=True);p.add_argument('--products',type=Path,required=True)
    p.add_argument('--role',required=True);p.add_argument('--target',default='rugal');p.add_argument('--seat',type=int,default=0);p.add_argument('--gap',type=int,default=40)
    p.add_argument('--keys',default='16');p.add_argument('--label',default='trial')
    a=p.parse_args();raw=pair(a.root,a.products,a.role,a.target,a.seat,a.gap,[0]*650+[int(v) for v in a.keys.split(',')]+[0]*180,a.label)
    print(a.label,sum(l.startswith(b'Q293 PRE') for l in raw.splitlines()),'pre -1 observations')
