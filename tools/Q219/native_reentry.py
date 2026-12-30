"""Replay a new horizontal command after a completed command and a missed X."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import native_buffer_restart as base
from native_wall import play,walk,punch,control_rows,require

# Initial approach lengths, fresh Forward edge, stock at birth.
CASES={
    'repeat':(50,61,515,1000),'early':(50,61,514,1000),'late':(50,61,516,1000),
    'outside':(49,60,515,1000),'below':(50,61,515,1999),'below-outside':(49,60,515,1999),
}
CONTROL={'spent':(50,61,515,2000),'saved':(50,61,515,2000),
         'saved-low':(50,61,515,1999),'incomplete':(50,61,515,1000),
         'reverse':(50,61,515,1000),'hold':(50,61,515,1000)}
NAMES=CASES|CONTROL

def plan(name):
    a,b,start,power=NAMES[name]
    opening=[walk(386,a),walk(493-b,b,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494)]
    if name.startswith('saved'):
        del opening[2]
    keys={'reverse':'BFB','incomplete':'FB','hold':'FBBF'}.get(name,'FBF')
    return opening,[walk(start+i,1,key=k) for i,k in enumerate(keys)]+[punch(start+len(keys))]

def capture(build,out):
    require(build.is_dir() and not out.exists(),'new private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(build/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(_,_,_,power) in NAMES.items():
        keys,rest=plan(name)
        for seat in (0,1):
            play(out,defs,name,seat,opening=keys,rest=rest,compressed=True,power=power)


def source(args):
    import re
    from native_wall import PINS,archive_inputs,build_ir,section,f32
    profiles=base.contract(args)
    path,=[p for p in args.archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PINS[0][0]]
    src,air,missing,_=archive_inputs(path,ikemen_root=args.engine,act_request='1')
    require(not missing,'missing motion or action source')
    ir=build_ir(src,air)
    state,=[s for s in ir['states'] if s['number']==-1]
    ordered=[(c['line'],dict(c['entries'])['value'],
              [re.sub(r'\s+','',v.lower()) for k,v in c['entries'] if k=='triggerall'])
             for c in state['controllers'] if c['type']=='changestate' and c['line'] in (490,511,1090,1101)]
    require([(line,target) for line,target,_ in ordered]==[(490,'2500'),(511,'2000'),(1090,'205'),(1101,'200')]
            and all('command="orochinagi"' in fields and any('lifemax/life' in f for f in fields)
                    for _,_,fields in ordered[:2]),'different eager command candidates')
    return profiles,f32(float(section(ir,'velocity')['walk.back']))


def check_cast(case,seat,ev,root,press=None):
    # The two funded scripts have different command histories. These observations
    # constrain the boundary; they do not supply a state to the simulation.
    owner,peer=56+seat,57-seat
    if press is None:press=518 if case=='saved' else 494
    changes=[(t,int(root(t,0)[8])) for t in range(1,940) if root(t-1,0)[8]!=root(t,0)[8]]
    require(changes==[(198,1000),(press,0)],'double or missing stock debit')
    events=[(t,v) for t in range(940) for v in ev.get(('ORDER',t),[])]
    expected=[]
    for actor,hit in ((58,248),(59,press+50)):
        expected.extend([(hit,f'touch/{actor}/{peer}/3/1'),(hit+1,f'damage/{peer}/250'),
                         (hit+1,f'receive/{peer}/150')])
    require(events==expected and
            [(t,v) for (k,t),v in ev.items() if k=='ALLOC']==
                [(246,[f'{owner}/58/1']),(press+48,[f'{owner}/59/1'])],'helper identity or settlement')
    child=[t for (k,t),v in ev.items() if k=='AUX' and '59/2000/2020/' in v[0]]
    require(child==list(range(press+48,press+100)) and
            sum(len(v) for (k,t),v in ev.items() if k=='BIND' and v[0].startswith(f'59/{owner}/'))==21,
            'missing binding or wrong helper lifetime')
    require(root(press,0)[:5]==['2000','0','1','2000','false'] and
            root(press+34,0)[:3]==['2010','2000','1'] and
            root(press+50,1)[7:9]==['950','150'] and root(press+51,1)[7:9]==['700','300'] and
            root(press+118,0)[:3]==['0','2010','1'] and root(press+187,1)[:3]==['0','5120','1']
            and root(939,1)[7:9]==['700','300'],'incomplete second cast or recovery')
    if case=='spent':
        require(root(518,0)[:5]==['2000','0','25','2000','false'] and ('CHOICE',518) not in ev,
                'unexpected actionable X during cast')


def verify(args):
    pins=['8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db',
          '8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994']
    require([sha256((p/'Opening.test').read_bytes()).hexdigest() for p in (args.out,args.repeat)]==pins
            and all(sha256((p/'data/system.zss').read_bytes()).hexdigest()==base.prev.SYSTEM
                    for p in (args.out,args.repeat)),'different observers or rules')
    profiles,retreat=source(args)
    digest=sha256()
    count=hits=compared=casts=0
    for seat in (0,1):
        actor=str(56+seat)
        for case,(_,_,start,power) in NAMES.items():
            rows,ev,root,pos=control_rows(args.out,args.repeat,case,seat)
            digest.update(('\n'.join(rows)+'\n').encode())
            count+=len(rows)
            codes={'F':8>>seat,'B':4<<seat,'X':128}
            samples={}
            for role,begin,length,key in sum(plan(case),[]):
                for t in range(begin,begin+length):
                    samples[role,t]=codes[key] if role==0 or key=='X' else 12-codes[key]
            for t in range(386,940):
                require(list(map(int,ev['STEP',t][0].split()[:2]))==
                        [samples.get((i,t),0) for i in (0,1)],'unexpected physical sample')
            buttons=sorted(t for (role,t),k in samples.items() if role==0 and k==128)
            require(root(0,0)[8]==str(power) and root(493,0)[8]==str(power-1000),'wrong initial meter')
            for i,t in enumerate(buttons):
                complete=not case.startswith('saved') if i==0 else case not in ('reverse','incomplete')
                funded=power==2000 and (case=='saved' and i==1 or case=='spent' and i==0)
                locked=case=='spent' and i==1
                special=[actor+'/Orochinagi']*int(complete)
                choice=[] if locked else [f'{actor}/{2000 if funded else 200}/{power-1000}']
                require(ev['BUFFER',t]==[actor+'/x']+special and
                        ev['READ',t]==special*2+[actor+'/x']*(0 if funded else 4 if locked else 2) and
                        ev.get(('CHOICE',t),[])==choice,'command transfer '+str((case,seat,t)))
                if case in CASES:
                    order=[r.split()[0] for r in rows if r.split()[1]==str(t) and
                           r.split()[0] in ('BRAKE','NEG','BUFFER','READ','BODY','CHOICE','ENTER','STEP')]
                    require(order==['BRAKE','NEG','BUFFER','BUFFER','READ','READ','READ','BODY','READ',
                                    'CHOICE','ENTER','STEP'],'incorrect -1 sequence')
            if case!='spent':
                require(root(502,0)[:5]==['0','200','1','0','true'] and
                        not any(k in ('ORDER','AIR') and 494<=t<start for k,t in ev),'missing clean whiff')
            if case in CASES:
                hits+=base.prev.verify_route("reentry-"+case,seat,rows,ev,root,pos,*profiles,
                                             approach=(start,3),turn=retreat,stock=power-1000)
                compared+=1
            elif power==2000:
                check_cast(case,seat,ev,root)
                casts+=1
            else:
                require(not any(k=='ORDER' and t>=494 for k,t in ev),'unexpected payment on control')
            require(all(root(939,r)[0:5:4]==['0','true'] for r in (0,1)),'native recovery')
    require((len(NAMES)*2,count,compared,hits,casts)==(24,329928,12,8,4) and
            digest.hexdigest()=='51b667f334b95d225fa22053789c1fd1e3e0a6929b0eb96abc144ed95a2f77ae',
            'changed reentry evidence')
    print('cases',len(NAMES)*2,'rows',count,'compared',compared,'hits',hits,'funded native controls',casts,
          'SHA256',digest.hexdigest())


if __name__=='__main__':
    cli=ArgumentParser(description=__doc__)
    for key in ('archives','engine','close','session','peer','out','repeat'):
        cli.add_argument('--'+key,type=Path,required=True)
    cli.add_argument('--source',type=Path,nargs=2,help='private independent Q193 observer directories')
    args=cli.parse_args()
    if args.source:
        for build,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination required')
            capture(build.resolve(),out.resolve())
    verify(args)
