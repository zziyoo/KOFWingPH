using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

// Detached, provenance-pinned body clock. It hands off on SelfState rather
// than pretending to execute the receiver's own common-state program.
public sealed record BorrowedBodyCursor(string Identity,int State,int Time,int Animation,string AnimationOwner,
    int AnimationClock,int Element,int Facing,uint X,uint Y,uint VX,uint VY,bool Alive,uint HitX,
    int ShakeFrames,int Ticks,int Mask,bool Returned,int OriginAnimation,int OriginClock,uint OriginX,uint OriginY)
{
    public int? ReturnControl {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public BorrowedBodyScreenBound? ScreenBound {get;init;}
}

public sealed record BorrowedBodyScreenBound(bool Value,bool MoveCameraX,bool MoveCameraY);
// This receipt preserves the ordered peer context used by a detached receiver
// body. Replay proves its consistency, not the authority of external samples.
public sealed record BorrowedBodyPeerCursor(BorrowedBodyCursor Body,string PeerHistory);

public sealed class SourceBorrowedBody
{
    private readonly string _identity;
    private readonly int _entry;
    private readonly bool _peerContext;
    private readonly bool _enemyState;
    private readonly bool _screenBound;
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<(string,int),int[]> _tracks;
    private readonly HashSet<int> _returns;
    private static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float F(uint b)=>BitConverter.UInt32BitsToSingle(b);
    private static bool Truth(uint b)=>SourceFloat32.Sign(b)!=0;
    private static uint Bool(bool b)=>B(b?1:0);
    private static string S(JsonElement e,string key)=>e.GetProperty(key).GetString()!;
    private static int I(JsonElement e,string key)=>e.GetProperty(key).GetInt32();
    private static int Integer(uint b)
    {
        float n=F(b);if(!float.IsFinite(n)||n!=MathF.Truncate(n)||n<0||n>1000000)throw new ArgumentException("Invalid integer operand.");
        return (int)n;
    }
    private SourceBorrowedBody(JsonElement e,string identity)
    {
        _identity=identity;_entry=I(e,"entry");
        _peerContext=S(e,"schema")=="borrowed-body-v2";
        if(_peerContext)
        {
            var context=e.GetProperty("context");
            _enemyState=context.GetProperty("enemyState").GetBoolean();
            _screenBound=context.GetProperty("screenBound").GetBoolean();
            if(!_enemyState&&!_screenBound)throw new ArgumentException("Empty peer context contract.");
        }
        _states=e.GetProperty("states").EnumerateArray().ToDictionary(s=>I(s,"state"),s=>s.Clone());
        _tracks=e.GetProperty("tracks").EnumerateArray().ToDictionary(t=>(S(t,"owner"),I(t,"action")),t=>t.GetProperty("durations").Deserialize<int[]>()!);
        _returns=e.GetProperty("returns").Deserialize<int[]>()!.ToHashSet();
        if(!_states.ContainsKey(_entry)||_states.Count>32||_returns.Count==0||_tracks.Values.Any(t=>t.Length==0||t.Take(t.Length-1).Any(v=>v<=0)||t[^1]==0||t[^1]<-1))
            throw new ArgumentException("Invalid borrowed body program.");
    }
    // expectedDigest must come from independently authenticated source compilation,
    // never from a caller requesting a move. No global roster admission is implied.
    public static SourceBorrowedBody Parse(byte[] product,string expectedDigest)
    {
        if(!string.Equals(Convert.ToHexString(SHA256.HashData(product)),expectedDigest,StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Borrowed body source identity mismatch.");
        using var d=JsonDocument.Parse(product);
        var e=d.RootElement;if(S(e,"schema") is not("borrowed-body-v1" or "borrowed-body-v2"))throw new ArgumentException("Wrong body schema.");
        return new(e,expectedDigest.ToUpperInvariant());
    }
    private int[] Track(BorrowedBodyCursor c)=>_tracks.TryGetValue((c.AnimationOwner,c.Animation),out var t)?t:throw new ArgumentException("Unproved current animation clock.");
    private int Element(BorrowedBodyCursor c)
    {
        var track=Track(c);int now=c.AnimationClock;
        for(int i=0;i<track.Length;i++){if(track[i]<0||now<track[i])return i+1;now-=track[i];}
        return 1;
    }
    private int AnimTime(BorrowedBodyCursor c)
    {
        var t=Track(c);return c.AnimationClock-(t[^1]<0?-1:t.Sum());
    }
    private int? ElementTime(BorrowedBodyCursor c,int elem)
    {
        var track=Track(c);
        if(elem<1||elem>track.Length)return null; // native undefined: trigger is false
        return c.AnimationClock-track.Take(elem-1).Sum();
    }
    private uint Eval(JsonElement e,BorrowedBodyCursor c,int? enemyState=null)
    {
        string kind=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");
        uint At(int n)=>Eval(a[n],c,enemyState);
        if(kind=="number")
        {
            uint bits=B(float.Parse(v,CultureInfo.InvariantCulture));
            if(!SourceFloat32.Finite(bits))throw new ArgumentException("Non-finite expression.");return bits;
        }
        if(kind=="symbol")return v switch{
            "time"=>B(c.Time),"animtime"=>B(AnimTime(c)),"pos x"=>c.X,"pos y"=>c.Y,
            "vel x"=>c.VX,"vel y"=>c.VY,"alive"=>Bool(c.Alive),"facing"=>B(c.Facing),
            "hitshakeover"=>Bool(c.Ticks>=c.ShakeFrames),_=>throw new ArgumentException("Unsupported borrowed symbol.")};
        if(kind=="redirect"&&_peerContext&&_enemyState&&enemyState.HasValue&&a.GetArrayLength()==2&&
            S(a[0],"kind")=="symbol"&&S(a[0],"value")=="enemy"&&S(a[1],"kind")=="symbol"&&S(a[1],"value")=="stateno")
            return B(enemyState.Value);
        if(kind=="unary")return v switch{"-"=>SourceFloat32.Negate(At(0)),"+"=>At(0),"!"=>Bool(!Truth(At(0))),_=>throw new ArgumentException("Unsupported unary.")};
        if(kind=="call")return v switch{"ifelse"=>Truth(At(0))?At(1):At(2),"gethitvar" when S(a[0],"value")=="xvel"=>c.HitX,_=>throw new ArgumentException("Unsupported call.")};
        if(kind=="legacy-animelem"){int? time=ElementTime(c,Integer(At(0)));return time.HasValue?Compare(v,B(time.Value),At(1)):0;}
        if(kind=="binary"){
            uint l=At(0);if(v=="&&")return Bool(Truth(l)&&Truth(At(1)));if(v=="||")return Bool(Truth(l)||Truth(At(1)));
            uint r=At(1);return v switch{"+"=>SourceFloat32.Add(l,r),"-"=>SourceFloat32.Add(l,SourceFloat32.Negate(r)),"*"=>SourceFloat32.Multiply(l,r),_=>Compare(v,l,r)};
        }
        throw new ArgumentException("Unsupported borrowed expression.");
    }
    private static uint Compare(string op,uint l,uint r)
    {
        int n=SourceFloat32.Compare(l,r);
        return Bool(op switch{"="=>n==0,"!="=>n!=0,"<"=>n<0,"<="=>n<=0,">"=>n>0,">="=>n>=0,_=>throw new ArgumentException("Unsupported comparison.")});
    }
    private BorrowedBodyCursor Header(BorrowedBodyCursor c,int n)
    {
        if(!_states.TryGetValue(n,out var state))throw new ArgumentException("Unclosed borrowed state.");
        var velocity=state.GetProperty("velocity");
        return c with{State=n,Time=0,VX=Eval(velocity[0],c),VY=Eval(velocity[1],c)};
    }
    public BorrowedBodyCursor Enter(uint x,uint y,int facing,int priorAnimation,int priorClock,bool alive,uint hitX,int shakeFrames)
    {
        if(_peerContext)throw new ArgumentException("Explicit ordered peer context required.");
        return EnterCore(x,y,facing,priorAnimation,priorClock,alive,hitX,shakeFrames);
    }
    public BorrowedBodyPeerCursor EnterPeer(uint x,uint y,int facing,int priorAnimation,int priorClock,bool alive,uint hitX,int shakeFrames)
    {
        if(!_peerContext)throw new ArgumentException("Body has no peer context contract.");
        return new(EnterCore(x,y,facing,priorAnimation,priorClock,alive,hitX,shakeFrames),"");
    }
    private BorrowedBodyCursor EnterCore(uint x,uint y,int facing,int priorAnimation,int priorClock,bool alive,uint hitX,int shakeFrames)
    {
        if(!SourceFloat32.Finite(x)||!SourceFloat32.Finite(y)||!SourceFloat32.Finite(hitX)||facing is not(-1 or 1)||
           SourceFloat32.Compare(x,B(-160))<0||SourceFloat32.Compare(x,B(160))>0||priorAnimation<0||priorClock<0||priorClock>600||shakeFrames<0||shakeFrames>120)
           throw new ArgumentException("Invalid borrowed entry.");
        return Header(new(_identity,_entry,0,priorAnimation,"receiver",priorClock,0,facing,x,y,0,0,alive,hitX,shakeFrames,0,0,false,
            priorAnimation,priorClock,x,y),_entry);
    }
    public BorrowedBodyCursor Step(BorrowedBodyCursor c)
    {
        ArgumentNullException.ThrowIfNull(c);
        if(_peerContext||c.Identity!=_identity||c.Returned||c.Ticks<0||c.Ticks>=600)throw new ArgumentException("Invalid borrowed body cursor.");
        var expected=Enter(c.OriginX,c.OriginY,c.Facing,c.OriginAnimation,c.OriginClock,c.Alive,c.HitX,c.ShakeFrames);
        for(int i=0;i<c.Ticks;i++){
            if(expected.Returned)throw new ArgumentException("Cursor crosses owner return.");
            expected=Advance(expected);
        }
        if(expected!=c)throw new ArgumentException("Borrowed body replay mismatch.");
        return Advance(c);
    }
    private static void RequirePeerState(int state)
    {
        if(state is <0 or >1000000)throw new ArgumentException("Invalid peer state context.");
    }
    public BorrowedBodyPeerCursor StepPeer(BorrowedBodyPeerCursor receipt,int enemyState)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        RequirePeerState(enemyState);
        var c=receipt.Body;
        if(!_peerContext||c==null||c.Identity!=_identity||c.Returned||c.Ticks<0||c.Ticks>=600||
            receipt.PeerHistory==null||receipt.PeerHistory.Length!=c.Ticks*8)
            throw new ArgumentException("Invalid peer body receipt.");
        var expected=EnterCore(c.OriginX,c.OriginY,c.Facing,c.OriginAnimation,c.OriginClock,c.Alive,c.HitX,c.ShakeFrames);
        for(int i=0;i<c.Ticks;i++)
        {
            var sample=receipt.PeerHistory.AsSpan(i*8,8);
            if(!int.TryParse(sample,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out int peer)||
                !sample.SequenceEqual(peer.ToString("X8",CultureInfo.InvariantCulture))||expected.Returned)
                throw new ArgumentException("Invalid peer context history.");
            RequirePeerState(peer);
            expected=Advance(expected,peer);
        }
        if(expected!=c)throw new ArgumentException("Peer body replay mismatch.");
        return AdvancePeerAuthenticated(receipt,enemyState);
    }
    // The enclosing paired capture must validate its entire deterministic
    // root replay before passing this internally reconstructed receipt.
    internal BorrowedBodyPeerCursor AdvancePeerAuthenticated(BorrowedBodyPeerCursor receipt,int enemyState)
    {
        RequirePeerState(enemyState);
        var c=receipt.Body;
        if(!_peerContext||c.Identity!=_identity||c.Returned||c.Ticks<0||c.Ticks>=600||receipt.PeerHistory.Length!=c.Ticks*8)
            throw new ArgumentException("Invalid authenticated peer body context.");
        return new(Advance(c,enemyState),receipt.PeerHistory+enemyState.ToString("X8",CultureInfo.InvariantCulture));
    }
    // Caller must have reconstructed this cursor from the pinned contact
    // entry in the enclosing receiver's replay. Public Step validates itself.
    internal BorrowedBodyCursor AdvanceAuthenticated(BorrowedBodyCursor c)
    {
        if(_peerContext)throw new ArgumentException("Old source host cannot supply peer body context.");
        return Advance(c);
    }

    private BorrowedBodyCursor Advance(BorrowedBodyCursor c,int? enemyState=null)
    {
        c=c with{Mask=0,ScreenBound=null};
        // A source ChangeState executes its new body immediately on the same
        // active tick. SelfState is an explicit handoff, not a local body.
        for(int hops=0;hops<32;hops++)
        {
            bool changed=false;
            foreach(var site in _states[c.State].GetProperty("controllers").EnumerateArray())
            {
                bool Match(JsonElement group)=>group.EnumerateArray().All(e=>Truth(Eval(e,c,enemyState)));
                if(!Match(site.GetProperty("all"))||!site.GetProperty("groups").EnumerateArray().Any(Match))continue;
                string kind=S(site,"kind");var effect=site.GetProperty("effect");
                uint Value(string k)=>Eval(effect.GetProperty(k),c,enemyState);
                uint Axis(string k,uint old,Func<uint,uint,uint> op)=>effect.TryGetProperty(k,out var e)?op(old,Eval(e,c,enemyState)):old;
                switch(kind){
                    case "nothitby":c=c with{Mask=7};break;
                    case "changeanim2":case "changeanim":
                        c=c with{Animation=Integer(Value("value")),AnimationOwner=kind=="changeanim2"?"issuer":"receiver",AnimationClock=0};
                        _=Track(c);break;
                    case "velset":c=c with{VX=Axis("x",c.VX,(_,v)=>v),VY=Axis("y",c.VY,(_,v)=>v)};break;
                    case "veladd":c=c with{VX=Axis("x",c.VX,SourceFloat32.Add),VY=Axis("y",c.VY,SourceFloat32.Add)};break;
                    case "velmul":c=c with{VX=Axis("x",c.VX,SourceFloat32.Multiply),VY=Axis("y",c.VY,SourceFloat32.Multiply)};break;
                    case "posset":c=c with{X=Axis("x",c.X,(_,v)=>v),Y=Axis("y",c.Y,(_,v)=>v)};break;
                    case "screenbound":
                        if(!_screenBound||Integer(Value("value"))!=1)throw new ArgumentException("Unproved fixed-stage screen bound.");
                        var camera=effect.GetProperty("movecamera");
                        int u=Integer(Eval(camera[0],c,enemyState)),v=Integer(Eval(camera[1],c,enemyState));
                        if(u>1||v>1)throw new ArgumentException("Invalid camera axis.");
                        c=c with{ScreenBound=new(true,u==1,v==1)};break;
                    case "makedust":break; // cosmetic only, not emitted by detached body
                    case "changestate":c=Header(c,Integer(Value("value")));changed=true;break;
                    case "selfstate":
                        int dest=Integer(Value("value"));if(!_returns.Contains(dest))throw new ArgumentException("Unclosed receiver return.");
                        return c with{State=dest,Time=0,Returned=true,Ticks=c.Ticks+1,ReturnControl=effect.TryGetProperty("ctrl",out var ctrl)?Integer(Eval(ctrl,c)):null};
                    default:throw new ArgumentException("Unsupported borrowed controller.");
                }
                if(changed)break;
            }
            if(changed)continue;
            uint x=SourceFloat32.Add(c.X,c.Facing==1?c.VX:SourceFloat32.Negate(c.VX));
            if(SourceFloat32.Compare(x,B(-160))<0)x=B(-160);
            if(SourceFloat32.Compare(x,B(160))>0)x=B(160);
            var track=Track(c);int clock=track[^1]>0&&c.AnimationClock>=track.Sum()?0:c.AnimationClock;
            c=c with{X=x,Y=SourceFloat32.Add(c.Y,c.VY),Time=c.Time+1,AnimationClock=clock+1,Ticks=c.Ticks+1};
            return c with{Element=Element(c)};
        }
        throw new ArgumentException("Borrowed body transition budget exhausted.");
    }
}
