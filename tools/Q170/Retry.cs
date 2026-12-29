using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static partial class Retry
{
    internal static readonly string[] Routes=["strike","edge","defend","outside","dry","short","stock"];
    internal static int Power(string route)=>route switch{"stock"=>2000,"edge" or "short"=>1999,_=>1000};

    internal static InputBits Input(string route,int role,int t,InputBits forward,InputBits back)
    {
        if(t<386)return Recast.Input("paid",role,t,forward,back);
        const InputBits x=InputBits.LightPunch;
        if(role==0 && t is >=480 and <=494)return t switch{480 or 493=>forward,494=>x,_=>back};
        if(route is "short" or "stock")
            return t<(role==0?430:428)?forward:0;
        if(route=="dry")
            return t>=533 && t<(role==0?583:595)?forward:role==0 && t==640?x:0;
        if(role==0)
            return t<436?forward:route!="outside" && t==640?x:0;
        if(t>=(route=="outside"?432:431) && t<493)return forward;
        if(t==554)return x;
        if(route=="outside")return 0;
        if(t is >=583 and <593)return forward;
        if(route=="defend")return t is >=495 and <509?back:t is >=518 and <526?forward:0;
        return t is >=519 and <527?forward:0;
    }

    internal static void Choice(BattleState before,int seat,IReadOnlyList<SourceActualRequest> requests,
        IEnumerable<string> native,Action<bool,string> check)
    {
        var starts=requests.Where(r=>r.Kind=="start").ToArray();
        check(starts.Select(r=>$"{56+r.Seat}/{r.State}/{before.Fighter(r.Seat).Power}").SequenceEqual(native),
            "source ChangeState selection or available charge");
        foreach(var r in starts.Where(r=>r.Seat==seat))
            check(r.Site==(r.State==2000?511:r.State==205?1090:1101),"owner command site "+r.Site);
    }
}

static partial class Retry
{
    internal static void RejectChanges(BattleState state,FrameInput input,int seat,BattleSimulation sim,
        Action<Action> reject,Action<Func<SourceActualNeutralFrame,SourceActualNeutralFrame>> edit,
        Action<Func<SourcePublicCast,SourcePublicCast>> corrupt)
    {
        int t=input.Frame;
        var cast=state.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        var chain=cast.Chain!;
        void Bad(Func<SourceRecast,SourceRecast> change)=>corrupt(c=>c with{Chain=change(chain)});
        void Key(InputBits owner,InputBits peer=0)=>reject(()=>sim.Step(state,
            new(t,seat==0?owner:peer,seat==0?peer:owner)));
        switch(t)
        {
            case 247:
                Bad(c=>c with{LastId=c.LastId+1});
                corrupt(c=>c with{Helper=c.Helper! with{BindWrites=0}});
                break;
            case 249:
            case 250:
            case 386:
                corrupt(c=>c with{Contact=c.Contact! with{Paid=!c.Contact.Paid}});
                Key(InputBits.LightPunch);
                break;
            case 481:
                Key(InputBits.LightPunch);
                Bad(c=>c with{Frozen=0});
                break;
            case 482:
            case 493:
                Key(0);
                Bad(c=>c with{Attempt=null});
                Bad(c=>c with{Attempt=c.Attempt! with{Meter=1000}});
                Bad(c=>c with{Attempt=c.Attempt! with{Turn=t-1}});
                Bad(c=>c with{Forward=c.Forward-1});
                break;
            case 494:
                Key(0);
                Key(InputBits.LightKick);
                Key(InputBits.LightPunch,InputBits.LightPunch);
                Bad(c=>c with{Attempt=c.Attempt! with{Turn=-1}});
                Bad(c=>c with{Attempt=c.Attempt! with{Press=t-1}});
                corrupt(c=>c with{Contact=c.Contact! with{ActorId=59}});
                corrupt(c=>c with{Recovery=c.Recovery! with{RetiredFrame=-1}});
                break;
            case 495:
            case 496:
                Key(InputBits.LightPunch);
                Bad(c=>c with{Attempt=c.Attempt! with{Press=-1}});
                Bad(c=>c with{Attempt=c.Attempt! with{Meter=c.Attempt.Meter+1}});
                Bad(c=>c with{Attempt=null,Ready=-1});
                Bad(c=>c with{Ready=c.Ready-1});
                edit(f=>f with{PrecedingHelper=f.PrecedingHelper! with{OwnerPower=1000}});
                break;
            case 497:
            case 498:
                if(state.Fighter(1-seat).SourceActualNeutralHost!.Root.Hit!=null)
                    edit(f=>f.Hit==null?f:f with{Hit=f.Hit with{Paid=!f.Hit.Paid}});
                if(state.Fighter(1-seat).SourceActualNeutralHost!.Root.Block!=null)
                    edit(f=>f.Block==null?f:f with{Block=f.Block with{PaidFrame=t==497?497:-1}});
                break;
            case 554:
            case 640:
                Bad(c=>c with{LastId=59});
                Bad(c=>c with{Ready=-1});
                edit(f=>f with{PrecedingHelper=f.PrecedingHelper! with{PaidFrame=t-1}});
                corrupt(c=>c with{Press=chain.Attempt!.Press});
                break;
        }
    }
}
