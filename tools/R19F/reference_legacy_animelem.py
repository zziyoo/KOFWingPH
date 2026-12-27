"""Pinned compiler comparison default; literal-token host, not a full engine match."""
import argparse
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
from reference_winner_integer_clocks import source
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.expressions import parse_expression


def run(src,go):
    cc=source(src/'compiler.go','d83faf938e32869c1da03ee37be7405e14140a58')
    cases=[{'Raw':op+str(n),'Op':op.strip() or '=','N':n} for op in ('','= ','!= ','< ','<= ','> ','>= ') for n in (-3,0,5)]
    program='''package main
import("strings";"strconv";"fmt";"encoding/json";"os")
type Error string;func(e Error)Error()string{return string(e)}
type Sys struct{ignoreMostErrors bool};var sys Sys
type OpCode int
const(OC_lt OpCode=iota;OC_gt;OC_le;OC_ge;OC_eq;OC_ne;OC_range_ii;OC_range_ie;OC_range_ei;OC_range_ee;OC_blnot)
type BytecodeExp struct{values []int32;ops []OpCode}
func(b *BytecodeExp)appendValue(v int32){b.values=append(b.values,v)}
func(b *BytecodeExp)append(o ...OpCode){b.ops=append(b.ops,o...)}
func BytecodeInt(n int32)int32{return n}
type CharCompiler struct{token string;reverseOrder bool}
func(c *CharCompiler)tokenizer(in *string)string{s:=strings.TrimSpace(*in);if s==""{*in="";return ""}
for _,op:=range []string{"<=",">=","!=","<",">","=","-","+"}{if strings.HasPrefix(s,op){*in=s[len(op):];return op}}
i:=0;for i<len(s)&&s[i]>='0'&&s[i]<='9'{i++};if i==0{i=1};*in=s[i:];return s[:i]}
func(c *CharCompiler)integer2(in *string)(int32,error){sign:=int64(1);if c.token=="-"||c.token=="+"{if c.token=="-"{sign=-1};c.token=c.tokenizer(in)}
n,e:=strconv.ParseInt(c.token,10,32);if e!=nil{return 0,e};c.token=c.tokenizer(in);return int32(sign*n),nil}
func(c *CharCompiler)intRange(in *string)(OpCode,OpCode,int32,int32,error){panic("range not in literal fixture")}
'''+ '\n'.join(cc[1041:1139])+'''
type Case struct{Raw,Op string;N int32}
func main(){var cases []Case;if e:=json.NewDecoder(os.Stdin).Decode(&cases);e!=nil{panic(e)}
ops:=map[OpCode]string{OC_lt:"<",OC_gt:">",OC_le:"<=",OC_ge:">=",OC_eq:"=",OC_ne:"!="}
for _,tc:=range cases{c:=CharCompiler{token:","};s:=tc.Raw;var out BytecodeExp
if e:=c.evaluateComparison(&out,&s,false);e!=nil{panic(e)}
if len(out.values)!=1||len(out.ops)!=1||out.values[0]!=tc.N||ops[out.ops[0]]!=tc.Op||c.token!=""{panic(fmt.Sprint(tc,out))}}
fmt.Print(len(cases))}
'''
    with TemporaryDirectory() as tmp:
        path=Path(tmp)/'legacy.go';path.write_text(program,encoding='utf-8')
        result=subprocess.run([go,'run',str(path)],input=json.dumps(cases),capture_output=True,text=True,check=True)
    assert int(result.stdout)==len(cases)
    for case in cases:
        node=parse_expression('AnimElem=7,'+case['Raw'])
        assert node.value==case['Op'] and int(node.args[1].value)==case['N']
    print(f'{len(cases)} pinned legacy comparison/default-operator cases; literal-token host, no private character')


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True);p.add_argument('--go',default='go')
    a=p.parse_args();run(a.source,a.go)
