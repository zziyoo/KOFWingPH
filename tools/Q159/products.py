"""Private exact original contact geometry, pinned native settlement and receiver entry."""
from pathlib import Path
from zipfile import ZipFile
import re,sys,json
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.opening_product import rows,wire,digest,PINS

def boxes(action):
    frames=[];defaults={1:[],2:[]};defs=action['geometry']
    for frame,t in enumerate(action['times']):
        local={k:list(v) for k,v in defaults.items()};cur={};expected={}
        for r in [x['source'] for x in defs if x['before_frame']==frame]:
            m=re.fullmatch(r'Clsn([12])(Default)?:\s*(\d+)',r,re.I)
            if m:
                g=int(m[1]);dest=defaults if m[2] else local;dest[g]=[];cur[g]=dest[g];expected[g]=int(m[3]);continue
            m=re.fullmatch(r'Clsn([12])\[(\d+)\]\s*=\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)',r,re.I)
            assert m and int(m[1]) in cur and int(m[2])==len(cur[int(m[1])]);cur[int(m[1])].append(list(map(int,m.groups()[2:])))
        assert all(len(cur[g])==expected[g] for g in cur)
        # In the reviewed actions, any declared default is overridden on every
        # actual frame by the authored local hurt boxes; no implicit Clsn1.
        frames.append({'time':t,'attack':local[1],'hurt':local[2]})
    return frames

def compile(archive,engine,normal):
    n=normal.read_bytes();assert digest(n)=='7a0b4082070866b4a07091e390c1423e163e60b9433f666e65943cf0704665d6';n=json.loads(n)
    s,a,err,p=archive_inputs(archive,act_request='1');assert not err and p['zipSha256']==n['archive']
    for name,pin in PINS.items():assert digest((engine/name).read_bytes())==pin
    ir=build_ir(s,a);selected,_=select_archive_positive_states(ir);b,=[x for x in selected['states'] if x['number']==5000]
    assert b['file'].endswith('/common_kof.cns') and b['line']==1383
    h=dict(b['entries']);assert h==dict(type='S',movetype='H',physics='N',velset='0,0')
    a5000,=[x for x in ir['actions']if x['action']==5000]
    with ZipFile(archive) as z:
        name,=[x for x in z.namelist() if x.endswith('/Constants.cns')];raw=z.read(name);text=raw.decode('latin1')
        const={k:int(re.search(r'^\s*'+re.escape(k)+r'\s*=\s*(\d+)',text,re.M|re.I).group(1))for k in ('attack','defence','airjuggle')}
        definition=z.read(p['definition']);dt=definition.decode('latin1');local=int(re.search(r'^\s*localcoord\s*=\s*(\d+)',dt,re.M|re.I).group(1));ver=re.search(r'^\s*mugenversion\s*=\s*([\d.]+)',dt,re.M|re.I).group(1)
    assert const=={'attack':100,'defence':100,'airjuggle':30} and local==320 and ver=='1.0'
    geo={k:boxes(v) for k,v in n['actions'].items()};assert geo['200'][1]['attack']==[[4,-88,59,-73]] and all(x['hurt']==[[-20,-88,19,-1],[-8,-104,15,-81]] for k in ('0','1')for x in geo[k])
    return wire(dict(format=1,archive=p['zipSha256'],normal=digest(normal.read_bytes()),native=PINS,definition=digest(definition),constants=const,localcoord=local,mugenVersion=ver,geometry=geo,receiver=dict(state=5000,owner=b['file'],ownerSha256=ir['sourceFiles'][b['file']],line=b['line'],header=h,rows=rows(b),air=[x['time'] for x in a5000['frames']]),dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    a,e,n,o=map(Path,sys.argv[1:]);v=compile(a,e,n);assert v==compile(a,e,n);assert not o.exists()and not o.resolve().is_relative_to(ROOT);o.write_bytes(v);o.chmod(0o600);print(digest(v))
