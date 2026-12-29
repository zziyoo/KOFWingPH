using System.Security.Cryptography;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningContactBox(float Left,float Top,float Right,float Bottom);
public sealed record SourceOpeningContactGeometry(int AttackAnim,int AttackAir,int AttackFrame,int ReceiverAnim,int ReceiverAir,int ReceiverFrame,
    SourceOpeningContactBox[] AttackLocal,SourceOpeningContactBox[] ReceiverLocal,SourceOpeningContactBox[] AttackWorld,SourceOpeningContactBox[] ReceiverWorld);
/// <summary>The accepted collision ledger before the next native update pays
/// damage/power. This is the canonical pending-contact frontier; it must not
/// be mistaken for a paid hit or advanced through an unlinked hitpause.</summary>
public sealed record SourceOpeningContactPending(int Tick,int AttackerSeat,int ReceiverSeat,int AttackerId,int ReceiverId,int HitId,
    SourceOpeningContactGeometry Geometry,SourceOpeningNormalHitDef HitDef,float AttackMultiplier,float FinalDefense,
    int PendingDamage,int PendingAttackerPower,int PendingReceiverPower,int HitPauseBeforeTick,int AttackerHitPause,int ReceiverHitPause,
    int ReceiverHitShake,int ReceiverHitTime,int ReceiverSlide,float ReceiverHitVelX,float ReceiverHitVelY,int ReceiverGroundType,int ReceiverAnimType,int ReceiverState,
    int TargetJuggle,int[] Targets,int[] HitDefTargets,int[][] TargetedBy,int HitCount,int MoveContact,bool GetHitPending,bool Paid);

/// <summary>The first grounded unguarded contact of the exact original far
/// normal. The same real source action pass supplies the evaluated HitDef,
/// original AIR box positions and both source banks. The native collision
/// executes after charUpdate and schedules payment for the following update.
/// No hitpause/recovery or general contact is silently substituted.</summary>
public sealed class SourceOpeningContactProgram
{
    public const string Fingerprint="1ff6238c97972895456b1cfd58598eb722c64b1c067614ac7bf55d4e375d5627";
    private sealed record Frame(int Time,SourceOpeningContactBox[] Attack,SourceOpeningContactBox[] Hurt);
    private readonly JsonElement[] _receiverRows;private readonly int[] _receiverAir;
    private readonly Dictionary<int,Frame[]> _actions;private readonly int _attack,_defence,_juggle;
    private SourceOpeningContactProgram(Dictionary<int,Frame[]> actions,int attack,int defence,int juggle,JsonElement[] rows,int[] air){_receiverRows=rows;_receiverAir=air;_actions=actions;_attack=attack;_defence=defence;_juggle=juggle;}
    private static void Need([DoesNotReturnIf(false)]bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    public static SourceOpeningContactProgram Parse(byte[] bytes,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==pin,"Unreviewed actual source contact product.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;var con=d.GetProperty("constants");var receiver=d.GetProperty("receiver");
        Need(d.GetProperty("format").GetInt32()==1&&d.GetProperty("normal").GetString()==SourceOpeningNormalProgram.Fingerprint&&d.GetProperty("localcoord").GetInt32()==320&&d.GetProperty("mugenVersion").GetString()=="1.0"&&receiver.GetProperty("state").GetInt32()==5000&&receiver.GetProperty("line").GetInt32()==1383&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign contact source/receiver authority.");
        SourceOpeningContactBox[] Boxes(JsonElement a)=>a.EnumerateArray().Select(e=>{var r=e.EnumerateArray().Select(x=>x.GetSingle()).ToArray();Need(r.Length==4&&r.All(float.IsFinite)&&r[0]<r[2]&&r[1]<r[3],"Unproved source contact rectangle.");return new SourceOpeningContactBox(r[0],r[1],r[2],r[3]);}).ToArray();
        var actions=d.GetProperty("geometry").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.EnumerateArray().Select(y=>new Frame(y.GetProperty("time").GetInt32(),Boxes(y.GetProperty("attack")),Boxes(y.GetProperty("hurt")))).ToArray());
        Need(actions.Keys.Order().SequenceEqual(new[]{0,1,200})&&actions[200].Select(f=>f.Time).SequenceEqual(new[]{3,4,5})&&actions[0].Concat(actions[1]).All(f=>f.Attack.Length==0&&f.Hurt.Length==2),"Unproved contact AIR scope.");
        var rows=receiver.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        var air=receiver.GetProperty("air").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        Need(rows.Length==7&&rows.Select(x=>x.GetProperty("site").GetInt32()).SequenceEqual(Enumerable.Range(0,7))&&air.SequenceEqual(new[]{1,4}),"Unproved receiver source clock.");
        return new(actions,con.GetProperty("attack").GetInt32(),con.GetProperty("defence").GetInt32(),con.GetProperty("airjuggle").GetInt32(),rows,air);
    }
    public SourceOpeningContactProgram WithNearLight(byte[] bytes,bool kickLight=false,bool farKick=false,bool heavy=false,bool nearHeavyKick=false,bool farHeavyKick=false,bool nearHeavyPunchFirst=false)
    {
        Need(!NearLightLinked&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==SourceGroundNormalBodyProgram.Fingerprint,"Unreviewed near light geometry product.");
        using var doc=JsonDocument.Parse(bytes);var raw=doc.RootElement.GetProperty("actions").GetProperty("205");
        var times=raw.GetProperty("times").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        Need(times.SequenceEqual(_actions[200].Select(f=>f.Time)),"Unproved near light AIR timing.");
        var lines=raw.GetProperty("geometry").EnumerateArray().ToArray();
        SourceOpeningContactBox[] Boxes(int f,string kind)=>lines.Where(x=>x.GetProperty("before_frame").GetInt32()==f&&x.GetProperty("source").GetString()!.StartsWith(kind+"[",StringComparison.OrdinalIgnoreCase)).Select(x=>{
            var v=x.GetProperty("source").GetString()!.Split('=')[1].Split(',').Select(t=>float.Parse(t.Trim(),System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Need(v.Length==4&&v.All(float.IsFinite)&&v[0]!=v[2]&&v[1]!=v[3],"Unproved near light AIR rectangle.");
            return new SourceOpeningContactBox(Math.Min(v[0],v[2]),Math.Min(v[1],v[3]),Math.Max(v[0],v[2]),Math.Max(v[1],v[3]));
        }).ToArray();
        var actions=new Dictionary<int,Frame[]>(_actions);
        actions.Add(205,times.Select((time,i)=>new Frame(time,Boxes(i,"Clsn1"),Boxes(i,"Clsn2"))).ToArray());
        Need(actions[205].Select(f=>f.Attack.Length).SequenceEqual(new[]{0,1,0})&&actions[205].All(f=>f.Hurt.Length==2),"Unproved near light geometry shape.");
        if(kickLight){
            raw=doc.RootElement.GetProperty("actions").GetProperty("235");lines=raw.GetProperty("geometry").EnumerateArray().ToArray();times=raw.GetProperty("times").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            Need(times.SequenceEqual(SourceOpeningNormalProgram.AuthoredTimes(235)),"Unproved near kick AIR timing.");
            actions.Add(235,times.Select((time,i)=>new Frame(time,Boxes(i,"Clsn1"),Boxes(i,"Clsn2"))).ToArray());
            Need(actions[235].Select(f=>f.Attack.Length).SequenceEqual(new[]{0,0,1,0,0}),"Unproved near kick source boxes.");
        }
        if(farKick){
            Need(kickLight,"Far kick requires near kick geometry.");
            raw=doc.RootElement.GetProperty("actions").GetProperty("230");lines=raw.GetProperty("geometry").EnumerateArray().ToArray();times=raw.GetProperty("times").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            Need(times.SequenceEqual(SourceOpeningNormalProgram.AuthoredTimes(230)),"Unproved far kick AIR timing.");
            actions.Add(230,times.Select((time,i)=>new Frame(time,Boxes(i,"Clsn1"),Boxes(i,"Clsn2"))).ToArray());
            Need(actions[230].Select(f=>f.Attack.Length).SequenceEqual(new[]{0,0,1,0,0,0}),"Unproved far kick source boxes.");
        }
        if(heavy){
            Need(farKick,"Hard normal requires prior far geometry.");
            raw=doc.RootElement.GetProperty("actions").GetProperty("210");lines=raw.GetProperty("geometry").EnumerateArray().ToArray();times=raw.GetProperty("times").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            Need(times.SequenceEqual(SourceOpeningNormalProgram.AuthoredTimes(210)),"Unproved hard normal AIR timing.");
            actions.Add(210,times.Select((time,i)=>new Frame(time,Boxes(i,"Clsn1"),Boxes(i,"Clsn2"))).ToArray());
            Need(actions[210].Select(f=>f.Attack.Length).SequenceEqual(new[]{0,0,1,0,0}),"Unproved hard normal source boxes.");
        }
        if(nearHeavyKick){
            Need(heavy,"Near heavy kick requires prior hard geometry.");
            raw=doc.RootElement.GetProperty("actions").GetProperty("245");lines=raw.GetProperty("geometry").EnumerateArray().ToArray();times=raw.GetProperty("times").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            Need(times.SequenceEqual(SourceOpeningNormalProgram.AuthoredTimes(245)),"Unproved near heavy kick AIR timing.");
            actions.Add(245,times.Select((time,i)=>new Frame(time,Boxes(i,"Clsn1"),Boxes(i,"Clsn2"))).ToArray());
            Need(actions[245].Select(f=>f.Attack.Length).SequenceEqual(new[]{0,0,1,1,0,0,0,0}),"Unproved near heavy kick source boxes.");
        }
        if(farHeavyKick){
            Need(nearHeavyKick,"Far heavy kick requires prior near heavy kick geometry.");
            raw=doc.RootElement.GetProperty("actions").GetProperty("240");lines=raw.GetProperty("geometry").EnumerateArray().ToArray();times=raw.GetProperty("times").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            Need(times.SequenceEqual(SourceOpeningNormalProgram.AuthoredTimes(240)),"Unproved far heavy kick AIR timing.");
            actions.Add(240,times.Select((time,i)=>new Frame(time,Boxes(i,"Clsn1"),Boxes(i,"Clsn2"))).ToArray());
            Need(actions[240].Select(f=>f.Attack.Length).SequenceEqual(new[]{0,0,0,0,0,0,0,1,0,0,0,0,0,0,0}),"Unproved far heavy kick source boxes.");
        }
        if(nearHeavyPunchFirst){
            Need(farHeavyKick,"Near heavy punch requires prior geometry.");
            raw=doc.RootElement.GetProperty("actions").GetProperty("215");lines=raw.GetProperty("geometry").EnumerateArray().ToArray();times=raw.GetProperty("times").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            Need(times.SequenceEqual(SourceOpeningNormalProgram.AuthoredTimes(215)),"Unproved near heavy punch AIR timing.");
            actions.Add(215,times.Select((time,i)=>new Frame(time,Boxes(i,"Clsn1"),Boxes(i,"Clsn2"))).ToArray());
            Need(actions[215].Select(f=>f.Attack.Length).SequenceEqual(new[]{0,1,1,0,0}),"Unproved near heavy punch source boxes.");
        }
        return new(actions,_attack,_defence,_juggle,_receiverRows,_receiverAir);
    }
    public const string SecondPunchGeometryFingerprint="887dbbafa4b99ac3c532009b1c38f68c0a624a1781f2df57bb4e4ac500a81d8d";
    internal bool NearHeavyPunchFullLinked=>_actions.ContainsKey(5002)&&NearHeavyPunchFirstLinked;
    public SourceOpeningContactProgram WithSecondPunchGeometry(byte[] bytes)
    {
        Need(NearHeavyPunchFirstLinked&&!NearHeavyPunchFullLinked&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==SecondPunchGeometryFingerprint,"Unreviewed second-epoch receiver geometry.");
        using var doc=JsonDocument.Parse(bytes);
        var d=doc.RootElement;
        Need(d.GetProperty("hardReceiver").GetString()==SourceOpeningRecoveryProgram.HardReceiverFingerprint&&d.GetProperty("recovery").GetString()==SourceOpeningRecoveryProgram.Fingerprint&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign hard receiver geometry.");
        Frame[] Frames(string id)=>d.GetProperty("geometry").GetProperty(id).EnumerateArray().Select(f=>{
            SourceOpeningContactBox[] Boxes(string k)=>f.GetProperty(k).EnumerateArray().Select(v=>{var b=v.EnumerateArray().Select(x=>x.GetSingle()).ToArray();Need(b.Length==4&&b[0]<b[2]&&b[1]<b[3],"Invalid hard receiver rectangle.");return new SourceOpeningContactBox(b[0],b[1],b[2],b[3]);}).ToArray();
            return new Frame(f.GetProperty("time").GetInt32(),Boxes("attack"),Boxes("hurt"));
        }).ToArray();
        var frames=Frames("5002");var later=Frames("5007");
        Need(frames.Select(f=>f.Time).SequenceEqual(new[]{1,2})&&later.Select(f=>f.Time).SequenceEqual(new[]{4,5,-1})&&frames.Concat(later).All(f=>f.Attack.Length==0&&f.Hurt.Length==2),"Unproved hard receiver geometry frames.");
        var actions=new Dictionary<int,Frame[]>(_actions){{5002,frames}};
        return new(actions,_attack,_defence,_juggle,_receiverRows,_receiverAir);
    }
    internal int[] ReceiverTimes(int anim)=>anim==5002&&HeavyLinked?[1,2]:_receiverAir;
    internal Dictionary<int,int> ReceiverElements(int anim,int air){var ts=ReceiverTimes(anim);return Enumerable.Range(1,ts.Length).ToDictionary(i=>i,i=>air-ts.Take(i-1).Sum());}
    internal int ReceiverAnimTime(int anim,int air){var ts=ReceiverTimes(anim);Need(air>=0&&air<=ts.Sum(),"Unproved receiver AIR");return air-ts.Sum();}
    internal SourceOpeningOwnedCursor RunReceiver(SourceOpeningOwnedCursor c,SourceOpeningNegativeOneReceipt n,SourceOpeningContactPending h,int facing,int peerFacing,bool thaw=false)
        =>RunReceiverBody(c,n.State,n.Bank,h,facing,peerFacing,thaw,false);
    public SourceOpeningOwnedCursor BeginGroundRecovery(SourceOpeningOwnedCursor c,SourceOpeningBank bank,SourceOpeningContactPending h,int facing,int peerFacing)
    {
        Need(c.State==5000&&c.Time==13&&h.Paid&&h.ReceiverHitShake==0&&h.AttackerHitPause==0&&h.ReceiverHitTime==h.HitDef.HitTime&&h.ReceiverHitVelY==0,"Unproved grounded recovery input.");
        return RunReceiverBody(c,c.State,bank,h,facing,peerFacing,true,true);
    }
    private SourceOpeningOwnedCursor RunReceiverBody(SourceOpeningOwnedCursor c,int negativeState,SourceOpeningBank bank,SourceOpeningContactPending h,int facing,int peerFacing,bool thaw,bool recover)
    {
        Need(c.State==5000&&(c.Time==0&&h.GetHitPending&&!h.Paid||h.Paid&&!h.GetHitPending&&c.Time>0&&(h.AttackerHitPause>0||thaw))&&!c.Ctrl&&negativeState==5000&&h.ReceiverId==c.Id&&(h.ReceiverHitShake>0||recover&&h.Paid&&h.ReceiverHitShake==0&&h.ReceiverHitVelY==0),"Unproved first source receiver pass.");
        string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
        int E(JsonElement e){string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");int V(int i)=>E(a[i]);
            if(k=="number")return int.Parse(v,System.Globalization.CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"time"=>c.Time,"hitshakeover"=>h.ReceiverHitShake<=0?1:0,"pos y"=>0,_=>throw new ArgumentException("Unlinked receiver symbol "+v)};
            if(k=="call"&&v=="gethitvar")return S(a[0],"value") switch{"animtype"=>h.ReceiverAnimType,"yvel"=>checked((int)h.ReceiverHitVelY),"fall"=>0,_=>throw new ArgumentException("Unlinked receiver hit fact")};
            if(k=="interval")return ((V(0)>=V(1)&&V(0)<=V(2))==(v=="=[]"))?1:0;
            if(k=="unary"&&v=="!")return V(0)==0?1:0;
            if(k=="binary")return v switch{"="=>V(0)==V(1)?1:0,"!="=>V(0)!=V(1)?1:0,">"=>V(0)>V(1)?1:0,"&&"=>V(0)!=0&&V(1)!=0?1:0,"||"=>V(0)!=0||V(1)!=0?1:0,_=>throw new ArgumentException("Unlinked receiver comparison")};
            throw new ArgumentException("Unlinked receiver expression "+k);
        }
        int anim=c.Anim;var fired=new List<int>();bool transfer=false;
        foreach(var row in _receiverRows){
            if(!row.GetProperty("all").EnumerateArray().All(e=>E(e)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>E(e)!=0)))continue;
            int site=row.GetProperty("site").GetInt32();fired.Add(site);
            var ps=row.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            if(recover&&site==5){Need(S(row,"kind")=="changestate"&&ps["value"]=="5001"&&c.Time>0,"Unproved grounded recovery transfer.");transfer=true;break;}
            Need((c.Time==0?site==0:site==3)&&S(row,"kind")=="changeanim"&&bank.Vars[1]==0,"Unlinked receiver controller or peer selector");
            if(site==3){Need(ps["value"]=="anim"&&OwnsReceiverAir(anim),"Unproved repeated receiver animation.");continue;}
            Need(ps["value"]=="ifelse((GetHitVar(groundtype) = 1 + ifelse(Facing * EnemyNear(Var(1)),Facing = -1,0,1)),5000,5010) + GetHitVar(animtype)","Unproved receiver animation expression");
            anim=(h.ReceiverGroundType==1+(facing*peerFacing==-1?0:1)?5000:5010)+h.ReceiverAnimType;
        }
        Need(OwnsReceiverAir(anim)&&anim==SourceOpeningNormalProgram.ReceiveAnim(h)&&fired.SequenceEqual(transfer?new[]{3,5}:new[]{c.Time==0?0:3}),"Unproved source receiver selection.");
        return c with{State=transfer?5001:c.State,Time=transfer?0:c.Time,Anim=anim,Air=0,AnimTime=ReceiverAnimTime(anim,0)};
    }
    internal bool NearLightLinked=>_actions.ContainsKey(205);
    internal bool KickLightLinked=>_actions.ContainsKey(235);
    internal bool FarKickLinked=>_actions.ContainsKey(230);
    internal bool NearHeavyPunchFirstLinked=>_actions.ContainsKey(215);
    internal bool FarHeavyKickLinked=>_actions.ContainsKey(240);
    internal bool NearHeavyKickLinked=>_actions.ContainsKey(245);
    internal bool HeavyLinked=>_actions.ContainsKey(210);
    internal bool OwnsReceiverAir(int anim)=>anim==5000||KickLightLinked&&anim==5010||HeavyLinked&&anim==5002;
    public void RequireContinuationRange(float distance)=>Need(float.IsFinite(distance)&&distance>(NearLightLinked?35:46)&&distance<230&&distance!=79,"Unproved continuous normal distance.");
    public void RequireApproach(float distance,bool farHeavyKick=false)=>Need(float.IsFinite(distance)&&distance>(NearLightLinked?35:46)&&(distance<79||farHeavyKick&&FarHeavyKickLinked&&distance==80),"Unproved contact-capable far normal distance.");
    private (Frame Frame,int Index) Find(int anim,int air){Need(_actions.TryGetValue(anim,out var ar)&&air>=0,"Unproved contact AIR position.");int at=0;for(int i=0;i<ar!.Length;i++){at+=ar[i].Time;if(air<at||i==ar.Length-1&&air==at)return(ar[i],i);}throw new ArgumentException("Unproved contact animation elapsed time.");}
    private static SourceOpeningContactBox World(SourceOpeningContactBox b,float x,int facing)=>facing==1?b with{Left=x+b.Left,Right=x+b.Right}:b with{Left=x-b.Right,Right=x-b.Left};
    private static bool Intersects(SourceOpeningContactBox a,SourceOpeningContactBox b)=>a.Left<b.Right&&a.Right>b.Left&&a.Top<b.Bottom&&a.Bottom>b.Top;
    internal SourceOpeningContactPending? Detect(int tick,SourceOpeningOwnedCursor[] during,SourceOpeningGraphRoot[] roots,SourceOrderedQueueSnapshot queue,bool continuation=false,SourceOpeningContactPending? firstEpoch=null)
    {
        var attack=during.SingleOrDefault(c=>SourceOpeningNormalProgram.IsLightState(c.State,NearLightLinked,KickLightLinked,FarKickLinked,HeavyLinked,NearHeavyKickLinked,FarHeavyKickLinked,NearHeavyPunchFirstLinked));if(attack==null)return null;
        int a=attack.Seat,d=1-a;var defend=during[d];var hit=roots[a].Normal!.HitDef;
        float ax=roots[a].Motion!.X,dx=roots[d].Motion!.X;if(continuation)RequireContinuationRange(Math.Abs(dx-ax));else RequireApproach(Math.Abs(dx-ax),attack.State==240);
        bool second=firstEpoch!=null;
        Need(second?NearHeavyPunchFullLinked&&firstEpoch is {Paid:true,ReceiverHitShake:0,HitCount:1,Geometry.AttackAnim:215}&&firstEpoch.AttackerSeat==a&&firstEpoch.ReceiverSeat==d&&attack.State==215&&attack.Air==6&&defend.State==5001&&!defend.Ctrl&&defend.Anim==5002&&defend.Air==0&&roots[d].Life==1000-firstEpoch.PendingDamage&&roots[a].Motion!.Vx==0&&roots[d].Motion!.Vx==0:defend.State==0&&defend.Ctrl&&(continuation?roots[a].Life>0&&roots[d].Life>0:roots[a].Life==1000&&roots[d].Life==1000&&roots[a].Power==0&&roots[d].Power==0)&&roots[a].Motion!.Vx==0&&roots[d].Motion!.Vx==0,"Unproved standing unguarded contact domain.");
        var ar=queue.Actors.Single(x=>x.Id==attack.Id);var dr=queue.Actors.Single(x=>x.Id==defend.Id);
        if(hit==null||ar.Move!=SourceOrderedActorQueue.Attack)return null;
        Need(dr.Move==(second?SourceOrderedActorQueue.Hurt:SourceOrderedActorQueue.Idle),"Unproved contact receiver schedule.");
        var (af,ai)=Find(attack.Anim,attack.Air);var (df,di)=Find(defend.Anim,defend.Air);
        int aface=a==0?1:-1,dface=-aface;var aw=af.Attack.Select(b=>World(b,ax,aface)).ToArray();var dw=df.Hurt.Select(b=>World(b,dx,dface)).ToArray();
        if(!aw.Any(x=>dw.Any(y=>Intersects(x,y))))return null;
        Need(hit.Attr==65&&hit.HitFlag==23&&hit.GuardFlag==3&&(hit.GroundType==1||(KickLightLinked&&attack.Anim==235||FarKickLinked&&attack.Anim==230)&&hit.GroundType==2)&&hit.Damage>0&&hit.Pause is {Length:2}&&hit.GroundVel is {Length:3}&&hit.GroundVel[1]==0&&hit.GroundVel[2]==0&&hit.Id==10,"Unproved live nonthrow ground contact.");
        float mul=roots[a].AttackMul[0]*((float)_attack/100);// Native charUpdate uses base defense until a delayed custom defense
        // actually reaches MoveType H; the idle target has not yet been hit.
        float defense=_defence*(second?roots[d].Defense:roots[d].DefenseDelay?1f:roots[d].Defense)/100;
        Need(float.IsFinite(mul)&&mul>0&&float.IsFinite(defense)&&defense>0&&_juggle==30,"Unproved native ground settlement multipliers.");
        double raw=hit.Damage*((double)mul/defense);int damage=checked((int)Math.Round(Math.Clamp(raw,1,roots[d].Life),MidpointRounding.AwayFromZero));
        Need(damage>0&&damage<roots[d].Life&&hit.GetPower>0&&hit.GivePower>0,"Unproved nonlethal source payment.");
        var geometry=new SourceOpeningContactGeometry(attack.Anim,attack.Air,ai,defend.Anim,defend.Air,di,af.Attack,df.Hurt,aw,dw);
        // Native 1.0 hitPause compatibility adds a tick before tick(), which
        // decrements attacker pause; CSF_gethit receiver has HitShake instead.
        // Common authored State5000 is selected at tick(), header executes next.
        return new(tick,a,d,attack.Id,defend.Id,hit.Id,geometry,hit,mul,defense,damage,hit.GetPower,hit.GivePower,Math.Max(1,hit.Pause[0]+1),hit.Pause[0],0,hit.Pause[1],hit.HitTime+1,hit.Slide,hit.GroundVel[0]*-aface,hit.GroundVel[1],hit.GroundType,SourceOpeningNormalProgram.HitAnimationType(attack.Anim),5000,_juggle,[defend.Id],[defend.Id],[[attack.Id,_juggle]],second?2:1,1,true,false);
    }
    public static void ValidateTerminal(SourceOpeningContactPending p,SourceOpeningGraphState g,int frame)
    {
        bool second=g.DoubleEpoch!=null;
        Need(p!=null&&p.Tick==frame-1&&p.AttackerSeat is 0 or 1&&p.ReceiverSeat==1-p.AttackerSeat&&!p.Paid&&p.GetHitPending&&p.ReceiverState==5000&&p.HitId==10&&p.HitCount==(second?2:1)&&p.MoveContact==1,"Foreign source pending-contact frontier.");
        var cursor=g.Session.Persistent!.Roots;var a=cursor[p.AttackerSeat];var d=cursor[p.ReceiverSeat];var queue=g.Session.Session.Queue;
        Need(a.Id==p.AttackerId&&d.Id==p.ReceiverId&&SourceOpeningNormalProgram.MarkerOwnsState(a.State,g.GroundBodyProgram)&&!a.Ctrl&&d.State==5000&&!d.Ctrl&&d.Time==0&&g.Roots[p.ReceiverSeat].PreviousState==(second?5001:0)&&queue.Actors.Single(x=>x.Id==a.Id).Move==SourceOrderedActorQueue.Attack&&queue.Actors.Single(x=>x.Id==d.Id).Move==SourceOrderedActorQueue.Hurt,"Unproved native committed contact roots.");
        var h=g.Roots[p.AttackerSeat].Normal!.HitDef!;Need(h!=null&&p.HitDef!=null&&p.HitDef.Attr==h.Attr&&p.HitDef.HitFlag==h.HitFlag&&p.HitDef.GuardFlag==h.GuardFlag&&p.HitDef.Damage==h.Damage&&p.HitDef.GuardDamage==h.GuardDamage&&p.HitDef.GetPower==h.GetPower&&p.HitDef.GivePower==h.GivePower&&p.HitDef.Pause!=null&&p.HitDef.Pause.SequenceEqual(h.Pause)&&p.HitDef.GuardPause!=null&&p.HitDef.GuardPause.SequenceEqual(h.GuardPause)&&p.HitDef.GroundType==h.GroundType&&p.HitDef.Slide==h.Slide&&p.HitDef.HitTime==h.HitTime&&p.HitDef.GroundVel!=null&&p.HitDef.GroundVel.SequenceEqual(h.GroundVel)&&p.HitDef.AirVel!=null&&p.HitDef.AirVel.SequenceEqual(h.AirVel)&&p.HitDef.Id==h.Id&&p.PendingDamage>0&&p.PendingDamage<g.Roots[p.ReceiverSeat].Life&&p.PendingAttackerPower==h.GetPower&&p.PendingReceiverPower==h.GivePower&&p.AttackerHitPause==h.Pause[0]&&p.HitPauseBeforeTick==h.Pause[0]+1&&p.ReceiverHitPause==0&&p.ReceiverHitShake==h.Pause[1]&&p.ReceiverHitTime==h.HitTime+1&&p.ReceiverSlide==h.Slide&&p.ReceiverGroundType==h.GroundType&&p.ReceiverAnimType==SourceOpeningNormalProgram.HitAnimationType(a.State)&&p.ReceiverHitVelX==h.GroundVel[0]*(p.AttackerSeat==0?-1:1)&&p.ReceiverHitVelY==h.GroundVel[1]&&p.TargetJuggle==30&&p.Targets!=null&&p.Targets.SequenceEqual(new[]{d.Id})&&p.HitDefTargets!=null&&p.HitDefTargets.SequenceEqual(new[]{d.Id})&&p.TargetedBy is {Length:1}&&p.TargetedBy[0]!=null&&p.TargetedBy[0].SequenceEqual(new[]{a.Id,30}),"Unproved source contact ledger.");
        Need(p.Geometry!=null&&SourceOpeningNormalProgram.MarkerOwnsState(p.Geometry.AttackAnim,g.GroundBodyProgram)&&p.Geometry.AttackAnim==a.Anim&&a.Anim==a.State&&p.Geometry.AttackAir==(second?6:SourceOpeningNormalProgram.Startup(a.Anim))&&p.Geometry.AttackAir==a.Air-1&&p.Geometry.AttackFrame==(second?2:SourceOpeningNormalProgram.ActiveElement(a.Anim)-1)&&(second?p.Geometry.ReceiverAnim==5002:p.Geometry.ReceiverAnim is 0 or 1)&&p.Geometry.ReceiverAnim==d.Anim&&p.Geometry.ReceiverAir==d.Air-1&&p.Geometry.ReceiverFrame==(second?0:Math.Min(7,p.Geometry.ReceiverAir/(p.Geometry.ReceiverAnim==0?6:5)))&&p.Geometry.AttackLocal!=null&&p.Geometry.ReceiverLocal!=null&&p.Geometry.AttackLocal.SequenceEqual(new[]{p.Geometry.AttackAnim==215?(second?new SourceOpeningContactBox(30,-80,75,-44):new SourceOpeningContactBox(14,-80,47,-26)):p.Geometry.AttackAnim==240?new SourceOpeningContactBox(56,-88,127,-57):p.Geometry.AttackAnim==245?new SourceOpeningContactBox(36,-101,79,-29):p.Geometry.AttackAnim==210?new SourceOpeningContactBox(12,-84,67,-61):p.Geometry.AttackAnim==230?new SourceOpeningContactBox(36,-72,107,-49):p.Geometry.AttackAnim==235?new SourceOpeningContactBox(17,-75,62,-17):p.Geometry.AttackAnim==205?new SourceOpeningContactBox(3,-91,49,-67):new SourceOpeningContactBox(4,-88,59,-73)})&&p.Geometry.ReceiverLocal.SequenceEqual(second?new[]{new SourceOpeningContactBox(-20,-72,19,-1),new SourceOpeningContactBox(-56,-100,-1,-53)}:new[]{new SourceOpeningContactBox(-20,-88,19,-1),new SourceOpeningContactBox(-8,-104,15,-81)})&&p.Geometry.AttackWorld!=null&&p.Geometry.ReceiverWorld!=null&&p.Geometry.AttackWorld.SequenceEqual(p.Geometry.AttackLocal.Select(x=>World(x,g.Roots[p.AttackerSeat].Motion!.X,p.AttackerSeat==0?1:-1)))&&p.Geometry.ReceiverWorld.SequenceEqual(p.Geometry.ReceiverLocal.Select(x=>World(x,g.Roots[p.ReceiverSeat].Motion!.X,p.ReceiverSeat==0?1:-1)))&&p.Geometry.AttackWorld.Any(x=>p.Geometry.ReceiverWorld.Any(y=>Intersects(x,y)))&&float.IsFinite(p.AttackMultiplier)&&p.AttackMultiplier>0&&float.IsFinite(p.FinalDefense)&&p.FinalDefense>0,"Unproved terminal contact geometry.");
        int expected=checked((int)Math.Round(Math.Clamp(h.Damage*((double)p.AttackMultiplier/p.FinalDefense),1,g.Roots[p.ReceiverSeat].Life),MidpointRounding.AwayFromZero));Need(p.PendingDamage==expected&&p.AttackMultiplier==g.Roots[p.AttackerSeat].AttackMul[0]&&p.FinalDefense==(second?g.Roots[p.ReceiverSeat].Defense:g.Roots[p.ReceiverSeat].DefenseDelay?1f:g.Roots[p.ReceiverSeat].Defense),"Unproved pending damage arithmetic or delayed defense.");
    }
}
