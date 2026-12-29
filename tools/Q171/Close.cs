using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

static class Close
{
    internal static readonly string[] Routes=["inside","outside","guard","touch","pressed","release","miss"];
    internal static int Power(string route)=>route=="pressed"?1999:1000;

    internal static InputBits Input(string route,int role,int t,InputBits forward,InputBits back)
    {
        if(t<386 || role==0 && t is >=480 and <=494)return Retry.Input("dry",role,t,forward,back);
        int end=route=="release"?458:493;
        int steps=route switch{"inside" or "guard"=>65,"outside"=>64,"touch"=>76,
            "pressed"=>78,"release"=>72,"miss"=>61,_=>throw new ArgumentException()};
        if(role==0)return t<386+(route switch{"inside" or "guard"=>54,"outside"=>55,_=>50})?forward:0;
        if(t>=end-steps && t<end)return forward;
        if(route is "guard" or "pressed" && t is >=495 and <509)return back;
        return t==554?InputBits.LightPunch:0;
    }

    internal static void Observe(BattleState before,BattleState after,int seat,string route,
        IReadOnlyList<SourceActualRequest> requests,IEnumerable<string> pushes,IEnumerable<string> body,
        IEnumerable<string> air,Action<bool,string> check)
    {
        int tick=before.Frame;
        SourceActualNeutralFrame Root(BattleState s,int i)=>s.Fighter(i).SourceActualNeutralHost!.Root;
        var l=Root(after,0);
        var r=Root(after,1);
        var selection=after.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Close!;
        var sequence=after.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence;
        string[] expected=(sequence?.Push??selection.Push) is {} p?
            [$"56/57/{p.Left:x8}/{p.Right:x8}/{p.Overlap:x8}/{l.PositionX:x8}/{r.PositionX:x8}/0.5/0.5/100/100"]:[];
        check(pushes.SequenceEqual(expected),"push "+string.Join(',',expected)+" native "+string.Join(',',pushes));
        float X(int i)=>BitConverter.UInt32BitsToSingle(Root(before,i).PositionX);
        int distance=(int)(X(1)-X(0)-34);
        var choice=sequence?.Last;
        int actor=sequence==null?(tick==494?seat:tick==554?1-seat:-1):choice?.Frame==tick?choice.Attacker:-1;
        check(body.SequenceEqual(actor>=0?[$"{56+actor}/{distance}"]:Array.Empty<string>()),
            "body distance "+distance+" native "+string.Join(',',body));
        bool near=route is "inside" or "guard" or "touch" or "pressed";
        if(sequence==null)check(selection.Selected==(tick<494?0:near?205:200),"wrong near/far binding");
        else if(choice!=null)
        {
            near=choice.State==205;
            if(actor>=0)
                check(near==(actor==seat && distance<18) && choice.AttackerX==Root(before,actor).PositionX &&
                      choice.DefenderX==Root(before,1-actor).PositionX,"reselected origins");
        }
        var observed=new List<string>();
        foreach(var f in new[]{l,r})
        {
            var c=f.Hit?.Boundary??f.Block?.Contact;
            if(c?.Frame!=tick)continue;
            uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
            observed.Add($"{56+c.Attacker}/{56+c.Defender}/{Bits(c.OverlapX):x8}/{Bits(c.OverlapY):x8}");
            if(c.Attacker==seat)
            {
                var spark=requests.Single(x=>x.Seat==seat && x.Aux?.Kind is "hit-spark" or "guard-spark");
                check(c.SourceSite==(near?73:18) && spark.State==(choice?.State??selection.Selected) &&
                      spark.Aux!.Value.B==(near?-15:-20) && spark.Aux.Value.C==-80,"normal source effect");
            }
        }
        check(air.SequenceEqual(observed),"AIR "+string.Join(',',observed)+" native "+string.Join(',',air));
    }

    internal static void RejectChanges(BattleState state,int seat,Action<Func<SourcePublicCast,SourcePublicCast>> corrupt)
    {
        var chain=state.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!;
        var c=chain.Close!;
        void Bad(SourceCloseSelection? changed)=>corrupt(s=>s with{Chain=chain with{Close=changed}});
        if(c.Push is {} p)
        {
            Bad(c with{Push=p with{Overlap=p.Overlap^1}});
            Bad(c with{Push=p with{Right=p.Left}});
        }
        if(state.Frame is 494 or 495 or 497 or 518 or 554)
        {
            Bad(null);
            Bad(c with{Selected=c.Selected==205?200:205});
            Bad(c with{OwnerX=0x7fc00000});
            Bad(c with{OwnerX=c.OwnerX^1});
            Bad(c with{PeerX=c.PeerX^1});
        }
    }
}
