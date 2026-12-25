"""The pinned command-sampling harness; real command update/read, authored root inputs."""
from reference_f31_sampling_air import main

CASES=r'''
func f40(){
    start:=n
    sys=&System{curRoundTime:90,winTeam:-1}
    sys.fightScreen.round.over_waittime=5
    a,b:=makeNamedRoot(0),makeNamedRoot(1)
    // Each seat has its own list. Root commandUpdate steps each list entry in c.cmd;
    // the second seat's external command-set index must not alias its own set.
    b.cmd=[]*CommandList{makeNamedRoot(1).cmd[0],b.cmd[0]}
    b.cmd[0].Buffer=b.cmd[1].Buffer
    sys.chars[0]=[]*Char{a};sys.chars[1]=[]*Char{b}
    cl:=&CharList{}
    for seat,root:=range []*Char{a,b}{
        root.info.constants=map[string]BytecodeValue{"input.pauseonhitpause":1}
        root.keys=[4]bool{}
        set:=root.cmd[seat]
        unbuf:=&set.Get("held-a")[0]
        unbuf.buffer_hitpause=false;unbuf.buffer_pauseend=false
        ok("F40 actual source one-step held kick",unbuf.maxbuftime==1&&unbuf.maxtime==1)
        for _,sample:=range []bool{false,true,true,false,true}{root.keys[1]=sample;cl.commandUpdate()
            ok("F40 native own sample, no opposite input",root.commandByName("held-a")==sample&& !sys.chars[1-seat][0].commandByName("held-a"))}
        root.hitpaused=true;cl.commandUpdate();root.keys[1]=false;root.hitpaused=false;cl.commandUpdate()
        ok("F40 explicit no-hitpause-buffer releases on first open sample",!root.commandByName("held-a"))
        root.keys[1]=true;sys.supertime=1;sys.superendcmdbuftime=1;cl.commandUpdate()
        sys.supertime=0;root.keys[1]=false;cl.commandUpdate()
        ok("F40 explicit no-pauseend-buffer leaves no super carry",!root.commandByName("held-a"))
        // Same source command can have a different result despite identical physical release.
        unbuf.buffer_hitpause=true;unbuf.buffer_pauseend=true
        root.keys[1]=true;root.hitpaused=true;cl.commandUpdate()
        root.keys[1]=false;root.hitpaused=false;cl.commandUpdate()
        ok("F40 buffered control actually persists on neutral; raw level would be incorrect",root.commandByName("held-a"))
        cl.commandUpdate();ok("F40 buffered control eventually expires",!root.commandByName("held-a"))
    }
    fmt.Printf("%d/%d F40 native root hold/seat/freeze cases; OS acquisition stubbed\n",n-start,n-start)
}
'''
if __name__=='__main__':main(('f40',CASES))
