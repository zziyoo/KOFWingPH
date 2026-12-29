"""F42 provisional probe. Host version override isolates the state owner's dialect; no device I/O."""
from reference_f31_sampling_air import main
C=r'''
func f42(){
  start:=n
  for flags:=0;flags<4;flags++ {for ver:=0;ver<2;ver++ {
    sys=&System{curRoundTime:90,winTeam:-1};sys.fightScreen.round.over_waittime=5
    roots:=[2]*Char{makeNamedRoot(0),makeNamedRoot(1)}
    roots[1].cmd=[]*CommandList{makeNamedRoot(1).cmd[0],roots[1].cmd[0]};roots[1].cmd[0].Buffer=roots[1].cmd[1].Buffer
    for s,c:=range roots{
      sys.chars[s]=[]*Char{c};c.info.constants=map[string]BytecodeValue{"input.pauseonhitpause":BytecodeValue(s)}
      c.info.mugenver[0]=ver;x:=&c.cmd[s].Get("edge-x")[0];x.buffer_hitpause=flags&1!=0;x.buffer_pauseend=flags&2!=0;x.maxbuftime=3
    }
    var last [2]bool;var left [2]int
    for tick:=0;tick<51;tick++{
      i:=tick%17;sys.supertime=0;sys.pausetime=0;sys.superendcmdbuftime=2;sys.pauseendcmdbuftime=2
      if i>=2&&i<=8{sys.pausetime=int32(9-i)};if i>=6&&i<=10{sys.supertime=int32(11-i)}
      for s,c:=range roots{c.keys[0]=(tick+s)%6<3||i==10;c.hitpaused=i==1||i==5||i==8||i==9
      c.superMovetime=int32((s+tick/17)%2);c.pauseMovetime=int32((s+1+tick/17)%2)}
      (&CharList{}).commandUpdate()
      for s,c:=range roots {
        hp:=c.hitpaused&&s==1;pe:=false
        if sys.supertime>0{pe=sys.supertime<=2&&c.superMovetime==0}else if sys.pausetime>0{pe=sys.pausetime<=2&&c.pauseMovetime==0}
        if left[s]>0&&!(hp&&flags&1!=0||pe&&flags&2!=0){left[s]--}
        if c.keys[0]&&!last[s]{w:=3;if flags==3&&(hp||pe){w++;if hp&&ver==0{w++}};if w>left[s]{left[s]=w}}
        last[s]=c.keys[0];x:=c.cmd[s].Get("edge-x")[0]
        ok(fmt.Sprintf("F42 flags=%d version=%d tick=%d seat=%d count=%d",flags,ver,tick,s,x.curbuftime),x.curbuftime==int32(left[s])&&c.commandByName("edge-x")== (left[s]>0))
      }
    }
  }}
  fmt.Printf("%d/%d F42 pinned clock observations\n",n-start,n-start)
}
'''
if __name__=='__main__':main(('f42',C),state_owner_version=True)
