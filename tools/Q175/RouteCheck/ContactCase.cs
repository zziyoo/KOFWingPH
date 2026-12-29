using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

internal sealed record ContactCase(int Steps,int Up,int X=0,int Retake=0,int FinalUp=0,int Start=591)
{
    internal static Dictionary<string,ContactCase> All {get;}=new()
    {
        ["before"]=new(10,591),["before-far"]=new(0,591),
        ["on"]=new(10,592,610),["on-short"]=new(10,592,609),
        ["on-late"]=new(10,592,611),["on-nine"]=new(9,592,610),
        ["on-far"]=new(0,592,610),
        ["after"]=new(10,593,610),["hold"]=new(10,610,610),
        ["renew"]=new(10,592,610,603,610),["renew-late"]=new(10,592,611,606,611),
        ["renew-far"]=new(9,592,610,608,610),["whiff"]=new(-9,592)
    };

    internal static Dictionary<string,ContactCase> Starts {get;}=new()
    {
        ["prior"]=new(10,593,610,0,0,591),
        ["impact"]=new(10,593,610,0,0,592),
        ["impact-early"]=new(10,593,609,0,0,592),
        ["impact-late"]=new(10,593,611,0,0,592),
        ["impact-hold"]=new(10,610,610,0,0,592),
        ["impact-nine"]=new(9,593,610,0,0,592),
        ["impact-far"]=new(0,593,610,0,0,592),
        ["after"]=new(10,594,0,0,0,593),
        ["none"]=new(10,0,0,0,0,0),
        ["miss"]=new(-9,593,0,0,0,592),
        ["edge"]=new(10,592,610,602,610,591),
        ["edge-late"]=new(10,592,611,602,611,591),
        ["edge-nine"]=new(9,592,610,602,610,591),
        ["safe"]=new(10,592,610,603,610,591)
    };

    internal static Dictionary<string,ContactCase> Retakes {get;}=new()
    {
        ["expired"]=new(10,593,610,603,610,592),
        ["later"]=new(10,593,610,604,610,592),
        ["lock"]=new(10,593,609,603,609,592),
        ["normal"]=new(10,593,611,603,611,592),
        ["nine"]=new(9,593,610,603,610,592),
        ["far"]=new(0,593,610,603,610,592),
        ["held"]=new(10,597,610,603,610,592),
        ["lift-edge"]=new(10,602,610,603,610,592),
        ["expired-held"]=new(10,603,610,604,610,592),
        ["tap"]=new(10,593,610,603,604,592),
        ["slide"]=new(10,603,610,608,609,592),
        ["keep"]=new(10,610,610,0,0,592),
        ["outside"]=new(-9,593,0,0,0,592)
    };

    internal static Dictionary<string,ContactCase> Walks {get;}=new()
    {
        ["nested"]=new(10,593,0,603,605,592){Double=610},
        ["direct"]=new(10,593,0,603,605,592){Double=611},
        ["hold"]=new(10,615,Start:592),
        ["rest"]=new(10,593,Start:592),
        ["locked"]=new(10,593,0,609,611,592),
        ["turn"]=new(10,593,0,610,611,592),
        ["one"]=new(10,593,0,611,612,592),
        ["late"]=new(10,593,0,611,619,592),
        ["carry"]=new(10,593,0,609,614,592),
        ["renew"]=new(10,609,0,610,616,592),
        ["brief"]=new(10,610,0,611,613,592),
        ["counter"]=new(10,593,610,609,610,592),
        ["reply"]=new(10,593,611,610,611,592),
        ["far"]=new(9,593,611,610,611,592),
    };

    internal static Dictionary<string,ContactCase> Motion {get;}=new()
    {
        ["button"]=new(10,593,612,Start:592),
        ["button-end"]=new(10,593,615,603,605,592),
        ["miss"]=new(9,593,614,Start:592),
        ["post"]=new(10,593,0,603,605,592){Double=612,Stop=613},
        ["limit"]=new(10,593,0,603,605,592){Double=613,Stop=615},
        ["shift"]=new(10,593,0,604,609,592){Double=614,Stop=615},
        ["end"]=new(10,593,0,605,608,592){Double=615,Stop=616},
        ["expired"]=new(10,593,0,603,605,592){Again=614,Stop=617},
        ["expired-end"]=new(10,593,0,604,606,592){Again=615,Stop=616},
        ["step"]=new(10,593,0,612,613,592),
        ["step-end"]=new(10,611,0,615,623,592),
    };

    internal static Dictionary<string,ContactCase> Neutral {get;}=new()
    {
        ["neutral"]=After([(606,608),(616,617)],[616]),
        ["walk-release"]=After([(611,612),(613,614)],[613]),
        ["outside"]=After([(605,608),(616,619)],[]),
        ["fresh"]=After([(616,619),(626,627)],[626],656,45),
        ["late"]=After([(616,619),(627,630)],[]),
        ["held"]=After([(616,618),(619,630)],[619]),
        ["twice"]=After([(606,608),(616,617),(640,641),(642,643)],[616,642]),
        ["twice-limit"]=After([(611,612),(613,614),(637,639),(647,648)],[613,647]),
        ["twice-fresh"]=After([(616,617),(618,619),(641,643),(644,645)],[618,644]),
        ["twice-late"]=After([(606,608),(616,617),(640,641),(651,653)],[616],656,45)
    };

    private static ContactCase After((int,int)[] backs,int[] jumps,int start=645,int steps=46)
    {
        var plan=jumps.Length switch{2=>(675,82,781,827),1=>(start,steps,712,767),_=>(645,15,680,735)};
        return new(10,593,Start:592){Backs=backs,Jumps=jumps,Plan=plan};
    }
    internal (int From,int To)[] Backs {get;init;}=[];
    internal int[] Jumps {get;init;}=[];
    internal (int Start,int Steps,int First,int Second) Plan {get;init;}

    internal static Dictionary<string,ContactCase> Pursuit {get;}=new()
    {
        ["early"]=Chase(5,0,1),["held"]=Chase(5,0,11),["opening"]=Chase(0,1,1),
        ["short"]=Chase(0,2,1),["near"]=Chase(5,2,11),["last"]=Chase(5,3,1),
        ["late"]=Chase(5,4,11),["land"]=Chase(5,16,1),["recover"]=Chase(5,18,1)
    };
    internal static Dictionary<string,ContactCase> AirReplies {get;}=new()
    {
        ["near"]=ReplyX(12,684,22),["far"]=ReplyX(5,684,30),["order"]=ReplyX(8,684,26),
        ["first"]=ReplyX(10,684,24),["shift"]=ReplyX(11,686,29,2),["next"]=ReplyX(10,685,25),
        ["later"]=ReplyX(10,695,30),["sound"]=ReplyX(10,698,30),["short"]=ReplyX(10,699,30),
        ["cross"]=ReplyX(10,702,30),["past"]=ReplyX(10,703,31)
    };
    private static ContactCase ReplyX(int approach,int press,int steps,int delay=0)=>
        Chase(approach,delay,1) with{AirButton=press,Plan=(735,steps,800,860)};
    internal int RunAt {get;init;}
    internal int RunUntil {get;init;}
    internal bool Brake {get;init;}
    internal static ContactCase Catch(int n,int press,int run,int end,bool guard=false)=>
        Chase(n,0,1) with{AirButton=press,Plan=(735,7,800,-1),RunAt=run,RunUntil=end,Brake=guard};
    internal int FirstForward {get;init;}=682;
    internal int FirstLength {get;init;}=1;
    internal static ContactCase FarRun(int n,int first,int length,int duration,bool hit=false)=>
        Catch(n,684,685,685+duration) with{FirstForward=first,FirstLength=length,Plan=(735,7,800,hit?-1:860)};
    private static ContactCase ApproachAfterPunch(int n,int first,int second,int duration,int steps,bool answer)=>
        Catch(n,684,second,second+duration) with{FirstForward=first,Plan=(735,steps,800,answer?860:-1)};
    private static ContactCase Separate(int first,int length)=>
        ApproachAfterPunch(0,682,689,11,15,false) with{BackFrom=first,BackLength=length};
    internal static readonly Dictionary<string,ContactCase> GroundSeparation=new()
    {
        ["ff-split"]=Separate(749,20),
        ["ff-early"]=Separate(748,18),
        ["ff-late"]=Separate(750,19),
        ["ff-near"]=Separate(749,9),
        ["ff-far"]=Separate(749,10),
        ["ff-edge"]=Separate(749,15),
        ["ff-outside"]=Separate(749,17),
        ["ff-limit"]=Separate(749,18),
    };
    internal static readonly Dictionary<string,ContactCase> PushRecheck=new()
    {
        ["ff-slide"]=ApproachAfterPunch(0,682,690,7,15,false),
        ["ff-stop"]=ApproachAfterPunch(0,682,690,7,14,false),
        ["ff-edge"]=ApproachAfterPunch(0,682,689,11,12,false),
        ["ff-crowd"]=ApproachAfterPunch(0,682,689,11,13,false),
        ["ff-hold"]=ApproachAfterPunch(0,682,689,11,14,false),
        ["ff-long"]=ApproachAfterPunch(0,679,689,11,20,false),
        ["ff-late"]=ApproachAfterPunch(0,684,690,11,13,false),
        ["ff-coast"]=ApproachAfterPunch(0,680,690,11,12,false),
        ["ff-one"]=ApproachAfterPunch(1,682,690,11,15,false),
        ["ff-two"]=ApproachAfterPunch(2,682,690,11,14,false),
        ["ff-short"]=ApproachAfterPunch(0,682,690,7,25,false),
        ["ff-tight"]=ApproachAfterPunch(2,682,690,10,16,false),
        ["ff-three"]=ApproachAfterPunch(3,682,690,6,29,false),
        ["ff-four"]=ApproachAfterPunch(4,682,690,6,32,false),
        ["ff-five"]=ApproachAfterPunch(5,682,690,6,34,false),
        ["ff-clear"]=ApproachAfterPunch(3,680,690,7,11,true),
    };
    internal static readonly Dictionary<string,ContactCase> RunBrake=new()
    {
        ["ff-six"]=ApproachAfterPunch(0,682,690,7,10,false),
        ["ff-edge"]=ApproachAfterPunch(0,680,690,6,10,false),
        ["ff-late"]=ApproachAfterPunch(0,684,690,10,10,false),
        ["ff-far"]=ApproachAfterPunch(0,681,690,8,7,false),
        ["ff-near"]=ApproachAfterPunch(0,682,690,9,8,false),
        ["ff-one"]=ApproachAfterPunch(1,682,690,7,10,false),
        ["ff-two"]=ApproachAfterPunch(2,682,690,7,10,false),
        ["ff-three"]=ApproachAfterPunch(3,682,690,6,10,false),
        ["ff-during"]=ApproachAfterPunch(3,682,690,7,10,true),
        ["ff-four"]=ApproachAfterPunch(4,682,690,6,10,false),
        ["ff-five"]=ApproachAfterPunch(5,682,690,6,14,false),
        ["ff-counter"]=ApproachAfterPunch(4,682,690,6,10,true),
        ["ff-brake"]=ApproachAfterPunch(0,682,689,11,10,false),
        ["ff-short"]=ApproachAfterPunch(0,679,689,11,5,false),
        ["ff-inside"]=ApproachAfterPunch(0,684,689,11,6,false),
        ["ff-front"]=ApproachAfterPunch(0,682,689,11,12,false),
        ["ff-coast"]=ApproachAfterPunch(0,682,690,11,10,false),
        ["ff-coast1"]=ApproachAfterPunch(1,682,690,11,10,false),
        ["ff-coast2"]=ApproachAfterPunch(2,682,690,11,9,false),
        ["ff-tight"]=ApproachAfterPunch(2,682,690,10,10,false),
    };
    internal static readonly Dictionary<string,ContactCase> ActiveIntercept=new()
    {
        ["ff-four"]=ApproachAfterPunch(0,682,688,8,10,false),
        ["ff-reply"]=ApproachAfterPunch(0,682,688,8,10,true),
        ["ff-shorter"]=ApproachAfterPunch(0,678,688,8,13,false),
        ["ff-far"]=ApproachAfterPunch(0,679,688,8,14,false),
        ["ff-advance"]=ApproachAfterPunch(1,684,688,8,13,false),
        ["ff-closer"]=ApproachAfterPunch(5,682,688,8,10,false),
        ["ff-five"]=ApproachAfterPunch(0,682,689,7,10,false),
        ["ff-edge"]=ApproachAfterPunch(0,679,689,7,10,false),
        ["ff-near"]=ApproachAfterPunch(0,680,689,8,8,false),
        ["ff-outside"]=ApproachAfterPunch(0,682,689,8,7,false),
        ["ff-hold"]=ApproachAfterPunch(0,684,689,9,10,false),
        ["ff-stop"]=ApproachAfterPunch(0,682,689,10,10,false),
        ["ff-step"]=ApproachAfterPunch(1,682,689,7,10,false),
        ["ff-step2"]=ApproachAfterPunch(2,682,689,7,10,false),
        ["ff-step3"]=ApproachAfterPunch(3,682,689,7,10,false),
        ["ff-step5"]=ApproachAfterPunch(5,682,689,7,10,false),
    };
    internal static readonly Dictionary<string,ContactCase> ThirdScan=new()
    {
        ["ff-more"]=ApproachAfterPunch(0,682,687,9,10,false),
        ["ff-one"]=ApproachAfterPunch(0,682,687,9,11,false),
        ["ff-two"]=ApproachAfterPunch(0,682,687,9,12,false),
        ["ff-three"]=ApproachAfterPunch(0,682,687,9,13,false),
        ["ff-short"]=ApproachAfterPunch(0,682,687,8,10,false),
        ["ff-near"]=ApproachAfterPunch(0,682,687,8,12,false),
        ["ff-edge"]=ApproachAfterPunch(0,677,687,8,10,false),
        ["ff-inside"]=ApproachAfterPunch(0,678,687,9,11,false),
        ["ff-latest"]=ApproachAfterPunch(0,684,687,9,12,false),
        ["ff-shift"]=ApproachAfterPunch(1,682,687,9,10,false),
        ["ff-shift2"]=ApproachAfterPunch(2,682,687,8,10,false),
        ["ff-closer"]=ApproachAfterPunch(5,682,687,9,8,false),
        ["ff-answer"]=ApproachAfterPunch(0,682,687,9,10,true),
        ["ff-wide"]=ApproachAfterPunch(0,677,687,8,8,true),
    };
    internal static readonly Dictionary<string,ContactCase> WalkIntercept=new()
    {
        ["ff-expired"]=ApproachAfterPunch(0,674,685,9,23,true),
        ["ff-tap"]=ApproachAfterPunch(0,674,685,1,31,true),
        ["ff-cell"]=ApproachAfterPunch(0,674,685,6,26,true),
        ["ff-hold"]=ApproachAfterPunch(0,674,685,12,20,true),
        ["ff-near"]=ApproachAfterPunch(5,674,685,9,18,true),
        ["ff-latewalk"]=ApproachAfterPunch(0,675,686,9,23,true),
        ["ff-longgap"]=ApproachAfterPunch(0,674,686,10,22,true),
        ["ff-later"]=ApproachAfterPunch(0,682,686,9,10,false),
        ["ff-dash"]=ApproachAfterPunch(0,684,686,9,10,false),
        ["ff-edge"]=ApproachAfterPunch(0,676,686,8,10,false),
        ["ff-live"]=ApproachAfterPunch(0,677,686,10,10,false),
        ["ff-one"]=ApproachAfterPunch(1,682,686,9,9,false),
        ["ff-four"]=ApproachAfterPunch(4,682,686,8,7,false),
        ["ff-five"]=ApproachAfterPunch(5,682,686,10,7,false),
        ["ff-carry"]=ApproachAfterPunch(0,682,685,11,7,false),
    };
    internal static readonly Dictionary<string,ContactCase> RunWhiff=new()
    {
        ["ff-wide"]=FarRun(0,682,1,9,false),
        ["ff-one"]=FarRun(1,682,1,9,false),
        ["ff-two"]=FarRun(2,682,1,9,false),
        ["ff-three"]=FarRun(3,682,1,9,false),
        ["ff-tail"]=FarRun(0,683,1,9,false),
        ["ff-held"]=FarRun(0,682,2,9,false),
        ["ff-short"]=FarRun(0,681,1,8,false),
        ["ff-threshold"]=FarRun(0,682,1,10,false),
        ["ff-edge"]=FarRun(0,675,1,9,false),
        ["ff-inside"]=FarRun(0,676,1,9,false),
        ["ff-after"]=FarRun(0,677,1,9,false),
        ["ff-clip"]=FarRun(4,682,1,9,true),
        ["ff-closer"]=FarRun(5,682,1,9,true),
        ["ff-first"]=FarRun(0,678,1,9,false),
    };
    internal int BackFrom {get;init;}
    internal int BackLength {get;init;}
    private static ContactCase ReleaseRun(int n,int press,int run,int length,int from,int count)=>
        Catch(n,press,run,run+length,from+count>10) with{BackFrom=run+from,BackLength=count};
    internal static readonly Dictionary<string,ContactCase> AirBrake=new()
    {
        ["early"]=ReleaseRun(12,684,685,9,9,1),
        ["stop"]=ReleaseRun(12,684,685,9,9,0),
        ["far"]=ReleaseRun(9,684,685,9,9,0),
        ["left"]=ReleaseRun(10,684,685,8,8,0),
        ["tap"]=ReleaseRun(11,684,685,8,8,1),
        ["hold"]=ReleaseRun(12,684,685,9,9,2),
        ["holdfar"]=ReleaseRun(9,684,685,8,8,3),
        ["resume"]=ReleaseRun(11,684,685,9,10,1),
        ["head"]=ReleaseRun(9,684,684,9,9,0),
        ["headclose"]=ReleaseRun(12,684,684,9,9,0),
        ["firstguard"]=ReleaseRun(10,684,684,9,9,2),
        ["next"]=ReleaseRun(9,685,685,9,9,0),
        ["third"]=ReleaseRun(9,686,686,9,9,0),
        ["nextguard"]=ReleaseRun(10,685,685,9,9,2),
        ["slide"]=ReleaseRun(11,685,686,9,9,1),
        ["brake"]=ReleaseRun(12,686,686,9,9,2),
    };
    internal static readonly Dictionary<string,ContactCase> AirPush=new()
    {
        ["nearer"]=Catch(10,684,685,696),["push"]=Catch(12,684,684,696),
        ["skirt"]=Catch(11,684,685,696),["single"]=Catch(12,684,686,696),
        ["double"]=Catch(12,684,685,696),["edge"]=Catch(9,684,684,696),
        ["cross"]=Catch(11,684,684,696),["mid"]=Catch(10,684,684,696),
        ["shift"]=Catch(12,685,685,697),["small"]=Catch(12,686,686,697),
        ["late"]=Catch(11,685,685,697),["grazing"]=Catch(10,686,686,697),
        ["brake"]=Catch(12,684,685,695,true),["block"]=Catch(12,685,686,696,true)
    };

    internal static readonly Dictionary<string,ContactCase> Intercepts=new()
    {
        ["catch"]=Catch(9,684,685,696),
        ["chase"]=Catch(11,684,686,696),["late"]=Catch(12,684,688,696),
        ["second"]=Catch(9,685,686,697),["third"]=Catch(9,686,686,697),
        ["block"]=Catch(9,684,685,695,true),["close-block"]=Catch(10,684,685,695,true),
        ["late-block"]=Catch(9,685,686,696,true)
    };

    internal int AirButton {get;init;}=-1;

    internal static Dictionary<string,ContactCase> ClosePursuit {get;}=new()
    {
        ["order"]=Chase(8,0,1),["limit"]=Chase(9,0,11),["close"]=Chase(10,0,1),
        ["split"]=Chase(10,2,1),["reach"]=Chase(11,2,11),["delay"]=Chase(12,3,1),
        ["outside"]=Chase(10,7,1),["ground"]=Chase(10,16,1),["landed"]=Chase(10,18,1),
        ["release"]=Chase(10,0,1) with{RecoveryForward=(684,707)},
        ["carry"]=Chase(10,0,1) with{RecoveryForward=(684,710)},
        ["resume"]=Chase(10,0,1) with{RecoveryForward=(706,710)}
    };
    internal (int From,int Until) RecoveryForward {get;init;}
    internal bool Advancing(int t)=>t>=RecoveryForward.From && t<RecoveryForward.Until;
    private static ContactCase Chase(int approach,int offset,int hold)=>
        new(10,593,Start:592){Backs=[(662,663),(665,665+hold)],Jumps=[665],
            Plan=(725,42,790,850),Approach=approach,PeerPress=665+offset};
    internal int Approach {get;init;}
    internal int PeerPress {get;init;}
    internal int Again {get;init;}
    internal int Stop {get;init;}=612;
    internal int Action=>Double>0?Double:Again>0?Again:X>0?X:Retake;

    internal int Double {get;init;}
    internal bool Held(int t)=>Backs.Any(r=>r.From<=t && t<r.To) || t>=Start && t<Up || t>=Retake && t<FinalUp || FinalHeld(t);
    private bool FinalHeld(int t)=>(Double>0 || Again>0) && t>=Action && t<Stop;
    internal int LastUp=>Double!=0 || Again!=0?Stop:FinalUp>0?FinalUp:Up;

    internal bool Before=>Up==591;
    internal bool Hit=>Before || Start is 0 or 593;
    internal int ParentBoundary=>Start!=591?591:Retake==602?602:-1;
    internal bool Miss=>Steps<0;
    internal int OldBoundary=>Miss?589:Before?590:Up==592?592:-1;
    internal ReversalCase? Reply=>X==0?null:new(Steps,X,591,Retake==0?Up:FinalUp);

    internal FrameInput Keys(int t,int seat)
    {
        var input=new LowCase(0,Math.Max(0,-Steps)).Keys(t,seat);
        if(Backs.Length>0 && t>=592)
        {
            var direction=seat==0?InputBits.Right:InputBits.Left;
            var k=Held(t)?(seat==0?InputBits.Left:InputBits.Right):
                Advancing(t) || t>=Plan.Start && t<Plan.Start+Plan.Steps?direction:t==Plan.First || t==AirButton?InputBits.LightPunch:0;
            var other=t==Plan.Second || t==PeerPress?InputBits.LightPunch:
                t>=616 && t<616+Approach?(seat==0?InputBits.Left:InputBits.Right):0;
            if(RunUntil>0 && (RunAt!=0 && t>=FirstForward && t<FirstForward+FirstLength || t>=(RunAt==0?684:RunAt) && t<RunUntil))
                other=seat==0?InputBits.Left:InputBits.Right;
            if(BackFrom==0?Brake && t==RunUntil:t>=BackFrom && t<BackFrom+BackLength)other=direction;
            return new(t,seat==0?k:other,seat==0?other:k);
        }
        if(Double!=0 && t>=645)
        {
            var step=t<691?(seat==0?InputBits.Right:InputBits.Left):t==712?InputBits.LightPunch:0;
            var peer=t==767?InputBits.LightPunch:0;
            return new(t,seat==0?step:peer,seat==0?peer:step);
        }
        var extra=t>=535 && t<535+Steps?(seat==0?InputBits.Right:InputBits.Left):
            t==X && X>0?InputBits.LightPunch:
            t>=(Before?590:Start) && t<Up || t>=Retake && t<FinalUp || FinalHeld(t)?
                (seat==0?InputBits.Left:InputBits.Right):0;
        return new(t,input.Player1|(seat==0?extra:0),input.Player2|(seat==1?extra:0));
    }
}
