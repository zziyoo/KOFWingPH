using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

static class Reselect
{
    internal static readonly string[] Routes=["nearfar","farnear","twoblocks","evade","press",
        "answer","reverse","recover","charged"];
    internal static int Power(string route)=>route=="charged"?1999:1000;

    internal static InputBits Input(string route,int role,int t,InputBits f,InputBits back)
    {
        if(t<519)
        {
            string start=route switch {
                "twoblocks"=>"guard","press" or "farnear" or "reverse"=>"outside",
                "recover"=>"miss","charged"=>"pressed",_=>"inside"};
            return Close.Input(start,role,t,f,back);
        }
        const InputBits x=InputBits.LightPunch;
        if(role==0)
        {
            if(route=="nearfar" && t is >=525 and <528 ||
               route=="twoblocks" && t is >=525 and <528 or >=599 and <615 ||
               route=="press" && t is >=525 and <536 ||
               route=="answer" && t is >=589 and <598)return f;
            if(route=="evade" && t is >=525 and <531 || route=="reverse" && t is >=633 and <647)return back;
            return (route switch{
                "answer"=>t==635,"reverse"=>t==560,"recover"=>t is 558 or 630,
                "evade"=>t is 560 or 635 or 672,_=>t is 560 or 635})?x:0;
        }
        if(route=="nearfar" && t is >=590 and <603 ||
           route is "farnear" or "reverse" && t is >=527 and <537 ||
           route=="evade" && t is >=590 and <605 || route=="press" && t is >=525 and <535 ||
           route=="answer" && t is >=589 and <594 || route=="recover" && t is >=521 and <535 ||
           route=="charged" && t is >=590 and <600)return f;
        if(route is "press" or "twoblocks" && t is >=561 and <575 ||
           route=="recover" && t is >=590 and <594)return back;
        return route=="answer" && t==554 || route=="reverse" && t==632?x:0;
    }

    internal static void RejectChanges(BattleState state,int seat,Action<Func<SourcePublicCast,SourcePublicCast>> corrupt,
        Action<Func<SourceActualNeutralFrame,SourceActualNeutralFrame>> edit)
    {
        var chain=state.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!;
        var sequence=chain.Sequence!;
        void Bad(SourceNormalSequence? s)=>corrupt(c=>c with{Chain=chain with{Sequence=s}});
        if(sequence.Push is {} push)
            Bad(sequence with{Push=push with{Overlap=push.Overlap^1}});
        if(sequence.Last is not {} q || state.Frame!=q.Frame+1 && state.Frame!=q.Frame+4 && state.Frame!=699)return;
        Bad(null);
        Bad(sequence with{Last=q.Earlier});
        Bad(sequence with{Last=q with{State=q.State==205?200:205}});
        Bad(sequence with{Last=q with{Attacker=1-q.Attacker}});
        Bad(sequence with{Last=q with{Earlier=q}});
        Bad(sequence with{Last=q with{DefenderX=q.AttackerX}});
        if(q.Earlier is {} previous)
        {
            Bad(sequence with{Last=q with{Earlier=previous with{State=previous.State==205?200:205}}});
            if(state.Fighter(seat).SourceActualNeutralHost!.Root.Session is {Count:>0})
                edit(f=>f with{Session=f.Session!.Select(h=>h with{
                    Boundary=h.Boundary with{SourceSite=999}}).ToArray()});
            if(state.Fighter(seat).SourceActualNeutralHost!.Root.Exchanges!=null)
                edit(f=>f with{Exchanges=f.Exchanges! with{Earned=0}});
        }
    }
}
