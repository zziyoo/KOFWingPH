"""Private native observations for isolated body differential. These are test
inputs/expectations only; the C# product never reads an observation or a trace.
"""
import json,sys
from pathlib import Path
STANDING={200,205,210,215,230,235,240,245}
def read(directory):
    scenes=[]
    for path in sorted(directory.glob('[01]-*.log')):
        seat=int(path.name[0]);pre={};post={};negative={};clock={};hits={};sound={}
        for ln in path.open():
            key,_,raw=ln.partition(' ')
            if key=='Q149EVENT':
                parts=raw.split()
                if len(parts)==7 and parts[1]==str(seat) and parts[4]=='sound' and int(parts[3]) in STANDING:
                    sound.setdefault(int(parts[0]),[]).append([int(parts[5]),int(parts[6])])
                continue
            if key not in {'Q149POS','Q151ROOT','Q153CLOCK','Q158HITDEF'} or not raw.startswith('{'):continue
            x=json.loads(raw)
            if x.get('seat')!=seat:continue
            t=x['tick']
            if key=='Q149POS':
                if x['stage']=='pre' and x['state'] in STANDING:pre[t]=x
                elif x['stage']=='post':post[t]=x
            elif key=='Q151ROOT' and x['stage']=='post':negative[t]=x
            elif key=='Q153CLOCK' and x['stage']=='action':clock[t]=x
            elif key=='Q158HITDEF' and x['state'] in STANDING:hits.setdefault(t,[]).append(x)
        steps=[]
        for t,p in pre.items():
            n=negative[t];o=post[t];c=clock[t];entry=p['time']==0
            assert p['state']==o['state'] or o['state']==0
            assert p['animTime']<=0 and p['anim']==p['state'] # native matrix default mode
            steps.append(dict(tick=t,state=p['state'],time=p['time'],anim=p['anim'],air=p['elem']['1'],animTime=p['animTime'],
                move='A' if entry else n['move'],facing=n['facing'],seed=p['seed'],vars=p['vars'],floats=p['floats'],config0=n['config'][0],
                peerMove=n['peerMove'],hitpause=n['hitpause'],contact=0 if entry else n['moveContact'],hit=0 if entry else n['moveHit'],
                guarded=0 if entry else n['moveGuarded'],reversed=0 if entry else n['moveReversed'],expected=dict(state=o['state'],anim=o['anim'],air=o['elem']['1'],
                move=c['move'],seed=o['seed'],vars=o['vars'],floats=o['floats'],contact=c['contact'],dx=c['x']-n['x'],sound=sound.get(t,[]),hits=hits.get(t,[]))))
        assert steps and steps[-1]['expected']['state']==0
        scenes.append(dict(label=path.stem,seat=seat,steps=steps))
    assert len(scenes)==18 and len({s['steps'][0]['state'] for s in scenes})==8
    return scenes
if __name__=='__main__':
    p,out=map(Path,sys.argv[1:]);data=read(p);out.write_text(json.dumps(data,separators=(',',':')));print(len(data),sum(len(s['steps']) for s in data),sum(len(x['expected']['hits']) for s in data for x in s['steps']))
