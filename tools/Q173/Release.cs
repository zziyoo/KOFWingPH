using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

// Input only. Independent of the native sampler and its observations.
static class Release
{
    private static readonly Dictionary<string,(int Walk,int Gap)[]> Plans=new(){
        ["blend"]=[(6,0),(0,0),(15,0),(10,0)],
        ["outside"]=[(7,0),(9,0),(9,0),(9,0)],
        ["inside"]=[(7,0),(9,0),(9,0),(9,0)],
        ["coast"]=[(7,1),(7,2),(5,3),(5,4)],
        ["stop"]=[(5,5),(8,6),(-2,1),(11,0)],
        ["push"]=[(15,0),(12,0),(11,0),(12,0)],
        ["retreat"]=[(-4,0),(13,0),(8,0),(7,0)],
        ["guard"]=[(8,0),(6,0),(9,0),(7,0)],
        ["counter"]=[(3,1),(11,0),(9,0),(9,0)],
        ["reverse"]=[(-3,0),(14,0),(10,0),(9,0)],
        ["unlinked"]=[(3,0)]
    };
    private static readonly int[] VariablePresses=[528,565,614,657];
    internal static readonly string[] Routes=Plans.Keys.ToArray();

    internal static InputBits Input(string route,int role,int t,InputBits forward,InputBits back)
    {
        if(t<519)
        {
            if(route=="inside" && role==0 && t==439)return 0;
            if(route=="inside" && role==1 && t==427)return forward;
            return Close.Input("inside",role,t,forward,back);
        }
        int i=0;
        foreach(var (walk,gap) in Plans[route])
        {
            int press=route=="blend"?VariablePresses[i]:538+42*i;
            int actor=i==0 && route is "counter" or "reverse" or "unlinked"?1:0;
            if(actor==role)
            {
                if(t==press)return InputBits.LightPunch;
                if(t>=press-gap-Math.Abs(walk) && t<press-gap)return walk>0?forward:back;
            }
            else if((route=="guard" || route=="reverse" && i==0) && t>press && t<=press+14)return back;
            i++;
        }
        return 0;
    }

    internal static void Observe(BattleState before,BattleState after,int seat,string route,
        Func<string,IEnumerable<string>> rows,Action<bool,string> check)
    {
        var q=after.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!.Last;
        if(before.Frame<=494 || q?.Frame!=before.Frame)return;
        var h=before.Fighter(q.Attacker).SourceActualNeutralHost!;
        var f=h.Root;
        int id=56+q.Attacker;
        string? cmd=route=="reverse" && q.Attacker!=seat?"back_x":null;
        check(q.Motion==new SourceWalkRelease(h.LastForwardFrame,h.LastBackFrame,f.Time,f.VelocityX,cmd),
            "physical release receipt");
        string prior=$"{f.PositionX:x8}/{f.VelocityX:x8}/false/false";
        check(rows("BRAKE").SequenceEqual(f.State==20?
            [$"{id}/20/{f.PreviousState}/{f.Time}/{prior}"]:Array.Empty<string>()),"brake order");
        int previous=f.State==20?20:f.PreviousState;
        check(rows("NEG").Single()==$"{id}/0/{previous}/{(f.State==20?0:f.Time)}/{prior}","-1 after brake");
        check(rows("BUFFER").SequenceEqual(cmd==null?new[]{$"{id}/x"}:[$"{id}/x",$"{id}/{cmd}"]) &&
            rows("READ").SequenceEqual(Enumerable.Repeat($"{id}/x",q.State==205?1:2)),"command sample or reads");
        var body=after.Fighter(q.Attacker).SourceActualNeutralHost!.Root;
        check(rows("ENTER").Single()==$"{id}/{q.State}/0/0/{f.PositionX:x8}/00000000/false/false" &&
            body.VelocityX==0 && body.PreviousState==0 && body.PositionX==f.PositionX,"normal header");
        if(before.Frame==622 && route is "inside" or "outside")
            check(q.State==(route=="inside"?205:200),"straddling threshold");
    }

    internal static void RejectChanges(BattleState state,int seat,Action<Func<SourcePublicCast,SourcePublicCast>> corrupt)
    {
        var chain=state.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!;
        var seq=chain.Sequence!;
        if(seq.Last is not {Motion:{} m} q || state.Frame!=q.Frame+1 && state.Frame!=699)return;
        void Bad(SourceNormalChoice v)=>corrupt(c=>c with{Chain=chain with{Sequence=seq with{Last=v}}});
        Bad(q with{Motion=m with{VelocityX=m.VelocityX^1}});
        Bad(q with{Motion=m with{Forward=q.Frame}});
        Bad(q with{Motion=m with{Command="holdfwd"}});
        Bad(q with{Motion=m with{Time=0}});
        Bad(q with{Motion=null});
        if(q.Earlier is {Motion:{} e} earlier)
        {
            Bad(q with{Earlier=earlier with{Motion=e with{VelocityX=e.VelocityX^1}}});
            Bad(q with{Earlier=earlier with{Motion=null}});
        }
    }
}
