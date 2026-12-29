"""Compile literal slices of pinned, public Ikemen Go reference methods with a minimal context.
No game assets. Exact method predicates and the KO flag-setting guard only, not a full native match.
Run with --source /path/to/Ikemen-GO/src and --go /path/to/go.
"""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse,hashlib,subprocess

def source(path,expected):
    data=path.read_bytes()
    if hashlib.sha1(f'blob {len(data)}\0'.encode()+data).hexdigest()!=expected:raise ValueError('Reference blob mismatch: '+path.name)
    return data.decode().splitlines()

def verdict(c,s,work,go):
    parts=['''package main
    import "fmt"
    const (FT_NotYet=iota;FT_KO;FT_TO;FT_DKO;FT_TODraw;SCF_ko)
    type Char struct{playerNo int;teamside int;flag bool};func(c *Char)scf(k int)bool{return c.flag}
    type System struct{winTeam,finishType,intro int;postMatchFlg bool;fightScreen struct {round struct{ctrl_time,over_waittime int}}};var sys System
    ''']
    for source,a,b in [(c,5568,5570),(c,5967,5972),(c,6612,6625),(s,1887,1903)]:
     parts.append('\n'.join(source[a-1:b])+'\n')
    parts+=['''func main(){
     n:=0; check:=func(t bool){if !t {panic("unexpected native predicate result")};n++}
     for _,out:=range []struct{team,cause int}{{-1,FT_NotYet},{0,FT_KO},{1,FT_KO},{0,FT_TO},{1,FT_TO},{-1,FT_DKO},{-1,FT_TODraw}} {
      sys.winTeam,sys.finishType=out.team,out.cause
      for slot:=0;slot<6;slot++ { side:=slot%2;c:=Char{playerNo:slot,teamside:side};
       check(c.win()==(side==out.team));check(c.lose()==(side!=out.team && out.team>=0))
       check(c.winKO()==(side==out.team && out.cause==FT_KO));check(c.winTime()==(side==out.team && out.cause==FT_TO))
       c.teamside=-1;check(!c.win()&&!c.lose()&&!c.winKO()&&!c.winTime())
       c.flag=false;check(c.alive());c.flag=true;check(!c.alive())
      }
     }
     sys.fightScreen.round.ctrl_time=3;sys.fightScreen.round.over_waittime=4
     for _,p:=range []struct{intro,cause,rs int;post bool}{{5,FT_NotYet,0,false},{4,FT_NotYet,1,false},{1,FT_NotYet,1,false},{0,FT_KO,2,false},{-1,FT_NotYet,2,false},{-1,FT_KO,3,false},{-4,FT_TO,3,false},{-5,FT_KO,4,false},{-5,FT_TO,0,true}}{
      sys.intro,sys.finishType,sys.postMatchFlg=p.intro,p.cause,p.post;check(int(sys.roundState())==p.rs)
     }
     fmt.Printf("%d public compiled outcome/round-state predicate assertions; no simulated match or private source\\n",n)
    }
    ''']
    path=work/'verdict.go';path.write_text(''.join(parts));subprocess.run([go,'run',str(path)],check=True)

def ko_guard(lines,work,go):
    a='''package main
    import "fmt"
    const (SCF_ko=iota; GSF_globalnoko; ASF_noko; ASF_noguardko)
    type Char struct{ life int; flag,hitpause,pauseBool,noko,noguardko bool; ghv struct{guarded bool} }
    type System struct{noko bool};var sys System;func (s *System) gsf(v int)bool{if v!=GSF_globalnoko{panic(v)};return s.noko}
    func (c *Char) hitPause()bool{return c.hitpause};func(c *Char)scf(v int)bool{if v!=SCF_ko{panic(v)};return c.flag}
    func (c *Char) setSCF(v int){if v!=SCF_ko{panic(v)};c.flag=true}
    func (c *Char) asf(v int)bool{switch v{case ASF_noko:return c.noko;case ASF_noguardko:return c.noguardko};panic(v)}
    '''
    # Extract only guard evaluation and flag effect. No audio, physics or other stage asserted.
    a+='\n'.join(lines[5567:5570])+'\nfunc(c *Char) finishKOGuard(){\n'+'\n'.join(lines[12714:12716])+ '\n'+lines[12729]+'\n'+ '\n'.join(lines[12736:12738])+'\n}\n'
    a+='''func main(){
     n:=0
     for m:=0;m<128;m++{for _,life:=range []int{1,0,-1} { c:=Char{life:life,flag:m&1!=0,hitpause:m&2!=0,pauseBool:m&4!=0,noko:m&16!=0,noguardko:m&64!=0};
     sys.noko=m&8!=0;c.ghv.guarded=m&32!=0;old:=c.flag;c.finishKOGuard()
     expected:=old||life<=0 && m&30==0 && m&96!=96
     if c.flag!=expected{panic(m)};n++}}
     c:=Char{life:0,hitpause:true};sys.noko=false;c.finishKOGuard();if !c.alive(){panic("marked too early")};c.hitpause=false;c.finishKOGuard();if c.alive(){panic("later marker missing")}
     fmt.Printf("%d native KO flag conditional rows, plus real extracted guard across hitpause release: 0 HP remained Alive until later eligible finish. No matches or assets.\\n",n)
    }
    '''
    path=work/'marker.go';path.write_text(a);subprocess.run([go,'run',str(path)],check=True)

def order(c):
    # Actual engine guards; no claim about controller implementation outside these regions.
    run='\n'.join(c[12433:12470]); stages=['if !c.pauseBool','c.minus = -2','sb, ok := c.gi().states[-2]','c.minus = -1','c.stateChange2()','c.minus = 0','c.ss.sb.run(c)']
    seen=[];i=-1
    for value in stages:
        i=run.index(value,i+1);seen.append(i)
    if 'c.isPlayerType() || c.keyctrl[1]' not in run[seen[1]:seen[2]]:raise ValueError('unproved minus-two owner')
    print('Pinned actionRun orders eligible root -2 before -1, state entry and selected local state.',flush=True)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--source',type=Path,required=True);p.add_argument('--go',default='go')
    args=p.parse_args();c=source(args.source/'char.go','82c17cfd35a9a404979b97f0aa708b10a441e837')
    s=source(args.source/'system.go','3d1adce48d8ad64babb590fe865af41966612029')
    with TemporaryDirectory() as td:
        order(c);verdict(c,s,Path(td),args.go);ko_guard(c,Path(td),args.go)
