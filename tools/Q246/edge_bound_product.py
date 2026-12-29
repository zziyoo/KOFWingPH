"""Private source audit for the fixed headless receiver-tail edge predicate.
Produces a small source-bound receipt, not a new native execution claim.
No original character source or raw trace is emitted.
"""
import gzip, hashlib, json, re, subprocess
from pathlib import Path
from zipfile import ZipFile
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir, select_archive_positive_states

COMMIT='5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
PINS={'q124-native.py':'a6acd4768b5e8db356080f30258ac3111001a4bbc0435344808dff5f39f56b46','q182-collect.py':'681c2fcb28cb032ee21c70a03012e551e766199481d1fb0d4ee44428bc6da0e4','q74_test.go':'26c228dab5cea360dc732488c326b7d7df86c209cfb23b6ee606d9859dccfff3'}
GO={'char.go':'57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed','bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8','system.go':'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1'}
CHAR='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
TAIL='a2c316f2f352ba60851c95c9d4a55f14799c22eedd9ddeb8af574fac2167a938'
COMMON=('common.air','common.cmd','common.const','common1.cns.zss','action.zss','demo.zss','dizzy.zss','functions.zss','guardbreak.zss','score.zss','system.zss','tag.zss','training.zss')
def h(b):return hashlib.sha256(b).hexdigest()
def require(v,why):
    if not v:raise ValueError(why)
def checked(p,sha):
    b=p.read_bytes();require(h(b)==sha,'source pin mismatch: '+p.name);return b.decode()
def main(engine,harness,archive,native,tail,out):
    require(subprocess.check_output(['git','-C',str(engine),'rev-parse','HEAD'],text=True).strip()==COMMIT,'exact reference commit')
    require(not subprocess.check_output(['git','-C',str(engine),'status','--porcelain'],text=True).strip(),'clean official reference')
    probes={k:checked(harness/k,v) for k,v in PINS.items()};go={k:checked(engine/'src'/k,v) for k,v in GO.items()}
    # Q124 changes the Q74 initialization before the actual Q182 loop;
    # Q182 leaves manual step ordering in place and adds observation hooks.
    require('sys.xmin, sys.xmax = -600, 600' in probes['q124-native.py'],'actual wide headless stage initialization')
    require('sys.setGameSize(320, 240)' in probes['q74_test.go'],'actual reference coordinate width')
    body=probes['q74_test.go'].split('step := func(ka, kd InputBits) {',1)[1].split('fmt.Printf("Q74 ',1)[0]
    for call in ('sys.stepRoundState()','sys.charList.action()','sys.charUpdate()','sys.globalCollision()','sys.globalTick()','sys.charList.xScreenBound()','sys.explodUpdate()'):
        require(body.count(call)==1,'manual scheduler missing '+call)
    require('sys.action()' not in body and 'sys.cam.Update' not in body,'manual scheduler must bypass camera updates')
    require('src = probe()' in probes['q182-collect.py'] and "src[:src.index('        fmt.Printf(\"STEP ')" in probes['q182-collect.py'],'actual Q182 producer retains manual step prefix')
    # The only edge bound writes in the clean reference occur inside the
    # camera action that this harness explicitly bypasses. Check all Go files.
    writes=[]
    for p in (engine/'src').glob('*.go'):
        for i,line in enumerate(p.read_text().splitlines(),1):
            if re.search(r'\b\w+\.(?:xmin|xmax)\s*(?:=|,|\+=|-=|\*=|/=)',line):writes.append((p.name,i))
            require(not re.search(r'&\s*\w+\.(?:xmin|xmax)\b',line),'edge pointer alias')
    require(writes==[('system.go',i) for i in (2850,2851,2853,2854,2857,2860,2941,2942,2944,2945,2948,2951)],'unknown stage bound writer')
    sys=go['system.go']; start=sys.index('func (s *System) action()');end=sys.index('\nfunc ',start+10)
    require(all(start<sum(len(l)+1 for l in sys.splitlines()[:i-1])<end for _,i in writes),'bound writer outside unused camera action')
    char=go['char.go'];bc=go['bytecode.go']
    for token in ('return c.backEdgeDist() - c.widthEdge[1] - offset','return c.frontEdgeDist() - c.widthEdge[0] - offset','offset = 0.5 / c.localscl','offset = 1.0 / c.localscl','return sys.xmax/c.localscl - c.pos[0]','return c.pos[0] - sys.xmin/c.localscl','c.widthEdge = [2]float32{0, 0}','c.localscl = 320 / c.localcoord'):
        require(token in char,'edge/scale source semantics changed')
    require(bc.count('crun.widthEdge = [2]float32{v1 * redirscale, v2 * redirscale}')==2,'width source semantics changed')
    widthwrites=[]
    for p in (engine/'src').glob('*.go'):
        for i,line in enumerate(p.read_text().splitlines(),1):
            if re.search(r'\b\w+\.widthEdge(?:\[[^]]+\])?\s*(?:=|\*=|\+=|-=)',line):widthwrites.append((p.name,i))
    require(sorted(widthwrites)==sorted([('bytecode.go',10252),('bytecode.go',10260),('char.go',6859),('char.go',6860),('char.go',12342)]),'unknown width writer')
    # No configured common source has an extra source width controller.
    for name in COMMON:
        require(not re.search(r'\bwidth\b', (engine/'data'/name).read_text(errors='replace'),re.I),'unreviewed common width usage '+name)
    require(h(archive.read_bytes())==CHAR,'authentic original archive')
    sources,air,missing,pr=archive_inputs(archive,None)
    require(not missing and pr['zipSha256']==CHAR,'complete original dependency inventory')
    with ZipFile(archive) as z:
        deftext=z.read(pr['definition']).decode('latin1')
    require(re.findall(r'^\s*localcoord\s*=\s*(\d+)\s*(?:;.*)?$',deftext,re.M|re.I)==['320'],'both authentic roots use 320 local coordinates')
    raw=build_ir(sources,air);members={n for k,n in pr['dependencies'].items() if k in ('cmd','stcommon') or re.fullmatch('st[0-9]*',k)}
    ir,_=select_archive_positive_states({**raw,'states':[s for s in raw['states'] if s['file'] in members]})
    require(not ir['parseIssues'] and len(ir['states'])==261 and len(members)==10,'complete source controller inventory')
    vs=[]
    for st in ir['states']:
        for c in st['controllers']:
            if c['type']!='width':continue
            p=[(k,v) for k,v in c['entries'] if not k.startswith('trigger') and k!='type'];require(len(p)==1 and p[0][0]=='edge','only explicitly local literal edge width writes')
            vals=[int(x.strip()) for x in p[0][1].split(',')];require(len(vals) in (1,2) and min(vals)>=0 and max(vals)<=64,'unbounded width')
            vs.extend(vals+[0]*(2-len(vals)))
    require(len(vs)==22 and max(vs)==64,'exact original bounded-width inventory')
    # Both independent old captures use the source scale at actual tail
    # preCollision on both seats. This is evidence for the scale only;
    # it supplies no edge distance, future bank or position to the gate.
    b=tail.read_bytes();require(h(b)==TAIL,'exact prior tail projection');t=json.loads(b)
    manifest=(native/'manifest.json').read_bytes();require(h(manifest)==t['nativeManifest'],'exact paired native manifest');m=json.loads(manifest)
    counts=[]
    for run in ('run1','run2'):
        n=0
        for case in t['cases']:
            route=case['route']+'.log.gz';wanted={i['tick'] for i in case['ticks']};path=native/run/route
            require(h(path.read_bytes())==m[route]['raw'][int(run[-1])-1],'native raw content changed')
            got=set()
            with gzip.open(path,'rt') as stream:
                for line in stream:
                    if not line.startswith('Q182 '):continue
                    x=json.loads(line[5:]); tick=x['tick'];seat=x.get('seat')
                    if tick>max(wanted):break
                    if tick in wanted and x['event']=='preCollision' and seat in (0,1) and x.get('id')==56+seat:
                        require(x['contactLocalScaleBits']==0x3f800000,'actual scale not one');require((tick,seat) not in got,'duplicate scale');got.add((tick,seat))
            require(got=={(tick,s) for tick in wanted for s in (0,1)},'missing old actual root scale observation');n+=len(got)
        counts.append(n)
    require(counts==[484,484],'actual tail scale census')
    result=dict(format=1,reference=COMMIT,archive=CHAR,tail=TAIL,harness=PINS,engine=GO,arenaMin=-600,arenaMax=600,localScale=1,widthWriteCount=11,widthUpper=64,legacyOffsetUpper=1,oldNativeScaleCounts=counts,staticBoundOnly=True,newNativeExecution=False)
    data=json.dumps(result,sort_keys=True,separators=(',',':')).encode();out.write_bytes(data);print(h(data),len(data),counts)
if __name__=='__main__':
    main(*map(Path,__import__('sys').argv[1:]))
