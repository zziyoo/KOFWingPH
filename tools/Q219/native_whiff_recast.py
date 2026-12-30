"""Two physical observers per match seed. Never read these rows in the host."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import shutil
import subprocess
import native_reentry as prior
from native_wall import play,walk,punch,control_rows,require,archive_inputs,build_ir,section,tracks,PINS

START={'saved':515,'earlier':514,'later':516}
PROBES={'saved-low':1999,'spent':2000}

def plan(case):
    if case in PROBES:
        return prior.plan(case)
    start=START[case]
    return prior.plan('saved')[0],[walk(start,1),walk(start+1,1,key='B'),walk(start+2,1),punch(start+3)]

def prepare(build,out,seed):
    require(build.is_dir() and not out.exists(),'new observer destination required')
    out.mkdir(mode=0o700)
    for item in ('data','chars'):
        (out/item).symlink_to(build/item)
    shutil.copyfile(build/'q74-headless.ini',out/'q74-headless.ini')
    if seed==1:
        (out/'Opening.test').symlink_to(build/'Opening.test')
        return
    for item in ('go.mod','go.sum'):
        shutil.copyfile(build/item,out/item)
    shutil.copytree(build/'src',out/'src')
    test=out/'src/birth_test.go'
    text=test.read_text()
    require(text.count('sys.randseed = 1\n')==1 and seed==123,'unverified seed setup')
    test.write_text(text.replace('sys.randseed = 1\n','sys.randseed = 123\n'))
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Opening.test','./src'],
                   cwd=out,check=True)

def capture(out):
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for case in START|PROBES:
        opening,keys=plan(case)
        for seat in (0,1):
            play(out,defs,case,seat,opening=opening,rest=keys,compressed=True,
                 power=PROBES.get(case,2000))

def product(args):
    engine=(args.engine/'src/char.go').read_bytes()
    sha=sha256(engine).hexdigest()
    require(sha=='57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed' and
            b'cs.weight = 100' in engine and engine.index(b'cl.pushDetection(cl.runOrder[idx])')<
            engine.index(b'cl.rebindIfPushed()')<engine.index(b'cl.hitDetectionPlayer(cl.runOrder[idx])'),
            'different engine push order')
    bodies=[]
    for slot,(owner,_) in enumerate(PINS):
        path,=[p for p in args.archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==owner]
        src,air,missing,_=archive_inputs(path,ikemen_root=args.engine,act_request='1')
        ir=build_ir(src,air)
        row,=tracks(ir,src,((2010,5030)[slot],))
        require(not missing and not row['missing'] and not any(row['attack']) and all(row['hurt'])
                and int(section(ir,'size').get('weight',100))==100,'unproved body or weight')
        bodies.append(dict(owner=owner,**{k:row[k] for k in ('action','durations','hurt')}))
    data=json.dumps(dict(engine=sha,bodies=bodies,finalLinked=False),sort_keys=True,separators=(',',':')).encode()
    print('body',sha256(data).hexdigest())
    path=args.out/'push.json'
    if path.exists():
        require(not path.is_symlink() and path.read_bytes()==data,'stale private body product')
    else:
        with path.open('xb') as output:
            output.write(data)


def check_observer(build,seed):
    h=sha256()
    for file in sorted((build/'src').rglob('*')):
        if not file.is_file():
            continue
        data=file.read_bytes()
        if file.name=='birth_test.go':
            assignment=f'sys.randseed = {seed}\n'.encode()
            require(data.count(assignment)==1,'missing match seed')
            data=data.replace(assignment,b'sys.randseed = 1\n')
        h.update((file.relative_to(build).as_posix()+' '+sha256(data).hexdigest()+'\n').encode())
    require(h.hexdigest()=='44ed833e712f6dc74366bab594586746bbf0c74d32163e81b952f67c460f3fc3',
            'different Q193 observer sources')


def verify(a,b,seed):
    digest=sha256()
    count=0
    for seat in (0,1):
        actor=str(56+seat)
        for case in START|PROBES:
            rows,ev,root,pos=control_rows(a,b,case,seat)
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
            power=PROBES.get(case,2000)
            require(root(0,0)[8]==str(power) and
                    ev['STEP',0][0].split()[2]=={1:'1264817709',123:'953755623'}[seed],'stock or RNG')
            if case=='spent':
                require(ev['CHOICE',494]==[f'{actor}/2000/1000'] and
                        ev['BUFFER',494]==ev['BUFFER',518]==[actor+'/x',actor+'/Orochinagi'] and
                        ev['READ',518]==[actor+'/Orochinagi']*2+[actor+'/x']*4,'spent or locked input')
                prior.check_cast(case,seat,ev,root)
                continue
            press=START.get(case,515)+3
            funded=power==2000
            require(ev['BUFFER',494]==[actor+'/x'] and ev['READ',494]==[actor+'/x']*2 and
                    ev['CHOICE',494]==[f'{actor}/200/{power-1000}'] and
                    all(root(t,0)[0]=='200' for t in range(494,502)) and
                    root(502,0)[:5]==['0','200','1','0','true'] and
                    ev['BUFFER',press]==[actor+'/x',actor+'/Orochinagi'] and
                    ev['READ',press]==[actor+'/Orochinagi']*2+[actor+'/x']*(0 if funded else 2) and
                    ev['CHOICE',press]==[f'{actor}/{2000 if funded else 200}/{power-1000}'],'two -1 choices')
            if not funded:
                require(root(526,0)[:5]==['0','200','1','0','true'] and root(939,0)[8]=='999' and root(939,1)[7:9]==['950','150'] and
                        not any(t>385 and k in ('ORDER','ALLOC') for k,t in ev),'low meter')
                continue
            prior.check_cast(case,seat,ev,root,press)
            require(pos(press+50,1)-pos(press+50,0)==34 and pos(press+51,1)-pos(press+51,0)==32,
                    'push and shake widths')
    expected={1:'811908c3ce0b5ae75f1d22ba859bad5b4e7133fd3c2c789d0f81721c3d5b562f',
              123:'07b342bcf66a5fb32d602324f9b4ffea2952d1054ff43f7aa501cbb31e4ec0fa'}
    require(digest.hexdigest()==expected[seed],'observer difference across runs')
    print('matched',count,digest.hexdigest())


if __name__=='__main__':
    cli=ArgumentParser()
    for k in ('engine','archives','out'):
        cli.add_argument('--'+k,type=Path,required=True)
    cli.add_argument('--builds',nargs=2,type=Path,required=True)
    cli.add_argument('--capture',action='store_true')
    args=cli.parse_args()
    args.out=args.out.resolve()
    args.builds=[p.resolve() for p in args.builds]
    require(args.builds[0]!=args.builds[1],'two independent builds required')
    roots=[Path(__file__).resolve().parents[2],args.archives,args.engine,*args.builds]
    require(not any(args.out.is_relative_to(root.resolve()) for root in roots),'private destination required')
    args.out.mkdir(exist_ok=True,mode=0o700)
    product(args)
    for seed,prefix in ((1,'one-'),(123,'native-')):
        pair=[args.out/(prefix+i) for i in 'ab']
        for build,out in zip(args.builds,pair):
            check_observer(build,1)
            if args.capture:
                prepare(build,out,seed)
            if seed!=1:
                check_observer(out,seed)
            require(sha256((out/'data/system.zss').read_bytes()).hexdigest()==prior.base.prev.SYSTEM,
                    'different common rules')
            if args.capture:
                capture(out)
            print(seed,sha256((out/'Opening.test').read_bytes()).hexdigest())
        verify(*pair,seed)
