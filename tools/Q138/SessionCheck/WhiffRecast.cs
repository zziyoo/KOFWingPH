using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.IO.Compression;
using NewKOF.BattleCore.Input;

internal static class WhiffRecast
{
    internal static readonly Dictionary<string,int> Start=new(){{"saved",515},{"earlier",514},{"later",516}};
    internal static InputBits Input(string route,int role,int t,InputBits forward,InputBits back)
    {
        if(t<386)return Recast.Input("paid",role,t,forward,back);
        if(role==1)return t is >=432 and <=492?forward:0;
        if(t<=435)return forward;
        if(t is >=481 and <=492)return back;
        if(t==493)return forward;
        if(t==494)return InputBits.LightPunch;
        return (t-Start[route]) switch{0 or 2=>forward,1=>back,3=>InputBits.LightPunch,_=>0};
    }
    internal static string[] Stream(string path)
    {
        using var data=new GZipStream(File.OpenRead(path+".gz"),CompressionMode.Decompress);
        using var reader=new StreamReader(data);
        return reader.ReadToEnd().Split('\n');
    }

    internal static int Observe(BattleState s,BattleStepResult step,int seat,string route,
        IEnumerable<string> pushes,IEnumerable<string> distance,IEnumerable<string> choices,
        IEnumerable<string> buffers,IEnumerable<string> reads,Action<bool,string> check)
    {
        int tick=s.Frame,press=Start[route]+3;
        var requests=step.PublicOpeningRequests!;
        Retry.Choice(s,seat,requests,choices,check);
        var cast=step.State.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        var chain=cast.Chain!;
        var history=chain.Interlude!;
        var left=step.State.Fighter(0).SourceActualNeutralHost!.Root;
        var right=step.State.Fighter(1).SourceActualNeutralHost!.Root;
        string[] expected=history.Push is {} p?
            [$"56/57/{p.Left:x8}/{p.Right:x8}/{p.Overlap:x8}/{left.PositionX:x8}/{right.PositionX:x8}/0.5/0.5/100/100"]:[];
        check(pushes.SequenceEqual(expected),"push, width or frozen slot");
        check(distance.SequenceEqual(tick==494?[$"{56+seat}/42"]:Array.Empty<string>()),"first X body distance");
        bool castNow=tick==198 || tick==press;
        string x=$"{56+seat}/x",special=$"{56+seat}/Orochinagi";
        string[] cmds=castNow?[x,special]:tick==494?[x]:[];
        check(buffers.SequenceEqual(cmds) && reads.SequenceEqual(cmds.Length==0?[]:new[]{cmds[^1],cmds[^1]}),
            "physical buffer and ordered reads");
        if(tick>=494)
            check(history.Miss==494 && history.Attack is {EntryFrame:494} && history.Return==(tick>=502?502:-1) &&
                history.FirstPress==198 && history.LastWalk==435 && history.Back==481 && history.Turn==493 &&
                history.Fresh==(tick>=press-3?press-3:-1) && history.Attack is {HitDefActive:true,ActivatedFrame:494,HitDefSite:18} &&
                (chain.Earlier!=null)==(tick>=press),"lost prefix or first HitDef");
        if(tick>=press)
            check(chain.Earlier is {ActorId:58,PaidFrame:249,ReturnFrame:385} && cast.Press==press &&
                chain.LastId==(tick>=press+48?59:58) && chain.Ready==(tick>=press+187?press+187:-1) &&
                (tick<press+50?cast.Contact==null:cast.Contact is {ActorId:59} hit &&
                  hit.Boundary.Frame==press+50 && hit.Paid==(tick>press+50)),"lost or repeated receipt");
        int next=tick*BattleEvent.MaxEventsPerFrame;
        check(step.Events.Count<=BattleEvent.MaxEventsPerFrame &&
            step.Events.All(e=>e.EventId==next++) &&
            requests.Where(e=>e.Kind=="aux" && e.Aux?.Kind is not
                ("debug" or "intro" or "varrangeset" or "nobardisplay" or "width" or "nothitby" or "hitoverride" or "bindtoparent"))
                .Select(e=>e.Aux).SequenceEqual(step.Events.Where(e=>e.ActualAux!=null).Select(e=>e.ActualAux)),
            "presentation event IDs or controller order");
        return expected.Length;
    }

    internal static void Negatives(BattleState s,int seat,string route,BattleSimulation sim,
        Action<Action> reject,Action<Func<SourcePublicCast,SourcePublicCast>> edit)
    {
        int tick=s.Frame,start=Start[route],press=start+3;
        var f=seat==0?InputBits.Right:InputBits.Left;
        var b=seat==0?InputBits.Left:InputBits.Right;
        void Deny(InputBits key,InputBits other=0)=>reject(()=>sim.Step(s,
            new(tick,seat==0?key:other,seat==0?other:key)));
        void Change(Func<SourceWhiffRecast,SourceWhiffRecast> mutate)=>
            edit(c=>c with{Chain=c.Chain! with{Interlude=mutate(c.Chain.Interlude!)}});
        if(tick==480)Deny(f,b); // funded early-prefix control has its own transfer
        if(tick==493)Deny(f,b);
        if(tick==494){Deny(f);Deny(InputBits.LightPunch|f);}
        if(tick==496){Deny(InputBits.LightPunch);Change(x=>x with{Miss=x.Miss-1});}
        if(tick==503){Change(x=>x with{Return=-1});Deny(f);}
        if(tick==start)Deny(b);
        if(tick==start+1){Deny(f);Change(x=>x with{Fresh=-1});}
        if(tick==start+2)Deny(InputBits.LightPunch);
        if(tick==press)
        {
            Deny(0);Deny(InputBits.LightPunch,b);Deny(InputBits.HeavyPunch);
            edit(c=>c with{StartPower=1999});
            Change(x=>x with{LastWalk=x.LastWalk+1});
        }
        if(tick==press+1)
        {
            Deny(InputBits.LightPunch);
            Change(x=>x with{Attack=x.Attack! with{ActivatedFrame=null}});
            Change(x=>x with{First=x.First+1,FirstTurn=x.FirstTurn+1,FirstPress=x.FirstPress+1});
            edit(c=>c with{Chain=c.Chain! with{Earlier=null}});
        }
        if(tick==press+49)
        {
            Change(x=>x with{Push=x.Push! with{Overlap=0}});
            edit(c=>c with{Helper=c.Helper! with{X=c.Helper.X^1}});
            edit(c=>c with{Chain=c.Chain! with{LastId=58}});
        }
        if(tick==press+51 || tick==press+52)
            edit(c=>c with{Contact=c.Contact! with{Paid=!c.Contact.Paid}});
        if(tick==press+188)
        {
            Deny(f);
            Change(x=>x with{Turn=x.Turn-1});
            edit(c=>c with{Chain=c.Chain! with{Interlude=null}});
        }
    }
}
