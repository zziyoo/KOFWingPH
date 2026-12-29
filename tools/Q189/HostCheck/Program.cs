using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

const string Digest="2075b836d8c1b80e6ec67ef645716c661b2e7f82c00f48fa6897b9911af0cd4e";
var program=SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[0]));
var host=new SourceAuthoredPostureHost(program);
uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
int assertions=0,steps=0,restores=0,returns=0,rejections=0;
void Eq<T>(T a,T b,string n){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{n}: got {a}, expected {b}");assertions++;}
void Refuse(Action f,string n){try{f();}catch(ArgumentException){rejections++;return;}throw new Exception("Accepted "+n);}
var held=host.Begin(0,true,0,0,1,true);
Eq(held.Frame!.State,10,"first crouch state");Eq(held.Frame.Time,1,"first crouch clock");Eq(held.Frame.AnimTime,-3,"first crouch animation");
var tap=host.Step(held,false,0,Bits(80f));
Eq(tap.Frame!.State,12,"release during state10");Eq(tap.Frame.Time,1,"early rise clock");Eq(tap.Frame.AnimTime,-3,"early rise animation");
var repress=host.Step(tap,true,0,Bits(80f));Eq(repress.Frame!.State,10,"re-hold during state12");Eq(repress.Frame.Time,1,"re-hold fresh state");
var data=File.ReadAllBytes(args[1]);
if(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()!=Digest)throw new Exception("Unproved native host projection");
using var doc=JsonDocument.Parse(data);var routes=doc.RootElement.GetProperty("routes");
Eq(routes.GetArrayLength(),10,"mirrored native routes");
foreach(var route in routes.EnumerateArray())
{
    int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    uint U(JsonElement e,string k)=>e.GetProperty(k).GetUInt32();
    bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    string name=$"{route.GetProperty("label").GetString()}:{N(route,"seat")}";
    SourceAuthoredPostureCursor? cursor=null;
    foreach(var e in route.GetProperty("steps").EnumerateArray())
    {
        string tick=$"{name}:{N(e,"tick")}";
        bool down=B(e,"down");
        if(cursor is null)
            cursor=host.Begin(N(route,"initialState"),B(route,"initialControl"),0,U(route,"initialVelocityX"),N(route,"initialFacing"),down);
        else
        {
            var saved=JsonSerializer.SerializeToUtf8Bytes(cursor);
            var restored=JsonSerializer.Deserialize<SourceAuthoredPostureCursor>(saved)!;
            host.Validate(restored);
            Eq(restored,cursor,tick+" snapshot bits");
            var live=host.Step(cursor,down,U(e,"ownX"),U(e,"opponentX"));
            var replay=host.Step(restored,down,U(e,"ownX"),U(e,"opponentX"));
            Eq(replay,live,tick+" resumed deterministic result");restores++;
            cursor=live;
        }
        steps++;Eq(cursor.Facing,N(e,"facing"),tick+" facing");
        var expected=N(e,"state");
        if(expected==0)
        {
            Eq(cursor.ReturnedToNeutral,true,tick+" return boundary");
            Eq(cursor.Frame,null,tick+" no trace-fed neutral state");returns++;
        }
        else
        {
            Eq(cursor.ReturnedToNeutral,false,tick+" posture active");
            var f=cursor.Frame!;
            Eq(f.State,expected,tick+" state");Eq(f.Time,N(e,"time"),tick+" state time");
            Eq(f.Animation,N(e,"animation"),tick+" animation");Eq(f.AnimTime,N(e,"animTime"),tick+" AIR time");
            Eq(f.Control,B(e,"control"),tick+" control");Eq(f.VelocityX,U(e,"velocityX"),tick+" binary32 velocity");
        }
    }
    Eq(cursor!.ReturnedToNeutral,true,name+" closed local handoff");
    Refuse(()=>host.Step(cursor,true,0,Bits(80f)),name+" external neutral destination");
}
Eq(steps,1204,"all native ticks");Eq(restores,1194,"all post-entry restores");Eq(returns,10,"native return boundaries");
// Domain rejection: no hidden state, nonfinite geometry, or forged clock.
Refuse(()=>host.Begin(100,true,0,0,1,true),"unproved run-entry exception");
Refuse(()=>host.Begin(0,false,0,0,1,true),"no control");Refuse(()=>host.Begin(0,true,0,0,1,false),"no down");
Refuse(()=>host.Begin(0,true,0,0x7f800000,1,true),"infinite velocity");
Refuse(()=>host.Validate(held with{Facing=0}),"unknown facing");
Refuse(()=>host.Validate(held with{Frame=held.Frame! with{AnimTime=-4}}),"forged finite clock");
Refuse(()=>host.Validate(held with{Frame=held.Frame! with{VelocityX=Bits(1f)}}),"foreign movement");
Refuse(()=>host.Validate(held with{Frame=held.Frame! with{Control=false}}),"foreign control");
Refuse(()=>host.Validate(held with{Frame=held.Frame! with{Physics="S"}}),"foreign physics");
Refuse(()=>host.Step(held,true,0x7fc00000,0),"nonfinite geometry");
Refuse(()=>host.Validate(held with{Frame=held.Frame! with{VelocityX=0x80000000}}),"forged signed zero on entry");
Refuse(()=>host.Validate(tap with{Frame=tap.Frame! with{VelocityX=0x80000000}}),"forged signed zero after standing cutoff");
var neutralCrouch=held;while(neutralCrouch.Frame!.State==10)neutralCrouch=host.Step(neutralCrouch,true,0,Bits(80f));
var epsilon=host.Step(neutralCrouch,true,0,Bits(-0.00001f));Eq(epsilon.Facing,1,"native distance epsilon no turn");
var crossed=host.Step(epsilon,true,0,Bits(-2f));Eq(crossed.Facing,-1,"actual behind turns");Eq(crossed.Frame!.VelocityX,0x80000000u,"signed zero preserved in crouch");
var rise=host.Step(crossed,false,0,Bits(-2f));Eq(rise.Frame!.VelocityX,0u,"standing cutoff canonicalizes zero");
Console.WriteLine(JsonSerializer.Serialize(new{nativeRoutes=routes.GetArrayLength(),steps,restores,returns,assertions,rejections,externalWorldGeometry=true,productionBattleSession=false,fullCharacter=false}));
