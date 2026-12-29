"""Measure the buffered run, launch contact and post-landing brake clock."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from native_active_intercept import audit,main,require

# Initial approach, first and second Forward press, hold, walk after recovery,
# optional X from the other side. The run, hit and normal choice are observed.
CASES={
    'six':(0,682,690,7,10,False),'edge':(0,680,690,6,10,False),
    'late':(0,684,690,10,10,False),'far':(0,681,690,8,7,False),
    'near':(0,682,690,9,8,False),'one':(1,682,690,7,10,False),
    'two':(2,682,690,7,10,False),'three':(3,682,690,6,10,False),
    'during':(3,682,690,7,10,True),'four':(4,682,690,6,10,False),
    'five':(5,682,690,6,14,False),'counter':(4,682,690,6,10,True),
    'brake':(0,682,689,11,10,False),'short':(0,679,689,11,5,False),
    'inside':(0,684,689,11,6,False),'front':(0,682,689,11,12,False),
    'coast':(0,682,690,11,10,False),'coast1':(1,682,690,11,10,False),
    'coast2':(2,682,690,11,9,False),'tight':(2,682,690,10,10,False),
}
CONTROLS={
    'prior':(0,682,689,10,10,False),'next':(0,682,691,7,10,False),
    'expired':(0,679,690,7,10,False),'early':(0,682,690,5,10,False),
    'renew5':(0,682,689,12,10,False),'renew6':(0,682,690,12,10,False),
    'post':(4,682,690,7,10,False),'still':(3,682,690,8,10,False),
    'walk':(0,685,690,7,10,False),'crowd':(0,682,689,11,13,False),
}
MATRIX=CASES|CONTROLS


def check_control(name,root,events,touch,brake):
    expected={'post':[695],'still':[696]}
    require(touch==expected.get(name,[]) and (('AIR',802) in events)==(not touch) and
            ('AIR',862) not in events,'adjacent contact '+name)
    if not touch:
        require(root(brake,1)[:3]==['101','100','1'] and root(brake+3,1)[:3]==['0','101','1']
                and root(800)[0]=='205','adjacent brake '+name)
    pushes=[t for t in range(735,800) if ('PUSH',t) in events]
    require(pushes=={'renew5':[745],'renew6':[745],'crowd':[747,748]}.get(name,[]),
            'adjacent ground push '+name)


def verify(out,repeat,geometry,command,standing):
    observed,digest=audit(out,repeat,geometry,command,standing,MATRIX,CONTROLS,check_control,(1,2))
    require(observed==(828106,32,8,4,26,30,4,14,14) and
            digest=='2ec72ba42b0970a1d94bb8f047e6b37fa7f8e6538c1c7cbc371f356592ce945e',
            'normalized evidence drift '+str(observed))
    count,hits,misses,answers,near,landings,delayed,projected,extended=observed
    print('rows',count,'empty landings',landings,'projected overlaps',projected,
          'late impacts',delayed,'extended runs',extended,'ground hits',hits,'near',near,
          'misses',misses,'replies',answers,'native controls',2*len(CONTROLS),'sha256',digest)


if __name__=='__main__':
    main(__doc__,MATRIX,verify)
