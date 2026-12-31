"""A shared source-native physical CMD bank, independent of route admission."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json,re
from .combat import archive_inputs
from .state200 import read_sections
from .admitted_route import ROOT,ENGINE

INPUT_PIN='8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'
COMPILER_PIN='34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb'
DIRS={'U','D','B','F','L','R','UB','UF','DB','DF','UL','UR','DL','DR','N'}
BUTTONS=set('abcxyzsdwm')
COMMON_PIN='69ff9e05bdcca58a625d5438b11e7c51ba57a7bc57b62272337d554a4020d6f1'

def need(value,msg):
    if not value:raise ValueError(msg)

def compile_steps(text,remap,auto=True,legacy=True):
    if not text.strip():return [],[]
    rows=[]
    for step in text.split(','):
        keys=[];greater=False
        for part in step.strip().split('+'):
            p=part.strip();slash=tilde=dollar=False;charge=0
            while p and p[0] in '/~$>':
                ch,p=p[0],p[1:].strip()
                if ch=='>':
                    need(not greater,'duplicate strict-step modifier');greater=True
                if ch=='/':
                    need(not slash,'duplicate hold modifier');slash=True
                if ch=='~':
                    need(not tilde,'duplicate release modifier');tilde=True
                if ch=='$':
                    need(not dollar,'duplicate lenient modifier');dollar=True
                if ch in '/~':
                    m=re.match(r'^\d+',p)
                    if m:
                        charge=int(m[0]) or charge;p=p[len(m[0]):].strip()
            need(p in DIRS|BUTTONS and charge<=3600,'unsupported command key '+p)
            if p in BUTTONS:p=remap.get(p,p);dollar=False
            keys.append(dict(key=p,held=slash,release=tilde,lenient=dollar,charge=charge))
        need(keys and len(keys)<=10,'invalid command step')
        rows.append(dict(keys=keys,greater=greater))
    need(0<len(rows)<=64,'invalid command length')
    expanded=[rows[0]]
    for prev,cur in zip(rows,rows[1:]):
        if auto and prev==cur and len(cur['keys'])==1 and cur['keys'][0]['key'] in DIRS:
            k=cur['keys'][0]
            expanded.append(dict(keys=[dict(key=k['key'],held=False,release=not k['release'],lenient=k['lenient'],charge=0)],greater=True))
            expanded.append(dict(keys=cur['keys'],greater=True))
        else:expanded.append(cur)
    need(len(expanded)<=64,'expanded command exceeds supported clock')
    def same_frame(first,next_):
        a,b=first['keys'],next_['keys']
        if any(k['held'] for k in b) or any(k['key'] in BUTTONS for k in a) or {k['key'] for k in a}&{k['key'] for k in b}:return False
        return any(k['key'] in BUTTONS and not k['release'] for k in b) or (any(k['key'] in DIRS and k['release'] for k in a) and any(not(k['key'] in DIRS and k['release']) for k in b))
    order=[];i=len(expanded)-1
    while i>=0:
        if i>0 and same_frame(expanded[i-1],expanded[i]):
            start=i-1
            while start>0 and same_frame(expanded[start-1],expanded[start]):start-=1
            order.extend(range(start,i+1));i=start-1
        else:order.append(i);i-=1
    # Native compatibility propagation follows parser loop ordering.
    if legacy:
        for row in expanded:
            if any(k['held'] for k in row['keys']):
                row['keys']=[dict(k,held=True) for k in row['keys']]
    return expanded,order

def compile_bank(archive,engine,include_common=False,definition=None):
    for name,pin in [('input.go',INPUT_PIN),('compiler.go',COMPILER_PIN)]:
        path=Path(engine)/'src'/name
        need(path.is_file() and sha256(path.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==pin,'unproved command engine source')
    src,_,_,meta=archive_inputs(archive,definition)
    member=src.source_info.get('commandMember')
    need(member in src and 'coordinateScopeError' not in src.source_info,'unproved DEF command owner')
    need(src.source_info.get('ikemenversion') in (None,'0.0'),'unsupported nonlegacy command dialect')
    sections=read_sections(src[member])
    defaults={};remap={}
    seen=set()
    for section in sections:
        if section.title not in ('defaults','remap'):continue
        need(section.title not in seen,'ambiguous repeated CMD settings section')
        seen.add(section.title)
        dest=defaults if section.title=='defaults' else remap
        for k,v in section.entries:
            need(k not in dest,'duplicate CMD setting')
            dest[k]=v
    need(set(defaults)<= {'command.time','command.buffer.time','command.steptime','command.autogreater',
        'command.buffer.hitpause','command.buffer.pauseend','command.buffer.shared'},'unsupported command default')
    need(all(k in BUTTONS and v in BUTTONS for k,v in remap.items()),'unsupported key remap')
    def integer(v,lo,hi):
        need(re.fullmatch(r'-?\d+',str(v)) is not None and lo<=int(v)<=hi,'invalid command numeric setting')
        return int(v)
    def boolean(v):return bool(integer(v,0,1))
    def setting(row,key,default):return row.get(key,defaults.get('command.'+key,default))
    command_sections=[('character',sec) for sec in sections if sec.title=='command']
    if include_common:
        raw=(Path(engine)/'data/common.cmd').read_bytes().replace(b'\r\n',b'\n')
        need(sha256(raw).hexdigest()==COMMON_PIN,'unproved configured common command source')
        common=read_sections(raw.decode('utf-8'))
        need(all(sec.title=='command' for sec in common),'unexpected common defaults/remap scope')
        command_sections.extend(('common',sec) for sec in common)
    commands=[]
    for origin,sec in command_sections:
        d=dict(sec.entries)
        need(len(d)==len(sec.entries) and set(d)<= {'name','command','time','steptime','autogreater','buffer.time','buffer.hitpause','buffer.pauseend','buffer.shared'},'unsupported command entry')
        name=d.get('name','');need(len(name)>=3 and name[0]==name[-1]=='"' and '"' not in name[1:-1],'invalid CMD name');name=name[1:-1]
        text=d.get('command','')
        time=integer(setting(d,'time',15),0,3600);step=integer(setting(d,'steptime',-1),-1,3600)
        if step<=0:step=time
        auto=boolean(setting(d,'autogreater',1))
        rawbuf=max(1,integer(setting(d,'buffer.time',1),0,3600))
        hp=boolean(setting(d,'buffer.hitpause',1));pause=boolean(setting(d,'buffer.pauseend',1));shared=boolean(setting(d,'buffer.shared',1))
        steps,order=compile_steps(text,remap,auto,True)
        buf=1 if steps and all(k['held'] for s in steps for k in s['keys']) else rawbuf
        commands.append(dict(name=name,origin=origin,line=sec.line,raw=text,time=time,stepTime=step,autoGreater=auto,rawBuffer=rawbuf,
            buffer=buf,hitpause=hp,pauseEnd=pause,shared=shared,steps=steps,order=order))
    need(1<=len(commands)<=4096,'command bank inventory outside limit')
    return dict(schema='source-command-bank-v1',engine=ENGINE,inputSource=INPUT_PIN,compilerSource=COMPILER_PIN,
        archive=meta['zipSha256'],commandSource=sha256(src[member].encode()).hexdigest(),legacy=True,remap=remap,
        commands=commands,commonSource=COMMON_PIN if include_common else None,scope='post-SOCD source logical physical keys; command recognition only; no state-route or roster admission')

def main():
    p=ArgumentParser(description=__doc__)
    p.add_argument('zip_path',type=Path);p.add_argument('output',type=Path);p.add_argument('--engine',type=Path,required=True)
    p.add_argument('--command-bank',action='store_true',required=True)
    p.add_argument('--include-common-commands',action='store_true',help='append the pinned default engine common.cmd, not arbitrary configured files')
    p.add_argument('--def-file',help='explicit unique DEF suffix')
    a=p.parse_args()
    try:
        need(not a.output.exists() and not a.output.resolve().is_relative_to(ROOT),'fresh private output required')
        bank=compile_bank(a.zip_path,a.engine,a.include_common_commands,a.def_file)
        raw=json.dumps(bank,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode()
        a.output.parent.mkdir(parents=True,exist_ok=True)
        with a.output.open('xb') as f:f.write(raw)
    except (ValueError,KeyError,OSError) as e:p.exit(1,'Command bank refused: '+str(e)+'\n')
    print(len(bank['commands']),'source CMD rows',sha256(raw).hexdigest())

if __name__=='__main__':main()
