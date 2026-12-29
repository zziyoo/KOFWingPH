using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchPeerCursor(int State,int Time,int Anim,int Air,int Draw,int Facing,string Type,string Physics,
    bool Control,bool Guard,bool InGuardDist,float X,float Y,float Vx,float Vy);
public sealed record SourceCrouchPeerFacts(int Down,int Back,int Forward,int Up,int Var59,int Var55,int Var10,int Var57,int RoundState);
public sealed record SourceCrouchPeerBody(SourceCrouchPeerCursor Before,int[] Sites);
public sealed record SourceCrouchPeerStep(SourceCrouchPeerCursor Collision,SourceCrouchPeerCursor Next,SourceCrouchPeerBody[] Bodies);

/// <summary>Authored, quiet precontact peer for the witnessed normal exchanges.
/// The anchor and initial cursor are input once. Subsequent positive body,
/// post-motion origin, displayed AIR frame, guard flag and proximity follow
/// authored conditions and the committed attacking actor. No receiver future
/// state/pose is consumed. Unsupported transitions remain explicit refusals.</summary>
public sealed class SourceCrouchPeerApproach
{
    public const string Fingerprint="1b9ba95c783cf9dd5766bed120710f45ce3c642cc3d36a09b970d2d3179362a8";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,int[]> _air;
    private readonly float _back,_forward,_stand,_crouch,_guardDist;
    public const string OpeningFingerprint="238dc57a6be4c74cc4ea43ceff32213c442a652af4646644762c40a64bca41da";
    private readonly bool _opening;
    private SourceCrouchPeerApproach(Dictionary<int,JsonElement> states,Dictionary<int,int[]> air,float back,float forward,float stand,float crouch,float distance,bool opening)=>(_states,_air,_back,_forward,_stand,_crouch,_guardDist,_opening)=(states,air,back,forward,stand,crouch,distance,opening);
    private static void Need(bool yes,string why){if(!yes)throw new ArgumentException(why);}
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    public static SourceCrouchPeerApproach Parse(byte[] data)=>ParseCore(data,false);
    internal static SourceCrouchPeerApproach ParseOpening(byte[] data)=>ParseCore(data,true);
    public static SourceCrouchPeerApproach ParsePaidReturn(byte[] data)=>ParseCore(data,true);
    public int ReturnAnimTime(SourceCrouchPeerCursor c){Need(_opening,"Unproved returned peer program");return c.Air-Duration(c.Anim);}
    private static SourceCrouchPeerApproach ParseCore(byte[] data,bool opening)
    {
        Need(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()==(opening?OpeningFingerprint:Fingerprint),"Unreviewed approach source program");
        using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        Need(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign approach product");
        var states=d.GetProperty("states").EnumerateArray().ToDictionary(x=>N(x,"state"),x=>x.Clone());Need(states.Keys.Order().SequenceEqual(opening?new[]{0,10,11,20}:new[]{0,10,20,120,130,131}),"Foreign approach body authority");
        var air=d.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.EnumerateArray().Select(v=>v.GetInt32()).ToArray());
        Need(air.Keys.Order().SequenceEqual(opening?new[]{0,10,11,20,21}:new[]{0,10,11,21,120,121,130,131})&&air.Values.All(x=>x.Length>0&&x.All(v=>v>0)),"Foreign approach AIR authority");
        var c=d.GetProperty("constants");return new(states,air,c.GetProperty("walk.back").GetSingle(),c.GetProperty("walk.fwd").GetSingle(),c.GetProperty("stand.friction").GetSingle(),c.GetProperty("crouch.friction").GetSingle(),c.GetProperty("attack.dist").GetSingle(),opening);
    }
    private int Duration(int anim)=>_air.TryGetValue(anim,out var a)?a.Sum():throw new ArgumentException("Foreign approach animation");
    private static bool Loops(int n)=>n is 0 or 20 or 21;
    private int Draw(int anim,int air)
    {
        int duration=Duration(anim);Need(air>=0&&air<=duration,"Unproved approach display clock");
        if(air==duration){if(Loops(anim))return 0;return _air[anim].Length-1;}
        int n=air;for(int i=0;i<_air[anim].Length;i++){if(n<_air[anim][i])return i;n-=_air[anim][i];}
        throw new ArgumentException("Unproved AIR element");
    }
    private void Validate(SourceCrouchPeerCursor c)
    {
        Need(_states.ContainsKey(c.State)&&c.Time>=0&&c.Air>=0&&c.Air<=Duration(c.Anim)&&c.Draw>=0&&c.Draw<_air[c.Anim].Length&&
            c.Control&&c.Facing is -1 or 1&&c.Type is "S" or "C"&&c.Physics==c.Type&&float.IsFinite(c.X)&&c.Y==0&&c.Vy==0&&
            float.IsFinite(c.Vx)&&MathF.Abs(c.Vx)<=_forward&&
            (c.State switch{0=>c.Type=="S"&&c.Anim==0,10=>c.Type=="C"&&c.Anim==10,11=>_opening&&c.Type=="C"&&c.Anim==11,20=>c.Type=="S"&&(c.Anim==21||_opening&&c.Anim==20),
                120=>c.Anim==(c.Type=="C"?121:120),130=>c.Type=="S"&&c.Anim==130,131=>c.Type=="C"&&c.Anim==131,_=>false}),
            "Unproved approach cursor");
    }
    public void ValidateInitial(SourceCrouchPeerCursor c,int attackerFacing)
    {
        Validate(c);
        Need(c.State is 0 or 10 or 20&&c.Facing==-attackerFacing&&!c.InGuardDist&&c.Time>0&&
            (c.State==0?c.Anim==0&&c.Vx==0&&!c.Guard:c.State==10?c.Anim==10&&c.Vx==0&&c.Guard:c.Anim==21&&c.Vx<0&&c.Guard),"Unproved approach admission");
    }
    internal void ValidateOpeningInitial(SourceCrouchPeerCursor c)
    {
        Validate(c);
        Need(_opening&&c.State==0&&c.Time>0&&c.Anim==0&&c.Vx==0&&!c.Guard&&!c.InGuardDist,"Unproved leading neutral admission");
    }
    public bool GuardDistance(string attackerMove,int attackerFacing,float attackerX,SourceCrouchPeerCursor peer)
    {
        Need(attackerFacing==-peer.Facing&&float.IsFinite(attackerX)&&attackerMove is "A" or "I","Foreign proximity authority");
        // Pinned native hit detection compares signed localcoordinated position
        // distance, not the displayed attack box or HitDef attr. Original
        // normals never override the character's guard distance here.
        float dist=(peer.X-attackerX)*attackerFacing;
        return attackerMove=="A"&&dist>0&&dist<_guardDist;
    }
    public SourceCrouchPeerStep Step(SourceCrouchPeerCursor c,SourceCrouchPeerFacts f)=>Advance(c,f,false);
    /// <summary>A real receiver return at time zero can retain the previous
    /// animation until its own authored body executes. This admits only the
    /// witnessed grounded H return and the actual guard-release destinations.</summary>
    public SourceCrouchPeerStep StepPaidReturn(SourceCrouchPeerCursor c,int previous,SourceCrouchPeerFacts f)=>PaidReturn(c,previous,f,false);
    public SourceCrouchPeerStep StepPaidTailReturn(SourceCrouchPeerCursor c,int previous,SourceCrouchPeerFacts f)=>PaidReturn(c,previous,f,true);
    private SourceCrouchPeerStep PaidReturn(SourceCrouchPeerCursor c,int previous,SourceCrouchPeerFacts f,bool tail)
    {
        Need(_opening&&c.Time==0&&c.Control&&c.Facing is -1 or 1&&float.IsFinite(c.X)&&c.Vx==0&&c.Vy==0&&c.Y==0&&!c.InGuardDist&&f.Up<=0&&f.Forward<=0&&
            (c.State==0&&previous==5001&&c.Anim is 5002 or 5007 or 5010 or 5015&&c.Type=="S"&&f.Down<=0&&(tail||f.Back<=0)||
             tail&&c.State==0&&previous==5120&&c.Anim==5120&&c.Type=="S"&&f.Down<=0||
             c.State==20&&previous==140&&c.Anim==140&&c.Type=="S"&&f.Down<=0&&f.Back>0||
             c.State==11&&previous==140&&c.Anim==141&&c.Type=="C"&&f.Down>0&&f.Back>0),"Unproved paid peer prepared return");
        return Advance(c,f,true);
    }
    private SourceCrouchPeerStep Advance(SourceCrouchPeerCursor c,SourceCrouchPeerFacts f,bool preparedReturn)
    {
        if(!preparedReturn)Validate(c);bool down=f.Down>0,back=f.Back>0,forward=f.Forward>0;
        Need(f.Up<=0&&f.Var59 is -1 or 0&&f.RoundState==2,"Unproved quiet human command route");
        if(_opening){
            // Native prepare: no attack proximity in this leading domain.
            // Crouch takes priority over walk; release of both directions
            // performs the special brake transfer to state 0.
            Need(!c.InGuardDist&&!(forward&&back)&&!(c.Type=="C"&&!down),"Foreign leading command");
            if(!preparedReturn){
                if(c.Type=="S"&&down)c=c with{State=10,Time=0,Vx=0};
                else if(c.Type=="S"&&forward!=back&&c.State!=20)c=c with{State=20,Time=0};
                if(c.State==20&&!back&&!forward)c=c with{State=0,Time=0};
            }
        }else{
            Need(!forward&&back==c.Guard&&(c.Type=="C")==down&&(down?back:true),"Unproved quiet human command route");
            bool guardState=c.State is 120 or 130 or 131;
            // Native prepare starts guard before the walk/crouch rules. Held back
            // before proximity sets the native guard flag without State 120.
            if(c.Guard&&c.InGuardDist&&!guardState&&back)c=c with{State=120,Time=0};
            else if(c.State==20)Need(back&&!c.InGuardDist,"Foreign walk prepare phase");
            else if(c.State==0)Need(!back&&!down,"Foreign neutral prepare phase");
        }
        var bodies=new List<SourceCrouchPeerBody>();
        for(int depth=0;depth<2;depth++){
            var table=_states[c.State];var h=table.GetProperty("header");
            if(c.Time==0){string t=S(h,"type"),p=S(h,"physics");c=c with{Type=t=="U"?c.Type:t,Physics=p=="U"?c.Physics:p};
                if(_opening&&h.TryGetProperty("anim",out var anim)){int n=int.Parse(anim.GetString()!,CultureInfo.InvariantCulture);Need(_air.ContainsKey(n),"Foreign leading header AIR");c=c with{Anim=n,Air=0,Draw=0};}}
            var before=c;var sites=new List<int>();int? next=null;
            static double Num(object v)=>v is int i?i:v is float f?f:v is double d?d:throw new ArgumentException("Foreign numeric operand");
            static bool Truth(object v)=>Num(v)!=0;
            static int Bit(bool v)=>v?1:0;
            object Eval(JsonElement e){
                string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");object A(int i)=>Eval(a[i]);
                if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
                if(k=="string")return v;
                if(k=="symbol")return v switch{"time"=>c.Time,"anim"=>c.Anim,"animtime"=>c.Air-Duration(c.Anim),"alive"=>1,"ishelper"=>0,"ctrl"=>Bit(c.Control),"roundstate"=>f.RoundState,"vel x"=>c.Vx,"statetype"=>c.Type,"inguarddist"=>Bit(c.InGuardDist),_=>throw new ArgumentException("Foreign reached approach symbol "+v)};
                if(k=="interval"){Need(v=="!=[]"||v=="=[]","Foreign source interval");bool within=Num(A(0))>=Num(A(1))&&Num(A(0))<=Num(A(2));return Bit(v=="=[]"?within:!within);}
                if(k=="call"){
                    if(v=="var")return Num(A(0)) switch{10=>f.Var10,55=>f.Var55,57=>f.Var57,59=>f.Var59,_=>throw new ArgumentException("Foreign approach var")};
                    if(v=="const")return S(a[0],"value") switch{"velocity.walk.back.x"=>_back,"velocity.walk.fwd.x"=>_forward,_=>throw new ArgumentException("Foreign approach constant")};
                    if(v=="ifelse")return Truth(A(0))?A(1):A(2);
                }
                if(k=="unary"&&v=="!")return Bit(!Truth(A(0)));
                Need(k=="binary","Foreign reached source expression");
                if(S(a[0],"kind")=="symbol"&&S(a[0],"value")=="command"){
                    bool held=S(a[1],"value") switch{"holdback"=>back,"holddown"=>down,"holdfwd"=>f.Forward>0,_=>throw new ArgumentException("Foreign held command")};
                    Need(v is "=" or "!=","Foreign command comparison");return Bit(v=="="?held:!held);
                }
                object l=A(0);if(v=="&&")return Bit(Truth(l)&&Truth(A(1)));if(v=="||")return Bit(Truth(l)||Truth(A(1)));object r=A(1);
                if(l is string||r is string){Need(v is "=" or "!=","Foreign type comparison");bool same=l is string ls&&r is string rs&&StringComparer.OrdinalIgnoreCase.Equals(ls,rs);return Bit(v=="="?same:!same);}
                return v switch{"="=>Bit(Num(l)==Num(r)),"!="=>Bit(Num(l)!=Num(r)),">"=>Bit(Num(l)>Num(r)),"<"=>Bit(Num(l)<Num(r)),">="=>Bit(Num(l)>=Num(r)),"<="=>Bit(Num(l)<=Num(r)),"+"=>Num(l)+Num(r),"*"=>Num(l)*Num(r),_=>throw new ArgumentException("Foreign approach operator "+v)};
            }
            foreach(var row in table.GetProperty("rows").EnumerateArray()){
                if(!row.GetProperty("all").EnumerateArray().All(e=>Truth(Eval(e)))||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Truth(Eval(e)))))continue;
                sites.Add(N(row,"site"));var p=row.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);
                switch(S(row,"kind")){
                    case "changeanim":{
                        int anim=checked((int)Num(Eval(row.GetProperty("effect"))));Need(_air.ContainsKey(anim),"Foreign approach animation change");
                        c=c with{Anim=anim,Air=0,Draw=0};break;}
                    case "velset":{
                        var e=row.GetProperty("effect");c=c with{Vx=e.TryGetProperty("x",out var vx)?(float)Num(Eval(vx)):c.Vx,Vy=e.TryGetProperty("y",out var vy)?(float)Num(Eval(vy)):c.Vy};break;}
                    case "statetypeset":c=c with{Type=p.TryGetValue("statetype",out var t)?t:c.Type,Physics=p.TryGetValue("physics",out var ph)?ph:c.Physics};break;
                    case "changestate":next=checked((int)Num(Eval(row.GetProperty("effect"))));Need(_opening?c.State==10&&next==11:c.State==120&&next is 130 or 131,"Unproved approach state transfer");break;
                    case "afterimage":Need(_opening&&c.State==0&&p.TryGetValue("time",out var at)&&at=="1","Unproved leading AfterImage request");break;
                    default:throw new ArgumentException("Unproved reached approach controller");
                }
                if(next.HasValue)break;
            }
            bodies.Add(new(before,sites.ToArray()));if(next.HasValue){c=c with{State=next.Value,Time=0};continue;}
            // Unit local scale, no bind/push, grounded native integration.
            // Native finish resets guard distance before hit detection; the
            // shared host recomputes it from the attack body's result.
            float x=c.X+c.Vx*c.Facing,vxAfter=c.Vx*(c.Physics=="S"?_stand:_crouch);
            if(c.Physics=="S"&&MathF.Abs(vxAfter)<1)vxAfter=0;
            var collision=c with{Time=checked(c.Time+1),Draw=Draw(c.Anim,c.Air),X=x,Vx=vxAfter,Guard=back,InGuardDist=false};
            int duration=Duration(c.Anim);int air=Loops(c.Anim)&&c.Air>=duration?1:Math.Min(c.Air+1,duration);
            var committed=collision with{Air=air};Validate(committed);
            return new(collision,committed,bodies.ToArray());
        }
        throw new ArgumentException("Unproved approach nesting depth");
    }
}

public sealed record SourceCrouchApproachEconomy(int AttackerId,int ReceiverId,int AttackerLife,int AttackerPower,int ReceiverLife,int ReceiverPower,
    int AttackerMax,int ReceiverMax,float AttackMultiplier,int AttackBase,double Defense,bool Kill,bool GuardKill,bool AutoGuard,bool Unguardable);
public sealed record SourceCrouchApproachExchangeFacts(SourceCrouchExchangeAttackFacts? Attack,SourceCrouchPeerFacts? Peer,SourceCrouchApproachEconomy? Economy,SourceCrouchChainFacts? Receiver);
public sealed record SourceCrouchApproachExchangeCursor(SourceCrouchExchangeCursor Exchange,SourceCrouchPeerCursor? Peer,float AttackX,float AttackY);
public sealed record SourceCrouchApproachExchangeStep(SourceCrouchApproachExchangeCursor? Next,SourceCrouchExchangeStep Exchange,SourceCrouchPeerStep? Approach,SourceCrouchExchangeContactInput? Offer);

/// <summary>Owns precontact peer geometry alongside the Q216 positive exchange.
/// Only initial world anchors are supplied; post-motion geometry and guard
/// eligibility derive from the peer and attacker themselves.</summary>
public sealed class SourceCrouchApproachExchangeHost(SourceCrouchExchangeHost exchange,SourceCrouchPeerApproach approach)
{
    private static void Need(bool yes,string why){if(!yes)throw new ArgumentException(why);}
    public SourceCrouchApproachExchangeCursor Begin(int tick,int attackerId,int receiverId,SourceCrouchSelectorFacts selection,int facing,SourceCrouchPeerCursor peer,float x,float y)
    {
        approach.ValidateInitial(peer,facing);
        Need(float.IsFinite(x)&&y==0&&(peer.X-x)*facing>0,"Foreign initial world anchors");
        return new(exchange.Begin(tick,attackerId,receiverId,selection,facing),peer,x,y);
    }
    public SourceCrouchApproachExchangeStep Step(SourceCrouchApproachExchangeCursor c,SourceCrouchApproachExchangeFacts f)
    {
        Need((c.Peer!=null)==(!c.Exchange.Ledger.Consumed&&c.Exchange.Attack!=null)&&(c.Peer!=null)==(f.Peer!=null)&&(c.Peer!=null)==(f.Economy!=null),"Foreign precontact peer custody");
        SourceCrouchPeerStep? p=null;SourceCrouchExchangeContactInput? offer=null;
        if(c.Peer!=null){
            p=approach.Step(c.Peer,f.Peer!);var q=p.Collision;var e=f.Economy!;
            var facts=new SourceCrouchContactFacts(c.Exchange.Tick,e.AttackerId,e.ReceiverId,e.AttackerLife,e.AttackerPower,e.ReceiverLife,e.ReceiverPower,
                e.AttackerMax,e.ReceiverMax,false,q.Type,"I",q.Guard,false,false,e.AutoGuard,e.Unguardable,e.Kill,e.GuardKill,e.AttackMultiplier,e.AttackBase,e.Defense);
            offer=new(facts,q.Anim,q.Draw,c.Exchange.Facing,q.Facing,c.AttackX,c.AttackY,q.X,q.Y,q.Physics);
        }
        var r=exchange.StepPreparedApproach(c.Exchange,new(f.Attack,offer,f.Receiver));
        SourceCrouchPeerCursor? peer=null;
        if(p!=null){
            var body=r.Attack?.Body??throw new ArgumentException("Missing approach attacker body");
            Need(body.PositionDelta==0,"Unproved moving source attack anchor");
            if(r.Next is {} n&&!n.Ledger.Consumed&&n.Attack!=null)peer=p.Next with{InGuardDist=approach.GuardDistance(body.Move,c.Exchange.Facing,c.AttackX,p.Collision)};
        }
        return new(r.Next==null?null:new(r.Next,peer,c.AttackX,c.AttackY),r,p,r.Contact==null?null:offer);
    }
}
