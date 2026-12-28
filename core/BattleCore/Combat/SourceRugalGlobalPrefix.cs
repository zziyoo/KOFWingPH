using NewKOF.BattleCore.Input;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>Persistent owned screen-effect receipt. This is not sprite playback.</summary>
public sealed record SourceRugalPrefixHud(int Id,int Animation,int Site,string Anchor,int X,int Y,int Facing,int Priority,int OnTop,int OwnPal,int Pause,int SuperPause,uint ScaleX,uint ScaleY);
public sealed record SourceRugalPrefixValue(int? Integer,uint? FloatBits);
public sealed record SourceRugalPrefixRequest(int Site,string Kind,int Id,string? Flag=null,IReadOnlyList<SourceRugalPrefixValue>? Arguments=null);
/// <summary>Observed native relative X and quiet peer helper count; first
/// round ground stationary peer, no attack/defense or actual hit clock.</summary>
public sealed record SourceRugalQuietGeometry(int Gap,int EnemyHelpers,int GameTime,int RootTime=0,int PreviousState=0,int EnemyVar11=0,uint? PreciseGap=null);
public sealed record SourceRugalPrefixFrame(string Product,int Phase,SourceCommandSliceFrame Command,IReadOnlyList<int> IntBank,IReadOnlyList<uint> FloatBank,SourceRandomState Random,IReadOnlyList<SourceRugalPrefixHud> Hud,int LastGameTime=-1,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] long ExtraDraws=0);
public sealed record SourceRugalPrefixStep(SourceRugalPrefixFrame After,SourceCommandSliceStep Command,int Visited,IReadOnlyList<SourceRugalPrefixRequest> Requests)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalNormalReceipt? Normal{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalNormalSetStep? NormalSet{get;init;}
}

/// <summary>Contiguous actual negative-state controller execution in three pinned formats.
/// Quiet human, single owner, first-round, ordinary palettes, no contact
/// or other owned effects. The root/child phases are still a bounded
/// standalone composition, not the full match scheduler.</summary>
internal sealed record SourceRugalObservedReceiver(SourceGroundHitClockFrame? Clock,int Life,int ReceiverPower,bool Paid,int Damage,int HitCount=1,SourceRugalTripCursor? Trip=null)
{
    internal bool Control=>Trip?.Control??Clock!.Value.Reaction.Control;
    internal bool Terminal=>Trip?.TerminalRequested??Clock!.Value.Reaction.TerminalRequested;
    internal int State=>Trip?.State??Clock!.Value.Reaction.State;
    internal int Time=>Trip?.Time??Clock!.Value.Reaction.Time;
    internal uint VelocityX=>Trip?.VelocityX??Clock!.Value.Reaction.VelocityX;
    internal int Hit=>Trip?.Hit??Clock!.Value.Hit;
    internal string Posture=>Trip?.Posture??"S";
    internal string MoveType=>Trip?.MoveType??(Terminal?"I":"H");
}
internal sealed record SourceRugalPostHitObservation(SourceRugalObservedReceiver Peer,int Power,int PriorHudPower,int ContactAge,bool TargetActive=true,SourceRugalPeerIdleFrame? Idle=null,int SecondState=0,bool PriorTripWake=false)
{
    internal SourceRugalPostHitObservation(SourceRugalReceiverFrame peer,int power,int priorHudPower,int contactAge,bool targetActive=true,SourceRugalPeerIdleFrame? idle=null)
        :this(new SourceRugalObservedReceiver(peer.Clock,peer.Life,peer.ReceiverPower,peer.Paid,peer.Contact.Hit.Damage),power,priorHudPower,contactAge,targetActive,idle){}
}
public sealed class SourceRugalGlobalPrefix
{
    private const string Digest="57195d7cbc6549c52cc084029d9655ca1095e4b7f5a0a92c3c7a45c0ae84e03c";
    private const string FullDigest="0fcddf0e86cba9ae674c2570461daf632f56f16ccf8dde88e9b7b2b7f77de7de";
    private const string AllDigest="1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780";
    private readonly bool _all;
    private readonly JsonElement[] _minusThree,_minusOne;
    private readonly string _digest;
    private readonly bool _full;
    private readonly (string Name,string Author,float YAccel,int Life)[] _peers;
    private readonly SourceRugalCommandSlice _slice;
    private readonly SourceDynamicHelperIds _ids;
    private readonly JsonElement[] _rows;
    private readonly int _life;
    private SourceRugalGlobalPrefix(JsonElement d,SourceRugalCommandSlice slice,SourceDynamicHelperIds ids,string digest)
    {
        _digest=digest;_all=digest==AllDigest;_full=_all||digest==FullDigest;
        _minusThree=_all?d.GetProperty("minusThree").EnumerateArray().Select(x=>x.Clone()).ToArray():[];
        _minusOne=_all?d.GetProperty("minusOne").EnumerateArray().Select(x=>x.Clone()).ToArray():[];
        if(_all&&(_minusThree.Length!=166||_minusOne.Length!=57||
            _minusThree.Where((x,i)=>x.GetProperty("index").GetInt32()!=i).Any()||
            _minusOne.Where((x,i)=>x.GetProperty("index").GetInt32()!=i).Any()))
            throw new ArgumentException("Unproved negative state order.");
        _peers=_full?d.GetProperty("peers").EnumerateArray().Select(x=>(x.GetProperty("name").GetString()!,x.GetProperty("author").GetString()!,float.Parse(x.GetProperty("yaccel").GetString()!,CultureInfo.InvariantCulture),x.GetProperty("life").GetInt32())).ToArray():[];
        _slice=slice;_ids=ids;_rows=d.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();_life=d.GetProperty("ownerLife").GetInt32();
        if(d.GetProperty("wholeGlobalProven").GetBoolean()||_rows.Length!=(_full?249:153)||_life<=0||
           _rows.Where((x,i)=>x.GetProperty("index").GetInt32()!=i).Any())
            throw new ArgumentException("Unproved contiguous prefix.");
    }
    public static SourceRugalGlobalPrefix Parse(byte[] source,byte[] slice,byte[] identities)
    {
        var digest=Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
        if(digest!=Digest&&digest!=FullDigest&&digest!=AllDigest)throw new ArgumentException("Unproved actual prefix source.");
        using var d=JsonDocument.Parse(source);
        if(d.RootElement.GetProperty("sliceSha256").GetString()!=Convert.ToHexString(SHA256.HashData(slice)).ToLowerInvariant())
            throw new ArgumentException("Foreign child source.");
        return new(d.RootElement,SourceRugalCommandSlice.Parse(slice,identities),SourceDynamicHelperIds.Parse(identities),digest);
    }
    public SourceRugalPrefixFrame Start(int seat,int root,int enemy,string name,string author,int seed)
        =>new(_digest,-1,_slice.Start(seat,root,enemy,name,author),Array.AsReadOnly(new int[60]),Array.AsReadOnly(new uint[60]),SourceRandomState.Begin(seed),Array.AsReadOnly(Array.Empty<SourceRugalPrefixHud>()));
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float Float(uint f)=>BitConverter.UInt32BitsToSingle(f);
    public SourceRugalPrefixStep Step(SourceRugalPrefixFrame f,SourceCommandSliceInput i,int rootState,SourceRugalQuietGeometry? geometry=null)
        =>StepCore(f,i,rootState,geometry,null,default,0,out _);
    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion) StepOwned(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,
        SourceOwnedCommonMotionProgram program,SourceOwnedMotionFrame prepared,int direction,SourceRugalNormalAttack? normal=null,SourceRugalPostHitObservation? postHit=null,bool openingReturned=false,bool specialOpeningReturned=false,bool crouchReturned=false)
    {
        if(!_all||program.Owner!="Rugal2002"||i.RootHitPause&&postHit is null||i.Phase!=2||(!i.Control&&normal is null)||
           geometry.PreciseGap is null||prepared.Time!=geometry.RootTime)
            throw new ArgumentException("Unproved owned Rugal composition.");
        var result=StepCore(f,i,prepared.State,geometry,program,prepared,direction,out var motion,normal,postHit,openingReturned:openingReturned,specialOpeningReturned:specialOpeningReturned,crouchReturned:crouchReturned);
        return(result,motion);
    }
    private sealed class CrouchPass(SourceOwnedCrouchProgram program,SourceOwnedCrouchFrame before,InputBits raw,bool afterNormal=false)
    {
        internal readonly SourceOwnedCrouchPreparation Prepared=afterNormal?program.PrepareAfterNormal(before,raw):program.Prepare(before,raw);
        internal SourceRugalCrouchReceipt? Receipt;
        internal SourceOwnedMotionStep Run(int var10,int var30)
        {
            var prepared=before with{Motion=before.Motion with{Var10=var10,Var30=var30}};
            var body=afterNormal?program.StepAfterNormal(prepared,raw):program.Step(prepared,raw);
            Receipt=new(Prepared,body);
            return new(body.After.Motion,0,body.ImmunityTicks);
        }
    }
    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion,SourceRugalCrouchReceipt Receipt) StepCrouch(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,
        SourceOwnedCrouchProgram program,SourceOwnedCrouchFrame before,InputBits raw)
    {
        var pass=new CrouchPass(program,before,raw);
        if(!_all||i.Phase!=2||i.RootHitPause||!i.Control||i.Posture!=pass.Prepared.Posture||!i.Commands.SequenceEqual(pass.Prepared.Commands)||
           geometry.PreciseGap==null||geometry.RootTime!=pass.Prepared.Time||geometry.PreviousState!=pass.Prepared.PreviousState)
            throw new ArgumentException("Unproved pre-header crouch composition.");
        var result=StepCore(f,i,pass.Prepared.State,geometry,null,default,0,out var motion,crouch:pass);
        return(result,motion,pass.Receipt??throw new ArgumentException("Crouch body did not execute."));
    }
    private sealed class NormalSetPass(SourceRugalNormalSetProgram program,SourceRugalNormalSetFrame body,bool entering,bool wide=false,SourceOwnedCrouchProgram? wideCrouch=null)
    {
        internal readonly SourceRugalNormalSetProgram Program=program;
        internal readonly SourceRugalNormalSetFrame Body=body;
        internal readonly bool Entering=entering;
        internal readonly bool Wide=wide;
        internal readonly SourceOwnedCrouchProgram? WideCrouch=wideCrouch;
        internal SourceRugalNormalSetStep? Receipt;
    }

    // First bounded scheduler slice: far standing normals, stationary observed Krizalid
    // outside every attack rectangle (including following authored PosAdd).
    // Near/crouching routes and actual contact still require a separate carrier.
    public (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion,SourceRugalNormalSetStep Body) StepFarNormalSet(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,
        SourceOwnedCommonMotionProgram program,SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,
        SourceRugalNormalSetFrame body,bool entering)
        =>StepFarNormalCore(f,i,geometry,program,before,normals,body,entering,210);
    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion,SourceRugalNormalSetStep Body) StepFarContactSet(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,
        SourceOwnedCommonMotionProgram program,SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,
        SourceRugalNormalSetFrame body,bool entering)
        =>StepFarNormalCore(f,i,geometry,program,before,normals,body,entering,80);
    private (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion,SourceRugalNormalSetStep Body) StepFarNormalCore(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,
        SourceOwnedCommonMotionProgram program,SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,
        SourceRugalNormalSetFrame body,bool entering,int minimumGap)
    {
        bool validState=body.OriginalState is 200 or 210 or 220 or 230;
        string cmd=body.Raw switch{InputBits.LightPunch=>"x",InputBits.HeavyPunch=>"y",InputBits.LightKick=>"a",InputBits.HeavyKick=>"b",_=>""};
        bool commandValid=cmd!=""&&(entering?i.Commands.SequenceEqual(new[]{cmd,"hold"+cmd}):i.Commands.Count==0);
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||
           i.RootHitPause||i.Posture!="S"||i.Control!=entering||!validState||!commandValid||before.Owner!="Rugal2002"||
           before.VelocityX!=0||before.Var10!=f.IntBank[10]||before.Var30!=f.IntBank[30]||
           before.Facing!=body.Facing||geometry.PreciseGap is not uint gap||Float(gap)<minimumGap||Float(gap)>400||
           before.Time!=geometry.RootTime||body.Random!=f.Random||Float(gap)!=body.BodyGap+33-body.Position*body.Facing||
           entering&&(before.State!=0||body.Time!=0||body.BodyGap!=Float(gap)-33)||
           !entering&&(before.State!=body.OriginalState||before.Time!=body.Time||before.AirTime!=body.AirTime))
            throw new ArgumentException("Unproved far normal scheduler scope.");
        var pass=new NormalSetPass(normals,body,entering);
        var result=StepCore(f,i,before.State,geometry,program,before,0,out var motion,setPass:pass);
        return(result,motion,pass.Receipt??throw new ArgumentException("Unproved normal-set body did not execute."));
    }

    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion,SourceRugalNormalSetStep Body) StepWideNormal(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,
        SourceOwnedCommonMotionProgram program,SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,
        SourceRugalNormalSetFrame body,bool entering,SourceOwnedCrouchProgram crouchProgram,SourceRugalPostHitObservation? repeat=null,bool matrix=false)
    {
        bool crouch=body.OriginalState>=400;
        string button=(body.Raw&~InputBits.Down) switch{InputBits.LightPunch=>"x",InputBits.HeavyPunch=>"y",InputBits.LightKick=>"a",InputBits.HeavyKick=>"b",_=>""};
        string[] expected=crouch?(entering?["holddown",button,"hold"+button]:["holddown"]):(entering?[button,"hold"+button]:[]);
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||i.RootHitPause||i.Control!=entering||
           button==""||i.Posture!=(crouch?"C":"S")||!i.Commands.SequenceEqual(expected)||before.Owner!="Rugal2002"||
           before.VelocityX!=0||before.Var10!=f.IntBank[10]||before.Var30!=f.IntBank[30]||before.Facing!=body.Facing||
           geometry.PreciseGap is not uint gap||Float(gap)<40||Float(gap)>380||
           before.Time!=geometry.RootTime||body.Random!=f.Random||Float(gap)!=body.BodyGap+33-body.Position*body.Facing||
           entering&&(before.State!=(crouch?11:0)||body.Time!=0)||
           !entering&&(before.State!=body.OriginalState||before.Time!=body.Time||before.AirTime!=body.AirTime))
            throw new ArgumentException("Unproved wide normal scheduler scope.");
        if(repeat!=null&&((matrix?body.OriginalState is not(200 or 210 or 220 or 400 or 410 or 420):body.OriginalState!=200)||repeat.TargetActive||!repeat.Peer.Terminal||repeat.Idle==null||repeat.ContactAge!=0||(!matrix&&repeat.Peer.HitCount!=1)))throw new ArgumentException("Unproved second normal input history.");
        var pass=new NormalSetPass(normals,body,entering,true,crouchProgram);
        var result=StepCore(f,i,before.State,geometry,program,before,0,out var motion,postHit:repeat,setPass:pass,freshRepeat:repeat!=null,wideIdleReturn:matrix);
        return(result,motion,pass.Receipt??throw new ArgumentException("Wide source body not executed."));
    }

    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion) StepWideContactFrozen(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,SourceOwnedCommonMotionProgram program,
        SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,SourceRugalNormalSetFrame body,SourceRugalPostHitObservation postHit)
    {
        bool crouch=body.OriginalState>=400;
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||!i.RootHitPause||i.Control||
           i.Posture!=(crouch?"C":"S")||!i.Commands.SequenceEqual(crouch?new[]{"holddown"}:Array.Empty<string>())||
           before.State!=body.OriginalState||before.Time!=body.Time||before.AirTime!=body.AirTime||
           body.Random!=f.Random||geometry.RootTime!=before.Time||geometry.PreciseGap is not uint gap||Float(gap)<40||Float(gap)>380)
            throw new ArgumentException("Unproved wide contact freeze scope.");
        var pass=new NormalSetPass(normals,body,false,true);
        var result=StepCore(f,i,before.State,geometry,program,before,0,out var motion,postHit:postHit,setPass:pass);
        if(pass.Receipt!=null||motion.After.Time!=before.Time||motion.After.AirTime!=before.AirTime||
           result.After.ExtraDraws!=f.ExtraDraws||result.After.Random.Draws!=f.Random.Draws+3)
            throw new ArgumentException("Unproved wide frozen positive phase.");
        return(result,motion);
    }
    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion,SourceRugalNormalSetStep Body) StepWideContactActive(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,SourceOwnedCommonMotionProgram program,
        SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,SourceRugalNormalSetFrame body,SourceRugalPostHitObservation postHit,
        SourceOwnedCrouchProgram crouchProgram,bool permitReturn=false,bool permitLater=false)
    {
        bool crouch=body.OriginalState>=400;
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||i.RootHitPause||i.Control||
           i.Posture!=(crouch?"C":"S")||!i.Commands.SequenceEqual(crouch?new[]{"holddown"}:Array.Empty<string>())||
           before.State!=body.OriginalState||before.Time!=body.Time||before.AirTime!=body.AirTime||
           body.Random!=f.Random||geometry.RootTime!=before.Time||geometry.PreciseGap is not uint gap||Float(gap)<40||Float(gap)>380)
            throw new ArgumentException("Unproved wide contact active scope.");
        var pass=new NormalSetPass(normals,body,false,true,crouchProgram);
        var result=StepCore(f,i,before.State,geometry,program,before,0,out var motion,postHit:postHit,setPass:pass,farReturn:permitReturn,laterHit:permitLater);
        return(result,motion,pass.Receipt??throw new ArgumentException("Missing wide recovery body."));
    }
    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion) StepWideEarlyNeutral(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,SourceOwnedCommonMotionProgram program,
        SourceOwnedMotionFrame before,SourceOwnedCrouchProgram crouchProgram,SourceRugalPostHitObservation postHit,int previous)
    {
        bool crouch=previous>=400;
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||i.RootHitPause||!i.Control||
           i.Posture!=(crouch?"C":"S")||!i.Commands.SequenceEqual(crouch?new[]{"holddown"}:Array.Empty<string>())||
           before.State!=(crouch?11:0)||before.VelocityX!=0||geometry.RootTime!=before.Time||geometry.PreviousState!=previous||
           previous is not(200 or 205 or 210 or 215 or 220 or 225 or 230 or 235 or 400 or 410 or 420 or 430)||
           geometry.PreciseGap is not uint gap||Float(gap)<40||Float(gap)>380)
            throw new ArgumentException("Unproved wide early neutral scope.");
        var pass=crouch?new CrouchPass(crouchProgram,new(before,previous,"C",true,true,before.Time,before.PositionX),InputBits.Down,true):null;
        var result=StepCore(f,i,before.State,geometry,crouch?null:program,before,0,out var motion,postHit:postHit,crouch:pass,farIdle:true,wideIdleReturn:true);
        return(result,motion);
    }
    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion) StepFarContactFrozen(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,SourceOwnedCommonMotionProgram program,
        SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,SourceRugalNormalSetFrame body,SourceRugalPostHitObservation postHit)
    {
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||!i.RootHitPause||i.Control||
           i.Posture!="S"||i.Commands.Count!=0||before.State!=body.OriginalState||before.Time!=body.Time||before.AirTime!=body.AirTime||
           body.Random!=f.Random||geometry.RootTime!=before.Time||geometry.PreciseGap is not uint gap||Float(gap)<80||Float(gap)>380)
            throw new ArgumentException("Unproved far contact freeze scope.");
        var pass=new NormalSetPass(normals,body,false);
        var result=StepCore(f,i,before.State,geometry,program,before,0,out var motion,postHit:postHit,setPass:pass);
        if(pass.Receipt!=null||motion.After.Time!=before.Time||motion.After.AirTime!=before.AirTime||
           result.After.ExtraDraws!=f.ExtraDraws||result.After.Random.Draws!=f.Random.Draws+3)
            throw new ArgumentException("Unproved frozen positive phase.");
        return(result,motion);
    }

    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion,SourceRugalNormalSetStep Body) StepFarContactActive(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,SourceOwnedCommonMotionProgram program,
        SourceOwnedMotionFrame before,SourceRugalNormalSetProgram normals,SourceRugalNormalSetFrame body,SourceRugalPostHitObservation postHit,bool permitReturn=false)
    {
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||i.RootHitPause||i.Control||
           i.Posture!="S"||i.Commands.Count!=0||before.State!=body.OriginalState||before.Time!=body.Time||before.AirTime!=body.AirTime||
           body.Random!=f.Random||geometry.RootTime!=before.Time||geometry.PreciseGap is not uint gap||Float(gap)<80||Float(gap)>380)
            throw new ArgumentException("Unproved far contact active recovery.");
        var pass=new NormalSetPass(normals,body,false);
        var result=StepCore(f,i,before.State,geometry,program,before,0,out var motion,postHit:postHit,setPass:pass,farReturn:permitReturn);
        return(result,motion,pass.Receipt??throw new ArgumentException("Missing real recovery body."));
    }

    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion) StepFarRecoveredIdle(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,SourceOwnedCommonMotionProgram program,
        SourceOwnedMotionFrame before,SourceRugalPostHitObservation postHit)
    {
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||i.RootHitPause||!i.Control||
           i.Posture!="S"||i.Commands.Count!=0||before.State!=0||before.VelocityX!=0||postHit.TargetActive||postHit.Idle==null||
           geometry.RootTime!=before.Time||geometry.PreciseGap is not uint gap||Float(gap)<80||Float(gap)>380)
            throw new ArgumentException("Unproved far return idle scope.");
        var result=StepCore(f,i,0,geometry,program,before,0,out var motion,postHit:postHit,farIdle:true,farReturn:true);
        return(result,motion);
    }

    internal (SourceRugalPrefixStep Global,SourceOwnedMotionStep Motion) StepFarNormalIdle(
        SourceRugalPrefixFrame f,SourceCommandSliceInput i,SourceRugalQuietGeometry geometry,
        SourceOwnedCommonMotionProgram program,SourceOwnedMotionFrame before,bool contact=false,bool wide=false)
    {
        if(!_all||program.Owner!="Rugal2002"||f.Command.EnemyName!="Krizalid"||i.Phase!=2||i.RootHitPause||
           i.Posture!="S"||!i.Control||i.Commands.Count!=0||before.State!=0||before.VelocityX!=0||
           geometry.RootTime!=before.Time||geometry.PreciseGap is not uint gap||Float(gap)<(wide?40:contact?80:210)||Float(gap)>400)
            throw new ArgumentException("Unproved far normal idle scope.");
        var result=StepCore(f,i,0,geometry,program,before,0,out var motion,farIdle:true);
        return(result,motion);
    }

    internal SourceRugalPrefixFrame StepOpening(SourceRugalPrefixFrame f,SourceCommandSliceInput i,int rootState,
        SourceRugalQuietGeometry geometry,SourceRugalOpeningProgram.Pass opening)
        =>StepCore(f,i,rootState,geometry,null,default,0,out _,null,null,opening).After;
    private SourceRugalPrefixStep StepCore(SourceRugalPrefixFrame f,SourceCommandSliceInput i,int rootState,
        SourceRugalQuietGeometry? geometry,SourceOwnedCommonMotionProgram? motionProgram,
        SourceOwnedMotionFrame prepared,int direction,out SourceOwnedMotionStep motion,SourceRugalNormalAttack? normal=null,SourceRugalPostHitObservation? postHit=null,SourceRugalOpeningProgram.Pass? opening=null,bool openingReturned=false,bool specialOpeningReturned=false,bool crouchReturned=false,CrouchPass? crouch=null,NormalSetPass? setPass=null,bool farIdle=false,bool farReturn=false,bool wideIdleReturn=false,bool laterHit=false,bool freshRepeat=false)
    {
        motion=default;
        if(f.Product!=_digest||f.IntBank is null||f.IntBank.Count!=60||f.FloatBank is null||f.FloatBank.Count!=60||
           f.FloatBank.Any(x=>!SourceFloat32.Finite(x))||f.Hud is null||f.Hud.Count>4||
           f.Hud.Select(h=>h.Id).Distinct().Count()!=f.Hud.Count||f.IntBank[27]!=(f.Command.Var27??0)||
           f.IntBank[12]!=(f.Command.Parent12??0)||i.Phase is not(0 or 1 or 2)||i.Palette is <1 or >11||
           i.Var59!=0||(crouch==null&&setPass?.Wide!=true?i.Posture!="S":i.Posture is not("S" or "C"))||(rootState is not(0 or 20)&&!(normal is not null&&rootState==normal.State)&&!(opening!=null&&rootState is 5900 or 191)&&!(opening?.Special==true&&rootState==192)&&!(crouch!=null&&rootState==crouch.Prepared.State)&&!(setPass!=null&&rootState==setPass.Body.OriginalState)&&!(setPass?.Wide==true&&rootState==11))||f.Phase is <-1 or >2||i.Phase<f.Phase||f.ExtraDraws<0||normal is null&&setPass is null&&!farIdle&&f.ExtraDraws!=0||f.Random.Draws!=(_full?3L:2L)*f.Command.Frame+f.ExtraDraws)
            throw new ArgumentException("Unproved quiet first-round root frame.");
        var peer=_peers.FirstOrDefault(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Name,f.Command.EnemyName)&&StringComparer.OrdinalIgnoreCase.Equals(x.Author,f.Command.EnemyAuthor));
        if(_full?(peer.Name is null||geometry is null||geometry.Gap is <40 or >400||geometry.EnemyHelpers is <0 or >2||
                  (_all&&geometry.EnemyVar11!=0)||geometry.PreciseGap is uint bits&&(!_all||!SourceFloat32.Finite(bits)||Float(bits)<40||Float(bits)>400||(int)Float(bits)!=geometry.Gap)||geometry.GameTime<0||geometry.GameTime>=1000000||geometry.RootTime<0||(geometry.PreviousState is not(0 or 20)&&!(normal is not null&&geometry.PreviousState==normal.State)&&!(opening!=null&&geometry.PreviousState is 5900 or 190 or 191)&&!(opening?.Special==true&&geometry.PreviousState==192)&&!(openingReturned&&geometry.PreviousState==(specialOpeningReturned?192:191))&&!(crouch!=null&&geometry.PreviousState==crouch.Prepared.PreviousState)&&!(crouchReturned&&geometry.PreviousState==12)&&!((setPass!=null||farIdle)&&geometry.PreviousState is 200 or 210 or 220 or 230)&&!(setPass?.Wide==true&&geometry.PreviousState is 10 or 11 or 12)&&!(wideIdleReturn&&geometry.PreviousState is 205 or 215 or 225 or 235)&&!(freshRepeat&&wideIdleReturn&&geometry.PreviousState is 400 or 410 or 420 or 430))||
                  f.Command.Frame>0&&geometry.GameTime!=f.LastGameTime+1):geometry is not null)
            throw new ArgumentException("Unproved quiet peer identity, geometry or clock.");
        // Quiet scope owns only these finite bank cells. The source has
        // other writers outside this prefix; do not import their histories
        // via an arbitrary snapshot.
        for(int n=0;n<60;n++)
        {
            int v=f.IntBank[n];bool ok=n switch
            {
                9 when postHit?.Peer.Trip!=null=>v is 0 or 1,37 when postHit?.Peer.Trip!=null=>v is >=0 and <=80,15 or 17 when postHit?.Peer.Trip!=null||postHit?.PriorTripWake==true=>v is 0 or -16,12 or 27=>true,50=>v==0||v is >=95 and <=105,57=>v is 0 or 3000,58=>_full?v==0:v is >=0 and <=3,
                30 when _full=>v is >=0 and <1000000,31 when _full=>v is >=0 and <=2,35 when _full=>v is >=0 and <=10,36 when _full=>postHit is null?v is -1 or 0:postHit.Peer.Trip!=null?v is >=-1 and <=21:setPass!=null?(i.RootHitPause?(v is -1 or 0 or 10 or 18||postHit.Peer.HitCount==2&&(v is 16 or 17||postHit.SecondState==235&&v is 1 or 2)):v is >=-1 and <=18):v is >=-1 and <=10,
                _=>v==0
            };
            float fv=Float(f.FloatBank[n]);bool fok=n switch{20=>postHit is null?fv is 0 or 1:(fv is 0 or .5f or 1||postHit.Peer.HitCount==2&&fv==1f/3f),21 or 30 or 31 or 32=>fv is 0 or 1,35 or 36 or 37 or 38=>fv is 0 or 100,1 when _full=>fv==0||fv is >=10 and <=40,2 when _full=>fv is >=0 and <=400,14 when _full=>postHit?.Peer.Trip!=null?fv is >=-1000 and <=1000:fv is >=0 and <=1000,10 when _full=>fv is 0 or 1,_=>fv==0};
            if(!ok||!fok)throw new ArgumentException($"Unproved quiet prefix bank slot {n}: int {v}, float {fv}.");
        }
        foreach(var hud in f.Hud)
            if(hud.Site<0||hud.Site>=_rows.Length||
               _rows[hud.Site].GetProperty("kind").GetString()!="explod"||
               hud.Anchor!=(f.Command.Seat==0?"left":"right")||!SourceFloat32.Finite(hud.ScaleX)||!SourceFloat32.Finite(hud.ScaleY))
                throw new ArgumentException("Unproved retained HUD identity.");
        var bank=f.IntBank.ToArray();var fl=f.FloatBank.ToArray();if(!_full)bank[58]=i.Var58;bank[59]=0;
        var random=new SourceRandomFrame(f.Random);bool control=i.Control,entered=false,returned=false,positive=false;
        SourceRugalHitReceipt? hit=null;var sounds=new List<SourceRugalSoundReceipt>();int bodyVisits=0;var huds=f.Hud.ToList();var requests=new List<SourceRugalPrefixRequest>();
        int Flag(bool yes)=>yes?1:0;
        float Num(object x)=>x switch{int n=>n,float v=>v,_=>throw new ArgumentException("Expected source number.")};
        int Int(object x)=>x is int n?n:checked((int)Num(x));
        bool Truth(object x)=>Num(x)!=0;
        int Slot(object x){int n=Int(x);return n>=0&&n<60?n:throw new ArgumentException("Unproved variable slot.");}
        object Eval(JsonElement e,bool enemy=false)
        {
            string kind=e.GetProperty("kind").GetString()!,key=e.GetProperty("value").GetString()!;
            var a=e.GetProperty("args");object E(int n)=>Eval(a[n],enemy);
            if(kind=="number")return key.Contains('.')?(object)float.Parse(key,CultureInfo.InvariantCulture):int.Parse(key,CultureInfo.InvariantCulture);
            if(kind=="string")return key;
            if(kind=="symbol")return key switch
            {
                "id"=>enemy?f.Command.EnemyId:f.Command.RootId,
                "p2name" when _all&&!enemy=>f.Command.EnemyName,
                "name" when enemy=>f.Command.EnemyName,"authorname" when enemy=>f.Command.EnemyAuthor,
                "life"=>enemy?(postHit?.Peer.Life??(_full?peer.Life:1)):_life, "lifemax"=>enemy?(_full?peer.Life:1):_life,"ctrl"=>enemy?(postHit is null?1:Flag(postHit.Peer.Control)):Flag(control),
                "roundstate"=>i.Phase,"roundsexisted"=>0,"teamside"=>f.Command.Seat+1,
                "stateno"=>enemy?((postHit is null||postHit.Peer.Terminal?0:postHit.Peer.State)):rootState,"p2stateno"=>(postHit is null||postHit.Peer.Terminal?0:postHit.Peer.State),"animtime" when enemy&&postHit?.Peer.Trip is {State:5120} wake=>wake.AirTime-17,"statetype" when !enemy&&(crouch!=null||setPass?.Wide==true)=>i.Posture,"statetype" when enemy&&postHit?.Peer.Trip!=null=>postHit.Peer.Posture,"p2statetype" when postHit?.Peer.Trip!=null=>postHit.Peer.Posture,"statetype" or "p2statetype"=>"S",
                "movetype" when !enemy&&(normal!=null&&rootState==normal.State||setPass!=null&&rootState==setPass.Body.OriginalState)=>"A",
                "movetype" when enemy&&postHit!=null=>postHit.Peer.MoveType,"p2movetype" when postHit!=null=>postHit.Peer.MoveType,
                "movetype" or "p2movetype"=>"I","teammode"=>"single","turns"=>"turns",
                "palno"=>i.Palette,"power"=>enemy?(postHit?.Peer.ReceiverPower??0):(postHit?.Power??0),"time"=>enemy?(postHit?.Idle?.Time??(postHit is null?0:postHit.Peer.Terminal?1:postHit.Peer.Time)):positive?prepared.Time:geometry?.RootTime??0,
                "animtime" when setPass!=null&&!enemy&&rootState==setPass.Body.OriginalState=>prepared.AirTime-setPass.Program.DurationFor(rootState),
                "animtime" when normal!=null&&!enemy&&rootState==normal.State=>prepared.AirTime-normal.Duration,
                "prevstateno" when _full=>geometry!.PreviousState,"gametime" when _full=>geometry!.GameTime,
                "p2bodydist x" when (setPass!=null||farIdle)&&!enemy=>Float(geometry!.PreciseGap!.Value)-33,
                "p2bodydist x" when normal!=null&&!enemy=>normal.BodyGap(Float(geometry!.PreciseGap!.Value),f.Command.EnemyName=="RUGAL"),
                "p2dist x" when _full=>geometry!.PreciseGap is uint gapBits?Float(gapBits):(float)geometry.Gap,"p2bodydist y" when _full=>postHit?.Peer.Trip is {} t?(float)(int)Float(t.PositionY):0f,
                "vel x" when _full&&enemy=>postHit is null?0f:Float(postHit.Peer.VelocityX),
                "vel y" when _full&&enemy=>postHit?.Peer.Trip is {} trip?Float(trip.VelocityY):0f,
                "numhelper" when _full&&enemy=>geometry!.EnemyHelpers,"numproj" when _full&&enemy=>0,
                "numproj" when _all&&!enemy=>0,
                "inguarddist" when _full=>0,"command" when _full&&!enemy=>i.Commands.ToHashSet(StringComparer.OrdinalIgnoreCase),
                "hitdefattr" when _full&&enemy=>"idle-hitdef",
                "numenemy"=>1,"numtarget" when !enemy&&postHit!=null=>Flag(postHit.TargetActive),"numpartner" or "numtarget"=>0,
                "movehit" or "movecontact" when !enemy&&postHit!=null=>postHit.ContactAge,
                "movehit" or "moveguarded" or "movecontact" or "movereversed" or "projhit" or "win" or "winko" or "lose" or "ishelper"=>0,
                "random" when !enemy=>random.Next(),
                _=>throw new ArgumentException("Unproved prefix symbol: "+key)
            };
            if(kind=="redirect")
            {
                var who=a[0];var name=who.GetProperty("value").GetString();
                if(_all&&name=="helper"&&!enemy)
                {
                    // Q68 proves the entire State 12000 body. Its fresh
                    // local bank only writes slots 1 and 2; slot 59 stays 0.
                    int id=Int(Eval(who.GetProperty("args")[0]));
                    var destination=a[1];
                    var selected=_ids.Lookup(f.Command.Pool,f.Command.Seat,id,0);
                    if(selected!=null&&
                       destination.GetProperty("kind").GetString()=="call"&&destination.GetProperty("value").GetString()=="var"&&
                       Int(Eval(destination.GetProperty("args")[0]))==59)
                    {
                        if(selected.TargetState==12000)return 0;
                        if(opening!=null&&selected.TargetState==20000&&f.Command.AiSwitch?.InstanceId==selected.InstanceId)
                            return f.Command.AiSwitch.Var59;
                    }
                    throw new ArgumentException("Unproved helper redirect.");
                }
                if(name=="target"&&!enemy&&postHit?.TargetActive==true)
                {
                    if(who.GetProperty("kind").GetString()=="call"&&Int(Eval(who.GetProperty("args")[0]))>0)
                        throw new ArgumentException("Foreign ordinary target id.");
                    return Eval(a[1],true);
                }
                if(name is not("enemy" or "enemynear"))throw new ArgumentException("Unproved prefix redirect: "+name);
                if(who.GetProperty("kind").GetString()=="call"&&Int(Eval(who.GetProperty("args")[0],enemy))!=0)
                    throw new ArgumentException("Unproved indexed enemy.");
                return Eval(a[1],true);
            }
            if(kind=="call")
            {
                if(key=="var"&&!enemy)return bank[Slot(E(0))];
                // A stationary unarmed peer in the admitted first-round
                // scope has no reversal latch. Other enemy slots refuse.
                if(_all&&enemy&&key=="var"&&Int(E(0))==11)return geometry!.EnemyVar11;
                if(key=="fvar"&&!enemy)return Float(fl[Slot(E(0))]);
                if(key=="numtarget"){int id=Int(E(0));return !enemy&&postHit?.TargetActive==true&&id<=0?1:0;}
                if(key is "projhittime" or "projcontacttime"){_=Int(E(0));return -1;}
                if(key=="numexplod"&&!enemy){int id=Int(E(0));return huds.Count(h=>h.Id==id);}
                if(key=="numhelper"&&!enemy)return _ids.Count(f.Command.Pool,f.Command.Seat,Int(E(0)));
                if(key=="gethitvar"&&enemy&&postHit!=null)
                    return a[0].GetProperty("value").GetString() switch
                    {
                        "damage"=>postHit.Peer.Paid?0:postHit.Peer.Damage,
                        "hitcount"=>postHit.Peer.HitCount,"hittime"=>postHit.Peer.Hit,
                        _=>throw new ArgumentException("Unproved reached receiver hit variable.")
                    };
                if(key=="gethitvar"&&a[0].GetProperty("value").GetString()=="damage")return 0;
                if(_full&&enemy&&key=="gethitvar"&&a[0].GetProperty("value").GetString()=="hittime")return -1;
                if(_full&&enemy&&key=="const"&&a[0].GetProperty("value").GetString()=="movement.yaccel")return peer.YAccel;
                if(_full&&key=="numprojid"){_=Int(E(0));return 0;}
                if(key=="ceil")return checked((int)MathF.Ceiling(Num(E(0))));
                if(key=="floor")return checked((int)MathF.Floor(Num(E(0))));
                if(key=="ifelse"){var c=E(0);var yes=E(1);var no=E(2);return Truth(c)?yes:no;}
                throw new ArgumentException("Unproved prefix call: "+key);
            }
            if(kind=="legacy-animelem"&&normal!=null&&rootState==normal.State)
            {
                int elem=Int(E(0)),offset=Int(E(1));
                if(elem<1||elem>normal.Durations.Length)throw new ArgumentException("Unknown normal AIR element.");
                int t=prepared.AirTime-normal.Durations.Take(elem-1).Sum();
                return Flag(key switch{"="=>t==offset,">"=>t>offset,"<"=>t<offset,_=>throw new ArgumentException("Unsupported AnimElem comparator.")});
            }
            if(kind=="unary"){if(key=="!")return Flag(!Truth(E(0)));if(key=="-"){var x=E(0);return x is int n?(object)checked(-n):-Num(x);}}
            if(kind=="interval")
            {
                float n=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));
                bool inside=(key.Contains('[')?n>=lo:n>lo)&&(key.Contains(']')?n<=hi:n<hi);
                return Flag(key.StartsWith('!')?!inside:inside);
            }
            if(kind=="binary")
            {
                if(_full&&a[1].GetProperty("kind").GetString()=="attr-mask")
                {
                    if(E(0) is not string marker||marker!="idle-hitdef"||key is not("=" or "!="))
                        throw new ArgumentException("Unproved hit attribute subject.");
                    return Flag(key=="!=");
                }
                var x=E(0);var y=E(1);
                bool Equal()=>x is HashSet<string> commands&&y is string cmd?commands.Contains(cmd):
                    x is string xs&&y is string ys?StringComparer.OrdinalIgnoreCase.Equals(xs,ys):
                    x is string||y is string?false:Num(x)==Num(y);
                if(key=="="||key=="!=")return Flag(Equal()==(key=="="));
                if(key=="&&")return Flag(Truth(x)&Truth(y));
                if(key=="||")return Flag(Truth(x)|Truth(y));
                float l=Num(x),r=Num(y);
                if(key=="<")return Flag(l<r);if(key==">")return Flag(l>r);if(key=="<=")return Flag(l<=r);if(key==">=")return Flag(l>=r);
                if(x is int n&&y is int m)return key switch{"+"=>checked(n+m),"-"=>checked(n-m),"*"=>checked(n*m),"/" when m!=0=>n/m,"%" when m!=0=>n%m,_=>throw new ArgumentException("Unproved integer operator.")};
                float z=key switch{"+"=>l+r,"-"=>l-r,"*"=>l*r,"/" when r!=0=>l/r,_=>throw new ArgumentException("Unproved prefix float operator.")};
                if(!float.IsFinite(z))throw new ArgumentException("Nonfinite prefix float.");return z;
            }
            throw new ArgumentException("Unproved reached prefix expression: "+kind);
        }
        // A persistent HUD receipt must still match the exact admitted
        // authored creation site in this quiet constant-power domain.
        foreach(var h in huds)
        {
            var effect=_rows[h.Site].GetProperty("effect");
            if(effect.ValueKind==JsonValueKind.Null)throw new ArgumentException("Unproved retained effect source.");
            var pos=effect.GetProperty("position");
            if(h.Id!=Int(Eval(effect.GetProperty("id")))||h.Animation!=Int(Eval(effect.GetProperty("animation")))||
               h.X!=Int(Eval(pos[0]))||h.Y!=Int(Eval(pos[1]))||h.Anchor!=effect.GetProperty("anchor").GetString()||
               h.Facing!=effect.GetProperty("facing").GetInt32()||h.Priority!=effect.GetProperty("priority").GetInt32()||
               h.OnTop!=effect.GetProperty("onTop").GetInt32()||h.OwnPal!=effect.GetProperty("ownPal").GetInt32()||
               h.Pause!=effect.GetProperty("pause").GetInt32()||h.SuperPause!=effect.GetProperty("superPause").GetInt32()||
               h.ScaleX!=Bits(h.Id==4530?(postHit?.PriorHudPower??0)/1000f:1)||h.ScaleY!=Bits(1))
                throw new ArgumentException("Unproved retained HUD creation receipt.");
        }
        bool All(JsonElement xs){foreach(var e in xs.EnumerateArray())if(!Truth(Eval(e)))return false;return true;}
        int birth=0,visited=0;
        void RunRows(JsonElement[] rows,int state)
        {
        foreach(var c in rows)
        {
            int site=c.GetProperty("index").GetInt32();visited++;
            if(i.RootHitPause&&!c.GetProperty("ignoreHitPause").GetBoolean())continue;
            if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
            if(setPass?.Wide==true&&setPass.Entering&&state==-1&&site is >=36 and <=47&&c.GetProperty("kind").GetString()=="changestate")
            {
                int[] states=[200,205,210,215,220,225,230,235,400,410,420,430];
                int selected=states[site-36];
                if(!control||rootState!=(selected>=400?11:0)||selected!=setPass.Body.OriginalState)
                    throw new ArgumentException("Foreign wide source entry.");
                rootState=selected;prepared=prepared with{State=rootState,Time=0,Animation=rootState,AirTime=0,VelocityX=0};
                entered=true;control=false;break;
            }
            if(setPass!=null&&setPass.Entering&&state==-1&&site is 36 or 38 or 40 or 42&&c.GetProperty("kind").GetString()=="changestate")
            {
                int selected=200+(site-36)*5;
                if(!control||rootState!=0||selected!=setPass.Body.OriginalState)throw new ArgumentException("Foreign far source entry.");
                rootState=selected;
                prepared=prepared with{State=rootState,Time=0,Animation=rootState,AirTime=0,VelocityX=0};
                entered=true;control=false;break;
            }
            if(normal!=null&&state==-1&&site==normal.Route&&c.GetProperty("kind").GetString()=="changestate")
            {
                if(!control||rootState is not(0 or 20))throw new ArgumentException("Unproved normal transfer.");
                normal.RequireMiss(Float(geometry!.PreciseGap!.Value),f.Command.EnemyName=="RUGAL");
                rootState=normal.State;prepared=prepared with{State=rootState,Time=0,Animation=rootState,AirTime=0,VelocityX=0};
                entered=true;control=false;break;
            }
            var effect=c.GetProperty("effect");
            if(effect.ValueKind==JsonValueKind.Null)
            {
                if(state==-2&&site is 16 or 17&&postHit?.Peer.Trip is {State:5120,AirTime:16}&&c.GetProperty("kind").GetString()=="nothitby")
                {requests.Add(new(site,"nothitby",site==16?4:13,site==16?"SCA":",AT"));continue;}
                throw new ArgumentException($"Reached unproved prefix effect at {state}:{site}");
            }
            string kind=c.GetProperty("kind").GetString()!;
            int Operand(string key)=>Int(Eval(effect.GetProperty(key)));
            int Literal(string key)=>effect.GetProperty(key).GetInt32();
            switch(kind)
            {
                case "varset":case "varadd":
                    int slot=Literal("slot");var value=Eval(effect.GetProperty("value"));
                    if(effect.GetProperty("bank").GetString()=="var")bank[slot]=kind=="varset"?Int(value):checked(bank[slot]+Int(value));
                    else fl[slot]=Bits(kind=="varset"?Num(value):Float(fl[slot])+Num(value));
                    if(_all&&(bank[59]!=0||Float(fl[39])!=0||Float(fl[5])!=0||Float(fl[6])!=0))
                        throw new ArgumentException("Reached nonquiet AI or peer effect.");
                    break;
                case "varrandom":
                    var ends=effect.GetProperty("range");bank[Literal("slot")]=random.NextRange(ends[0].GetInt32(),ends[1].GetInt32());break;
                case "assertspecial":requests.Add(new(site,kind,0,effect.GetProperty("flag").GetString()));break;
                case "stopsnd":requests.Add(new(site,kind,Operand("channel")));break;
                case "explod":
                    int id=Operand("id"),anim=Operand("animation");var pos=effect.GetProperty("position");string anchor=effect.GetProperty("anchor").GetString()!;
                    if(anchor!=(f.Command.Seat==0?"left":"right")||huds.Any(h=>h.Id==id)||Literal("removeTime")!=-1||Literal("bindTime")!=-1)
                        throw new ArgumentException("Unproved HUD effect lifetime.");
                    huds.Add(new(id,anim,site,anchor,Int(Eval(pos[0])),Int(Eval(pos[1])),Literal("facing"),Literal("priority"),Literal("onTop"),Literal("ownPal"),Literal("pause"),Literal("superPause"),Bits(1),Bits(1)));
                    requests.Add(new(site,kind,id));break;
                case "modifyexplod":
                    int modify=Operand("id"),index=huds.FindIndex(h=>h.Id==modify);
                    // Pinned engine resolves matches before scale evaluation.
                    if(index>=0){var scale=effect.GetProperty("scale");huds[index]=huds[index] with{ScaleX=Bits(Num(Eval(scale[0]))),ScaleY=Bits(Num(Eval(scale[1])))};requests.Add(new(site,kind,modify));}break;
                case "removeexplod":
                    int remove=Operand("id");if(huds.RemoveAll(h=>h.Id==remove)>0)requests.Add(new(site,kind,remove));break;
                case "displaytoclipboard" when _full:
                    var values=effect.GetProperty("params").EnumerateArray().Select(x=>Eval(x) switch
                    {int n=>new SourceRugalPrefixValue(n,null),float v=>new SourceRugalPrefixValue(null,Bits(v)),_=>throw new ArgumentException("Unproved diagnostic value.")}).ToArray();
                    requests.Add(new(site,kind,0,effect.GetProperty("format").GetString(),Array.AsReadOnly(values)));break;
                case "null" when _full:break;
                case "helper":
                    if(state!=-2||site!=152||Operand("id")!=10000+bank[27]||Literal("target")!=12000)throw new ArgumentException("Foreign reached creator.");
                    birth++;break;
                default:throw new ArgumentException("Unproved prefix effect: "+kind);
            }
        }
        }
        if(_all)RunRows(_minusThree,-3);
        RunRows(_rows,-2);
        if(_all)RunRows(_minusOne,-1);
        // The positive body is due after all three negative lists and
        // before the selected child body's turn. The global bank used by
        // State 0 is the bank written this very tick, not a shadow copy.
        long extra=f.ExtraDraws;
        if(i.RootHitPause&&postHit!=null)motion=new(prepared with{Var10=bank[10],Var30=bank[30]},0,0);
        else if(setPass!=null)
        {
            if(rootState!=setPass.Body.OriginalState||setPass.Entering!=entered)
                throw new ArgumentException("Unproved normal-set source transfer.");
            if(Float(fl[10])!=1f||(postHit==null?Float(fl[20])!=1f:Float(fl[20]) is not(0 or .5f or 1f)&&!(postHit.Peer.HitCount==2&&Float(fl[20])==1f/3f))||Float(fl[35])!=100f||(postHit?.Peer.Trip!=null?bank[9] is not(0 or 1):bank[9]!=0)||bank[52]!=0||bank[59]!=0)
                throw new ArgumentException("Unproved normal-set body bank.");
            if(freshRepeat&&Float(fl[20])!=1f)throw new ArgumentException("New action source damage factor is not reset.");
            long before=random.State.Draws;
            var receipt=setPass.Program.StepScheduled(setPass.Body,random.State,bank[50],laterHit?Float(fl[20]):1f);
            if(postHit!=null&&((receipt.HitDefs.Count!=0&&!laterHit&&!freshRepeat||receipt.HitDefs.Count>1)||receipt.After.Returned&&!farReturn))
                throw new ArgumentException("Unproved post-contact transfer or further HitDef.");
            setPass.Receipt=receipt;
            random=new SourceRandomFrame(receipt.After.Random);
            extra+=random.State.Draws-before;
            prepared=prepared with{Var10=bank[10],Var30=bank[30],PositionX=Bits(Float(prepared.PositionX)+receipt.PositionDelta)};
            if(receipt.After.Returned)
            {
                rootState=receipt.After.State;control=true;
                if(setPass.Wide&&rootState==11)
                    motion=setPass.WideCrouch!.ReturnFromNormal(prepared,setPass.Body.OriginalState);
                else
                    motion=motionProgram!.ReturnFromRugalNormalSet(prepared with{State=0,Time=0},setPass.Wide);
            }
            else motion=new(prepared with{Time=receipt.After.Time,AirTime=receipt.After.AirTime},0,0);
        }
        else if(normal!=null&&rootState==normal.State)
        {
            positive=true;
            long before=random.State.Draws;
            normal.RequireMiss(Float(geometry!.PreciseGap!.Value),f.Command.EnemyName=="RUGAL");
            prepared=prepared with{Var10=bank[10],Var30=bank[30]};
            foreach(var c in normal.Controllers.EnumerateArray())
            {
                bodyVisits++;
                if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
                var e=c.GetProperty("effect");
                switch(c.GetProperty("kind").GetString())
                {
                    case "playsnd":
                        string[] value=e.GetProperty("value").GetString()!.Split(',');
                        sounds.Add(new(int.Parse(value[0][1..],CultureInfo.InvariantCulture),int.Parse(value[1],CultureInfo.InvariantCulture)));break;
                    case "hitdef":
                        int damage=Int(Eval(e.GetProperty("damageExpr")));
                        int sample=Int(Eval(e.GetProperty("hitSoundSample")));
                        var get=e.GetProperty("getPowerExpr");var give=e.GetProperty("givePowerExpr");
                        hit=new(damage,e.GetProperty("hitSoundGroup").GetInt32(),sample,Int(Eval(get[0])),Int(Eval(get[1])),Int(Eval(give[0])),Int(Eval(give[1])));break;
                    case "changestate":
                        if(e.GetProperty("value").GetString()!="0"||e.GetProperty("ctrl").GetString()!="1")
                            throw new ArgumentException("Foreign attack return.");
                        returned=true;rootState=0;control=true;break;
                    default:throw new ArgumentException("Unproved normal body.");
                }
            }
            extra+=random.State.Draws-before;
            if(returned)motion=motionProgram!.ReturnFromRugalNormal(prepared with{State=0,Time=0});
            else motion=new(prepared with{Time=prepared.Time+1,AirTime=prepared.AirTime+1},0,0);
        }
        else if(crouch!=null)motion=crouch.Run(bank[10],bank[30]);
        else if(motionProgram is not null)
            motion=motionProgram.StepPrepared(prepared with{Var10=bank[10],Var30=bank[30]},direction);
        // The existing selected child host independently evaluates the same
        // pure bank writes and creator gate from the original checkpoint.
        // Only its one committed identity allocation/child phase survives;
        // this prefix does not allocate or execute that helper a second time.
        var childInput=_full?i with{Var58=bank[58]}:i;
        if(motionProgram is not null)childInput=childInput with
            {Commands=i.Commands.Where(x=>x is not("holdfwd" or "holdback" or "fwd" or "back" or "x" or "holdx")).ToArray()};
        if(crouch!=null)childInput=childInput with{Posture=crouch.Receipt!.Body.After.Posture,Commands=Array.Empty<string>()};
        if(normal!=null)childInput=childInput with{Control=control};
        if(setPass!=null)childInput=childInput with{Control=control,Commands=Array.Empty<string>()};
        if(opening!=null)childInput=childInput with{Commands=Array.Empty<string>()};
        var child=opening==null?_slice.Step(f.Command,childInput):
            _slice.StepOpening(f.Command,childInput,x=>opening.RunRoot(x,bank,fl),opening.RunSwitch,opening.Special);
        if((child.After.Var27??0)!=bank[27]||child.Births!=birth)
            throw new ArgumentException("Contiguous source/selected child order mismatch.");
        bank[12]=child.After.Parent12??0;
        return new(new(_digest,i.Phase,child.After,Array.AsReadOnly(bank),Array.AsReadOnly(fl),random.State,huds.AsReadOnly(),geometry?.GameTime??-1,extra),child,visited,requests.AsReadOnly()){Normal=bodyVisits==0?null:new(entered,returned,hit,sounds.AsReadOnly(),bodyVisits),NormalSet=setPass?.Receipt};
    }
}
