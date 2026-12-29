"""Pinned command-list step: compare each sample with the contract used by F41."""
from reference_f31_sampling_air import main

CASES=r'''
func f41(){
    start:=n
    for width:=1;width<=7;width++ {
        sys=&System{curRoundTime:90,winTeam:-1}
        sys.fightScreen.round.over_waittime=5
        a,b:=makeNamedRoot(0),makeNamedRoot(1)
        b.cmd=[]*CommandList{makeNamedRoot(1).cmd[0],b.cmd[0]}
        b.cmd[0].Buffer=b.cmd[1].Buffer
        sys.chars[0]=[]*Char{a};sys.chars[1]=[]*Char{b}
        list:=&CharList{}
        for seat,root:=range []*Char{a,b}{
            root.info.constants=map[string]BytecodeValue{"input.pauseonhitpause":1}
            for _,name:=range []string{"x","a","y","b"}{
                c:=&root.cmd[seat].Get("edge-"+name)[0]
                c.maxbuftime=int32(width);c.buffer_hitpause=false;c.buffer_pauseend=false
            }
        }
        // Input acquisition is stubbed; the parser, input-time update, root Step,
        // pause classification, edge detection, buffering and query are from the pinned engine.
        var prev [2][4]bool
        var remains [2][4]int
        for tick:=0;tick<32;tick++{
            sys.supertime=0;sys.pausetime=0
            if tick>=5 && tick<=8{sys.supertime=2;sys.superendcmdbuftime=3}
            if tick>=8 && tick<=12{sys.pausetime=2;sys.pauseendcmdbuftime=3}
            for seat,root:=range []*Char{a,b}{
                root.hitpaused=(tick+seat)%7<3
                for j:=0;j<4;j++{
                    k:=(tick+seat*3+j)%17
                    root.keys[j]=(k==1 || k==4 || k>=7 && k<=14) && tick<23
                }
            }
            list.commandUpdate()
            for seat,root:=range []*Char{a,b}{
                for j,name:=range []string{"x","a","y","b"} {
                    down:=root.keys[j]
                    if remains[seat][j]>0{remains[seat][j]--}
                    if down && !prev[seat][j]{remains[seat][j]=width}
                    prev[seat][j]=down
                    c:=&root.cmd[seat].Get("edge-"+name)[0]
                    want:=remains[seat][j]>0
                    ok(fmt.Sprintf("F41 width=%d tick=%d seat=%d key=%s actual=%d expected=%d query=%v",width,tick,seat,name,c.curbuftime,remains[seat][j],root.commandByName("edge-"+name)),
                        c.curbuftime==int32(remains[seat][j]) && root.commandByName("edge-"+name)==want && root.commandByName("edge-"+name)==want)
                }
            }
        }
    }
    fmt.Printf("%d/%d F41 pinned bare-edge seat/clock observations; no OS/AI input\n",n-start,n-start)
}
'''
if __name__=='__main__':main(('f41',CASES))
