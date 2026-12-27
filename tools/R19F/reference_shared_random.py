"""Export actual pinned source RNG observations, including initial signed/zero seeds.
Only original seed fixtures and public engine methods; no character assets.
"""
import argparse
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from reference_winner_integer_clocks import source


def run(src,go,out):
    lines=source(src/'common.go','a741eab79603480e04b31b126971a21dcec71e7c')
    program='''package main
import("encoding/json";"fmt")
type System struct{randseed int32};var sys System
func Btoi(b bool)int32{if b{return 1};return 0}
'''+ '\n'.join(lines[24:45])+'''
type Draw struct{Seed int32;Value int32}
type Case struct{Initial int32;Draws []Draw}
func main(){var all []Case;for _,seed:=range []int32{1,0,-1,-2147483648,2147483647,997}{
 Srand(seed);c:=Case{Initial:seed};for i:=0;i<4096;i++{v:=Rand(0,999);c.Draws=append(c.Draws,Draw{sys.randseed,v})};all=append(all,c)}
 b,e:=json.Marshal(all);if e!=nil{panic(e)};fmt.Print(string(b))}
'''
    with TemporaryDirectory() as tmp:
        path=Path(tmp)/'rng.go';path.write_text(program,encoding='utf-8')
        result=subprocess.run([go,'run',str(path)],capture_output=True,text=True,check=True)
    cases=json.loads(result.stdout)
    body={'referenceBlob':'a741eab79603480e04b31b126971a21dcec71e7c','cases':cases}
    out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps(body),encoding='utf-8')
    print(f'{sum(len(c["Draws"]) for c in cases)} pinned shared source RNG observations')


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True)
    p.add_argument('--go',default='go');p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();run(a.source,a.go,a.out)
