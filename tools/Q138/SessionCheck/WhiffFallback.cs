using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class WhiffFallback
{
    internal sealed record Route(int Stock,int Steps,int Press);
    internal static readonly Dictionary<string,Route> Cases=new();

    static WhiffFallback()
    {
        foreach(var (name,stock,walk) in new[]{("saved-low",1999,50),("dry",1000,50),
            ("stride",1999,51),("stride-zero",1000,51)})
        foreach(var (suffix,press) in new[]{("",518),("-early",517),("-late",519)})
            Cases.Add(name+suffix,new(stock,walk,press));
    }

    internal static InputBits Input(string name,int role,int t,InputBits fwd,InputBits back)
    {
        if(t<386)return Recast.Input("paid",role,t,fwd,back);
        if(role==1)return t is >=432 and <=492?fwd:0;
        var route=Cases[name];
        if(t<386+route.Steps)return fwd;
        if(t is >=481 and <=492)return back;
        if(t==493)return fwd;
        if(t==494)return InputBits.LightPunch;
        return (route.Press-t) switch{3 or 1=>fwd,2=>back,0=>InputBits.LightPunch,_=>0};
    }

    internal static void Observe(string name,int seat,BattleState before,BattleState after,
        IEnumerable<string> buffers,IEnumerable<string> reads,IEnumerable<string> bodies,
        IEnumerable<string> air,Action<bool,string> check)
    {
        var route=Cases[name];
        int t=before.Frame,press=route.Press;
        var a=after.Fighter(seat).SourceActualNeutralHost!.Root;
        var b=after.Fighter(1-seat).SourceActualNeutralHost!.Root;
        var data=after.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        var chain=data.Chain!;
        var s=chain.Interlude!;
        string x=$"{seat+56}/x",special=$"{seat+56}/Orochinagi";
        string[] expected=t==198 || t==press?[x,special]:t==494?[x]:[];
        string[] read=t==198?[special,special]:t==494?[x,x]:t==press?[special,special,x,x]:[];
        check(buffers.SequenceEqual(expected) && reads.SequenceEqual(read),"direction history or command reads");
        float X(int id)=>BitConverter.UInt32BitsToSingle(before.Fighter(id).SourceActualNeutralHost!.Root.PositionX);
        check(bodies.SequenceEqual(t==494 || t==press?[$"{56+seat}/{(int)(X(1)-X(0)-34)}"]:Array.Empty<string>()),
            "body distance or selection order");
        if(t>=494)
            check(data.Press==198 && chain.LastId==58 && chain.Earlier==null && data.Helper==null &&
                data.Contact is {ActorId:58,Paid:true} && s.FirstPress==198 && s.LastWalk==385+route.Steps &&
                s.Back==481 && s.Turn==493 && s.Miss==494 && s.Return==(t>=502?502:-1) &&
                s.Fresh==(t>=press-3?press-3:-1) &&
                s.Attack is {EntryFrame:494,HitDefSite:18,HitDefActive:true,ActivatedFrame:494},
                "old command or missed normal erased");
        if(t<press)
            check(chain.Ready<0 && chain.Attempt==null && b.Hit==null && b.Session==null,"premature transfer");
        else
        {
            int balance=route.Stock-1000;
            check(chain.Ready==press && chain.Forward==press-3 && chain.Attempt==new SourceCommandRetry(balance,press-1,press) &&
                a.PrecedingHelper==b.PrecedingHelper && a.PrecedingHelper is {Earlier:null,ActorId:58,PaidFrame:249} old &&
                old.OwnerPower==balance && (t!=press || a.Attack is {HitDefActive:true} start && start.EntryFrame==press),
                "fallback reallocated a child or lost its funded predecessor");
            bool connected=route.Steps==51;
            var hit=b.Hit??b.Session?.SingleOrDefault();
            check(connected && t>=press+2?
                hit is {Damage:23,AttackPower:16,ReceivePower:13} && hit.Paid==(t>=press+3) &&
                hit.Boundary is {SourceSite:18,AttackElement:2} && hit.Boundary.Frame==press+2:
                hit==null,"ordinary receipt");
            if(t==press+(connected?24:8))
                check(a.State==0 && b.State==0 && a.Power==balance+(connected?16:0) &&
                    b.Power==(connected?163:150) && after.Fighter(1-seat).Health==(connected?927:950),
                    "unsettled return");
        }
        uint Bits(float value)=>BitConverter.SingleToUInt32Bits(value);
        string[] collision=b.Hit?.Boundary is {} c && c.Frame==t?
            [$"{56+c.Attacker}/{56+c.Defender}/{Bits(c.OverlapX):x8}/{Bits(c.OverlapY):x8}"]:[];
        check(air.SequenceEqual(collision),"independent AIR overlap");
    }

    internal static void Negatives(string name,int seat,BattleState s,BattleSimulation sim,
        Action<Action> reject,Action<Func<SourcePublicCast,SourcePublicCast>> edit,
        Action<Func<SourceActualNeutralFrame,SourceActualNeutralFrame>> change)
    {
        int t=s.Frame,press=Cases[name].Press;
        var f=seat==0?InputBits.Right:InputBits.Left;
        var b=seat==0?InputBits.Left:InputBits.Right;
        void Deny(InputBits key,InputBits other=0)=>reject(()=>sim.Step(s,
            new(t,seat==0?key:other,seat==0?other:key)));
        void Alter(Func<SourceWhiffRecast,SourceWhiffRecast> patch)=>
            edit(c=>c with{Chain=c.Chain! with{Interlude=patch(c.Chain.Interlude!)}});
        if(t==431)Deny(f,b);
        if(t==437)Deny(f,b);
        if(t==480)Deny(f,b);
        if(t==493)Deny(f,b);
        if(t==494){Deny(0);Deny(f|InputBits.LightPunch);}
        if(t==498){Deny(InputBits.LightPunch);Alter(h=>h with{Attack=null});}
        if(t==503)
        {
            Deny(f);
            Alter(h=>h with{LastWalk=h.LastWalk==435?436:435});
            Alter(h=>h with{Approach=h.Approach! with{PeerX=0}});
        }
        if(t==press-3)Deny(b);
        if(t==press-2){Deny(f);Alter(h=>h with{Fresh=-1});}
        if(t==press-1)Deny(InputBits.LightPunch);
        if(t==press)
        {
            Deny(0);Deny(InputBits.HeavyPunch);Deny(InputBits.LightPunch,b);
            edit(c=>c with{StartPower=c.StartPower==1000?1999:1000});
            edit(c=>c with{StartPower=2000});
            Alter(h=>h with{Miss=h.Miss+1});
        }
        if(t==press+1)
        {
            Deny(InputBits.LightPunch);
            edit(c=>c with{Chain=c.Chain! with{Attempt=null}});
            edit(c=>c with{Chain=c.Chain! with{Attempt=c.Chain.Attempt! with{Meter=1000}}});
            edit(c=>c with{Chain=c.Chain! with{Ready=t}});
            edit(c=>c with{Contact=c.Contact! with{Paid=false}});
        }
        if(Cases[name].Steps==51 && t-press is 3 or 4)
            change(r=>r.Hit==null?r:r with{Hit=r.Hit with{Paid=!r.Hit.Paid}});
        if(t==press+25)
        {
            Deny(f);
            Alter(h=>h with{Return=-1});
            edit(c=>c with{Chain=c.Chain! with{LastId=59}});
        }
    }
}
