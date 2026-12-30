using System.Security.Cryptography;
using System.IO.Compression;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static partial class WallCases
{
    private sealed record Route(int Hold,int Back,int Button,int? PeerHold=null,int[]? Later=null,int Advance=-1)
    {
        internal bool Press(int t)=>t==Button || Later?.Contains(t)==true;
    }
    private static readonly Dictionary<string,Route> Cases=new()
    {
        ["pin"]=new(320,0,930),["stop"]=new(210,0,888),["short"]=new(177,0,888),
        ["leave"]=new(210,5,888),["far"]=new(210,9,888),["edge"]=new(210,14,888),
        ["miss"]=new(210,15,888),["away"]=new(210,20,888)
    };

    private static readonly Dictionary<string,Route> SplitCases=new()
    {
        ["brake"]=new(177,6,888,174),["near"]=new(179,6,888,172),
        ["far"]=new(178,6,888,173),["repin"]=new(177,6,888,175),
        ["touch"]=new(177,13,888,174),["whiff"]=new(177,14,888,174),
        ["stop"]=new(177,0,888,174),["stride"]=new(178,6,888,174),
        ["free"]=new(176,6,888,175),["early"]=new(180,6,888,171)
    };

    private static readonly Dictionary<string,Route> LateCases=new()
    {
        ["free"]=new(176,6,888,175),
        ["repeat"]=new(176,6,888,175,[913]),
        ["slide"]=new(175,0,888,174,[914]),
        ["reach"]=new(177,7,888,172,[914]),
        ["edge"]=new(176,9,888,172,[914]),
        ["delay"]=new(175,0,888,172,[915]),
        ["cut"]=new(174,6,888,172,[914]),
        ["expire"]=new(173,7,888,172,[915]),
        ["away"]=new(175,13,888,173,[914]),
        ["miss"]=new(176,14,888,175),
        ["chain"]=new(175,0,820,174,[850,880,913]),
        ["series"]=new(174,6,840,173,[876,913]),
        ["locked"]=new(176,6,888,175,[903]),
        ["recovering"]=new(176,6,888,175,[911])
    };

    private static readonly Dictionary<string,Route> OverlapCases=new()
    {
        ["recovering"]=new(176,6,888,175,[911]),
        ["same"]=new(176,6,888,175,[912]),
        ["edge"]=new(176,6,888,175,[910]),
        ["near"]=new(175,0,888,174,[911]),
        ["far"]=new(177,7,888,172,[911]),
        ["slide"]=new(175,0,888,172,[912]),
        ["whiff"]=new(175,13,888,173,[911]),
        ["late-miss"]=new(175,13,888,173,[912]),
        ["repeated"]=new(175,0,820,174,[843,866,889]),
        ["mixed"]=new(174,6,840,173,[864,887]),
        ["early-hit"]=new(175,0,888,174,[910]),
        ["early-miss"]=new(175,13,888,173,[910]),
        ["locked"]=new(176,6,888,175,[903]),
        ["unlock"]=new(176,6,888,175,[904]),
        ["first"]=new(176,6,888,175,[905]),
        ["before"]=new(176,6,888,175,[909])
    };

    private static readonly Dictionary<string,Route> InterruptCases=new()
    {
        ["first"]=OverlapCases["first"],["before"]=OverlapCases["before"],
        ["wrap"]=new(176,6,888,175,[906]),["switch"]=new(176,6,888,175,[907]),
        ["brake"]=new(176,6,888,175,[908]),["near"]=new(175,0,888,174,[905]),
        ["near-end"]=new(175,0,888,174,[909]),["far"]=new(177,7,888,172,[905]),
        ["gap"]=new(175,13,888,173,[905]),["gap-end"]=new(175,13,888,173,[909]),
        ["chain"]=new(175,0,820,174,[837,854,871]),["mixed"]=new(174,6,840,173,[859,878]),
        ["locked"]=OverlapCases["locked"],["unlock"]=OverlapCases["unlock"],
        ["outside"]=new(176,6,820,175,[837,854,871])
    };

    private static readonly Dictionary<string,Route> WhiffCases=new()
    {
        ["outside"]=InterruptCases["outside"],
        ["four-hit"]=new(175,1,820,174,[837,854,871]),
        ["four-end"]=new(175,1,820,174,[837,854,875]),
        ["edge-hit"]=new(176,7,820,172,[837,854]),
        ["edge-miss"]=new(175,7,820,172,[837,854]),
        ["end-hit"]=new(176,7,820,172,[837,858]),
        ["end-miss"]=new(175,7,820,172,[837,858]),
        ["phase0"]=new(175,2,820,174,[837,854,871]),
        ["phase1"]=new(175,2,820,174,[837,854,872]),
        ["phase2"]=new(175,2,820,174,[837,854,873]),
        ["phase3"]=new(175,2,820,174,[837,854,874]),
        ["phase4"]=new(175,2,820,174,[837,854,875])
    };

    private static Route Fresh(int steps,int other,int advance,int samples)=>
        new(steps,0,494,other,[advance+samples],advance);
    private static Route Restart(int back,int advance,int samples)=>
        new(176,back,820,175,[advance+samples],advance);

    private static readonly Dictionary<string,Route> AfterCases=new()
    {
        ["fresh"]=Fresh(50,61,518,1),["fresh-step"]=Fresh(50,61,519,2),
        ["short"]=Fresh(49,60,518,3),["long"]=Fresh(49,60,518,4),
        ["far"]=Fresh(50,61,520,8),["close"]=Fresh(50,61,520,9),
        ["inside"]=Fresh(50,61,520,10),
        ["wall"]=Restart(14,829,1),["wall-wide"]=Restart(16,829,1),
        ["wall-short"]=Restart(16,830,2),["wall-long"]=Restart(16,830,3),
        ["wall-far"]=Restart(14,832,7),["wall-close"]=Restart(14,832,8),
        ["wall-late"]=Restart(17,846,4),
        ["early"]=Fresh(50,61,502,1),["command"]=Fresh(50,61,517,1)
    };

    private static readonly Dictionary<string,Route> RestartCases=new()
    {
        ["restart"]=Fresh(50,61,517,1),["one-before"]=Fresh(50,61,516,1),["one-after"]=Fresh(50,61,518,1),
        ["first"]=Fresh(50,61,505,1),["middle"]=Fresh(50,61,510,1),
        ["miss"]=Fresh(49,60,515,3),["stride"]=Fresh(49,60,514,4),
        ["far"]=Fresh(50,61,510,8),["near"]=Fresh(50,61,509,9),
        ["earliest"]=Fresh(50,61,503,1),["guard"]=Fresh(50,61,504,1),
        ["locked"]=Fresh(50,61,502,1),["back"]=Fresh(50,61,517,1),
        ["changed"]=Fresh(50,61,517,2),["repeat"]=Fresh(50,61,515,3)
    };

    private static IEnumerable<string> Lines(string path)
    {
        if(File.Exists(path))return File.ReadLines(path);
        using var gzip=new GZipStream(File.OpenRead(path+".gz"),CompressionMode.Decompress);
        using var reader=new StreamReader(gzip);
        return reader.ReadToEnd().Split('\n');
    }

    internal static void Run(string folder,Func<int,bool,BattleSimulation> load,
        Func<string,int,int,FrameInput> opening,Dictionary<int,int[]>[] air,Func<int[],int,int> elem,
        Func<InputBits,int> code,Func<BattleState,Func<SourceActualNeutralFrame,SourceActualNeutralFrame>,
        Func<SourcePublicCast,SourcePublicCast>?,BattleState> alter,bool partialWall,bool lateWall,bool overlap,bool interrupt,bool whiff,bool afterWhiff,bool restart,
        Func<int,bool,int,BattleSimulation>? stock)
    {
        int steps=0,negatives=0,pushes=0,hits=0,misses=0,paid=0;
        long draws=0;
        int shared=0,limited=0,pinned=0,excluded=0,prefix=0;
        bool reentry=stock!=null;
        var matrix=reentry?ReentryCases:restart?RestartCases:afterWhiff?AfterCases:whiff?WhiffCases:interrupt?InterruptCases:overlap?OverlapCases:lateWall?LateCases:partialWall?SplitCases:Cases;
        foreach(var name in matrix.Keys)
        for(int seat=0;seat<2;seat++)
        {
            var route=matrix[name];
            var forward=seat==0?InputBits.Right:InputBits.Left;
            var back=seat==0?InputBits.Left:InputBits.Right;
            int stop=602+route.Hold,leave=stop+8;
            int peerStop=602+(route.PeerHold??route.Hold);
            bool openFloor=afterWhiff && route.Back==0;
            int? refused=reentry?null:restart?name switch
                {
                    "locked" or "back"=>route.Advance,"changed" or "repeat"=>route.Advance+1,_=>(int?)null
                }:afterWhiff?name switch
                {
                    "early"=>route.Advance,"command"=>route.Later![0],_=>(int?)null
                }:whiff?null:interrupt?name switch
                {
                    "locked" or "unlock"=>route.Later![0],
                    "outside"=>route.Later![^1]+2,
                    _=>(int?)null
                }:overlap?(name is "locked" or "unlock" or "first" or "before"?route.Later![0]:null):
                lateWall?(name is "locked" or "recovering"?route.Later![0]:null):
                partialWall?name switch{"free"=>stop,"early"=>peerStop,_=>(int?)null}:null;
            FrameInput Keys(int t)
            {
                if(afterWhiff && t>=route.Advance)
                {
                    var action=reentry?RepeatEdge(name,route.Advance,t,forward,back):NewEdge(name,route,t,forward,back);
                    return new(t,seat==0?action:0,seat==0?0:action);
                }
                if(openFloor && t>=386)
                {
                    var walk=t<386+route.Hold || t is 480 or 493?forward:
                        t is >=481 and <493?back:route.Press(t)?InputBits.LightPunch:0;
                    var approach=t>=493-route.PeerHold!.Value && t<493?back:0;
                    return new(t,seat==0?walk:approach,seat==0?approach:walk);
                }
                if(t<535)return opening("near",t,seat);
                var moving=t>=602 && t<stop;
                var owner=moving?forward:t>=leave && t<leave+route.Back?back:
                    route.Press(t)?InputBits.LightPunch:0;
                var peer=moving && t<peerStop?forward:t==590?InputBits.Down|InputBits.LightPunch:0;
                return new(t,seat==0?owner:peer,seat==0?peer:owner);
            }
            int tick=0;
            void Check(bool ok,string label)
            {
                if(!ok)throw new InvalidDataException(label);
            }
            void Reject(Action action)
            {
                try{action();}
                catch(ArgumentException){negatives++;return;}
                throw new InvalidDataException("Missing wall rejection");
            }
            try
            {
                var old=load(seat,false);
                var start=old.CreatePublicOpeningStart(-60,60,1);
                int edge=afterWhiff?route.Advance:whiff?route.Later![^1]+2:overlap?route.Later![0]:lateWall?stop:partialWall?peerStop:590;
                int boundary=reentry?edge+1:restart?refused??(name is "earliest" or "guard"?edge:route.Later![0]):edge;
                for(;tick<boundary;tick++)start=old.Step(start,Keys(tick)).State;
                bool control=whiff && name is "four-hit" or "four-end" or "edge-hit" or "end-hit";
                if(restart && name=="one-after")
                {
                    var prior=old.Step(start,Keys(tick)).State;
                    Check(prior.Fighter(seat).SourceActualNeutralHost!.Root.State==200,"lost later input");
                    Console.WriteLine($"CONTROL {name} seat{seat} prior accepts at t{tick}");
                }
                else if(control)
                {
                    var prior=old.Step(start,Keys(tick));
                    Check(prior.SourceContactWrites!.Single().Kind=="touch","lost earlier direct impact");
                    Console.WriteLine($"CONTROL {name} seat{seat} prior touches at t{tick}");
                }
                else
                {
                    if(whiff)
                    {
                        try
                        {
                            old.Step(start,Keys(tick));
                            throw new InvalidDataException("Prior published a miss during recovery");
                        }
                        catch(ArgumentException e) when(e.Message=="Unproved active miss during recovery."){negatives++;}
                    }
                    else if(reentry)
                    {
                        try{old.Step(start,Keys(tick));throw new InvalidDataException("Missing prior turn rejection");}
                        catch(ArgumentException e) when(e.Message=="Unproved follow-up to miss."){negatives++;}
                    }
                    else if(restart && refused==null && boundary!=edge)
                    {
                        try
                        {
                            old.Step(start,Keys(tick));
                            throw new InvalidDataException("Missing prior command rejection");
                        }
                        catch(ArgumentException e) when(e.Message=="Unresolved opposing direction in command window.")
                        {negatives++;}
                    }
                    else Reject(()=>old.Step(start,Keys(tick)));
                    Console.WriteLine($"RED {name} seat{seat} prior rejects at t{tick}{(reentry?" stock1000":"")}");
                }
                int power=name.StartsWith("below")?1999:1000;
                var sim=stock?.Invoke(seat,true,power)??load(seat,true);
                var frozen=stock?.Invoke(seat,true,power)??load(seat,true);
                var s=sim.CreatePublicOpeningStart(-60,60,1);
                var live=new BattleSession(s,simulation:sim);
                Reject(()=>old.Step(s,Keys(0)));
                var log=Lines(Path.Combine(folder,$"{name}-{seat}.log"))
                    .Select(line=>line.Split(' ')).Where(r=>r.Length>2 && int.TryParse(r[1],out _))
                    .ToLookup(r=>(r[0],int.Parse(r[1])));
                var rng=new SourceRandomFrame(SourceRandomState.Begin(1));
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                int end=refused??(openFloor?700:940);
                for(tick=0;tick<end;tick++)
                {
                    int t=tick;
                    var keys=Keys(t);
                    var row=log[("STEP",t)].Single();
                    Check(int.Parse(row[2])==code(seat==0?keys.Player1:keys.Player2) &&
                        int.Parse(row[3])==code(seat==0?keys.Player2:keys.Player1),"physical keys");
                    if(reentry && name=="repeat" && (t==edge || t==edge+2))
                    {
                        // Share the entire legal prefix. Only the current edge differs.
                        foreach(string variant in t==edge?new[]{"reverse"}:new[]{"incomplete","hold"})
                        {
                            var input=RepeatEdge(variant,edge,t,forward,back);
                            var key=new FrameInput(t,seat==0?input:0,seat==1?input:0);
                            var sample=Lines(Path.Combine(folder,$"{variant}-{seat}.log"))
                                .Single(line=>line.StartsWith($"STEP {t} ")).Split(' ');
                            Check(int.Parse(sample[2])==code(input) && sample[3]=="0","invalid counterexample");
                            Reject(()=>sim.Step(s,key));
                            Reject(()=>frozen.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),key));
                        }
                    }
                    if(afterWhiff && t>edge && t<=route.Later![0]+1)
                    {
                        var cast=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
                        var seq=cast.Chain!.Sequence!;
                        var walk=seq.WhiffWalk!;
                        void Invalid(SourceNormalSequence changed)=>Reject(()=>sim.Step(alter(s,f=>f,
                            c=>c with{Chain=c.Chain! with{Sequence=changed}}),keys));
                        Invalid(seq with{CanAfterWhiff=false});
                        if(restart)
                        {
                            Invalid(seq with{CanBufferRestart=false});
                            Reject(()=>sim.Step(alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                Attempt=c.Chain!.Attempt! with{Turn=c.Chain.Attempt!.Turn+1}}}),keys));
                            if(!reentry || t!=edge+1)Reject(()=>sim.Step(s,new(t,seat==0?back:0,seat==1?back:0)));
                            if(reentry)
                            {
                                Invalid(seq with{CanReenter=false});
                                Invalid(seq with{WhiffWalk=walk with{Reverse=t}});
                                if(t>edge+1)Invalid(seq with{WhiffWalk=walk with{Reverse=null}});
                                if(t==edge+2)Reject(()=>sim.Step(s,new(t,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0)));
                                if(t==edge+3)Reject(()=>sim.Step(s,new(t,seat==0?forward:0,seat==1?forward:0)));
                                if(t==edge+4)Invalid(seq with{Last=seq.Last! with{Motion=seq.Last!.Motion! with{Command=null}}});
                            }
                        }
                        Invalid(seq with{WhiffWalk=walk with{Start=walk.Start+1}});
                        Invalid(seq with{WhiffWalk=walk with{Press=t}});
                        Reject(()=>sim.Step(alter(s,f=>f with{PositionX=f.PositionX^1u},null),keys));
                        Reject(()=>sim.Step(s,new(t,back,forward)));
                        if(t==route.Later[0])
                        {
                            Reject(()=>sim.Step(s,FrameInput.Empty(t)));
                            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.LightPunch)));
                        }
                    }
                    if(!afterWhiff && t>590)
                    {
                        var seq=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!;
                        var w=seq.Wall!;
                        void Invalid(SourceNormalSequence changed)=>Reject(()=>sim.Step(alter(s,f=>f,
                            c=>c with{Chain=c.Chain! with{Sequence=changed}}),keys));
                        FrameInput Input(InputBits k,InputBits p=0)=>new(t,seat==0?k:p,seat==0?p:k);
                        if(whiff && !control && t>=edge && t<=edge+4)
                        {
                            Invalid(seq with{CanReactionWhiff=false});
                            if(s.Fighter(1-seat).SourceActualNeutralHost!.Root.Hit is {Paid:true} prior)
                            {
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{AirTime=f.AirTime+1},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{Hit=prior with{Paid=false}},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f with{Session=f.Session!.Append(prior).ToArray()},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f.Attack==null?f:f with{Attack=f.Attack with{HitDefActive=false}},null),keys));
                                Reject(()=>sim.Step(s,Input(InputBits.LightPunch)));
                            }
                        }
                        if(interrupt)
                        {
                            var incoming=s.Fighter(1-seat).SourceActualNeutralHost!.Root.Hit;
                            if(route.Later!.Contains(t))
                            {
                                Invalid(seq with{CanInterruptReaction=false});
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{VelocityX=0},null),keys));
                            }
                            if(incoming is {Origin.RehitFrom:not null,Paid:false})
                            {
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{PreviousState=0},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{VelocityX=f.VelocityX^1u},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{Hit=f.Hit with{
                                    Origin=f.Hit.Origin! with{RehitFrom=null}}},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{Hit=f.Hit with{Paid=true}},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f with{Session=f.Session!.SkipLast(1).ToArray()},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f with{Session=f.Session!.Append(f.Session!.Last()).ToArray()},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f with{Session=f.Session!.Select(h=>
                                    h.Boundary.Frame==incoming.Origin.RehitFrom?h with{Paid=false}:h).ToArray()},null),keys));
                            }
                        }
                        if(overlap && route.Later!.Contains(t))
                        {
                            Invalid(seq with{CanRecoveryOverlap=false});
                            Reject(()=>sim.Step(s,Input(InputBits.LightPunch,forward)));
                            Reject(()=>sim.Step(s,Input(InputBits.LightPunch|back)));
                            Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{Hit=f.Hit with{Paid=false}},null),keys));
                            Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{Hit=f.Hit with{
                                Clock=f.Hit.Clock with{Hit=f.Hit.Clock.Hit+1}}},null),keys));
                        }
                        if(overlap && route.Later!.Contains(t-1))
                        {
                            var selection=seq.Last!;
                            Invalid(seq with{Last=selection with{RecoveringFrom=null,IdleAirTime=1}});
                            Invalid(seq with{Last=selection with{RecoveringFrom=selection.RecoveringFrom+1}});
                            Reject(()=>sim.Step(s,Input(InputBits.LightPunch)));
                        }
                        if(lateWall && t==591)Invalid(seq with{CanLateWall=false});
                        if(lateWall && t>=route.Button)
                        {
                            var target=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
                            if(target.Hit is {} hit && hit.Clock.ActiveTicks==hit.Origin!.InitialFreeze)
                            {
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{Hit=f.Hit with{Paid=false}},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f with{ContactFreeze=1}:f,null),keys));
                            }
                            if(target.Hit is {Clock.Reaction.State:5001,Clock.Reaction.Time:1 or 2})
                            {
                                Reject(()=>sim.Step(alter(s,f=>f with{PositionX=f.PositionX^1u},null),keys));
                                Reject(()=>sim.Step(alter(s,f=>f.Hit==null?f:f with{VelocityX=f.VelocityX^1u},null),keys));
                                Reject(()=>sim.Step(s,Input(InputBits.LightPunch)));
                            }
                            if(route.Later?.Contains(t-1)==true)
                            {
                                var last=seq.Last!;
                                Invalid(seq with{Last=last with{Motion=last.Motion! with{Time=last.Motion.Time+1}}});
                                Invalid(seq with{Last=last with{Earlier=last.Earlier!.Earlier}});
                            }
                        }
                        if(t==591)
                        {
                            Invalid(seq with{CanWallWalk=false});
                            Invalid(seq with{Wall=w with{Chord=w.Chord-1}});
                            Reject(()=>sim.Step(s,Input(forward,forward)));
                        }
                        if(t==602)Reject(()=>sim.Step(s,Input(0,forward)));
                        if(partialWall && t==peerStop+1)
                        {
                            Invalid(seq with{CanPartialWall=false});
                            Invalid(seq with{Wall=w with{PeerStop=null}});
                            Invalid(seq with{Wall=w with{PeerStop=peerStop-1}});
                            Reject(()=>sim.Step(s,Input(forward,forward)));
                        }
                        if(partialWall && t==stop)
                        {
                            Reject(()=>sim.Step(s,Input(0,forward)));
                            if(!lateWall && name is ("repin" or "stride" or "near"))
                                Reject(()=>sim.Step(s,Input(forward)));
                        }
                        if(!partialWall && t==777)Reject(()=>sim.Step(s,FrameInput.Empty(t)));
                        if(partialWall?seq.Push!=null:t==779 || t==stop+1)
                        {
                            Invalid(seq with{Push=null});
                            Invalid(seq with{Push=seq.Push! with{Left=seq.Push.Left^1u}});
                            // After many pinned ticks distinct legal approach lengths
                            // can converge. Check the one-tick offset at first contact.
                            if(!partialWall && t==779)Invalid(seq with{Wall=w with{Start=w.Start+1}});
                            Invalid(seq with{Wall=w with{Start=w.Chord+1}});
                            if(t==stop+1)Invalid(seq with{Wall=w with{Stop=w.Stop-1}});
                            if(partialWall)
                            {
                                Invalid(seq with{Push=seq.Push with{Overlap=seq.Push.Overlap^1u}});
                                Invalid(seq with{Wall=w with{PeerStop=peerStop+1}});
                            }
                        }
                        if(t==stop && route.Hold==320)Reject(()=>sim.Step(s,Input(forward,forward)));
                        if(t==stop+7 || t==route.Button+1)Reject(()=>sim.Step(s,Input(InputBits.LightPunch)));
                        if(t==leave+route.Back && route.Back==20)Reject(()=>sim.Step(s,Input(back)));
                        if(t==route.Button+1)
                            Invalid(seq with{Last=seq.Last! with{AttackerX=seq.Last.AttackerX^1u}});
                    }
                    var targetBefore=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
                    var before=BattleCheckpoint.Write(s);
                    if(afterWhiff?t==edge+1:lateWall && t==route.Button+3 && log[("AIR",t-1)].Any())
                    {
                        var text=System.Text.Encoding.UTF8.GetString(before);
                        var schema=reentry?"Q235/C/Reentry":restart?"Q233/C/BufferRestart":afterWhiff?"Q231/C/AfterWhiff":whiff?"Q229/C/ReactionWhiff":interrupt?"Q227/C/InterruptReaction":overlap?"Q225/C/RecoveryOverlap":"Q223/C/LateWall";
                        Check(text.Contains(schema),"missing checkpoint schema");
                        try
                        {
                            BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(
                                text.Replace(schema,reentry?"Q233/C/BufferRestart":restart?"Q231/C/AfterWhiff":afterWhiff?"Q229/C/ReactionWhiff":whiff?"Q227/C/InterruptReaction":interrupt?"Q225/C/RecoveryOverlap":overlap?"Q223/C/LateWall":"Q221/C/PartialWall")));
                            throw new InvalidDataException("wrong checkpoint schema accepted");
                        }
                        catch(System.Text.Json.JsonException){negatives++;}
                    }
                    live.StepExact(1,_=>keys);
                    var result=live.LastCommittedStep!;
                    var replay=frozen.Step(BattleCheckpoint.Read(before),keys);
                    var after=BattleCheckpoint.Write(result.State);
                    Check(live.CurrentState==result.State && live.Scheduler.TotalSteps==t+1 &&
                        after.SequenceEqual(BattleCheckpoint.Write(replay.State)) &&
                        result.Events.SequenceEqual(replay.Events) &&
                        result.PublicOpeningRequests!.SequenceEqual(replay.PublicOpeningRequests!) &&
                        before.SequenceEqual(BattleCheckpoint.Write(s)),"commit or replay");
                    digest.AppendData(after);
                    s=result.State;
                    steps++;
                    for(int role=0;role<2;role++)
                    {
                        var f=s.Fighter(role==0?seat:1-seat);
                        var h=f.SourceActualNeutralHost!;
                        var root=h.Root;
                        var parts=row[8+role].Split(':');
                        var times=air[role][root.State==191?191:root.Animation];
                        bool ctrl=h.PublicRound!.Countdown==0 && root.State is 0 or 10 or 12 or 20;
                        var view=$"{root.State}/{root.PreviousState}/{root.Time}/{root.Animation}/{(ctrl?"true":"false")}/{root.PositionX:x8}/{root.VelocityX:x8}/{f.Health}/{root.Power}/{f.HitstopRemainingFrames}/{root.Facing}/{elem(times,root.AirTime)}/{elem(times,root.AirTime-1)}";
                        Check(view==parts[0],$"role {role} {view} expected {parts[0]}");
                        Check(parts[1]==string.Concat(root.Variables.Select((v,j)=>v==0?"":$"{j}={v},")),"bank");
                    }
                    var sequence=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence;
                    var nativePush=log[("PUSH",t)].Select(r=>r[2]);
                    if(sequence?.Push is {} q && t>=590)
                    {
                        uint X(int id)=>s.Fighter(id).SourceActualNeutralHost!.Root.PositionX;
                        Check(nativePush.Single()==$"56/57/{q.Left:x8}/{q.Right:x8}/{q.Overlap:x8}/{X(0):x8}/{X(1):x8}/0.5/0.5/100/100","push order");
                        pushes++;
                        if(partialWall)
                        {
                            float room=600-Math.Abs(BitConverter.UInt32BitsToSingle(seat==0?q.Right:q.Left));
                            float half=.5f*BitConverter.UInt32BitsToSingle(q.Overlap);
                            if(room==0)pinned++;
                            else if(room+.0001f<half)limited++;
                            else shared++;
                        }
                    }
                    else if(t>=590)Check(!nativePush.Any(),"missing push");
                    if(afterWhiff && t>=route.Button)
                    {
                        var root=s.Fighter(seat).SourceActualNeutralHost!.Root;
                        var peer=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
                        int next=route.Later![0];
                        int baseline=openFloor?0:1;
                        if(t<next+2)Check(peer.Hit==null && (root.Session?.Count??0)==baseline &&
                            root.Signals!.MoveHit==0 && !result.SourceContactWrites!.Any(),"hit recorded on a miss");
                        if(t==route.Button+8)Check(root is {State:0,PreviousState:200,Time:1,Attack:null},
                            "incomplete whiff");
                        if(t>=edge && t<next)Check(root.State==20 && root.Time==t-edge+1 &&
                            sequence!.WhiffWalk==new SourceWhiffWalk(edge){Reverse=reentry && t>edge?edge+1:null},"bad approach sample");
                        if(t==next)
                        {
                            var choice=sequence!.Last!;
                            Check(sequence.WhiffWalk==new SourceWhiffWalk(edge,next){Reverse=reentry?edge+1:null} &&
                                choice.Earlier!.Frame==route.Button && choice.RecoveringFrom==null &&
                                choice.Motion is {} walk && walk.Command==(reentry?"Orochinagi":null) &&
                                (!reentry || walk.Back==edge+1 && root.Power==power-1000 &&
                                 root.PrecedingHelper is {ActorId:58,Payment.Paid:true} && choice.State==200) && walk.Forward==t-1 && walk.Time==t-edge &&
                                root.Attack?.EntryFrame==t && root.PreviousState==0 && root.Time==1 &&
                                root.VelocityX==0 && choice.AttackerX==root.PositionX && choice.DefenderX==peer.PositionX &&
                                log[("CHOICE",t)].Single()[2]==$"{seat+56}/{choice.State}/{root.Power}",
                                "unverified fresh X");
                        }
                        if(log[("AIR",t)].Any())
                        {
                            var hit=peer.Hit!;
                            var impact=log[("AIR",t)].Single()[2].Split('/');
                            Check(t==next+2 && !hit.Paid && hit.Origin is {RehitFrom:null,Interrupted:false} &&
                                peer.PreviousState==0 && peer.State==5000 && hit.Boundary.Frame==t &&
                                impact[2]==$"{BitConverter.SingleToUInt32Bits(hit.Boundary.OverlapX):x8}" &&
                                impact[3]==$"{BitConverter.SingleToUInt32Bits(hit.Boundary.OverlapY):x8}",
                                "wrong post-miss impact");
                        }
                        var ledger=log[("LEDGER",t)].Single();
                        var sender=ledger[2].Split('/');
                        var receiver=ledger[3].Split('/');
                        Check(peer.Signals!.ReceivedHits==int.Parse(receiver[11]),"unexpected combo after miss");
                        if(root.Attack!=null)Check(root.Signals!.MoveHit==int.Parse(sender[1]) &&
                            root.Signals.TargetSeat==(sender[6]=="1"?1-seat:-1) &&
                            peer.Signals.TargetedBySeat==(receiver[8]=="1"?seat:-1),"stale target");
                        if(peer.Hit is {} h && !h.Clock.Reaction.TerminalRequested)
                            Check(receiver[10]==(h.Paid?0:h.Damage).ToString() &&
                                h.Clock.Shake==int.Parse(receiver[12]) && h.Clock.Hit==int.Parse(receiver[13]),"impact clocks");
                    }
                    if(!afterWhiff && route.Press(t))
                    {
                        var choice=sequence!.Last!;
                        var gap=log[("RANGE",t)].Single()[2].Split('/');
                        Check(choice.Frame==t && choice.Attacker==seat && gap[3]==$"{choice.AttackerX:x8}" &&
                            gap[4]==$"{choice.DefenderX:x8}" &&
                            log[("CHOICE",t)].Single()[2]==$"{seat+56}/{choice.State}/{s.Fighter(seat).SourceActualNeutralHost!.Root.Power}","distance and selection");
                    }
                    if(overlap && t>=route.Later![0])
                    {
                        var striker=s.Fighter(seat).SourceActualNeutralHost!.Root;
                        var defender=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
                        var ledger=log[("LEDGER",t)].Single();
                        var first=ledger[2].Split('/');
                        var second=ledger[3].Split('/');
                        if(interrupt)
                        {
                            var round=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!;
                            var sparks=row[8].Split(':')[2].Split(',').Where(x=>x.StartsWith("4000=-1/"))
                                .Select(x=>int.Parse(x.Split('/')[1])).OrderDescending();
                            Check(sparks.SequenceEqual(new[]{round.PriorSparkAge,round.SparkAge}.Where(age=>age>0)),
                                "concurrent spark lifetimes");
                            Check(defender.Signals!.ReceivedHits==int.Parse(second[11]),"native combo count");
                            if(defender.Hit is {} h && !h.Clock.Reaction.TerminalRequested)
                                Check(int.Parse(second[10])==(h.Paid?0:h.Damage) &&
                                    int.Parse(second[12])==h.Clock.Shake && int.Parse(second[13])==h.Clock.Hit,
                                    "pending damage and hit clocks");
                        }
                        if(route.Press(t))
                        {
                            Check(targetBefore is {State:5001,Hit:{Paid:true,Clock.Reaction.TerminalRequested:false}} &&
                                sequence!.Last!.RecoveringFrom==targetBefore.Hit.Boundary.Frame &&
                                sequence.Last.IdleAirTime==0 && striker.Attack?.EntryFrame==t &&
                                striker.Signals!.MoveHit==0,"overlap entry");
                        }
                        if(targetBefore.Hit is {Paid:true} pending && striker.Attack?.EntryFrame>pending.Boundary.Frame)
                        {
                            Check(!result.Events.Any(e=>e.Type==BattleEventType.Hit) &&
                                !result.SourceContactWrites!.Any(e=>e.Kind!="touch"),"second payment before contact");
                            if(defender.State==5001)
                                Check(defender.Hit?.Boundary==pending.Boundary && defender.Hit.Paid &&
                                    defender.Hit.Clock.ActiveTicks==pending.Clock.ActiveTicks+1,"old reaction lost");
                            else if(interrupt && defender.State==5000)
                            {
                                var last=defender.Session!.Last();
                                var pose=last.Clock.Reaction;
                                var impact=defender.Hit!;
                                Check(last.Paid && last.Boundary==pending.Boundary && !pose.TerminalRequested &&
                                    last.Clock.ActiveTicks==pending.Clock.ActiveTicks+1 && pose.State==5001 &&
                                    defender is {State:5000,PreviousState:5001,Time:0} && !impact.Paid &&
                                    impact.Origin?.RehitFrom==last.Boundary.Frame && impact.Clock.ActiveTicks==0 &&
                                    defender.VelocityX==pose.VelocityX && defender.Animation==pose.Animation &&
                                    defender.AirTime==pose.ControlTick,"lost interrupted reaction");
                                var box=log[("AIR",t)].Single()[2].Split('/');
                                Check(box[2]==$"{BitConverter.SingleToUInt32Bits(impact.Boundary.OverlapX):x8}" &&
                                    box[3]==$"{BitConverter.SingleToUInt32Bits(impact.Boundary.OverlapY):x8}" &&
                                    impact.Boundary.HurtElement==int.Parse(row[9].Split(':')[0].Split('/')[12]),"hurt AIR");
                            }
                            else Check(defender.Session!.Last() is {Paid:true,Clock.Reaction.TerminalRequested:true} done &&
                                done.Boundary==pending.Boundary && done.Clock.ActiveTicks==pending.Clock.ActiveTicks,
                                "missing actual return");
                        }
                        if(whiff && !control && t>=edge)
                        {
                            Check(!result.SourceContactWrites!.Any() && !log[("AIR",t)].Any() &&
                                striker.Session!.Where(h=>h.Boundary.Frame>=route.Button)
                                    .Concat(defender.Hit is {} liveHit?[liveHit]:[])
                                    .Select(h=>h.Boundary.Frame).SequenceEqual(route.Later!.Prepend(route.Button)
                                        .SkipLast(1).Select(button=>button+2)) &&
                                defender.Signals!.ReceivedHits==route.Later.Length &&
                                (striker.Attack==null || striker.Attack is {HitDefActive:true} &&
                                    striker.Attack.EntryFrame==route.Later[^1] && striker.Signals!.MoveHit==0),
                                "miss consumed a receipt or lost its HitDef");
                        }
                        if(striker.Attack!=null)
                            Check(striker.Signals!.MoveHit==int.Parse(first[1]) &&
                                striker.Signals.TargetSeat==(first[6]=="1"?1-seat:-1) &&
                                defender.Signals!.TargetedBySeat==(second[8]=="1"?seat:-1),"contact flags");
                    }
                    var requests=result.PublicOpeningRequests!;
                    string sounds=string.Concat(requests.Where(r=>r.Kind=="sound" || r.Aux?.Kind=="commonsound")
                        .Select(r=>r.Aux is {} cue?$"{r.Seat}/{cue.A}/{cue.B}/{cue.C},":$"{r.Seat}/{r.Group}/{r.Sample}/{r.Channel},"));
                    Check(row[10]==sounds+"-","sound");
                    var payments=result.Events.Where(e=>e.Type==BattleEventType.Hit).ToArray();
                    var writes=result.SourceContactWrites!;
                    string Format(SourceContactWrite w)=>w.Kind=="touch"
                        ?$"touch/{(w.Helper?w.ActorId:w.Seat+56)}/{w.Target+56}/{w.Priority}/{w.Value}"
                        :$"{w.Kind}/{w.Seat+56}/{w.Value}";
                    Check(writes.SequenceEqual(replay.SourceContactWrites!) &&
                        writes.Select(Format).SequenceEqual(log[("ORDER",t)].Select(r=>r[2])),"write order");
                    Check(writes.Where(w=>w.Kind=="damage").Select(w=>(w.Seat,w.Value))
                        .SequenceEqual(payments.Select(p=>(1-p.SourceFighterId,p.Amount))),"published damage");
                    paid+=payments.Length;
                    if(t>=route.Button && payments.Length>0)
                    {
                        Check(payments.Single().MoveId=="source-state-"+sequence!.Last!.State,"attack source");
                        hits++;
                    }
                    int limit=1024;
                    while(rng.State.Seed!=int.Parse(row[4]) && limit-->0)rng.Next();
                    Check(s.SourceRandom==rng.State,"shared random");
                }
                if(refused!=null)
                {
                    var key=Keys(tick);
                    var row=log[("STEP",tick)].Single();
                    Check(int.Parse(row[2])==code(seat==0?key.Player1:key.Player2) &&
                        int.Parse(row[3])==code(seat==0?key.Player2:key.Player1),"refused input");
                    if(interrupt && name=="outside")
                    {
                        Check(!log[("AIR",tick)].Any() && row[9].StartsWith("5001/") &&
                            s.Fighter(1-seat).SourceActualNeutralHost!.Root.Hit is {Paid:true},"negative re-hit");
                        void Miss(BattleSimulation engine,BattleState state)
                        {
                            try{engine.Step(state,key);}
                            catch(ArgumentException e) when(e.Message=="Unproved active miss during recovery.")
                            {negatives++;return;}
                            throw new InvalidDataException("Unexpected publication on unlinked miss.");
                        }
                        Miss(sim,s);
                        Miss(frozen,BattleCheckpoint.Read(BattleCheckpoint.Write(s)));
                    }
                    else
                    {
                        Reject(()=>sim.Step(s,key));
                        Reject(()=>frozen.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),key));
                    }
                    prefix+=tick;
                    excluded++;
                    Console.WriteLine($"REFUSED {name} seat{seat} t{tick} prefix={Convert.ToHexString(digest.GetHashAndReset())}");
                    continue;
                }
                Reject(()=>sim.Step(s,FrameInput.Empty(tick)));
                if(!log[("ORDER",route.Button+2)].Any())misses++;
                if(route.Later!=null)misses+=route.Later.Count(t=>!log[("ORDER",t+2)].Any());
                Check(s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0) || name=="pin","recovery");
                draws+=rng.State.Draws;
                Console.WriteLine($"{name} seat={seat} steps={s.Frame} draws={rng.State.Draws} checkpoints={Convert.ToHexString(digest.GetHashAndReset())}");
            }
            catch(Exception e){throw new InvalidDataException($"{name} seat{seat} t{tick}",e);}
        }
        if(reentry)
        {
            if(steps!=8400 || prefix!=0 || hits!=8 || misses!=16 || excluded!=0 || pushes!=0 || paid!=20)
                throw new InvalidDataException($"Reentry coverage {steps}/{hits}/{misses}/{prefix}/{pushes}/{paid}");
            Console.WriteLine($"Q235 steps={steps} restores={steps} hits={hits} misses={misses} paid={paid} draws={draws} negatives={negatives}");
            return;
        }
        if(restart)
        {
            if(steps-prefix!=15400 || prefix!=4106 || hits!=20 || misses!=24 ||
               excluded!=8 || pushes!=0 || paid!=50)
                throw new InvalidDataException($"Restart coverage {steps}/{hits}/{misses}/{prefix}/{pushes}/{paid}");
            Console.WriteLine($"Q233 steps={steps-prefix} prefix={prefix} restores={steps} hits={hits} misses={misses} paid={paid} draws={draws} negatives={negatives}");
            return;
        }
        if(afterWhiff)
        {
            if(steps-prefix!=22960 || prefix!=2040 || hits!=24 || misses!=32 || excluded!=4 ||
               limited!=0 || shared!=14 || pinned!=0 || pushes!=14 || paid!=70)
                throw new InvalidDataException($"Coverage {steps}/{hits}/{misses}/{prefix}/{pushes}/{paid}");
            Console.WriteLine($"Q231 steps={steps-prefix} prefix={prefix} restores={steps} hits={hits} misses={misses} paid={paid} pushes={pushes} draws={draws} negatives={negatives}");
            return;
        }
        if(whiff)
        {
            if(steps!=22560 || hits!=72 || misses!=16 || excluded!=0 || prefix!=0 ||
               limited!=0 || shared!=44 || pinned!=0 || pushes!=44 || paid!=120)
                throw new InvalidDataException($"Coverage {steps}/{hits}/{misses}/{prefix}/{pushes}/{paid}");
            Console.WriteLine($"Q229 steps={steps} restores={steps} hits={hits} misses={misses} paid={paid} pushes={pushes} draws={draws} negatives={negatives}");
            return;
        }
        if(interrupt)
        {
            if(steps-prefix!=22560 || hits!=64 || misses!=0 || excluded!=6 || prefix!=5360 ||
               limited!=0 || shared!=42 || pinned!=0 || pushes!=42 || paid!=124)
                throw new InvalidDataException($"Coverage {steps-prefix}/{hits}/{misses}/{prefix}/{pushes}/{paid}");
            Console.WriteLine($"Q227 steps={steps-prefix} excluded={excluded} prefix={prefix} restores={steps} hits={hits} misses={misses} paid={paid} pushes={pushes} draws={draws} negatives={negatives}");
            return;
        }
        if(overlap)
        {
            if(steps-prefix!=22560 || hits!=54 || misses!=8 || excluded!=8 || prefix!=7242 ||
               limited!=0 || shared!=50 || pinned!=0 || pushes!=50 || paid!=118)
                throw new InvalidDataException($"Coverage {steps-prefix}/{hits}/{misses}/{prefix}/{pushes}/{paid}");
            Console.WriteLine($"Q225 steps={steps-prefix} excluded={excluded} prefix={prefix} restores={steps} hits={hits} misses={misses} paid={paid} pushes={pushes} draws={draws} negatives={negatives}");
            return;
        }
        if(lateWall)
        {
            if(steps-prefix!=22560 || hits!=48 || misses!=6 || excluded!=4 || prefix!=3628 ||
               limited!=0 || shared!=50 || pinned!=0 || pushes!=50 || paid!=104)
                throw new InvalidDataException($"Coverage {steps-prefix}/{hits}/{misses}/{limited}/{shared}/{pinned}/{pushes}/{paid}");
            Console.WriteLine($"Q223 steps={steps-prefix} excluded={excluded} prefix={prefix} restores={steps} hits={hits} misses={misses} paid={paid} pushes={pushes} draws={draws} negatives={negatives}");
            return;
        }
        if(partialWall)
        {
            if(steps-prefix!=15040 || hits!=14 || misses!=2 || excluded!=4 ||
               limited!=16 || shared!=40 || pinned!=4 || pushes!=60 || paid!=54)
                throw new InvalidDataException($"Coverage {steps-prefix}/{hits}/{misses}/{limited}/{shared}/{pinned}/{pushes}/{paid}");
            Console.WriteLine($"Q221 steps={steps-prefix} excluded={excluded} prefix={prefix} restores={steps} hits={hits} misses={misses} paid={paid} pushes={pushes} shared={shared} limited={limited} pinned={pinned} draws={draws} negatives={negatives}");
            return;
        }
        if(hits!=10 || misses!=6 || pushes!=714 || paid!=42)throw new InvalidDataException("Incomplete coverage");
        Console.WriteLine($"Q219 steps={steps} restores={steps} hits={hits} misses={misses} paid={paid} pushes={pushes} draws={draws} negatives={negatives}");
    }
}
