using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
namespace NewKOF.BattleCore.Combat;

public readonly record struct SourceRugalPeerIdleFrame(int Time,int Animation,int AirTime,int AnimTime,uint PositionX,int Facing);
internal sealed class SourceRugalPeerIdleProgram
{
    internal const string Digest="6807901713acb3a0b6a320c88018c8d76deafc0dd25dc051a4d582c04e17fc09";
    internal const int IdleDuration=164;
    private readonly JsonElement _rows;
    private readonly int _duration;
    internal SourceRugalPeerIdleProgram(byte[] source)
    {
        if(Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant()!=Digest)
            throw new ArgumentException("Unproved owned receiver idle body.");
        using var d=JsonDocument.Parse(source);_rows=d.RootElement.GetProperty("controllers").Clone();
        _duration=d.RootElement.GetProperty("durations").EnumerateArray().Sum(x=>x.GetInt32());
        if(_duration!=IdleDuration||_rows.GetArrayLength()!=4)throw new ArgumentException("Unproved idle clock.");
    }
    internal SourceRugalPeerIdleFrame Enter(SourceRugalReceiverFrame f,int animTime)
    {
        return Enter(f.Clock,f.PositionX,f.Contact.ReceiverFacing,animTime);
    }
    internal SourceRugalPeerIdleFrame Enter(SourceGroundHitClockFrame clock,uint position,int facing,int animTime)
    {
        if(!clock.Reaction.TerminalRequested||clock.Reaction.VelocityX!=0||!clock.Reaction.Control)
            throw new ArgumentException("Unproved receiver return.");
        return Execute(new(0,clock.Reaction.Animation,clock.Reaction.ControlTick,animTime,position,facing));
    }
    internal SourceRugalPeerIdleFrame EnterTrip(SourceRugalTripCursor c)
    {
        if(!c.TerminalRequested||!c.Control||c.VelocityX!=0||c.VelocityY!=0||c.State!=0||c.Animation!=5120)
            throw new ArgumentException("Unproved actual Trip return.");
        return Execute(new(0,c.Animation,c.AirTime,0,c.PositionX,c.Facing),5120);
    }
    internal SourceRugalPeerIdleFrame Step(SourceRugalPeerIdleFrame f,int previous=5001)
    {
        if(previous is not(5001 or 5120)||f.Time<1||f.Animation!=0||f.AirTime!=((f.Time-1)%_duration)+1||f.AnimTime!=f.AirTime-_duration)
            throw new ArgumentException("Unproved idle cursor.");
        return Execute(f,previous);
    }
    private SourceRugalPeerIdleFrame Execute(SourceRugalPeerIdleFrame f,int prev=5001)
    {
        if(f.Facing is not(-1 or 1))throw new ArgumentException("Unproved receiver facing.");
        int Eval(JsonElement x)
        {
            var kind=x.GetProperty("kind").GetString();var key=x.GetProperty("value").GetString();var a=x.GetProperty("args");
            if(kind=="number")return int.Parse(key!,CultureInfo.InvariantCulture);
            if(kind=="symbol")return key switch{"anim"=>f.Animation,"animtime"=>f.AnimTime,"time"=>f.Time,"vel x"=>0,
                "prevstateno"=>prev,"alive"=>1,_=>throw new ArgumentException("Unproved peer idle observation.")};
            if(kind=="call"&&key=="abs")return Math.Abs(Eval(a[0]));
            if(kind=="unary"&&key=="!")return Eval(a[0])==0?1:0;
            if(kind=="binary")
            {
                int l=Eval(a[0]),r=Eval(a[1]);
                return (key switch{"="=>l==r,"!="=>l!=r,"<"=>l<r,"&&"=>l!=0&&r!=0,"||"=>l!=0||r!=0,_=>throw new ArgumentException("Unsupported receiver idle operator.")})?1:0;
            }
            throw new ArgumentException("Unsupported receiver idle expression.");
        }
        bool All(JsonElement a)=>a.EnumerateArray().All(x=>Eval(x)!=0);
        foreach(var c in _rows.EnumerateArray())
        {
            if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
            var e=c.GetProperty("effect");
            switch(c.GetProperty("kind").GetString())
            {
                case "changeanim":
                    if(Eval(e.GetProperty("value"))!=0)throw new ArgumentException("Foreign receiver animation.");
                    f=f with{Animation=0,AirTime=0,AnimTime=-_duration};break;
                case "velset":
                    if(e.EnumerateObject().Any(x=>x.Name is not("x" or "y")||Eval(x.Value)!=0))
                        throw new ArgumentException("Foreign receiver idle motion.");break;
                default:throw new ArgumentException("Unproved receiver departure.");
            }
        }
        int next=f.AirTime==_duration?1:f.AirTime+1;
        return f with{Time=f.Time+1,AirTime=next,AnimTime=next-_duration};
    }
}
