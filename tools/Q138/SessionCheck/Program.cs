using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool release=args.Length==12 && args[7]=="--release";
bool reselect=release || args.Length==11 && args[7]=="--reselect";
bool close=reselect || args.Length==11 && args[7]=="--close";
bool retry=close || args.Length==10 && args[7]=="--retry";
bool whiffRecast=args.Length==12 && args[7]=="--whiff-recast";
bool fallback=args.Length==12 && args[7]=="--whiff-fallback";
bool approach=args.Length==12 && args[7]=="--first-contact";
bool gate=approach || args.Length==12 && args[7]=="--funding-gate";
bool slots=gate || args.Length==13 && args[7]=="--recovery-slots";
bool window=slots || args.Length==13 && args[7]=="--funded-pause";
bool funded=window || args.Length==12 && args[7]=="--hit-funded";
int stock=funded?1999:1000;
bool interlude=whiffRecast || fallback || funded;
int matchSeed=interlude?int.Parse(args[11]):1;
bool recast=interlude || retry || args.Length==10 && args[7]=="--recast";
int length=reselect?700:close?600:retry || fallback?700:recast?920:600;
bool continuous=recast || args.Length==9 && args[7]=="--continuous";
if(!continuous && args.Length!=7)throw new ArgumentException("SessionCheck PAIR SUBJECT PEER CAST FALL SESSION NATIVE [--continuous COMMANDS | --recast COMMANDS PRODUCT | --retry COMMANDS PRODUCT | --close COMMANDS PRODUCT CLOSE | --reselect COMMANDS PRODUCT CLOSE | --release COMMANDS PRODUCT CLOSE RELEASE | --whiff-recast COMMANDS PRODUCT BODIES SEED | --whiff-fallback COMMANDS PRODUCT BODIES SEED | --hit-funded COMMANDS PRODUCT BODIES SEED | --funded-pause COMMANDS PRODUCT BODIES SEED PRIOR_NATIVE | --first-contact COMMANDS PRODUCT BODIES SEED | --funding-gate COMMANDS PRODUCT BODIES SEED | --recovery-slots COMMANDS PRODUCT BODIES SEED PRIOR_NATIVE]");
var docs=args.Take(6).Select(File.ReadAllBytes).ToArray();
string label="";
int steps=0,refusals=0,hits=0,counters=0,blocks=0;
long draws=0;
void Check(bool valid,string why){if(!valid)throw new InvalidDataException(label+" "+why);}
void Reject(Action operation)
{
    try{operation();}
    catch(ArgumentException){refusals++;return;}
    throw new InvalidDataException("Missing rejection "+label);
}
// Re-seal both sides so that semantic validation, not a stale digest, rejects the edit.
static BattleState Alter(BattleState s,Func<SourceActualNeutralFrame,SourceActualNeutralFrame> change,
    Func<SourcePublicCast,SourcePublicCast>? patch=null)
{
    var hosts=s.Fighters.Select(f=>{
        var h=f.SourceActualNeutralHost!;
        return h with{PublicRound=h.PublicRound! with{
            PairDigest="",Cast=patch==null?h.PublicRound.Cast:patch(h.PublicRound.Cast!)},Root=change(h.Root)};
    }).ToArray();
    var data=new{a=hosts[0],b=hosts[1],random=s.SourceRandom!.Value};
    var digest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data)));
    var fighters=s.Fighters.Select((f,i)=>f with{SourceActualNeutralHost=hosts[i] with{
        PublicRound=hosts[i].PublicRound! with{PairDigest=digest}}}).ToArray();
    return new BattleState(s.Frame,fighters,s.StateVersion){SourceRandom=s.SourceRandom};
}
BattleSimulation Load(int seat,bool session=true)
{
    var (a,b)=slots && session?SourceActualNeutralProgram.ParseRecoverySlotSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10]),stock):window && session?SourceActualNeutralProgram.ParseFundedPauseSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10]),stock):funded && session?SourceActualNeutralProgram.ParseHitFundedSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10]),stock):fallback && session?SourceActualNeutralProgram.ParseWhiffFallbackSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10]),stock):whiffRecast && session?SourceActualNeutralProgram.ParseWhiffRecastSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10])):release && session?SourceActualNeutralProgram.ParseReleaseSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10]),File.ReadAllBytes(args[11])):reselect && session?SourceActualNeutralProgram.ParseReselectSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10]),stock):close && session?SourceActualNeutralProgram.ParseCloseRetrySession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),
        File.ReadAllBytes(args[10]),stock):retry && session?SourceActualNeutralProgram.ParseRetrySession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),stock):
        recast && session?SourceActualNeutralProgram.ParseRecastSession(
        docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9])):
        continuous && session?SourceActualNeutralProgram.ParseContinuousSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],File.ReadAllBytes(args[8])):
        (continuous || session)?SourceActualNeutralProgram.ParseParentCastSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5]):
        SourceActualNeutralProgram.ParseParentCastRecovery(docs[0],docs[1],docs[2],docs[3],docs[4],1000);
    var stage=new StageDefinition(-600,600,0,(close || interlude) && session?34:60);
    return BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,stage);
}

InputBits Input(string route,int role,int t,InputBits fwd,InputBits back)
{
    if(funded)return HitFunded.Input(route,role,t,fwd,back);
    if(fallback)return WhiffFallback.Input(route,role,t,fwd,back);
    if(whiffRecast)return WhiffRecast.Input(route,role,t,fwd,back);
    if(release)return Release.Input(route,role,t,fwd,back);
    if(reselect)return Reselect.Input(route,role,t,fwd,back);
    if(close)return Close.Input(route,role,t,fwd,back);
    if(retry)return Retry.Input(route,role,t,fwd,back);
    if(recast)return Recast.Input(route,role,t,fwd,back);
    if(continuous)return Continuous.Input(route,role,t,fwd,back);
    return LegacyPlan.Input(route,role,t,fwd,back);
}

using var pair=JsonDocument.Parse(docs[0]);
using var cast=JsonDocument.Parse(docs[3]);
using var fall=JsonDocument.Parse(docs[4]);
var air=new Dictionary<int,int[]>[]{new(),new()};
using var session=JsonDocument.Parse(docs[5]);
var guardSpark=new int[2];
var sparks=new int[2];
for(int i=0;i<2;i++)
{
    using var actor=JsonDocument.Parse(docs[i+1]);
    var root=actor.RootElement;
    var opening=pair.RootElement.GetProperty("roots")[i];
    sparks[i]=opening.GetProperty("spark").GetProperty("animation").GetInt32();
    void Track(int id,JsonElement a)=>air[i][id]=a.GetProperty("durations").Deserialize<int[]>()!;
    void Tracks(JsonElement animations)
    {
        foreach(var a in animations.EnumerateArray())Track(a.GetProperty("action").GetInt32(),a);
    }
    var guard=session.RootElement.GetProperty("roots")[i];
    Tracks(guard.GetProperty("air"));
    guardSpark[i]=guard.GetProperty("spark").GetProperty("animation").GetInt32();
    Tracks(root.GetProperty("walk").GetProperty("animations"));
    foreach(var a in opening.GetProperty("bodies").EnumerateArray())Track(a.GetProperty("state").GetInt32(),a);
    var normal=root.GetProperty("normalAttack");
    Track(200,normal);
    if(close && i==0)
    {
        using var source=JsonDocument.Parse(File.ReadAllBytes(args[10]));
        Track(205,source.RootElement.GetProperty("normalSet").GetProperty("profiles")[1].GetProperty("normalAttack"));
    }
    Tracks(normal.GetProperty("settlement").GetProperty("groundHit").GetProperty("program").GetProperty("animations"));
    Tracks(i==0?cast.RootElement.GetProperty("air"):fall.RootElement.GetProperty("animations"));
}
static int Elem(int[] times,int age)
{
    for(int i=0;i<times.Length;i++)if(times[i]<0 || (age-=times[i])<0)return i+1;
    return 1;
}
static string Bool(bool x)=>x?"true":"false";
static int Code(InputBits x)=>x switch{InputBits.Right=>8,InputBits.Left=>4,InputBits.LightPunch=>128,_=>0};
if(approach)
{
    for(int seat=0;seat<2;seat++)
    {
        BattleSimulation Whiff(int power)
        {
            var (a,b)=power==2000?SourceActualNeutralProgram.ParseWhiffRecastSession(docs[0],docs[1],docs[2],docs[3],
                docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),File.ReadAllBytes(args[10])):
                SourceActualNeutralProgram.ParseWhiffFallbackSession(docs[0],docs[1],docs[2],docs[3],
                docs[4],docs[5],File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),File.ReadAllBytes(args[10]),power);
            return BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,34));
        }
        FirstContact.Verify(Load(seat),Whiff,seat,matchSeed,Alter,Reject,Check,name=>label=name);
    }
    Console.WriteLine($"Q249 seed={matchSeed} rejects={refusals}");
    return;
}
if(gate)
{
    for(int seat=0;seat<2;seat++)
        FundingGate.Verify(Load(seat),seat,matchSeed,Alter,Reject,Check,name=>label=name);
    Console.WriteLine($"Q247 seed={matchSeed} rejects={refusals}");
    return;
}
var damaged=docs[5].ToArray();
damaged[^1]^=1;
Reject(()=>SourceActualNeutralProgram.ParseParentCastSession(docs[0],docs[1],docs[2],docs[3],docs[4],damaged));
Reject(()=>SourceActualNeutralProgram.ParseParentCastSession(docs[0],docs[2],docs[1],docs[3],docs[4],docs[5]));
if(continuous)
{
    var proof=File.ReadAllBytes(args[8]);
    var legacy=Load(0,false);
    Reject(()=>Load(0).Step(legacy.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
    var (previous,_)=SourceActualNeutralProgram.ParseParentCastSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5]);
    var (_,peer)=SourceActualNeutralProgram.ParseContinuousSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],proof);
    Reject(()=>BattleSimulation.ForActualMixedSession(previous,peer,new(-600,600,0,60)));
    Reject(()=>SourceActualNeutralProgram.ParseContinuousSession(docs[0],docs[2],docs[1],docs[3],docs[4],docs[5],proof));
    Reject(()=>SourceActualNeutralProgram.ParseContinuousSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],[..proof,32]));
}
if(recast)
{
    var product=File.ReadAllBytes(args[9]);
    var proof=File.ReadAllBytes(args[8]);
    Reject(()=>SourceActualNeutralProgram.ParseRecastSession(docs[0],docs[1],docs[2],docs[3],
        docs[4],docs[5],proof,[..product,32]));
    if(funded)
    {
        var bodies=File.ReadAllBytes(args[10]);
        foreach(int opening in new[]{0,1000,1998,2000,2001})
            Reject(()=>SourceActualNeutralProgram.ParseHitFundedSession(docs[0],docs[1],docs[2],docs[3],
                docs[4],docs[5],proof,product,bodies,opening));
        var (owner,peer)=SourceActualNeutralProgram.ParseWhiffFallbackSession(docs[0],docs[1],docs[2],docs[3],
            docs[4],docs[5],proof,product,bodies,1999);
        var (current,_)=SourceActualNeutralProgram.ParseHitFundedSession(docs[0],docs[1],docs[2],docs[3],
            docs[4],docs[5],proof,product,bodies,1999);
        Reject(()=>BattleSimulation.ForActualMixedSession(current,peer,new(-600,600,0,34)));
        for(int index=0;index<2;index++)
        {
            var prior=BattleSimulation.ForActualMixedSession(index==0?owner:peer,index==0?peer:owner,
                new(-600,600,0,34));
            var prefix=prior.CreatePublicOpeningStart(-60,60,matchSeed);
            var candidate=Load(index);
            if(window)
            {
                var (older,other)=SourceActualNeutralProgram.ParseHitFundedSession(docs[0],docs[1],docs[2],
                    docs[3],docs[4],docs[5],proof,product,bodies,1999);
                var (extended,_)=SourceActualNeutralProgram.ParseFundedPauseSession(docs[0],docs[1],docs[2],
                    docs[3],docs[4],docs[5],proof,product,bodies,1999);
                Reject(()=>BattleSimulation.ForActualMixedSession(extended,other,new(-600,600,0,34)));
                var exact=BattleSimulation.ForActualMixedSession(index==0?older:other,index==0?other:older,
                    new(-600,600,0,34));
                if(slots)
                {
                    var (oldA,oldB)=SourceActualNeutralProgram.ParseFundedPauseSession(docs[0],docs[1],docs[2],
                        docs[3],docs[4],docs[5],proof,product,bodies,1999);
                    var frozen=BattleSimulation.ForActualMixedSession(index==0?oldA:oldB,index==0?oldB:oldA,
                        new(-600,600,0,34));
                    var start=frozen.CreatePublicOpeningStart(-60,60,matchSeed);
                    Reject(()=>candidate.Step(start,FrameInput.Empty(0)));
                    Reject(()=>frozen.Step(candidate.CreatePublicOpeningStart(-60,60,matchSeed),FrameInput.Empty(0)));
                    var (next,_)=SourceActualNeutralProgram.ParseRecoverySlotSession(docs[0],docs[1],docs[2],
                        docs[3],docs[4],docs[5],proof,product,bodies,1999);
                    Reject(()=>BattleSimulation.ForActualMixedSession(next,oldB,new(-600,600,0,34)));
                    while(start.Frame<513)start=frozen.Step(start,Keys(start.Frame)).State;
                    foreach(string name in new[]{"edge-516","edge-520"})
                    {
                        var test=start;
                        int stopAt=name=="edge-516"?513:516;
                        FrameInput Sample(int frame)=>new(frame,Input(name,index,frame,InputBits.Right,InputBits.Left),
                            Input(name,1-index,frame,InputBits.Left,InputBits.Right));
                        while(test.Frame<stopAt)test=frozen.Step(test,Sample(test.Frame)).State;
                        try{frozen.Step(test,Sample(test.Frame));throw new InvalidDataException("Old pause accepted edge");}
                        catch(ArgumentException ex) when(ex.Message==(stopAt==513?"Unproved action before funding.":
                            "Unverified edge in funded command."))
                        {
                            refusals++;
                            Console.WriteLine($"RED {name} seat={index} Q243 refused t{test.Frame}");
                        }
                    }
                }
                var entry=exact.CreatePublicOpeningStart(-60,60,matchSeed);
                Reject(()=>candidate.Step(entry,FrameInput.Empty(0)));
                Reject(()=>exact.Step(candidate.CreatePublicOpeningStart(-60,60,matchSeed),FrameInput.Empty(0)));
                while(entry.Frame<514)entry=exact.Step(entry,Keys(entry.Frame)).State;
                var key=index==0?InputBits.Right:InputBits.Left;
                Reject(()=>exact.Step(entry,new(514,index==0?key:0,index==1?key:0)));
                entry=exact.Step(entry,Keys(entry.Frame)).State;
                Reject(()=>exact.Step(entry,FrameInput.Empty(515)));
            }
            Reject(()=>candidate.Step(prefix,FrameInput.Empty(0)));
            Reject(()=>prior.Step(candidate.CreatePublicOpeningStart(-60,60,matchSeed),FrameInput.Empty(0)));
            FrameInput Keys(int frame)=>new(frame,Input("over",index,frame,InputBits.Right,InputBits.Left),
                Input("over",1-index,frame,InputBits.Left,InputBits.Right));
            while(prefix.Frame<437)prefix=prior.Step(prefix,Keys(prefix.Frame)).State;
            try{prior.Step(prefix,Keys(437));throw new InvalidDataException("Q239 admitted a funded normal");}
            catch(ArgumentException ex) when(ex.Message=="Unproved approach before miss."){refusals++;}
        }
    }
    if(fallback)
    {
        var bodies=File.ReadAllBytes(args[10]);
        foreach(int opening in new[]{0,999,1001,1998,2000,2001})
            Reject(()=>SourceActualNeutralProgram.ParseWhiffFallbackSession(docs[0],docs[1],docs[2],docs[3],
                docs[4],docs[5],proof,product,bodies,opening));
        Reject(()=>SourceActualNeutralProgram.ParseWhiffFallbackSession(docs[0],docs[1],docs[2],docs[3],
            docs[4],docs[5],proof,product,[..bodies,0],1999));
        if(matchSeed==1)
        {
            var (owner,other)=SourceActualNeutralProgram.ParseRetrySession(docs[0],docs[1],docs[2],
                docs[3],docs[4],docs[5],proof,product,1999);
            for(int i=0;i<2;i++)
            {
                var frozen=BattleSimulation.ForActualMixedSession(i==0?owner:other,i==0?other:owner,new(-600,600,0,60));
                var prefix=frozen.CreatePublicOpeningStart(-60,60,1);
                FrameInput Keys(int frame)=>new(frame,Input("saved-low",i,frame,InputBits.Right,InputBits.Left),
                    Input("saved-low",1-i,frame,InputBits.Left,InputBits.Right));
                while(prefix.Frame<481)prefix=frozen.Step(prefix,Keys(prefix.Frame)).State;
                try{frozen.Step(prefix,Keys(481));throw new InvalidDataException("Old retry accepted missing F.");}
                catch(ArgumentException ex) when(ex.Message=="Unsettled source command prefix."){refusals++;}
            }
        }
    }
    if(whiffRecast)
    {
        var bodies=File.ReadAllBytes(args[10]);
        Reject(()=>SourceActualNeutralProgram.ParseWhiffRecastSession(docs[0],docs[1],docs[2],docs[3],
            docs[4],docs[5],proof,product,[..bodies,0]));
        var (owner,peer)=SourceActualNeutralProgram.ParseRecastSession(docs[0],docs[1],docs[2],docs[3],
            docs[4],docs[5],proof,product);
        for(int index=0;index<2;index++)
        {
            var prior=BattleSimulation.ForActualMixedSession(index==0?owner:peer,index==0?peer:owner,
                new(-600,600,0,60));
            var before=prior.CreatePublicOpeningStart(-60,60,1);
            var candidate=Load(index);
            Reject(()=>candidate.Step(before,FrameInput.Empty(0)));
            Reject(()=>prior.Step(candidate.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
            Reject(()=>prior.CreatePublicOpeningStart(-60,60,123));
            FrameInput Keys(int frame)
            {
                var first=InputBits.Right;
                var second=InputBits.Left;
                return new(frame,Input("saved",index,frame,first,second),Input("saved",1-index,frame,second,first));
            }
            while(before.Frame<481)before=prior.Step(before,Keys(before.Frame)).State;
            try{prior.Step(before,Keys(481));throw new InvalidDataException("Legacy mistook the prefix.");}
            catch(ArgumentException ex) when(ex.Message.Contains("Previous cast is not retired")){refusals++;}
        }
    }
    if(retry)
    {
        foreach(int opening in new[]{-1,0,999,1001,1998,2001})
            Reject(()=>SourceActualNeutralProgram.ParseRetrySession(docs[0],docs[1],docs[2],docs[3],
                docs[4],docs[5],proof,product,opening));
        Reject(()=>SourceActualNeutralProgram.ParseRetrySession(docs[0],docs[1],docs[2],docs[3],
                docs[4],docs[5],proof,[..product,0],1000));
    }
    var (a,b)=SourceActualNeutralProgram.ParseContinuousSession(docs[0],docs[1],docs[2],docs[3],
        docs[4],docs[5],proof);
    var old=BattleSimulation.ForActualMixedSession(a,b,new(-600,600,0,60));
    Reject(()=>Load(0).Step(old.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
    Reject(()=>old.Step(Load(0).CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
}
int mutual=0,observations=0;
if(close)
{
    var product=File.ReadAllBytes(args[10]);
    var x=File.ReadAllBytes(args[8]);
    var rec=File.ReadAllBytes(args[9]);
    var (far,peer)=SourceActualNeutralProgram.ParseRetrySession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],x,rec,1000);
    var (owner,other)=SourceActualNeutralProgram.ParseCloseRetrySession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],x,rec,product,1000);
    Reject(()=>BattleSimulation.ForActualMixedSession(owner,other,new(-600,600,0,35)));
    Reject(()=>BattleSimulation.ForActualMixedSession(owner,peer,new(-600,600,0,34)));
    for(int seat=0;seat<2;seat++)
    {
        var prior=BattleSimulation.ForActualMixedSession(seat==0?far:peer,seat==0?peer:far,new(-600,600,0,60));
        var original=prior.CreatePublicOpeningStart(-60,60,1);
        var candidate=Load(seat);
        Reject(()=>candidate.Step(original,FrameInput.Empty(0)));
        Reject(()=>prior.Step(candidate.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
        // A real walk into close range must still stop at the old geometry gate.
        int end=0;
        try
        {
            for(;end<494;end++)
            {
                InputBits Sample(int i)=>Close.Input("inside",i==seat?0:1,end,
                    i==0?InputBits.Right:InputBits.Left,i==0?InputBits.Left:InputBits.Right);
                original=prior.Step(original,new(end,Sample(0),Sample(1))).State;
            }
        }
        catch(ArgumentException ex) when(ex.Message.Contains("no-contact/no-wall")){refusals++;}
        Check(end is >385 and <494,"prior close gate");
        if(reselect)
        {
            var frozen=BattleSimulation.ForActualMixedSession(seat==0?owner:other,seat==0?other:owner,new(-600,600,0,34));
            var state=frozen.CreatePublicOpeningStart(-60,60,1);
            Reject(()=>candidate.Step(state,FrameInput.Empty(0)));
            Reject(()=>frozen.Step(candidate.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
            // The legacy program still stops at the first recovered forward edge.
            FrameInput SampleNext(int t)
            {
                InputBits Key(int i)=>Reselect.Input("nearfar",i==seat?0:1,t,
                    i==0?InputBits.Right:InputBits.Left,i==0?InputBits.Left:InputBits.Right);
                return new(t,Key(0),Key(1));
            }
            while(state.Frame<525)state=frozen.Step(state,SampleNext(state.Frame)).State;
            Reject(()=>frozen.Step(state,SampleNext(state.Frame)));
        }
    }
    Reject(()=>SourceActualNeutralProgram.ParseCloseRetrySession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],
        File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),[..product,32],1000));
    foreach(int unsupported in new[]{999,2000})
        Reject(()=>SourceActualNeutralProgram.ParseCloseRetrySession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],
            File.ReadAllBytes(args[8]),File.ReadAllBytes(args[9]),product,unsupported));
}
if(release)
{
    var x=File.ReadAllBytes(args[8]);
    var rec=File.ReadAllBytes(args[9]);
    var normals=File.ReadAllBytes(args[10]);
    Reject(()=>SourceActualNeutralProgram.ParseReleaseSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],
        x,rec,normals,[..File.ReadAllBytes(args[11]),0]));
    var (a,b)=SourceActualNeutralProgram.ParseReselectSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5],
        x,rec,normals,1000);
    for(int seat=0;seat<2;seat++)
    {
        var frozen=BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,34));
        var candidate=Load(seat);
        var prior=frozen.CreatePublicOpeningStart(-60,60,1);
        Reject(()=>candidate.Step(prior,FrameInput.Empty(0)));
        Reject(()=>frozen.Step(candidate.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
        FrameInput Sample(int t)
        {
            InputBits Key(int i)=>Release.Input("outside",i==seat?0:1,t,
                i==0?InputBits.Right:InputBits.Left,i==0?InputBits.Left:InputBits.Right);
            return new(t,Key(0),Key(1));
        }
        while(prior.Frame<538)prior=frozen.Step(prior,Sample(prior.Frame)).State;
        Reject(()=>frozen.Step(prior,Sample(538)));
    }
}
int pushCount=0,legacyPeak=0;
using var checkpoints=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
var routes=slots?["edge-516","edge-520","early","over","late"]:window?["early","over","late"]:funded?["over"]:fallback?WhiffFallback.Cases.Keys.ToArray():whiffRecast?WhiffRecast.Start.Keys.ToArray():release?Release.Routes:reselect?Reselect.Routes:close?Close.Routes:retry?Retry.Routes:recast?Recast.Routes:continuous?Continuous.Routes:LegacyPlan.Routes;
foreach(string route in routes)
for(int seat=0;seat<2;seat++)
{
    stock=funded?1999:fallback?WhiffFallback.Cases[route].Stock:release?1000:reselect?Reselect.Power(route):close?Close.Power(route):retry?Retry.Power(route):2000;
    bool low=fallback || retry && stock<2000;
    string key=route+"-"+seat;
    string path=Path.Combine(window && route=="over"?args[12]:args[6],key+".log");
    string[] file=interlude?WhiffRecast.Stream(path):File.ReadAllLines(path);
    string[][] Table(string name)=>file.Where(x=>x.StartsWith(name+" ")).Select(x=>x.Split(' ')).Where(x=>!interlude || int.Parse(x[1])<length).ToArray();
    var born=Table("ALLOC").ToDictionary(x=>int.Parse(x[1]),x=>x[2]);
    var retired=Table("RETIRE").ToDictionary(x=>int.Parse(x[1]),x=>x[2]);
    var choices=Table("CHOICE").ToLookup(x=>int.Parse(x[1]),x=>x[2]);
    var pushes=Table("PUSH").ToLookup(x=>int.Parse(x[1]),x=>x[2]);
    var body=Table("BODY").ToLookup(x=>int.Parse(x[1]),x=>x[2]);
    var overlap=Table("AIR").ToLookup(x=>int.Parse(x[1]),x=>x[2]);
    var order=Table("ORDER").ToLookup(x=>int.Parse(x[1]),x=>x[2]);
    var phases=new[]{"BRAKE","NEG","BUFFER","READ","ENTER"}.ToDictionary(
        k=>k,k=>Table(k).ToLookup(x=>int.Parse(x[1]),x=>x[2]));
    var rows=Table("STEP");
    var flags=Table("LEDGER");
    var motion=Table("FALL");
    var aux=Table("AUX");
    var bindings=Table("BIND").ToDictionary(x=>int.Parse(x[1]),x=>x[2]);
    var receipts=Table("HIT").ToDictionary(x=>int.Parse(x[1]),x=>x[2]);
    var direct=Table("REQUEST").ToLookup(x=>int.Parse(x[1]),x=>x[2]);
    var operands=Table("OPERAND").ToLookup(x=>int.Parse(x[1]),x=>x[2]);
    Check(file.Contains("PASS") && new[]{flags,rows,motion,aux}.All(x=>x.Length==length),"native stream");
    var sim=Load(seat);
    Reject(()=>sim.CreatePublicOpeningStart(-150,150,1));
    Reject(()=>sim.CreatePublicOpeningStart(-60,60,2));
    var s=sim.CreatePublicOpeningStart(-60,60,matchSeed);
    var live=continuous?new BattleSession(s,simulation:sim):null;
    var rng=new SourceRandomFrame(SourceRandomState.Begin(matchSeed));
    int paid=0,binds=0,destroy=0;
    bool blocking=route is "guard" or "reverse";
    int stop=release && route=="unlinked"?538:!continuous && route=="trade"?476:length;
    if(!recast && route=="trade")Check(flags[478].Skip(2).All(x=>x.StartsWith("1/1/0/1/")) &&
        rows[478].Skip(8).Take(2).All(x=>x.StartsWith("5000/200/0/")) &&
        rows[479][8].Contains("/970/34/") && rows[479][9].Contains("/927/184/"),"native trade");
    for(int t=0;t<length;t++)
    {
        label=$"{key} t{t}";
        var row=rows[t];
        var ka=Input(route,0,t,seat==0?InputBits.Right:InputBits.Left,seat==0?InputBits.Left:InputBits.Right);
        var kd=Input(route,1,t,seat==1?InputBits.Right:InputBits.Left,seat==1?InputBits.Left:InputBits.Right);
        var input=new FrameInput(t,seat==0?ka:kd,seat==0?kd:ka);
        Check(row[1]==t.ToString() && row[2]==Code(ka).ToString() && row[3]==Code(kd).ToString(),"keys");
        var before=BattleCheckpoint.Write(s);
        if(funded && t is 0 or 497 or 519 or 706)
        {
            var wire=System.Text.Json.Nodes.JsonNode.Parse(before)!;
            Check((string?)wire["RootSchema"]==(slots?"Q245/C/RecoverySlots":window?"Q243/C/FundedPause":"Q241/C/HitFunded"),"funded schema");
            wire["RootSchema"]=slots?"Q243/C/FundedPause":window?"Q241/C/HitFunded":"Q239/C/WhiffFallback";
            try{BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire));throw new InvalidDataException("Wrong schema");}
            catch(JsonException ex) when(ex.Message.Contains("inconsistent Q root schema")){refusals++;}
        }
        if(fallback && t==WhiffFallback.Cases[route].Press+1)
        {
            var wire=System.Text.Json.Nodes.JsonNode.Parse(before)!;
            Check((string?)wire["RootSchema"]=="Q239/C/WhiffFallback","retry schema shadowed fallback");
            wire["RootSchema"]="Q170/C/Retry";
            try
            {
                BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire));
                throw new InvalidDataException("Accepted mismatched retry schema");
            }
            catch(JsonException ex) when(ex.Message.Contains("inconsistent Q root schema")){refusals++;}
        }
        if(t==stop)
        {
            if(release)
            {
                Check(choices[t].Single()==$"{57-seat}/202/163" &&
                    phases["READ"][t].Single()==$"{57-seat}/fwd_x" &&
                    phases["BUFFER"][t].SequenceEqual(new[]{$"{57-seat}/x",$"{57-seat}/fwd_x"}),"unlinked CMD");
                var previous=live!.LastCommittedStep;
                try{live.StepExact(1,_=>input);throw new InvalidDataException("Unexpected 202 admission");}
                catch(ArgumentException ex) when(ex.Message.Contains("202 at 1518")){refusals++;}
                Check(live.Scheduler.TotalSteps==t && live.CurrentState==s && live.LastCommittedStep==previous,
                    "partial unlinked transfer");
            }
            else Reject(()=>sim.Step(s,input));
            Reject(()=>sim.Step(BattleCheckpoint.Read(before),input));
            Check(BattleCheckpoint.Write(s).SequenceEqual(before),"rejected transaction");
            break;
        }
        if(t is 0 or 249 or 385 or 386 or 474 or 477 or 502)
        {
            Reject(()=>Load(seat,false).Step(s,input));
            Reject(()=>sim.Step(s,new(t,InputBits.Down,InputBits.Down)));
        }
        void RejectAlter(Func<SourceActualNeutralFrame,SourceActualNeutralFrame> change)=>
            Reject(()=>sim.Step(Alter(s,change),input));
        if(!recast && t==386)
        {
            RejectAlter(f=>f with{PrecedingHelper=null,Signals=null});
            RejectAlter(f=>f with{PrecedingHelper=f.PrecedingHelper! with{PaidFrame=t-1}});
            RejectAlter(f=>f with{PrecedingHelper=f.PrecedingHelper! with{
                Payment=f.PrecedingHelper.Payment with{GivePower=0}}});
            RejectAlter(f=>f with{Signals=f.Signals! with{TargetSeat=1}});
            Reject(()=>sim.Step(s,new(t,InputBits.LightKick,InputBits.None)));
        }
        if(t==477 && route=="lead")
            RejectAlter(f=>f with{Signals=f.Signals! with{FallTime=f.PrecedingHelper!.FallTime}});
        if(!release && t==477 && route=="counter")
            RejectAlter(f=>f with{Signals=f.Signals! with{Countered=0}});
        if(!recast && t==478 && blocking)
        {
            RejectAlter(f=>f.Block==null?f:f with{Block=f.Block with{PaidFrame=-1}});
            RejectAlter(f=>f.Block==null?f:f with{Block=f.Block with{
                Contact=f.Block.Contact! with{AttackBox=999}}});
            RejectAlter(f=>f.Block==null?f:f with{Block=f.Block with{
                Impact=f.Block.Impact!.Value with{ActiveTicks=0}}});
        }
        if(t==525 && route=="repeat")
        {
            RejectAlter(f=>f with{Session=[f.Session![0],f.Session[0]]});
            RejectAlter(f=>f with{Session=[f.Session![0] with{Paid=false}]});
            RejectAlter(f=>f with{Session=[f.Session![0] with{Boundary=f.Session[0].Boundary with{
                Frame=f.PrecedingHelper!.PaidFrame}}]});
        }
        if(low && !fallback)
        {
            if(close)
            {
                Close.RejectChanges(s,seat,patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)));
                if(reselect)
                {
                    if(release)
                    {
                        Release.RejectChanges(s,seat,patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)));
                        if(route=="blend" && t==520)
                            Reject(()=>sim.Step(s,new(t,seat==0?InputBits.Right:0,seat==1?InputBits.Left:0)));
                        if(route=="reverse" && t==565)
                            Reject(()=>sim.Step(s,new(t,seat==0?InputBits.Right:0,seat==1?InputBits.Left:0)));
                        if(route=="reverse" && t is 567 or 699)
                        {
                            Check(s.Fighter(seat).SourceActualNeutralHost!.Root.Exchanges!.Guard!.WalkForward,"guard into walk");
                            RejectAlter(f=>f with{Exchanges=f.Exchanges! with{Guard=f.Exchanges.Guard! with{WalkForward=false}}});
                        }
                        if(t>494 && (ka==InputBits.LightPunch || kd==InputBits.LightPunch))
                        {
                            RejectAlter(f=>f with{VelocityX=f.VelocityX^1});
                            Reject(()=>sim.Step(s,new(t,input.Player1|InputBits.Right,input.Player2|InputBits.Left)));
                        }
                        if(t==699)Reject(()=>sim.Step(s,new(t,seat==1?InputBits.LightPunch:0,seat==0?InputBits.LightPunch:0)));
                    }
                    Reselect.RejectChanges(s,seat,patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)),RejectAlter);
                    if(t>494 && (ka==InputBits.LightPunch || kd==InputBits.LightPunch))
                        Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.LightPunch)));
                    if(route=="nearfar" && t is 527 or 530 or 584 or 680)
                        Reject(()=>sim.Step(s,new(t,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0)));
                }
                else if(t==583)
                {
                    Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,0)));
                    Reject(()=>sim.Step(s,new(t,0,InputBits.LightPunch)));
                }
            }
            Retry.RejectChanges(s,input,seat,sim,Reject,RejectAlter,
                patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)));
            if(!release && t is (494 or 495))
            {
                int original=stock;
                foreach(int wrong in new[]{1000,1999,2000}.Where(v=>v!=original && (!close || v!=2000)))
                {
                    stock=wrong;
                    var foreign=Load(seat);
                    Reject(()=>foreign.Step(BattleCheckpoint.Read(before),input));
                }
                stock=original;
            }
        }
        if(window)HitFunded.PauseNegatives(route,seat,s,sim,Reject,
            patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)),RejectAlter);
        if(funded && !window)HitFunded.Negatives(seat,s,sim,Reject,
            patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)),RejectAlter);
        if(fallback)WhiffFallback.Negatives(route,seat,s,sim,Reject,
            patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)),RejectAlter);
        if(whiffRecast)WhiffRecast.Negatives(s,seat,route,sim,Reject,
            patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)));
        if(recast && !retry && !interlude)Recast.RejectChanges(s,input,seat,sim,Reject,
            patch=>Reject(()=>sim.Step(Alter(s,f=>f,patch),input)));
        if(continuous && !recast)
        {
            Continuous.RejectHistory(route,s,RejectAlter);
            Continuous.RejectEdges(route,seat,s,sim,Reject);
        }
        if(!continuous && t==525 && blocking)
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.None)));
        BattleStepResult result;
        try
        {
            if(live==null)result=sim.Step(s,input);
            else
            {
                live.StepExact(1,_=>input);
                result=live.LastCommittedStep!;
                Check(live.CurrentState==result.State && live.Scheduler.TotalSteps==t+1,"session commit");
            }
        }
        catch(Exception ex){throw new Exception(label,ex);}
        var replay=(slots && t is 516 or 520 or 548 or 553 or 567 or 571 || window && t is 517 or 518 or 519 or 549 or 550 or 551 or 552 or 568 or 569 or 570 || release && t is 528 or 614 or 656 or 657 or 658 or 538 or 539 or 540 or 541 or 566 or 567 or 580 or 582 or 622 or 624 or 664 or 665 or 666 or 667 or 688 ||
            reselect && t is 525 or 536 or 559 or 560 or 561 or 562 or 563 or 584 or 635 or 636 or 638 or 672 or 699 || t is 0 or 249 or 298 or 385 or 386 or 476 or 477 or 502 or 565 || retry && t is 493 or 495 or 496 or 497 or 510 or 517 or 518 or 554 or 557 or 640 or 643 || recast && t is 481 or 494 or 542 or 543 or 544 or 545 or 546 or 576 or 594 or 681 or 682 or 793?Load(seat):sim)
            .Step(BattleCheckpoint.Read(before),input);
        var requests=result.PublicOpeningRequests!;
        if(release)Release.Observe(s,result.State,seat,route,k=>phases[k][t],Check);
        if(close)Close.Observe(s,result.State,seat,route,requests,pushes[t],body[t],overlap[t],Check);
        if(whiffRecast)
        {
            pushCount+=WhiffRecast.Observe(s,result,seat,route,pushes[t],body[t],choices[t],
                phases["BUFFER"][t],phases["READ"][t],Check);
            legacyPeak=Math.Max(legacyPeak,result.Events.Count+requests.Count(r=>
                r.Aux?.Kind is "width" or "nothitby" or "hitoverride" or "bindtoparent"));
            checkpoints.AppendData(BattleCheckpoint.Write(result.State));
        }
        if(fallback)
        {
            WhiffFallback.Observe(route,seat,s,result.State,phases["BUFFER"][t],
                phases["READ"][t],body[t],overlap[t],Check);
            checkpoints.AppendData(BattleCheckpoint.Write(result.State));
        }
        if(funded)
        {
            pushCount+=HitFunded.Observe(route,seat,s,result,phases["BUFFER"][t],phases["READ"][t],
                body[t],overlap[t],pushes[t],Check);
            checkpoints.AppendData(BattleCheckpoint.Write(result.State));
        }
        if(retry || fallback || funded)Retry.Choice(s,seat,requests,choices[t],Check);
        Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State)) &&
            result.Events.SequenceEqual(replay.Events) && requests.SequenceEqual(replay.PublicOpeningRequests!) &&
            BattleCheckpoint.Write(s).SequenceEqual(before),"replay");
        s=result.State;
        var data=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        int limit=128;
        while(rng.State.Seed!=int.Parse(row[4]) && limit-->0)rng.Next();
        Check(s.SourceRandom==rng.State,$"random {s.SourceRandom} native {rng.State}");
        Check(data.ContinueSession && (!recast?(data.Recovery!.ReturnFrame>=0)==(t>=385):data.Chain!=null),"control handoff");
        if(recast)
        {
            var chain=data.Chain!;
            Check((chain.Born==t)==born.ContainsKey(t) && (data.Recovery!.RetiredFrame==t)==retired.ContainsKey(t) &&
                (chain.Born!=t || born[t]==$"{56+seat}/{chain.LastId}/1") &&
                (data.Recovery.RetiredFrame!=t || retired[t]==$"{chain.LastId}/2000"),"object allocation or release");
            Check(aux[t][3]==$"{Bool(data.Press==t || chain.Attempt?.Press==t)}/false/{Bool(ka==InputBits.LightPunch)}","command");
        }
        Check(row[7]==(data.Helper==null?"2":"3") &&
            aux[t][2]==$"{data.Pause}/{data.Buffer}/{data.MoveTime}/{Bool(data.Pause==1&&data.Buffer==1)}/{Bool(data.Pause>0)}/{data.Flash}","queue");
        if(data.Helper is {} o)
        {
            var durations=air[0][o.State];
            string expectedHit="-1/250/150/10/-5/-5.5/0/0/-1/0/0/0/0";
            if(data.Contact is {} hitData)
            {
                var victim=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
                expectedHit=FormattableString.Invariant($"{57-seat}/{hitData.Damage}/{hitData.GivePower}/{hitData.Shake}/{hitData.VelocityX}/{hitData.VelocityY}/{(hitData.Paid?0:hitData.Damage)}/{(victim.State==5000?hitData.Shake-victim.Time:0)}/{hitData.HitTime}/3/1/{victim.Facing*hitData.VelocityX}/{hitData.VelocityY}");
            }
            if(recast)expectedHit=Recast.Target(data,s.Fighter(1-seat).SourceActualNeutralHost!.Root,seat);
            Check(receipts[t]==expectedHit,$"target {receipts[t]} want {expectedHit}");
            string helper=$"{data.Chain?.LastId??58}/{o.Id}/{o.State}/{o.Time}/{o.State}/{Elem(durations,o.Time)}/{o.X:x8}/00000000/{Elem(durations,o.Time-1)}/0/-1/16388/{(data.Contact==null?0:1)}/{Bool(data.Pause>0)}/{(seat==0?1:-1)}/false/{seat}/0";
            Check(aux[t][5]==helper,$"object {helper} native {aux[t][5]}");
        }
        else Check(aux[t].Length==5 && !receipts.ContainsKey(t),"extra helper");
        var bind=requests.Count(r=>r.Aux?.Kind=="bindtoparent");
        if(bindings.TryGetValue(t,out var bound))
            Check(bind==1 && data.Helper!=null && bound==$"{data.Chain?.LastId??58}/{56+seat}/{data.Helper.Time-1}/1/60/0/0","parent bind");
        else Check(bind==0,"unexpected binding");
        var debug=requests.Where(x=>x.Aux?.Kind=="debug").SelectMany(x=>
            new[]{x.Aux!.Value.A,x.Aux.Value.B,x.Aux.Value.C}.Select((v,i)=>$"{x.Seat}/{i}/{v}"));
        Check(debug.SequenceEqual(operands[t]),"debug "+string.Join(',',debug)+" expected "+string.Join(',',operands[t]));
        var cues=requests.Where(x=>x.Aux?.Kind is "afterimage" or "forcefeedback")
            .Select(x=>$"{x.Seat}/{x.Aux!.Value.Kind}/{x.Aux.Value.A}");
        Check(cues.SequenceEqual(direct[t]),"requests "+string.Join(',',cues)+" expected "+string.Join(',',direct[t]));
        binds+=requests.Count(r=>r.Aux?.Kind=="bindtoparent");
        destroy+=requests.Count(r=>r.Aux?.Kind=="destroyself");
        for(int role=0;role<2;role++)
        {
            int id=role==0?seat:1-seat;
            var f=s.Fighter(id);
            var h=f.SourceActualNeutralHost!;
            var root=h.Root;
            var clock=h.PublicRound!;
            var parts=row[8+role].Split(':');
            var times=air[role][root.State==191?191:root.Animation];
            var view=$"{root.State}/{root.PreviousState}/{root.Time}/{root.Animation}/{Bool(clock.Countdown==0 && root.State is 0 or 20 or 120 or 130 or 140)}/{root.PositionX:x8}/{root.VelocityX:x8}/{f.Health}/{root.Power}/{f.HitstopRemainingFrames}/{root.Facing}/{Elem(times,root.AirTime)}/{Elem(times,root.AirTime-1)}";
            Check(view==parts[0],$"role {role} {view} native {parts[0]}");
            Check(parts[1]==string.Concat(root.Variables.Select((v,j)=>v==0?"":$"{j}={v},")),"variable bank");
            var effects=parts[2].Split(',',StringSplitOptions.RemoveEmptyEntries).ToList();
            if(clock.OverlayAge!=0)Check(effects.Remove($"191=0/{clock.OverlayAge}"),"overlay");
            if(role==0)for(var e=data.Effects;e!=null;e=e.Next)
                Check(effects.Remove($"{e.Animation}={e.Id}/{e.Age}"),"cast effect");
            if(clock.SparkAge!=0)Check(effects.Remove($"{(clock.BlockSparkDuration>0?guardSpark[role]:sparks[role])}=-1/{clock.SparkAge}"),"normal spark");
            Check(effects.Count==clock.MeterCount && effects.All(x=>x.StartsWith("6000=6000/")),"effects");
            if(role==1)
            {
                var c=data.Recovery!.Cursor;
                Check(motion[t][3]==$"{c?.PositionY??0:x8}/{c?.VelocityY??0:x8}/3eb33333/c0900000","vertical");
            }
            if(recast && data.Chain!.Ready<0 && data.Chain is not {Earlier:not null,Funding:{Window:not null,Receipt:null}})
            {
                Recast.VerifyFlight(data,root,role,flags[t],motion[t],Check);
                continue;
            }
            if(!data.ContinueSession || data.Recovery?.ReturnFrame<0 && !recast)continue;
            var last=data.Recovery!.Cursor??data.Chain?.PreviousCursor;
            var sig=root.Signals!;
            var hit=root.Hit;
            string Target(int target)=>target<0?"0/-1":$"1/{56+target}";
            int move=hit is {Clock.Reaction.TerminalRequested:false} || root.Block?.Impact!=null?65536:root.State is 200 or 205?131072:32768;
            var line=$"{sig.MoveHit}/{sig.MoveHit+sig.MoveGuarded}/{sig.MoveGuarded}/{sig.Countered}/{Bool(sig.InGuardDistance)}/{Bool(sig.Guarded)}/{Target(sig.TargetSeat)}/{Target(sig.TargetedBySeat)}/{(hit is {Paid:false}?hit.Damage:0)}/{sig.ReceivedHits}/{hit?.Clock.Shake??root.Block?.Impact?.Shake??0}/{hit?.Clock.Hit??root.Block?.Impact?.Hit??-1}/1/{move}/{(role==0?0:last!.GroundSpeed)}";
            if(role==1)
            {
                var cursor=last!;
                var a=cursor.ThrowImmune;
                var b=cursor.AllImmune;
                Check(motion[t][4]==$"{hit?.Clock.Shake??root.Block?.Impact?.Shake??0}/{hit?.Clock.Hit??root.Block?.Impact?.Hit??-1}/{sig.FallTime}/{cursor.FallCount}/false/false/{cursor.DownTime}/{cursor.GroundSpeed}" &&
                    motion[t][5]==$"1/{move}/{a}/{(a>0?9344:0)}/{b}/{(b>0?7:0)}","fall replacement or immunity");
            }
            Check(line==flags[t][2+role],$"role {role} ledger {line} native {flags[t][2+role]}");
            if(sig.Countered>0 && hit==null && s.Fighter(1-id).SourceActualNeutralHost!.Root.Hit is {Paid:false})counters++;
        }
        string sounds=string.Concat(requests.Where(r=>r.Kind=="sound" || r.Aux?.Kind=="commonsound")
            .Select(r=>r.Aux is {} cue?$"{r.Seat}/{cue.A}/{cue.B}/{cue.C},":$"{r.Seat}/{r.Group}/{r.Sample}/{r.Channel},"));
        Check(row[10]==sounds+"-","sound "+sounds+" native "+row[10]);
        var payments=result.Events.Where(e=>e.Type==BattleEventType.Hit || recast && e.Type==BattleEventType.Blocked && e.Amount>0).ToArray();
        int[] loss=Enumerable.Range(0,2).Select(i=>t==0?0:int.Parse(rows[t-1][i+8].Split('/')[7])-int.Parse(row[i+8].Split('/')[7])).ToArray();
        Check(payments.Length==loss.Count(d=>d>0) && payments.All(p=>p.Amount==loss[p.SourceFighterId==seat?1:0] &&
            p.Amount>0 && p.MoveId==(data.Contact?.Boundary.Frame==t-1?"source-state-2020":reselect?"source-state-"+data.Chain!.Sequence!.Last!.State:close && p.SourceFighterId==seat?"source-state-"+data.Chain!.Close!.Selected:"source-state-200")),"settlement");
        if(continuous)
        {
            var writes=result.SourceContactWrites!;
            observations+=writes.Count;
            if(payments.Length==2)mutual++;
            string Format(SourceContactWrite w)=>w.Kind=="touch"
                ?$"touch/{(w.Helper?(recast?w.ActorId:58):w.Seat+56)}/{w.Target+56}/{w.Priority}/{w.Value}"
                :$"{w.Kind}/{w.Seat+56}/{w.Value}";
            Check(writes.SequenceEqual(replay.SourceContactWrites!) && writes.Select(Format).SequenceEqual(order[t]),
                $"collision or payment order {string.Join(" ",writes.Select(Format))} native {string.Join(" ",order[t])}");
            Check(writes.Where(w=>w.Kind=="damage").Select(w=>(w.Seat,w.Value))
                .SequenceEqual(payments.Select(p=>(1-p.SourceFighterId,p.Amount))),"published damage order");
        }
        else Check(result.SourceContactWrites==null,"default observer drift");
        int guarded=result.Events.Count(e=>e.Type==BattleEventType.Blocked);
        if(reselect && guarded!=0)
        {
            var choice=data.Chain!.Sequence!.Last!;
            Check(result.Events.Single(e=>e.Type==BattleEventType.Blocked) is {Amount:0} e &&
                e.SourceFighterId==choice.Attacker && e.MoveId=="source-state-"+choice.State,"guard source");
        }
        else if(close && guarded!=0)
            Check(result.Events.Single(e=>e.Type==BattleEventType.Blocked) is
                {MoveId:"source-state-205",Amount:0} guard && guard.SourceFighterId==seat,"guard source");
        Check(guarded==(recast && !low?(order[t].Any(x=>x.EndsWith("/25") && x.StartsWith("damage/"))?1:0):continuous?order[t].Count(x=>x.StartsWith("touch/") && x.EndsWith("/2")):
            blocking && t==476?1:0),"blocked receipt");
        steps++;paid+=payments.Length;blocks+=guarded;
    }
    Check(binds==(recast && !low?42:21) && destroy==(recast && !low?2:1) && paid==(continuous?Table("ORDER").Count(r=>(!release || int.Parse(r[1])<stop) && r[2].StartsWith("damage/")):blocking || stop<600?1:route=="whiff"?2:3),"object or payment count");
    if(stop==length)
    {
        if(!retry || low)Reject(()=>sim.Step(s,FrameInput.Empty(length)));
        Check(s.Fighters.All(f=>f.SourceActualNeutralHost!.Root is {State:0,Hit:null,Signals:{MoveHit:0,MoveGuarded:0,Countered:0,TargetSeat:-1,TargetedBySeat:-1}} r &&
            (continuous?r.Block==null:(r.Session?.Count??0)==paid-1)),"terminal");
    }
    hits+=paid;draws+=rng.State.Draws;
    Console.WriteLine($"{key} steps={s.Frame} payments={paid} draws={rng.State.Draws}");
}
if(slots)
{
    Console.WriteLine($"Q245 seed={matchSeed} checkpoints={Convert.ToHexString(checkpoints.GetHashAndReset())}");
    Check(steps==9200 && hits==30 && blocks==0 && observations==100 && pushCount==80,"recovery slot matrix");
}
else if(window)
{
    Console.WriteLine($"Q243 seed={matchSeed} checkpoints={Convert.ToHexString(checkpoints.GetHashAndReset())}");
    Check(steps==5520 && hits==18 && blocks==0 && observations==60 && pushCount==48,"pause matrix "+observations);
}
else if(funded)
{
    Console.WriteLine($"Q241 seed={matchSeed} checkpoints={Convert.ToHexString(checkpoints.GetHashAndReset())}");
    Check(steps==1840 && hits==6 && blocks==0 && observations==20 && pushCount==16,"funding matrix "+observations);
}
else if(fallback)
{
    Console.WriteLine($"Q239 seed={matchSeed} checkpoints={Convert.ToHexString(checkpoints.GetHashAndReset())}");
    Check(steps==16800 && hits==36 && blocks==0 && observations==120,"fallback matrix");
}
else if(whiffRecast)
{
    Console.WriteLine($"Q237 seed={matchSeed} pushes={pushCount} unfilteredPeak={legacyPeak} checkpoints={Convert.ToHexString(checkpoints.GetHashAndReset())}");
    Check(steps==5520 && hits==12 && blocks==0 && observations==36 && pushCount==72,"whiff recast matrix");
}
else if(release)
{
    Console.WriteLine($"mutual={mutual} observations={observations}");
    Check(steps==15076 && mutual==0 && observations==440 && hits==108 && blocks==10 &&
        draws==375340 && counters==0,"release matrix");
}
else if(reselect)
{
    Console.WriteLine($"mutual={mutual} observations={observations}");
    Check(steps==12600 && mutual==0 && observations==252 && hits==60 && blocks==10 &&
        draws==320195 && counters==0,"reselection matrix");
}
else if(close)
{
    Console.WriteLine($"mutual={mutual} observations={observations}");
    Check(steps==8400 && blocks==4 && hits==36 && observations==142 && draws==215571 && mutual==0,"close matrix");
}
else if(retry)
{
    Console.WriteLine($"mutual={mutual} observations={observations}");
    Check(steps==9800 && blocks==2 && hits==36 && observations==134 && draws==253270 && mutual==0,"retry matrix");
}
else if(recast)
{
    Console.WriteLine($"mutual={mutual} observations={observations}");
    Check(steps==9200 && mutual==2 && hits==32 && blocks==2 && observations==110 && draws==242603,"recast matrix");
}
else if(continuous)
{
    Console.WriteLine($"mutual={mutual} observations={observations}");
    Check(steps==15600 && mutual==8 && hits==62 && blocks==16 && counters==4 && observations==270,"matrix");
}
else Check(steps==9352 && hits==34 && blocks==4 && counters==2 && draws==240481,"matrix");
Console.WriteLine($"PASS steps={steps} hits={hits} counters={counters} blocks={blocks} draws={draws} rejects={refusals}");
