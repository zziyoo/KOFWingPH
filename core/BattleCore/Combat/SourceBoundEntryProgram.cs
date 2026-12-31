using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

// A bounded source-owned two-contact entry. The caller supplies only the
// neutral origin and physical levels; the post-contact capture root is output.
public sealed record SourceBoundEntryRoot(uint IssuerX,uint ReceiverX,int Facing,int ReceiverIdleAge,int ReceiverLife);
public sealed record SourceBoundEntryCursor(string Identity,SourceBoundEntryRoot Root,string Inputs,
    int State,int Time,uint IssuerX,uint ReceiverX,uint VX,uint ReceiverVX,int ReceiverState,int ReceiverAnimation,
    int ReceiverAge,int ReceiverLife,int HitPause,int Shake,int ReleaseAge,int BackAge,InputBits Held,bool Captured,
    bool GuardRoute=false,int ReceiverTime=0,int GuardMask=0,bool GuardBlockedCapture=false,bool GuardReturned=false);

public sealed class SourceBoundEntryProgram
{
    private readonly string _identity;
    private readonly Dictionary<int,Track> _tracks;
    private readonly SourcePushRect[] _size;
    private readonly float[] _friction;
    private readonly float _approach,_advance,_hitVelocity;
    private readonly int _distance,_window,_damage,_p1Pause,_p2Pause,_crouchStart,_crouchReturn;
    private readonly int[] _firstOffsets,_captureOffsets;
    private GuardProfile? _guard;
    private sealed record GuardProfile(float Back,float Velocity,float Stop,int Distance,int Time,int Chip,int Mask,int CaptureMask,int MinState,int MaxState,int GapMin,int GapMax);

    private sealed record Track(int[] Times,int? Loop,SourcePushRect[][] Hurt,SourcePushRect[][] Strike)
    {
        public int Element(int age)
        {
            int total=Times.TakeWhile(t=>t>0).Sum();
            if(Times[^1]>0&&age>=total)
            {
                if(!Loop.HasValue)return Times.Length-1;
                int prefix=Times.Take(Loop.Value).Sum();
                age=prefix+(age-prefix)%(total-prefix);
            }
            for(int i=0;i<Times.Length;i++){if(Times[i]<0||age<Times[i])return i;age-=Times[i];}
            throw new ArgumentException("Unproved AIR clock.");
        }
        public int Start(int elem)=>Times.Take(elem).Sum();
    }
    private static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float F(uint b)=>BitConverter.UInt32BitsToSingle(b);
    private static void Need(bool v,string m){if(!v)throw new ArgumentException(m);}
    private static string S(JsonElement d,string k)=>d.GetProperty(k).GetString()!;
    private static int I(JsonElement d,string k)=>d.GetProperty(k).GetInt32();
    private static float V(JsonElement d,string k)=>d.GetProperty(k).GetSingle();
    private static SourcePushRect Rect(JsonElement a)=>new(a[0].GetInt32(),a[1].GetInt32(),a[2].GetInt32(),a[3].GetInt32());
    private static bool Inside(uint x)=>float.IsFinite(F(x))&&F(x) is >=-160 and <=160;
    private SourceBoundEntryProgram(JsonElement d,string id)
    {
        _identity=id;_window=I(d,"commandWindow");_distance=I(d,"distance");
        var crouch=d.GetProperty("commonCrouch");
        _crouchStart=crouch.GetProperty("10").Deserialize<int[]>()!.Sum();
        _crouchReturn=crouch.GetProperty("12").Deserialize<int[]>()!.Sum();
        Need(crouch.GetProperty("11").Deserialize<int[]>()!.SequenceEqual(new[]{-1})&&_crouchStart>0&&_crouchReturn>0,"Invalid common crouch track.");
        _approach=V(d,"approach");_advance=V(d,"advance");_hitVelocity=V(d,"hitVelocity");
        _firstOffsets=d.GetProperty("firstOffsets").Deserialize<int[]>()!;
        _captureOffsets=d.GetProperty("captureOffsets").Deserialize<int[]>()!;
        _size=d.GetProperty("size").EnumerateArray().Select(Rect).ToArray();
        _friction=d.GetProperty("friction").Deserialize<float[]>()!;
        _damage=checked((int)Math.Round((double)I(d,"damage")*I(d,"attack")/I(d,"defense"),MidpointRounding.AwayFromZero));
        _p1Pause=d.GetProperty("pauses")[0].GetInt32();_p2Pause=d.GetProperty("pauses")[1].GetInt32();
        _tracks=d.GetProperty("tracks").EnumerateObject().ToDictionary(k=>int.Parse(k.Name),k=>{
            var t=k.Value;SourcePushRect[][] Read(string key)=>t.GetProperty(key).EnumerateArray().Select(a=>a.EnumerateArray().Select(Rect).ToArray()).ToArray();
            return new Track(t.GetProperty("times").Deserialize<int[]>()!,t.GetProperty("loop").Deserialize<int?>(),Read("hurt"),Read("strike"));
        });
        Need(d.GetProperty("command").Deserialize<string[]>()!.SequenceEqual(new[]{"release-down","back","press-a"})&&
            _size.Length==2&&_friction.Length==2&&_window is >0 and <=60&&_damage>0&&_p1Pause>0&&_p2Pause>_p1Pause&&
            _tracks.Keys.Order().SequenceEqual(new[]{0,1400,1405,1410,5012,5017}),"Invalid entry program.");
    }
    public static SourceBoundEntryProgram Parse(byte[] wire,string pin,byte[] capture,string capturePin)
    {
        Need(Convert.ToHexString(SHA256.HashData(wire)).Equals(pin,StringComparison.OrdinalIgnoreCase)&&
            Convert.ToHexString(SHA256.HashData(capture)).Equals(capturePin,StringComparison.OrdinalIgnoreCase),"Wrong entry/capture source digest.");
        using var doc=JsonDocument.Parse(wire);using var cap=JsonDocument.Parse(capture);var d=doc.RootElement;var c=cap.RootElement;
        Need(S(d,"schema")=="source-bound-entry-v1"&&S(d,"capture").Equals(capturePin,StringComparison.OrdinalIgnoreCase)&&
            S(d,"issuer")==S(c,"issuer")&&S(d,"receiver")==S(c,"receiver")&&I(c,"entry")==1410,"Entry/capture source mismatch.");
        return new(d,pin.ToUpperInvariant());
    }
    public static SourceBoundEntryProgram Parse(byte[] wire,string pin,byte[] capture,string capturePin,byte[] guard,string guardPin)
    {
        var p=Parse(wire,pin,capture,capturePin);
        Need(Convert.ToHexString(SHA256.HashData(guard)).Equals(guardPin,StringComparison.OrdinalIgnoreCase),"Wrong guard source digest.");
        using var doc=JsonDocument.Parse(guard);using var ep=JsonDocument.Parse(wire);var d=doc.RootElement;var e=ep.RootElement;
        Need(S(d,"schema")=="source-bound-guard-v1"&&S(d,"entry").Equals(pin,StringComparison.OrdinalIgnoreCase)&&
            S(d,"issuer")==S(e,"issuer")&&S(d,"receiver")==S(e,"receiver")&&S(d,"captureAttribute")=="ST","Guard/entry source mismatch.");
        foreach(var k in d.GetProperty("tracks").EnumerateObject())
        {
            var t=k.Value;SourcePushRect[][] Read(string key)=>t.GetProperty(key).EnumerateArray().Select(a=>a.EnumerateArray().Select(Rect).ToArray()).ToArray();
            p._tracks.Add(int.Parse(k.Name),new(t.GetProperty("times").Deserialize<int[]>()!,t.GetProperty("loop").Deserialize<int?>(),Read("hurt"),Read("strike")));
        }
        var range=d.GetProperty("throwBlockRange");p._guard=new(V(d,"backVelocity"),V(d,"guardVelocity"),V(d,"stopThreshold"),I(d,"guardDistance"),I(d,"guardTime"),
            checked((int)Math.Round((double)I(d,"guardDamage")*I(e,"attack")/I(e,"defense"),MidpointRounding.AwayFromZero)),
            I(d,"throwMask"),I(d,"captureMask"),range[0].GetInt32(),range[1].GetInt32(),I(d,"gapMin"),I(d,"gapMax"));
        Need(p._guard.Chip>0&&p._guard.Time>0&&(p._guard.Mask&p._guard.CaptureMask)!=0&&
            new[]{21,125,135,145,155}.All(p._tracks.ContainsKey),"Unproved standing guard profile.");
        return p;
    }
    public SourceBoundEntryCursor Start(SourceBoundEntryRoot r)
    {
        ArgumentNullException.ThrowIfNull(r);
        Need(r.Facing is -1 or 1&&Inside(r.IssuerX)&&Inside(r.ReceiverX)&&
            F(r.IssuerX)==-F(r.ReceiverX)&&(F(r.ReceiverX)-F(r.IssuerX))*r.Facing is >=40 and <=130&&r.ReceiverLife>_damage&&r.ReceiverIdleAge is >=0 and <2000,"Invalid neutral entry root.");
        return new(_identity,r,"",0,0,r.IssuerX,r.ReceiverX,0,0,0,0,r.ReceiverIdleAge,r.ReceiverLife,0,0,-1,-1,0,false);
    }
    private SourceBoundEntryCursor Replay(SourceBoundEntryCursor c)
    {
        Need(c.Identity==_identity&&c.Inputs.Length%2==0&&c.Inputs.Length<=240&&c.Inputs.All(x=>x is >='0' and <='9' or >='A' and <='F'),"Invalid entry cursor.");
        var q=Start(c.Root);
        for(int i=0;i<c.Inputs.Length;i+=2)
        {
            Need(!q.Captured&&!q.GuardReturned,"Entry already terminal.");
            q=Advance(q,(InputBits)Convert.ToByte(c.Inputs.Substring(i,2),16),c.GuardRoute?(c.Root.Facing==1?InputBits.Right:InputBits.Left):0);
        }
        Need(q==c,"Unreachable entry cursor.");
        return q;
    }
    public SourceBoundEntryCursor Step(SourceBoundEntryCursor c,InputBits issuer,InputBits receiver)
    {
        Need(!c.Captured&&!c.GuardReturned,"Entry already terminal.");
        return Advance(Replay(c),issuer,receiver);
    }
    public SourceBoundCaptureRoot CaptureRoot(SourceBoundEntryCursor c)
    {
        Replay(c);Need(c.Captured,"No authorized capture.");
        return new(c.IssuerX,0,c.ReceiverX,0,c.Root.Facing,-c.Root.Facing,c.ReceiverAnimation,c.ReceiverLife);
    }
    private static bool Touch(SourcePushRect a,SourcePushRect d,float ax,float dx,int facing)
    {
        float al=ax+(facing==1?a.Left:-a.Right),ar=ax+(facing==1?a.Right:-a.Left);
        float dl=dx+(facing==-1?d.Left:-d.Right),dr=dx+(facing==-1?d.Right:-d.Left);
        return MathF.Min(ar,dr)>=MathF.Max(al,dl)&&Math.Min(a.Bottom,d.Bottom)>=Math.Max(a.Top,d.Top);
    }
    private SourceBoundEntryCursor AdvanceGuard(SourceBoundEntryCursor c,int oldState)
    {
        var p=_guard!;int st=c.ReceiverState,t=c.ReceiverTime,anim=c.ReceiverAnimation,age=c.ReceiverAge;
        float x=F(c.ReceiverX),v=F(c.ReceiverVX);int life=c.ReceiverLife;
        int mask=st>=p.MinState&&st<=p.MaxState?p.Mask:0;
        bool inDist=oldState is >=1400 and <=1410&&(x-F(c.IssuerX))*c.Root.Facing<=p.Distance;
        void Change(int state,int action){st=state;t=0;anim=action;age=0;}
        if(st==0)Change(20,21);
        if(st==20&&inDist)Change(120,125);
        if(st==120&&t>=_tracks[125].Times.Sum())Change(130,135);
        if(st==150)
        {
            if(t==0){life-=p.Chip;anim=155;age=0;}
            if(c.Shake==0){Change(151,155);v=p.Velocity;}
        }
        if(st==151&&t>=p.Time){Change(130,135);v=0;}
        if(st==130&&!inDist)Change(140,145);
        if(st==20)v=p.Back;
        if(st!=150)
        {
            x=Math.Clamp(x-v*c.Root.Facing,-160,160);v*=_friction[1];
            if(MathF.Abs(v)<p.Stop)v=0;
        }
        return c with{ReceiverState=st,ReceiverTime=t+1,ReceiverAnimation=anim,ReceiverAge=age+1,
            ReceiverX=B(x),ReceiverVX=B(v),ReceiverLife=life,GuardMask=mask};
    }
    private SourceBoundEntryCursor Advance(SourceBoundEntryCursor c,InputBits key,InputBits receiver)
    {
        var facing=c.Root.Facing;var back=facing==1?InputBits.Left:InputBits.Right;
        int age=c.Inputs.Length/2;
        bool guard=receiver!=0;
        Need((age==0||guard==c.GuardRoute)&&(!guard||_guard!=null&&receiver==(facing==1?InputBits.Right:InputBits.Left)&&
            (F(c.Root.ReceiverX)-F(c.Root.IssuerX))*facing>=_guard.GapMin&&(F(c.Root.ReceiverX)-F(c.Root.IssuerX))*facing<=_guard.GapMax),"Unproved receiver input for entry.");
        int oldState=c.State;float initialReceiverX=F(c.ReceiverX);
        if(guard)c=AdvanceGuard(c,oldState);
        c=c with{GuardRoute=guard};
        Need(age<120&&(key==0||key==InputBits.Down||key==back||key==(back|InputBits.LightPunch)||key==InputBits.LightPunch),"Unsupported entry input sample.");
        c=c with{Inputs=c.Inputs+((byte)key).ToString("X2")};
        if(c.State is 0 or 10 or 11 or 12&&!(guard&&age>0&&c.State==0))
        {
            int release=c.ReleaseAge,away=c.BackAge;
            if(release>=0&&age-release>=_window)release=away=-1;
            bool completed=away>=0&&key.HasFlag(InputBits.LightPunch)&&!c.Held.HasFlag(InputBits.LightPunch);
            if(c.Held==InputBits.Down&&key!=InputBits.Down)release=age;
            if(release>=0&&key.HasFlag(back)&&!c.Held.HasFlag(back))away=age;
            c=c with{ReleaseAge=release,BackAge=away,Held=key};
            if(completed)c=c with{State=1400,Time=0,ReleaseAge=-1,BackAge=-1};
            else
            {
                Need(key==InputBits.Down&&(c.State is 0 or 10 or 11)||c.State is 10 or 11&&key==back||
                    c.State==12&&key==0&&c.Time<_crouchReturn,"Outside neutral command prefix.");
                int state=key==InputBits.Down?(c.State==11||c.State==10&&c.Time>=_crouchStart?11:10):12;
                return c with{State=state,Time=c.State==state?c.Time+1:1,ReceiverAge=guard?c.ReceiverAge:c.ReceiverAge+1};
            }
        }
        else Need(key==0,"Additional inputs during this entry are not admitted.");

        int s=c.State,t=c.Time,ds=c.ReceiverState,da=c.ReceiverAnimation,dt=c.ReceiverAge;
        float ax=F(c.IssuerX),dx=F(c.ReceiverX),vx=F(c.VX),dv=F(c.ReceiverVX);
        int life=c.ReceiverLife,shake=c.Shake,pause=c.HitPause;
        bool active=pause==0,hitWasPending=ds==5000&&shake==_p2Pause;
        if(!guard)
        {
        if(hitWasPending){life-=_damage;da=5012;dt=0;}
        else if(ds==0)dt++;
        else if(ds==5000&&shake==0){ds=5001;dv=_hitVelocity;dt=0;}
        if(ds==5001&&da==5012&&dt>=_tracks[5012].Times.Sum()){da=5017;dt=0;}
        }
        if(active)
        {
            if(s==1400&&t>=_tracks[1400].Start(1)&&t<=_tracks[1400].Start(5)&&
                (initialReceiverX-ax)*facing-_size[0].Right-_size[1].Right<_distance){s=1405;t=0;vx=0;}
            if(s==1405&&(c.ReceiverState==5000||c.ReceiverState==150)){s=1410;t=0;vx=0;}
            if(guard&&s==1410&&t>=_tracks[s].Times.Sum()){s=0;t=0;vx=0;}
            if(s==0)return c with{State=0,Time=t+1,VX=0,GuardReturned=c.ReceiverState==140&&c.GuardBlockedCapture};
            var tr=_tracks[s];
            Need(t<tr.Times.Sum(),"Entry missed its controlled contact window.");
            if(s==1400&&t>=tr.Start(1)&&t<=tr.Start(6))vx=_approach;
            if(s==1405)
            {
                if(t==tr.Start(1))ax+=facing*_firstOffsets[0];
                if(t==tr.Start(5))ax+=facing*_firstOffsets[1];
                if(t<tr.Start(2))vx=_advance;
                if(t==tr.Start(4))vx=0;
            }
            if(s==1410)
            {
                if(t==0||t==tr.Start(2))ax+=facing*_captureOffsets[0];
                if(t==tr.Start(1))ax+=facing*_captureOffsets[1];
            }
            ax=Math.Clamp(ax+vx*facing,-160,160);
            vx*= _friction[0];
        }
        if(ds==5001){dx=Math.Clamp(dx-dv*facing,-160,160);dv*=_friction[1];}
        var attackTrack=_tracks[s];int ae=attackTrack.Element(t);
        var defenderTrack=_tracks[da];int de=defenderTrack.Element(dt);
        var push=SourcePushGeometry.Resolve(new(B(ax),0,facing,_size[0],attackTrack.Hurt[ae]),
            new(B(dx),0,-facing,_size[1],defenderTrack.Hurt[de]),B(-160),B(160));
        ax=F(push.FirstX);dx=F(push.SecondX);
        if(shake>0)shake--;
        if(pause>0)pause--;
        bool contact=active&&attackTrack.Strike[ae].Any(a=>defenderTrack.Hurt[de].Any(d=>Touch(a,d,ax,dx,facing)));
        bool captured=false;
        if(contact&&s==1405&&ds==0)
        {
            ds=5000;shake=_p2Pause;pause=_p1Pause-1;
        }
        else if(guard&&contact&&s==1405&&ds is 120 or 130)
        {
            ds=150;dv=0;shake=_p2Pause;pause=_p1Pause-1;
            c=c with{ReceiverTime=0};
        }
        else if(guard&&contact&&s==1410)
        {
            Need((c.GuardMask&_guard!.CaptureMask)!=0,"Unguarded capture on a guarded route.");
            c=c with{GuardBlockedCapture=true};
        }
        else if(contact&&s==1410&&ds==5001&&t==attackTrack.Start(2))
        {s=1415;ds=1420;captured=true;}
        if(ds==5001)dt++;
        return c with{State=s,Time=captured?0:t+(active?1:0),IssuerX=B(ax),ReceiverX=B(dx),VX=B(vx),ReceiverVX=B(dv),
            ReceiverState=ds,ReceiverAnimation=da,ReceiverAge=dt,ReceiverLife=life,Shake=shake,HitPause=pause,Captured=captured};
    }
}
