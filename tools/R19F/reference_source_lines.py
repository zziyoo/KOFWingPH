"""Execute pinned physical-line readers on original legacy-byte/Unicode fixtures."""
import argparse
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
from reference_winner_integer_clocks import source

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.source_text import source_lines


def run(src,go,out):
    common=source(src/'common.go','a741eab79603480e04b31b126971a21dcec71e7c')
    compiler=source(src/'compiler.go','d83faf938e32869c1da03ee37be7405e14140a58')
    animation=source(src/'anim.go','5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6')
    assert 'c.lines, c.i = SplitAndTrim(filetext, "\\n"), 0' in '\n'.join(compiler)
    assert 'SplitAndTrim(text, "\\n")' in '\n'.join(animation)
    cases=[]
    for separator in (b'\x85',b'\x83\x85',b'\x0b',b'\x0c',b'\x1c',b'\x1d',b'\x1e','\u2028'.encode(),'\u2029'.encode()):
        for ending in (b'\n',b'\r\n'):
            for tail in (b'',ending):
                cases.append({'Raw':(b'[Command]'+ending+b'name="owned'+separator+b'choice"'+ending+b'command=x'+tail).hex(),'Normalize':False})
    cases.append({'Raw':b'[Command]\rname="owned"\r\ncommand=x\n'.hex(),'Normalize':True})
    program='''package main
import("strings";"encoding/json";"encoding/hex";"os")
'''+ '\n'.join(common[494:501]+common[798:805])+'''
type Case struct{Raw string;Normalize bool}
func main(){var cases []Case;if e:=json.NewDecoder(os.Stdin).Decode(&cases);e!=nil{panic(e)};var result [][]string
for _,c:=range cases{b,e:=hex.DecodeString(c.Raw);if e!=nil{panic(e)};s:=string(b);if c.Normalize{s=NormalizeNewlines(s)}
lines:=SplitAndTrim(s,"\\n");var row []string;for _,line:=range lines{row=append(row,hex.EncodeToString([]byte(line)))};result=append(result,row)}
if e:=json.NewEncoder(os.Stdout).Encode(result);e!=nil{panic(e)}}
'''
    with TemporaryDirectory() as tmp:
        path=Path(tmp)/'lines.go';path.write_text(program,encoding='utf-8')
        result=subprocess.run([go,'run',str(path)],input=json.dumps(cases),capture_output=True,text=True,check=True)
    observations=json.loads(result.stdout)
    for case,expected in zip(cases,observations):
        raw=bytes.fromhex(case['Raw'])
        try:text=raw.decode('utf-8');codec='utf-8'
        except UnicodeDecodeError:text=raw.decode('latin-1');codec='latin-1'
        actual=[line.strip().encode(codec).hex() for line in source_lines(text)]
        if expected and expected[-1]=='':expected=expected[:-1]
        assert expected==actual,(case,expected,actual)
    receipt={'referenceBlob':'a741eab79603480e04b31b126971a21dcec71e7c',
             'cases':len(cases),'actualCnsAndAirReaderVerified':True,'privateInputUsed':False}
    out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps(receipt,indent=2),encoding='utf-8')
    print(f'{len(cases)} pinned physical source-line cases; no private source')


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True)
    p.add_argument('--go',default='go');p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();run(a.source,a.go,a.out)
