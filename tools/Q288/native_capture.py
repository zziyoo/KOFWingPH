"""Fresh physical-input Kyo mixed-contact probe at the fixed native engine revision."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
import os
import runpy
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
Q271=runpy.run_path(str(ROOT/'tools/Q271/native.py'))
KYO='f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb'
RUGAL='1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'

def need(ok,msg):
    if not ok:raise ValueError(msg)

def install(path,out,role,digest,engine):
    need(sha256(path.read_bytes()).hexdigest()==digest,'archive identity mismatch')
    _,_,missing,prov=archive_inputs(path)
    if missing:_,_,missing,prov=archive_inputs(path,ikemen_root=engine)
    need(not missing,'incomplete archive')
    with ZipFile(path) as archive:
        for item in archive.infolist():
            rel=Path(item.filename)
            if item.is_dir() or rel.suffix.lower() not in ('.def','.cns','.cmd','.air','.sff','.snd','.act','.txt'):continue
            dest=out/'chars'/role/rel
            need(dest.resolve().is_relative_to(out/'chars'/role),'invalid member')
            dest.parent.mkdir(parents=True,exist_ok=True)
            with dest.open('xb') as f:f.write(archive.read(item))
    return str(Path('chars')/role/prov['definition'])

def source(engine):
    code=Q271['probe_source'](False)
    def change(a,b):
        nonlocal code
        need(code.count(a)==1,'native harness drift')
        code=code.replace(a,b)
    change('"strconv"','"strconv"\n"strings"\n"math"')
    change('"chars/kriz/Krizalid.def", "chars/zero/Zero2k0Boss.def"','os.Getenv("Q288_RECEIVER"), os.Getenv("Q288_ISSUER")')
    system=(engine/'src/system.go').read_text()
    block=system[system.index('if s.envcol_time > 0 {',system.index('//s.bgPalFX.step()')):]
    block=block[:block.index('// Run the main character logic')]
    need('s.supertime = s.supertimebuffer' in block,'unexpected pause clock')
    change('if sys.supertime != 0 || sys.pausetime != 0 || sys.supertimebuffer < 0 || sys.pausetimebuffer < 0 {\n\t\t\tt.Fatal("unexpected global pause in the logical-step probe")\n\t\t}\n\t\tsys.specialFlag = 0','s:=&sys\n'+block)
    change('fmt.Printf(" pred=%d snd=%s\\n",pred,cues)',r'''fmt.Printf(" bind=%d/%d/%d/%d globalpause=%d/%d/%d/%d contact=%d/%d/%d body=%08x/%08x/%08x/%08x",a.bindToId,a.bindTime,d.bindToId,d.bindTime,sys.pausetime,sys.pausetimebuffer,sys.supertime,sys.supertimebuffer,a.moveHit(),a.moveContact(),a.moveGuarded(),math.Float32bits(a.pos[0]),math.Float32bits(a.pos[1]),math.Float32bits(d.pos[0]),math.Float32bits(d.pos[1]))
        fmt.Printf(" pred=%d snd=%s\n",pred,cues)''')
    return code[:code.index('func q92Action(')]+r'''
func q92Action(t *testing.T,a,d *Char,step func(InputBits,InputBits)) {
    if path:=os.Getenv("Q288_TAPE");path!="" {
        raw,err:=os.ReadFile(path);if err!=nil {t.Fatal(err)}
        for _,line:=range strings.Split(strings.TrimSpace(string(raw)),"\n") {
            row:=strings.Fields(line);if len(row)!=2 {t.Fatal("bad input tape")}
            x,e:=strconv.Atoi(row[0]);y,f:=strconv.Atoi(row[1]);if e!=nil||f!=nil {t.Fatal("bad input number")}
            step(InputBits(x),InputBits(y))
        }
        return
    }
    for i:=0;sys.roundState()!=2 || !a.ctrl() || !d.ctrl();i++ {
        if i>600 {t.Fatal("round entry timeout")};step(0,0)
    }
    for i:=0;i<4;i++ {step(0,0)}
    back:=InputBits(IB_PL);if a.facing<0 {back=IB_PR}
    guard:=InputBits(0);if os.Getenv("Q288_GUARD")=="1" {guard=IB_PR;if d.facing>0 {guard=IB_PL}}
    // Authored command ~D, B, a, with actual directional release.
    for _,k:=range []InputBits{IB_PD,IB_PD,back,back|IB_A,0} {step(k,guard)}
    for i:=0;i<300;i++ {step(0,guard)}
    if a.ss.no!=0 || !a.ctrl() {t.Fatal("issuer did not regain control")}
}
'''

def build(out,engine,archives):
    need(not out.is_relative_to(ROOT) and not out.exists(),'fresh private output required')
    out.mkdir(mode=0o700)
    Q271['Q92']['Q86']['SOURCES']['copy_engine'](engine,out)
    paths={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    issuer=install(paths[KYO],out,'issuer',KYO,engine)
    receiver=install(paths[RUGAL],out,'receiver',RUGAL,engine)
    (out/'roles.txt').write_text(issuer+'\n'+receiver+'\n')
    path=out/'src/q288_test.go';path.write_text(source(engine))
    subprocess.run(['gofmt','-w',str(path)],check=True)
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Q288Native.test','./src'],cwd=out,check=True)

def capture(build,out):
    need(not out.exists() and not out.is_relative_to(ROOT),'fresh private evidence required')
    out.mkdir(mode=0o700)
    issuer,receiver=(build/'roles.txt').read_text().splitlines()
    counts=[]
    for seat in (0,1):
        for gap,guard in ((40,0),(70,0),(100,0),(130,0),(70,1)):
            label=f'{seat}-{gap}-{guard}'
            env=dict(os.environ,Q288_ISSUER=issuer,Q288_RECEIVER=receiver,SWAP=str(1-seat),Q92GAP=str(gap),
                Q288_GUARD=str(guard),Q92ACTOR='zero',Q270WAKE='1',NOEXTRA='0',GOMAXPROCS='1')
            command=[str(build/'Q288Native.test'),'-test.run','^TestQ92$','-test.v']
            def run(suffix):
                proc=subprocess.run(command,cwd=build,env=env,capture_output=True)
                (out/(label+suffix+'.log')).write_bytes(proc.stdout+proc.stderr)
                need(proc.returncode==0 and b'PASS' in proc.stdout.splitlines(),'native route refused '+label)
                return [row for row in proc.stdout.splitlines() if row.startswith(b'Q80 ')]
            first=run('')
            fields=[dict(w.split(b'=',1) for w in row.split()[2:]) for row in first]
            tape=out/(label+'.tape');tape.write_bytes(b''.join(f[b'input'].replace(b'/',b' ')+b'\n' for f in fields))
            env['Q288_TAPE']=str(tape)
            frozen=run('-frozen')
            need(first==frozen,'native input replay divergence '+label)
            borrowed=[r for r in fields if r[b'D'].split(b'/')[0]==b'1420']
            states=[int(r[b'D'].split(b'/')[0]) for r in fields]
            if borrowed:
                need(all(r[b'owners'].split(b'/')[2]==b'false' for r in borrowed),'borrowed state owner')
                need(5020 in states and 5100 in states and 5120 in states,'missing native interruption or living wake')
            counts.append((label,len(first),len(borrowed),fields[-1][b'life'].decode()))
            print(counts[-1],flush=True)
    need(any(x[2]>0 for x in counts),'no actual physical capture')
    return counts

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for k in ('out',):p.add_argument('--'+k,type=Path,required=True)
    for k in ('engine','archives','capture'):p.add_argument('--'+k,type=Path)
    a=p.parse_args()
    if a.capture:capture(a.capture.resolve(),a.out.resolve())
    elif a.engine and a.archives:build(a.out.resolve(),a.engine.resolve(),a.archives.resolve())
    else:p.error('choose build or capture')
