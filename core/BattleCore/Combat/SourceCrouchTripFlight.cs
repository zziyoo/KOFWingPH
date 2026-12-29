using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchTripCursor(int Time,int Air,int Facing,int HitTime,float HitX,float HitY,float X,float Y,float Vx,float Vy);
public sealed record SourceCrouchTripStep(SourceCrouchTripCursor? Next,int? TargetState,float X,float Y,float Vx,float Vy,int[] Sites);

/// <summary>Source-owned 5071 trip flight from the real 5070 handoff. Original
/// 440 HitDef, opposite-facing quiet unit-scale grounded admission, no wall or
/// external motion. The landing request exposes pre-nested 5100 entry motion;
/// the newly requested body's subsequent ground/bounce motion is not modeled.</summary>
public sealed class SourceCrouchTripFlight
{
    public const string Fingerprint="8ea4643072635d01584887129056f2bcc38e4585504400ca64ff82eadad544ee";
    private readonly JsonElement[] _rows,_velocity;
    private readonly int _airHitTime;
    private readonly float _yaccel;
    public float HitYAcceleration=>_yaccel;
    private SourceCrouchTripFlight(JsonElement[] rows,JsonElement[] velocity,int airHitTime,float yaccel)=>(_rows,_velocity,_airHitTime,_yaccel)=(rows,velocity,airHitTime,yaccel);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceCrouchTripFlight Parse(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==Fingerprint,"Unreviewed source trip product");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;var h=d.GetProperty("header");
        Need(N(d,"format")==1&&N(d,"state")==5071&&S(h,"type")=="A"&&S(h,"movetype")=="H"&&S(h,"physics")=="N"&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign trip owner");
        var rows=d.GetProperty("rows").EnumerateArray().Select(r=>r.Clone()).ToArray();
        Need(rows.Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,3))&&rows.Select(r=>S(r,"kind")).SequenceEqual(new[]{"hitvelset","veladd","changestate"}),"Foreign trip controllers");
        Need(d.GetProperty("action").EnumerateArray().Select(r=>r.GetInt32()).SequenceEqual(new[]{10,4,4,4,-1}),"Foreign trip AIR");
        var hit=d.GetProperty("hit");var v=hit.GetProperty("velocity").EnumerateArray().Select(r=>r.Clone()).ToArray();Need(N(hit,"state")==440&&v.Length==2,"Foreign trip source HitDef");
        return new(rows,v,N(hit,"airHitTime"),hit.GetProperty("yaccel").GetSingle());
    }
    public SourceCrouchTripCursor Begin(int attack,int previous,int attackerFacing,int facing,int var40,float x,float y,float vx,float vy)
    {
        Need(attack==440&&previous==5070&&attackerFacing is -1 or 1&&facing==-attackerFacing&&var40==0&&y==0&&vx==0&&vy==0,"Unproved source trip handoff");
        float Value(JsonElement e){string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");float A(int i)=>Value(a[i]);return k switch{
            "number"=>float.Parse(v,CultureInfo.InvariantCulture),"unary" when v=="-"=>-A(0),"binary" when v=="-"=>A(0)-A(1),"call" when v=="var"&&A(0)==40=>var40,"call" when v=="ifelse"=>A(0)!=0?A(1):A(2),_=>throw new ArgumentException("Foreign trip HitDef expression")};}
        // Source negative velocity is expressed relative to the attacker;
        // native gethit xvel uses the opposing sign in world coordinates.
        var c=new SourceCrouchTripCursor(0,0,facing,_airHitTime,-Value(_velocity[0])*attackerFacing,Value(_velocity[1]),x,y,vx,vy);Validate(c);return c;
    }
    public int AnimTime(SourceCrouchTripCursor c){Need(c.Air>=0,"Foreign infinite trip AIR");return checked(c.Air+1);}
    public void Validate(SourceCrouchTripCursor c)
    {
        Need(c.Time>=0&&c.Air==c.Time&&c.Facing is -1 or 1&&c.HitTime==Math.Max(-1,_airHitTime-c.Time)&&float.IsFinite(c.X)&&float.IsFinite(c.Y)&&float.IsFinite(c.Vx)&&float.IsFinite(c.Vy)&&float.IsFinite(c.HitX)&&float.IsFinite(c.HitY)&&c.HitX*c.Facing<0&&c.HitY<0,"Unproved trip cursor");
    }
    public SourceCrouchTripStep Step(SourceCrouchTripCursor c)
    {
        Validate(c);float vx=c.Vx,vy=c.Vy;int? target=null;var sites=new List<int>();
        double Eval(JsonElement e){string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double A(int i)=>Eval(a[i]);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"time"=>c.Time,"vel y"=>vy,"pos y"=>c.Y,_=>throw new ArgumentException("Foreign trip symbol "+v)};
            if(k=="call"&&v=="gethitvar"&&S(a[0],"value")=="yaccel")return _yaccel;
            Need(k=="binary","Foreign trip expression");double l=A(0),r=A(1);return v switch{"="=>l==r?1:0,">"=>l>r?1:0,">="=>l>=r?1:0,_=>throw new ArgumentException("Foreign trip operator "+v)};
        }
        foreach(var r in _rows)
        {
            if(!r.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)||!r.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0)))continue;
            var p=r.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);sites.Add(N(r,"site"));
            switch(S(r,"kind")){
                case "hitvelset":Need(p["x"]=="1"&&p["y"]=="1","Foreign trip HitVelSet");vx=c.HitX*c.Facing;vy=c.HitY;break;
                case "veladd":vy+=(float)Eval(r.GetProperty("effect"));break;
                case "changestate":target=int.Parse(p["value"]);Need(target==5100,"Foreign landing request");break;
                default:throw new ArgumentException("Foreign trip controller");
            }
            if(target.HasValue)break;
        }
        // No 5071 physics step is executed after the original ChangeState:
        // nested 5100 receives pre-motion velocity, including this tick's add.
        if(target.HasValue)return new(null,target,c.X,c.Y,vx,vy,sites.ToArray());
        float x=c.X+vx*c.Facing,y=c.Y+vy;int hit=Math.Max(-1,c.HitTime-1);var next=c with{Time=checked(c.Time+1),Air=checked(c.Air+1),HitTime=hit,X=x,Y=y,Vx=vx,Vy=vy};Validate(next);
        return new(next,null,x,y,vx,vy,sites.ToArray());
    }
}
