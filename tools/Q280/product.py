"""Compile an explicitly admitted human, grounded source motion/follow-up slice."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools'/n) for n in ('Q272','Q273','Q275')]
from corpus import load,check_engine,canonical
from contact_binding import contact_binding

def need(condition,msg):
    if not condition:raise ValueError(msg)
def norm(x):return re.sub(r'\s+','',x.lower())
def fields(c):return dict(c['entries'])
def triggers(c):return [(k,norm(v)) for k,v in c['entries'] if k.startswith('trigger')]
def command_name(c):
    names=[v[v.index('"')+1:-1] for k,v in c['entries'] if k.startswith('trigger') and v.lower().startswith('command = "') and v.endswith('"')]
    need(len(names)==1,'ambiguous follow-up command')
    return names[0]
def command(bank,name):
    matches=[fields(c) for c in bank.ir['commands'] if fields(c).get('name')=='"'+name+'"']
    need(len(matches)==1,'ambiguous source command')
    f=matches[0];need(set(f)=={'name','command','time'},'unproved command flags')
    defaults=[fields(s) for s in bank.ir['otherSections'] if s['title']=='defaults']
    need(defaults==[{'command.time':'15','command.buffer.time':'1'}],'unproved command defaults')
    remap=[fields(s) for s in bank.ir['otherSections'] if s['title']=='remap']
    need(len(remap)==1 and all(a==b for a,b in remap[0].items()),'nonidentity command remap')
    steps=[s.strip() for s in f['command'].split(',')]
    need(steps[-1]=='a' and all(s in ('B','F','D','DB','DF','~B','~F') for s in steps[:-1]) and 2<=len(steps)<=8 and all(x!=y for x,y in zip(steps,steps[1:])),'unsupported source command grammar')
    return dict(steps=steps,window=int(f['time']),buffer=1)
def product(bank,engine,route,entry):
    bank.check_snapshot();check_engine(engine)
    need(len(route)==3 and len(set(route))==3,'invalid route')
    # Only the actual human/controlled, mode-specific -1 branch. AI and helper bypass are excluded.
    root=[c for s in bank.states[-1] for c in s['controllers'] if c['type']=='changestate' and fields(c).get('value')==str(route[0]) and ('triggerall','var(59)!=1') in triggers(c)]
    need(len(root)==1,'unproved human root branch')
    r=root[0];tr=triggers(r)
    expected=['var(59)!=1','!ishelper','roundstate=2','statetype!=a']
    need(all(('triggerall',v) in tr for v in expected),'unsupported root gates')
    cmds=[v for k,v in r['entries'] if k=='triggerall' and v.lower().startswith('command = "')]
    need(len(cmds)==1,'missing authored root command')
    m=re.fullmatch(r'command\s*=\s*"([^"]+)"\s*\|\|\s*helper\(99999\),var\(22\)\s*>\s*0',cmds[0],re.I)
    need(m is not None,'unsupported root command branch')
    initial=command(bank,m[1])
    modes=[re.fullmatch(r'var\(10\)=(\d+)',v) for k,v in tr if k=='triggerall']
    modes=[m for m in modes if m]
    need(len(modes)==1 and len(tr)==9 and ('trigger1','ctrl||stateno=40||(stateno=[100,101])||var(2)>=1') in tr and ('trigger2','var(1)=1') in tr and ('trigger3','var(1)=2') in tr,'unsupported root admission')
    states=[];follow=None
    for i,n in enumerate(route):
        [s]=bank.states[n];h=fields(s)
        need(h['type']=='S' and h['movetype']=='A' and h['physics']=='N' and h['ctrl']=='0' and h.get('velset') in (None,'0,0') and h.get('facep2','1' if i==0 else '0')==('1' if i==0 else '0'),'unsupported attack header')
        anim=int(h['anim']);[a]=bank.actions[anim]
        need(a['loop_start'] is None and all(f['time']>0 and not f.get('flip') for f in a['frames']),'unsupported AIR')
        durations=[f['time'] for f in a['frames']]
        def tick(e):
            need(1<=e<=len(durations),'bad source element')
            return sum(durations[:e-1])
        def bounds(expr):
            m=re.fullmatch(r'animelemtime\((\d+)\)(>=|>)0&&animelemtime\((\d+)\)<0',norm(expr))
            need(m is not None,'unsupported source window')
            return [tick(int(m[1]))+(m[2]=='>'),tick(int(m[3]))]
        ops=[];gate=None;latch=None;idle=None;hit=None;reset=False;end=False
        for c in s['controllers']:
            f=fields(c);k=c['type'];t=triggers(c)
            if k in ('velset','velmul'):
                need(c['semantics']=={'persistent':'1','ignorehitpause':'0'} and 'x' in f and 'y' not in f,'unsupported motion controller')
                win=[]
                for key,condition in t:
                    need(re.fullmatch(r'trigger\d+',key) is not None,'unsupported velocity trigger grouping')
                    m=re.fullmatch(r'animelem=(\d+)',condition)
                    if m:win.append([tick(int(m[1])),tick(int(m[1]))+1]);continue
                    m=re.fullmatch(r'animelemtime\((\d+)\)>=0',condition)
                    if m:win.append([tick(int(m[1])),sum(durations)]);continue
                    win.append(bounds(condition))
                need(len(win)>0 and re.fullmatch(r'-?(?:\d+(?:\.\d+)?|\.\d+)',f['x']),'nonliteral velocity')
                ops.append(dict(kind=k,windows=win,value=float(f['x'])))
            elif k=='statetypeset':
                m=re.fullmatch(r'animelem=(\d+)',t[0][1])
                need(len(t)==1 and m and f['movetype']=='I','unsupported state type change')
                idle=tick(int(m[1]))
            elif k=='varset':
                need('var(16)' in f,'unsupported state variable')
                if f['var(16)']=='0':
                    need(t==[('trigger1','time=0')] and c['semantics']=={'persistent':'1','ignorehitpause':'0'},'unsupported latch reset');reset=True
                else:
                    need(f['var(16)']=='1' and c['semantics']=={'persistent':'1','ignorehitpause':'1'} and len(t)==3 and t[1]==('trigger1','var(59)!=1'),'unsupported buffer latch')
                    name=command_name(c);follow=command(bank,name) if follow is None else follow
                    need(command(bank,name)==follow,'inconsistent latch command');latch=bounds(f['triggerall'])
            elif k=='changestate':
                dst=int(f['value'])
                if dst==0:
                    need(t==[('trigger1','animtime=0')] and f['ctrl']=='1','unsupported natural return');end=True
                else:
                    need(i+1<len(route) and dst==route[i+1] and t[1]==('trigger1','var(16)=1') and t[2]==('trigger2','var(59)=1'),'unsupported follow-up transition')
                    gate=bounds(f['triggerall'])
            elif k=='hitdef' and f.get('attr'):
                need(hit is None and t[:2]==[('triggerall','var(12)=0'),('triggerall','!movecontact&&!movereversed')] and t[3]==('trigger1','var(28):=1'),'unproved source HitDef')
                m=re.fullmatch(r'(\d+)\+\(helper\(40000\),var\(0\)\),(\d+)',norm(f['pausetime']))
                need(m is not None,'unsupported source pause');hit=dict(id=int(f['id']),window=bounds([v for k,v in c['entries'] if k=='trigger1'][0]),pause=int(m[1]))
            elif k not in ('playsnd','hitdef','varadd'):
                raise ValueError('unsupported attack controller '+k)
        need(bool(ops) and idle is not None and hit and end and (i==2 and not reset and latch is None and gate is None or i<2 and reset and latch is not None and gate is not None),'unclosed chain')
        states.append(dict(state=n,animation=anim,durations=durations,zeroVelocity=h.get('velset')=='0,0',motion=ops,idle=idle,reset=reset,latch=latch,gate=gate,hit=hit))
    b=contact_binding(bank,bank,route[-1],entry)
    return dict(schema='source-followup-chain-v1',archive=bank.archive,contactSha256=sha256(canonical(b)).hexdigest(),mode=int(modes[0][1]),initial=initial,follow=follow,states=states)

if __name__=='__main__':
    p=ArgumentParser()
    for n in ('archive','engine','out'):p.add_argument('--'+n,type=Path,required=True)
    p.add_argument('--route',type=int,nargs=3,required=True);p.add_argument('--entry',type=int,required=True)
    a=p.parse_args();need(not a.out.resolve().is_relative_to(ROOT),'private output only')
    wire=canonical(product(load(a.archive,a.engine),a.engine,a.route,a.entry))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
