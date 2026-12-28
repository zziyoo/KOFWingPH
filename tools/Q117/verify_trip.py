"""Independent source-parameter flight/landing/animation check; not an Ikemen duel."""
import json,struct,sys,math,itertools
def fl(x):return struct.unpack('<f',struct.pack('<I',x))[0]
def bits(x):return struct.unpack('<I',struct.pack('<f',x))[0]
def f32(x):return fl(bits(x))
def require(ok,msg):
    if not ok:raise AssertionError(msg)
def compare(source,trace):
    p=json.load(open(source)); samples=json.load(open(trace)); checks=0;routes=0
    for key,items in itertools.groupby(samples,lambda r:(r['seat'],r['seed'],r['gap'])):
        rows=list(items); routes+=1; facing=-1 if key[0]==0 else 1
        x=fl(rows[0]['PeerX']);y=0.;vx=0.;vy=0.; expected=[]
        def emit(state,time,anim,air,down,shake):
            expected.append((state,time,anim,air,bits(x),bits(y),bits(vx),bits(vy),down,shake))
        for i in range(1,p['shake']+1):emit(5070,i,5070,1,p['down'],p['shake']-i)
        vx=fl(p['velocityX']);vy=fl(p['velocityY']);flight=0
        while True:
            if vy>0 and y>=fl(p['ground']):break
            x=f32(x+f32(facing*vx));y=f32(y+vy);flight+=1
            emit(5071,flight,5070,flight,p['down'],0)
            vy=f32(vy+fl(p['accel']))
        impact=math.floor(vy);y=0.;vy=0.
        for d in range(1,p['down']+1):
            vx=f32(vx*fl(p['friction']))
            if abs(vx)<fl(p['threshold']):vx=0.
            # AIR 5170 lasts 3, then AIR 5110 holds the one-frame pose.
            x=f32(x+f32(facing*vx));emit(5110,d,5170 if d<=3 else 5110,min(d,3) if d<=3 else 1,p['down']-d,0)
        vx=0.
        for t in range(1,18):emit(5120,t,5120,t,0,0)
        emit(0,0,5120,17,0,0)
        require(len(rows)==len(expected),(key,len(rows),len(expected)))
        for i,(r,e) in enumerate(zip(rows,expected),1):
            c=r['Cursor']; actual=tuple(c[k] for k in ('State','Time','Animation','AirTime','PositionX','PositionY','VelocityX','VelocityY','Down','Shake'))
            require(r['Elapsed']==i and actual==e,(key,i,actual,e))
            checks+=len(e)+1
            if c['State'] in (5110,5120,0):
                index=int(impact>5)+int(impact>14)
                require((c['ImpactSpeed'],c['GroundEffect'],c['GroundSound'])==(impact,60+index,index),(key,i,'ground feedback'))
                checks+=3
            require(c['Control']==(c['State']==0),(key,i,'control'));checks+=1
        require(rows[-1]['source15']==rows[-1]['source17']==-16,(key,'source wake bank'))
    require(routes==8,'route count')
    print(f'Independent source parameters: {routes} routes, {len(samples)} source-state samples, {checks} field comparisons')
if __name__=='__main__':compare(*sys.argv[1:])
