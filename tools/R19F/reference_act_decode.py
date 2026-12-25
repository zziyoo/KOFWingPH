#!/usr/bin/env python3
"""Run pinned reference ACT decoding on tiny authored colors, not a renderer."""
import argparse
from pathlib import Path
import subprocess
import tempfile

from reference_helper_clock import PIN

BLOB='7db22faf80ebd5ca7a7fec528c5355628d578a2e'


def program(repo):
    key=f'{PIN}:src/image.go'
    def git(*args):
        return subprocess.check_output(['git','-C',str(repo),*args],text=True)
    if git('rev-parse',key).strip()!=BLOB:
        raise ValueError('wrong pinned public image.go Git blob')
    content=git('show',key).splitlines()
    return HEADER+'\n'.join(content[597:644])+'\n'+TESTS


HEADER = '''
package main
import ("fmt";"io";"os")
func OpenFile(path string)(*os.File,error){return os.Open(path)}
func chk(err error){if err!=nil{panic(err)}}
'''

TESTS = '''
func ok(label string,b bool){if !b{panic(label)};fmt.Println("PASS",label)}
func main(){
 raw:=make([]byte,768)
 raw[0]=23;raw[1]=47;raw[2]=71
 raw[765]=7;raw[766]=13;raw[767]=19
 path:=os.Args[1]
 chk(os.WriteFile(path,raw,0600))
 p,err:=readActPalette(path);chk(err)
 ok("256 colors allocated",len(p)==256)
 ok("first stored RGB triplet maps to index 255",p[255]==0xff472f17)
 ok("last stored triplet maps to transparent index zero",p[0]==0x00130d07)
 chk(os.WriteFile(path,append(raw,0,0,0,4),0600))
 p2,err:=readActPalette(path);chk(err)
 ok("ACT footer does not change colors or transparency",p2[255]==p[255] && p2[0]==p[0])
 fmt.Println("4/4 native ACT decode expectations met")
}
'''

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('repo',type=Path)
    parser.add_argument('--go',default='go')
    args=parser.parse_args()
    with tempfile.TemporaryDirectory() as temp:
        p=Path(temp)/'act_probe.go'
        p.write_text(program(args.repo),encoding='utf-8')
        subprocess.run([args.go,'run',str(p),str(Path(temp)/'authored.act')],check=True)
