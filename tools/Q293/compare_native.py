"""Convert private observer output to typed facts, not selected route inputs."""
from pathlib import Path
import json,sys,re,runpy
M=runpy.run_path(str(Path(__file__).with_name('observe_native.py')))
def read_rows(path,names,requests):
    current=None;frames=[];seen=[];last_facing=None
    for line in path.read_bytes().split(b'\n'):
        if line.startswith(b'Q293 '):
            p=line.decode('ascii',errors='strict').split()
            if p[1]=='PRE':
                if current is not None:seen.append(current)
                values=p[2:];ints={};floats={};strings={}
                for n,v in zip(M['INTS'],values):
                    if v!='(Undefined)':ints[n]=int(v)
                offset=len(M['INTS'])
                for n,v in zip(M['FLOATS'],values[offset:]):
                    if v!='(Undefined)':floats[n]=float(v)
                offset+=len(M['FLOATS'])
                for axis in M['AXES']:
                    options='SCAL' if 'statetype' in axis else 'IAH'
                    match=[v for v,b in zip(options,values[offset:]) if b=='1']
                    if len(match)==1:strings[axis]=match[0]
                    offset+=len(options)
                assert len(values)==offset
                current=dict(integers=ints,floats=floats,strings=strings,active=[],none=False)
            elif p[1]=='VAR':
                assert current is not None and len(p)==62
                current['integers'].update({f'var({i})':int(v) for i,v in enumerate(p[2:])})
            elif p[1]=='ANIM':
                current['integers'].update({f'animelemtime({i})':int(v) for i,v in enumerate(p[2:],1) if v!='(Undefined)'})
            elif p[1].startswith('CMD'):
                offset=int(p[1][3:])
                assert len(p[2:])==min(40,len(names)-offset)
                current['active'].extend(n for n,v in zip(names[offset:],p[2:]) if v=='1')
            elif p[1].startswith('FACT'):
                offset=int(p[1][4:])
                assert len(p[2:])==min(35,len(requests)-offset)
                for (key,typ,_),value in zip(requests[offset:],p[2:]):
                    if value=='(Undefined)':continue
                    current[{'i':'integers','f':'floats','s':'strings'}[typ]][key]=int(value) if typ=='i' else float(value) if typ=='f' else value.upper()
            elif p[1]=='POSTVAR':
                assert current['none'] and len(p)==62
                current['postVars']=[int(v) for v in p[2:]]
            elif p[1]=='NONE':
                current['none']=True
            else:raise ValueError('observer output')
        elif line.startswith(b'Q80 '):
            if current is not None:seen.append(current);current=None
            fields=dict(x.decode('ascii').split('=',1) for x in line.split()[2:])
            a=fields['A'].split('/');tick=int(line.split()[1])
            # Physical facing at command collection is the preceding native frame.
            facing=int(float(a[9]));sample=last_facing or facing;last_facing=facing
            frames.append(dict(tick=tick,held=int(fields['input'].split('/')[0]),facing=sample,contexts=seen,
                               post=int(a[0]),own=fields['owners'].split('/')[0]=='true',round=int(fields['round'])))
            seen=[]
    return frames

def main(root,products,label):
    roles=json.loads((root/'roles-full.json').read_text())
    role=label.split('-')[0];assert role in roles
    bank=json.loads((products/(roles[role]['archive']+'.bank.json')).read_bytes())
    names=list(dict.fromkeys(c['name'] for c in bank['commands']))
    selector=json.loads((products/(roles[role]['archive']+'.selection.json')).read_bytes())
    data=read_rows(root/(label+'-observer.log'),names,M['fact_requests'](selector))
    path=root/(label+'.comparison.json')
    path.write_text(json.dumps(data,ensure_ascii=True,separators=(',',':')))
    return path
if __name__=='__main__':
    main(Path(sys.argv[1]),Path(sys.argv[2]),sys.argv[3])
