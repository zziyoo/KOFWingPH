from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json,sys,re
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools'/n) for n in ('Q272','Q273')]
from corpus import load,check_engine,canonical
from mugen_importer.state200 import collision_boxes

def need(ok,msg):
    if not ok:raise ValueError(msg)

def norm(s):return re.sub(r'\s+','',s.lower())

def common(bank,engine,pair,own,wake,idle,mode,sysvar,prior):
    bank.check_snapshot();check_engine(engine)
    data=json.loads(pair)
    need(data['receiver']==bank.archive and data['identity']==bank.identity(),'wrong receiver owner')
    [w]=bank.states[wake];[n]=bank.states[idle]
    need(dict(w['entries'])['type']=='L' and dict(w['entries'])['physics']=='N' and dict(n['entries'])['type']=='S' and dict(n['entries'])['physics']=='S','unsupported common headers')
    wc=w['controllers'];nc=n['controllers']
    need([c['type'] for c in wc]==['changestate','changeanim','changeanim','velset','nothitby','hitfallset','palfx','nothitby','nothitby','changestate'],'unproved wake controller order')
    need([c['type'] for c in nc]==['changeanim','velset','changestate','destroyself','afterimage','turn'],'unproved idle controller order')
    need(all(c['semantics']=={'persistent':'1','ignorehitpause':'0'} for c in wc+nc),'unproved common clocks')
    def params(c):return {k:norm(v) for k,v in c['entries']}
    def triggers(c):return [(k,norm(v)) for k,v in c['entries'] if k.startswith('trigger')]
    need(triggers(wc[0])==[('trigger1','sysvar(2)=[1,12]')] and not 1<=sysvar<=12,'alternate wake branch not admitted')
    need(triggers(wc[1])==[('triggerall','time=0'),('trigger1','anim!=[5111,5119]'),('trigger2','!selfanimexist(5120+(anim%10))')] and not 5111<=prior<=5119,'alternate wake AIR not admitted')
    wake_anim=int(params(wc[1])['value'])
    need(triggers(wc[2])==[('triggerall','time=0'),('trigger1','anim=[5111,5119]'),('trigger1','selfanimexist(5120+(anim%10))')],'alternate wake AIR condition drift')
    need(triggers(wc[3])==[('trigger1','time=0')] and params(wc[3])['x']=='0','wake velocity')
    need(triggers(wc[4])==[('trigger1','1')] and params(wc[4])['value']=='sca','wake invulnerability')
    need(triggers(wc[5])==[('trigger1','animtime=0')] and params(wc[5])['value']=='1','hitfallset boundary')
    need(triggers(wc[6])==[('trigger1','time=0')] and params(wc[6])['time']=='1','presentation boundary')
    need(triggers(wc[7])==[('trigger1','animtime=0')] and params(wc[7])['value']=='sca','exit body immunity')
    need(triggers(wc[8])==[('trigger1','animtime=0')] and params(wc[8])['value2']==',at','exit throw immunity')
    need(triggers(wc[9])==[('trigger1','animtime=0')] and int(params(wc[9])['value'])==idle and params(wc[9])['ctrl']=='1','wake exit')
    default_mask=int(params(wc[4]).get('time','1'))
    exit_mask=int(params(wc[7]).get('time','1'))
    throw_mask=int(params(wc[8])['time'])
    need(default_mask>0 and exit_mask>0 and throw_mask>0,'invalid source mask timer')
    need(triggers(nc[0])==[('trigger1','(anim!=[0,1])&&anim!=5'),('trigger2','anim=5&&animtime=0')] and wake_anim not in (0,1,5),'idle AIR trigger')
    m=re.fullmatch(r'ifelse\(var\((\d+)\)=(\d+),(\d+),(\d+)\)',params(nc[0])['value'])
    need(m is not None and int(m[1])==10,'unsupported idle mode selector')
    idle_anim=int(m[3] if mode==int(m[2]) else m[4])
    need(triggers(nc[1])==[('trigger1','time=0')] and params(nc[1])['x']==params(nc[1])['y']=='0','idle motion')
    need(triggers(nc[2])==[('trigger1','!alive')] and triggers(nc[3])==[('trigger1','ishelper')],'non-living/helper states unproved')
    need(triggers(nc[4])==[('trigger1','time=0')] and params(nc[4])['time']=='1','idle presentation')
    need(triggers(nc[5])==[('trigger1','var(59)=1&&ctrl=0'),('trigger1','teammode=single||teammode=turns'),('trigger1','p2distx<0')],'idle turning rule')
    native=(engine/'src/bytecode.go').read_text()
    need('ST_S    StateType     = 1 << iota' in native and 'ST_SCA  = ST_S | ST_C | ST_A' in native and 'AT_NA AttackType = 1 << (iota + 6)' in native and 'AT_AT  = AT_NT | AT_ST | AT_HT' in native,'unproved native attribute mapping')
    need(sha256((engine/'src/anim.go').read_bytes().replace(b'\r\n',b'\n')).hexdigest()=='6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2','unproved AIR compiler')
    [sec]=[s for s in bank.ir['otherSections'] if s['title']=='size'];size=dict(sec['entries'])
    need(size.get('xscale')=='1' and size.get('yscale')=='1' and not any(k in size for k in ('weight','pushfactor','stand.sizebox','crouch.sizebox','air.sizebox','down.sizebox')),'unproved own size')
    ground=[-int(size['ground.back']),-int(size['height']),int(size['ground.front']),0]
    tracks=[]
    for action in (wake_anim,idle_anim):
        [a]=bank.actions[action]
        need(bank.animation_ref(action,'receiver',bank,'receiver')['status']=='resolved' and a['loop_start'] is None and all(not f.get('flip') and f['x']==f['y']==0 and f['time']>0 for f in a['frames']),'unsupported own common AIR')
        tracks.append(dict(action=action,durations=[f['time'] for f in a['frames']],hurt=collision_boxes(a,2,normalize_edges=True,allow_degenerate=True)))
    return dict(schema='source-owned-wake-v1',archive=bank.archive,pairSha256=sha256(pair).hexdigest(),wake=wake,idle=idle,prior=prior,mode=mode,sysvar=sysvar,root=True,alive=True,
        wakeAnimation=wake_anim,idleAnimation=idle_anim,wakePosture=8,idlePosture=1,
        wakeBodyMask=1|2|4,wakeBodyTime=default_mask,exitBodyTime=exit_mask,exitThrowMask=(1<<7)|(1<<10)|(1<<13),exitThrowTime=throw_mask,size=ground,tracks=tracks)
if __name__=='__main__':
    p=ArgumentParser()
    for x in ('archive','engine','pair','out'):p.add_argument('--'+x,type=Path,required=True)
    for x in ('wake','idle','mode','sysvar','prior'):p.add_argument('--'+x,type=int,required=True)
    a=p.parse_args();need(not a.out.resolve().is_relative_to(ROOT),'private output only')
    wire=canonical(common(load(a.archive,a.engine),a.engine,a.pair.read_bytes(),True,a.wake,a.idle,a.mode,a.sysvar,a.prior))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
