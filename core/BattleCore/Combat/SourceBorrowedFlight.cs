using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// The state owner supplies the controller program. ChangeAnim and
// SelfAnimExist resolve in the receiving player's own animation library.
internal sealed class SourceBorrowedFlight
{
    internal const string Digest="BF01EAAF8889B0069C05ED8C3CDD572334212338E0CAD1F142E160125DDFD008";
    private readonly JsonElement[] sites;
    private readonly Dictionary<int,int> air;
    internal Dictionary<int,(bool All,int Time)> Exclusions {get;}=new();
    internal int MeterAllowance {get;}
    internal int GuardDistance {get;}
    internal int AnimTime(int animation,int tick)=>air.TryGetValue(animation,out int duration)?
        tick-duration:throw new ArgumentException("Unlinked receiver animation.");
    private static int Int(JsonElement o,string k)=>o.GetProperty(k).GetInt32();
    private static string Text(JsonElement o,string k)=>o.GetProperty(k).GetString()!;
    private static float Float(uint bits)=>BitConverter.UInt32BitsToSingle(bits);

    internal SourceBorrowedFlight(byte[] wire,string actor,string target,JsonElement globals)
    {
        if(Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unproved borrowed release.");
        using var doc=JsonDocument.Parse(wire);
        var p=doc.RootElement;
        var helper=globals.EnumerateArray().Single(c=>Int(c,"line")==Int(p,"helperSite"));
        MeterAllowance=Int(p,"helperAllowance");
        GuardDistance=Int(p,"guardDistance");
        if(Text(p,"archive")!=actor||Text(p,"target")!=target||Text(helper,"kind")!="helper"||
            Int(helper.GetProperty("effect"),"pause")!=MeterAllowance||
            Int(helper.GetProperty("effect"),"id")!=8000)
            throw new ArgumentException("Pause ownership or helper mismatch.");
        foreach(var effect in p.GetProperty("exclusions").EnumerateArray())
        {
            int line=Int(effect,"line");
            var controller=globals.EnumerateArray().Single(c=>Int(c,"line")==line);
            if(Text(controller,"kind")!="nothitby"||controller.GetProperty("all").GetArrayLength()!=0||
                controller.GetProperty("groups").GetRawText()!=effect.GetProperty("groups").GetRawText())
                throw new ArgumentException("Wake-up predicate mismatch.");
            Exclusions.Add(line,(Text(effect,"mask")=="SCA",Int(effect,"time")));
        }
        air=p.GetProperty("tracks").EnumerateArray().ToDictionary(
            a=>Int(a,"action"),a=>a.GetProperty("durations").Deserialize<int[]>()!.Sum());
        sites=p.GetProperty("sites").EnumerateArray().Select(x=>x.Clone()).ToArray();
    }

    private readonly record struct View(int Time,int GameTime,int Round,int Anim,int Tick,uint Y,uint Vy);
    private bool Enabled(JsonElement site,View v)
    {
        float Eval(JsonElement node)
        {
            string op=Text(node,"value");
            var args=node.GetProperty("args");
            float N(int i)=>Eval(args[i]);
            switch(Text(node,"kind"))
            {
                case "number":return float.Parse(op,CultureInfo.InvariantCulture);
                case "symbol":return op switch{
                    "time"=>v.Time,"roundstate"=>v.Round,"gametime"=>v.GameTime,
                    "anim"=>v.Anim,"animtime"=>AnimTime(v.Anim,v.Tick),
                    "vel y"=>Float(v.Vy),"pos y"=>Float(v.Y),
                    _=>throw new ArgumentException("Unknown flight trigger.")};
                case "interval" when op=="=[]":return N(0)>=N(1)&&N(0)<=N(2)?1:0;
                case "call" when op=="selfanimexist":return air.ContainsKey((int)N(0))?1:0;
                case "binary" when op=="%":return N(0)%N(1);
                case "binary":return (op switch{
                    "="=>N(0)==N(1),"!="=>N(0)!=N(1),">"=>N(0)>N(1),">="=>N(0)>=N(1),
                    "&&"=>N(0)!=0&&N(1)!=0,_=>throw new ArgumentException("Unknown flight operator.")})?1:0;
                default:throw new ArgumentException("Unknown flight expression.");
            }
        }
        return site.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)&&
               site.GetProperty("group").EnumerateArray().All(e=>Eval(e)!=0);
    }

    internal bool Step(ref SourceActualNeutralFrame f,ref SourceSpecialBank bank,ref SourceGlobalPause pause,
        int gameTime,int round,List<SourceActualRequest>? requests)
    {
        if(f.State!=1406||f.PreviousState!=1502||f.Time is <0 or >128||bank.StateOwner==bank.Seat||
           f.Time>0&&bank.AirOwner!=bank.Seat||round!=2||pause.Remaining!=0)
            throw new ArgumentException("Unproved flight input.");
        var v=new View(f.Time,gameTime,round,f.Animation,f.AirTime,bank.PositionY,bank.VelocityY);
        bool immune=false;
        foreach(var site in sites)
        {
            if(!Enabled(site,v))continue;
            var p=site.GetProperty("effect");
            int line=Int(site,"line");
            switch(Text(site,"kind"))
            {
                case "velset":
                    f=f with{VelocityX=p.GetProperty("x").GetUInt32()};
                    v=v with{Vy=p.GetProperty("y").GetUInt32()};
                    break;
                case "nothitby" when Text(p,"value")=="SCA":
                    immune=true;
                    break;
                case "changeanim":
                    v=v with{Anim=Int(p,"value"),Tick=0};
                    if(!air.ContainsKey(v.Anim))throw new ArgumentException("Missing receiver AIR.");
                    bank=bank with{AirOwner=bank.Seat};
                    break;
                case "pause":
                    pause=pause.Schedule(bank.Seat,bank.StateOwner,Int(p,"time"));
                    requests?.Add(new(bank.Seat,f.State,line,"aux"){Aux=new("pause",line,Int(p,"time"),0,1,0)});
                    break;
                case "veladd":
                    v=v with{Vy=SourceFloat32.Add(v.Vy,p.GetProperty("y").GetUInt32())};
                    break;
                case "envshake":
                    requests?.Add(new(bank.Seat,f.State,line,"aux")
                        {Aux=new("envshake",line,Int(p,"time"),Int(p,"freq"),Int(p,"ampl"),0)});
                    break;
                case "selfstate" when Int(p,"value")==5100&&immune:
                    f=f with{State=5100,PreviousState=f.State,Time=0,Animation=v.Anim,AirTime=v.Tick};
                    bank=bank with{StateOwner=bank.Seat,VelocityY=v.Vy,AllImmune=1};
                    return true;
                default:throw new ArgumentException("Unproved release controller.");
            }
        }
        if(!immune||bank.AirOwner!=bank.Seat)throw new ArgumentException("Incomplete flight action.");
        uint x=SourceFloat32.Add(f.PositionX,f.Facing==1?f.VelocityX:SourceFloat32.Negate(f.VelocityX));
        f=f with{Time=v.Time+1,Animation=v.Anim,AirTime=v.Tick+1,
            PositionX=BitConverter.SingleToUInt32Bits(Math.Clamp(Float(x),-160f,160f))};
        bank=bank with{VelocityY=v.Vy,PositionY=SourceFloat32.Add(v.Y,v.Vy),AllImmune=1};
        return false;
    }
}
