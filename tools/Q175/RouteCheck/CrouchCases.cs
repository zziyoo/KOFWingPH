using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Input;

// Input schedules only. The compiler and live session receive no expected states.
internal sealed record CrouchCase(int Release,InputBits Remaining,int Count,int Punch)
{
    internal static Dictionary<string,CrouchCase> Cases {get;}=new()
    {
        ["together"]=new(644,0,0,695),
        ["down-up"]=new(644,InputBits.Left,4,705),
        ["back-up"]=new(644,InputBits.Down,30,681),
        ["early-both"]=new(638,0,0,693),
        ["during"]=new(638,InputBits.Down,18,663),
        ["long"]=new(747,InputBits.Left,9,835),
        ["hold"]=new(693,0,0,720)
    };

    internal FrameInput Keys(int t,int seat)
    {
        var back=seat==0?InputBits.Left:InputBits.Right;
        var k=t<Release?back|InputBits.Down:
            t<Release+Count?(Remaining==InputBits.Left?back:Remaining):
            t==Punch?InputBits.LightPunch:0;
        var peer=t==888?InputBits.LightPunch:0;
        return new(t,seat==0?k:peer,seat==0?peer:k);
    }

    internal int DownUp=>Release+(Remaining==InputBits.Down?Count:0);
    internal int BackUp=>Release+(Remaining==InputBits.Left?Count:0);

    internal static SourceLaunch MoveStart(SourceLaunch q)
    {
        var r=q.Route!;
        var e=r.Exit!;
        var edit=q with{Route=r with{Exit=e with{Start=e.Start+1},Seal=null}};
        var stamp=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(edit)));
        return edit with{Route=edit.Route! with{Seal=stamp}};
    }

    internal static void CheckPhase(int t,int seat,SourceActualNeutralFrame before,
        SourceActualNeutralFrame after,int[] times,IEnumerable<string> pre,IEnumerable<string> run,
        IEnumerable<string> post,IEnumerable<string> motion)
    {
        int id=56+seat;
        int state=after.State;
        int age=after.Time-1;
        bool first=age==0;
        bool key=first && (state is 12 or 20 || state==0 && before.State==20);
        string Prior(int anim)=>$"{id}/{before.State}/{before.PreviousState}/{before.Time}/{anim}/true";
        string Current(int anim)=>$"{id}/{state}/{after.PreviousState}/{age}/{anim}/true";
        string early=key?Current(before.Animation):Prior(before.Animation);
        string body=key && state==12?Current(after.Animation):early;
        string late=first && state==11?body:Current(after.Animation);
        int physics=state is 140 or 11?2:1;
        int animTime=after.AirTime-1-times.Sum();
        string exit=$"{id}/{state}/{after.PreviousState}/{age}/{after.Animation}/{animTime}/{physics}/{physics}/true/false";
        if(!pre.Contains(early) || !run.Contains(body) || !post.Contains(late) || !motion.Contains(exit))
            throw new InvalidDataException($"guard phases at {t} expected {early} / {body} / {late} / {exit}");
    }
}
