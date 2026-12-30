using System.Text.Json;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

bool reentry=args.Length==22 && args[14]=="--reentry";
bool restart=reentry || args.Length==22 && args[14]=="--buffer-restart";
bool afterWhiff=restart || args.Length==22 && args[14]=="--after-whiff";
bool reactionWhiff=afterWhiff || args.Length==22 && args[14]=="--reaction-whiff";
bool interrupt=reactionWhiff || args.Length==22 && args[14]=="--interrupted-reaction";
bool recoveringOverlap=interrupt || args.Length==22 && args[14]=="--recovering-overlap";
bool lateWall=recoveringOverlap || args.Length==22 && args[14]=="--late-wall";
bool splitWall=lateWall || args.Length==22 && args[14]=="--partial-wall";
bool wall=splitWall || args.Length==22 && args[14]=="--wall-separation";
bool separation=wall || args.Length==22 && args[14]=="--ground-separation";
bool pushRecheck=separation || args.Length==22 && args[14]=="--push-recheck";
bool runBrake=pushRecheck || args.Length==22 && args[14]=="--run-brake";
bool activeIntercept=runBrake || args.Length==22 && args[14]=="--active-intercept";
bool thirdScan=activeIntercept || args.Length==22 && args[14]=="--third-scan";
bool walkIntercept=thirdScan || args.Length==22 && args[14]=="--walk-intercept";
bool runWhiff=walkIntercept || args.Length==22 && args[14]=="--run-whiff";
bool airBrake=runWhiff || args.Length==22 && args[14]=="--air-brake";
bool airPush=airBrake || args.Length==22 && args[14]=="--air-push";
bool intercepts=airPush || args.Length==22 && args[14]=="--air-intercept";
bool airReplies=intercepts || args.Length==21 && args[14]=="--air-reply";
bool closePursuit=airReplies || args.Length==20 && args[14]=="--close-pursuit";
bool pursuit=closePursuit || args.Length==19 && args[14]=="--retreat-contact";
bool neutral=pursuit || args.Length==18 && args[14]=="--neutral-retreat";
bool fullControl=neutral || args.Length==18 && args[14]=="--guard-motion";
bool walks=fullControl || args.Length==18 && args[14]=="--guard-walk";
bool retake=walks || args.Length==17 && args[14]=="--guard-retake";
bool guardStart=retake || args.Length==17 && args[14]=="--guard-start";
var contacts=separation?ContactCase.GroundSeparation:pushRecheck?ContactCase.PushRecheck:runBrake?ContactCase.RunBrake:activeIntercept?ContactCase.ActiveIntercept:thirdScan?ContactCase.ThirdScan:walkIntercept?ContactCase.WalkIntercept:runWhiff?ContactCase.RunWhiff:airBrake?ContactCase.AirBrake:airPush?ContactCase.AirPush:intercepts?ContactCase.Intercepts:airReplies?ContactCase.AirReplies:closePursuit?ContactCase.ClosePursuit:pursuit?ContactCase.Pursuit:neutral?ContactCase.Neutral:fullControl?ContactCase.Motion:walks?ContactCase.Walks:retake?ContactCase.Retakes:guardStart?ContactCase.Starts:ContactCase.All;
bool contactRelease=guardStart || args.Length==17 && args[14]=="--contact-release";
bool standing=contactRelease || args.Length==17 && args[14]=="--standing";
var replies=standing?ReversalCase.Standing:ReversalCase.All;
bool reversals=standing || args.Length==17 && args[14]=="--reversal";
bool changes=reversals || args.Length==16 && args[14]=="--edges";
bool lows=changes || args.Length==15;
bool exits=args.Length==14 || lows;
if(!exits && args.Length!=13)throw new ArgumentException("RouteCheck PAIR SUBJECT PEER CAST FALL SESSION COMMANDS RECAST CLOSE RELEASE LAUNCH GUARD [EXIT [LOW [--edges | --reversal SYSTEM | --standing SYSTEM | --contact-release SYSTEM | --guard-start SYSTEM | --guard-retake SYSTEM | --guard-walk RETREAT SYSTEM | --guard-motion RETREAT SYSTEM | --neutral-retreat RETREAT SYSTEM | --retreat-contact RETREAT AIR SYSTEM | --close-pursuit RETREAT AIR CHOICES SYSTEM | --air-reply RETREAT AIR CHOICES REPLY SYSTEM | --air-intercept/--air-push/--air-brake/--run-whiff/--walk-intercept/--third-scan/--active-intercept/--run-brake/--push-recheck/--ground-separation/--wall-separation/--partial-wall/--late-wall/--recovering-overlap/--interrupted-reaction/--reaction-whiff/--after-whiff/--buffer-restart/--reentry RETREAT AIR CHOICES REPLY INTERCEPT SYSTEM]]] NATIVE");
var system=reversals?File.ReadAllBytes(args[^2]):[];
var retreat=walks?File.ReadAllBytes(args[15]):[];
var airContact=pursuit?File.ReadAllBytes(args[16]):[];
var choices=closePursuit?File.ReadAllBytes(args[17]):[];
var replySource=airReplies?File.ReadAllBytes(args[18]):[];
var interceptSource=intercepts?File.ReadAllBytes(args[19]):[];
var p=args.SkipLast(intercepts?8:airReplies?7:closePursuit?6:pursuit?5:walks?4:reversals?3:changes?2:1).Select(File.ReadAllBytes).ToArray();
BattleSimulation Load(int seat,bool routes)=>LoadAt(seat,routes,1000);

BattleSimulation LoadAt(int seat,bool routes,int stock)
{
    var (a,b)=reentry && routes?SourceActualNeutralProgram.ParseReentrySession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource,
        File.ReadAllBytes(Path.Combine(args[^1],"reaction.json")),stock)
        :reentry || restart && routes?SourceActualNeutralProgram.ParseBufferRestartSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource,
        File.ReadAllBytes(Path.Combine(args[^1],"reaction.json")))
        :restart || afterWhiff && routes?SourceActualNeutralProgram.ParseAfterWhiffSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource,
        File.ReadAllBytes(Path.Combine(args[^1],"reaction.json")))
        :afterWhiff || reactionWhiff && routes?SourceActualNeutralProgram.ParseReactionWhiffSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource,
        File.ReadAllBytes(Path.Combine(args[^1],"reaction.json")))
        :reactionWhiff || interrupt && routes?SourceActualNeutralProgram.ParseInterruptedReactionSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource,
        File.ReadAllBytes(Path.Combine(args[^1],"reaction.json")))
        :interrupt || recoveringOverlap && routes?SourceActualNeutralProgram.ParseRecoveryOverlapSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :recoveringOverlap || lateWall && routes?SourceActualNeutralProgram.ParseLateWallSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :lateWall || splitWall && routes?SourceActualNeutralProgram.ParsePartialWallSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :splitWall || wall && routes?SourceActualNeutralProgram.ParseWallSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :wall || separation && routes?SourceActualNeutralProgram.ParseGroundSeparationSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :separation || pushRecheck && routes?SourceActualNeutralProgram.ParsePushRecheckSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :pushRecheck || runBrake && routes?SourceActualNeutralProgram.ParseRunBrakeSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :runBrake || activeIntercept && routes?SourceActualNeutralProgram.ParseActiveInterceptSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :activeIntercept || thirdScan && routes?SourceActualNeutralProgram.ParseThirdScanSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :thirdScan || walkIntercept && routes?SourceActualNeutralProgram.ParseWalkInterceptSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :walkIntercept || runWhiff && routes?SourceActualNeutralProgram.ParseRunWhiffSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :runWhiff || airBrake && routes?SourceActualNeutralProgram.ParseAirBrakeSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :airBrake || airPush && routes?SourceActualNeutralProgram.ParseAirPushSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :airPush || intercepts && routes?SourceActualNeutralProgram.ParseAirInterceptSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource,interceptSource)
        :intercepts || airReplies && routes?SourceActualNeutralProgram.ParseAirReplySession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource)
        :airReplies || closePursuit && routes?SourceActualNeutralProgram.ParseClosePursuitSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices)
        :closePursuit || pursuit && routes?SourceActualNeutralProgram.ParseRetreatContactSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact)
        :pursuit || neutral && routes?SourceActualNeutralProgram.ParseNeutralRetreatSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat)
        :neutral || fullControl && routes?SourceActualNeutralProgram.ParseGuardMotionSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat)
        :fullControl || walks && routes?SourceActualNeutralProgram.ParseGuardWalkSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat)
        :walks || retake && routes?SourceActualNeutralProgram.ParseGuardRetakeSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system)
        :retake || guardStart && routes?SourceActualNeutralProgram.ParseGuardStartSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system)
        :guardStart || contactRelease && routes?SourceActualNeutralProgram.ParseContactReleaseSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system)
        :contactRelease || standing && routes?SourceActualNeutralProgram.ParseStandingReversalSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system)
        :standing || reversals && routes?SourceActualNeutralProgram.ParseGuardReversalSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system)
        :reversals || changes && routes?SourceActualNeutralProgram.ParseGuardEdgeSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13])
        :changes || lows && routes?SourceActualNeutralProgram.ParseLowNormalSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13])
        :lows || exits && routes?SourceActualNeutralProgram.ParseCrouchExitSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12])
        :routes || exits?SourceActualNeutralProgram.ParseLaunchRoutes(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11])
        :SourceActualNeutralProgram.ParseLaunchSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10]);
    return BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,34));
}

FrameInput Keys(string name,int t,int seat)
{
    if(contactRelease && t>=535)return contacts[name].Keys(t,seat);
    if(reversals && t>=535)return replies[name].Keys(t,seat);
    if(changes && t>=535)return EdgeCase.All[name].Keys(t,seat);
    if(lows && t>=535)return LowCase.All[name].Keys(t,seat);
    if(lows)name="near";
    if(CrouchCase.Cases.TryGetValue(name,out var release))
        return t<591?Keys("near",t,seat):release.Keys(t,seat);
    var (steps,kyo,peer)=name switch
    {
        "both"=>(0,33,31),"second"=>(13,35,33),"late"=>(28,42,40),
        "outside"=>(32,7,0),"stand"=>(0,4,0),"cover"=>(18,10,0),"low"=>(28,6,0),
        "near"=>(0,0,0),"raise"=>(0,4,0),
        _=>throw new ArgumentException("Unknown route.")
    };
    var forward=seat==0?InputBits.Right:InputBits.Left;
    var back=seat==1?InputBits.Right:InputBits.Left;
    var k=t switch
    {
        184 or 197 or >=386 and <440 or 480 or 493=>forward,
        >184 and <197 or >=481 and <493=>back,
        198 or 494 or 835=>InputBits.LightPunch,
        >=591 and <631 when name is "stand" or "cover"=>back,
        >=591 and <613 when name is "low" or "near"=>back|InputBits.Down,
        >=613 and <618 when name is "low" or "near"=>back,
        >=591 and <602 when name=="raise"=>back|InputBits.Down,
        >=602 and <631 when name=="raise"=>back,
        _=>t>=835-kyo && t<835?forward:InputBits.None
    };
    var d=t switch
    {
        >=428 and <493 or >=587 and <590=>back,
        590 or 888=>InputBits.LightPunch,
        _ when t>=535 && t<535+steps=>forward,
        _=>t>=834-peer && t<834?back:InputBits.None
    };
    return new(t,seat==0?k:d,seat==0?d:k);
}

string[] cases=contactRelease?contacts.Keys.ToArray():reversals?replies.Keys.ToArray():changes?EdgeCase.All.Keys.ToArray():lows?LowCase.All.Keys.ToArray():exits?CrouchCase.Cases.Keys.ToArray():["near","raise","second","late","stand","cover","low","outside","both"];
string label="";
int steps=0,refusals=0,hits=0,missing=0;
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

var proof=File.ReadAllBytes(args[10]);
using var launchDoc=JsonDocument.Parse(proof);
using var pair=JsonDocument.Parse(p[0]);
using var cast=JsonDocument.Parse(p[3]);
using var fall=JsonDocument.Parse(p[4]);
var air=new Dictionary<int,int[]>[]{new(),new()};
using var session=JsonDocument.Parse(p[5]);
var guardSpark=new int[2];
var sparks=new int[2];
for(int i=0;i<2;i++)
{
    using var actor=JsonDocument.Parse(p[i+1]);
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
    if(lows && i==1)
    {
        using var product=JsonDocument.Parse(p[13]);
        Tracks(product.RootElement.GetProperty("animations"));
    }
    var normal=root.GetProperty("normalAttack");
    Track(200,normal);
    if(airReplies && i==0)
    {
        using var aerial=JsonDocument.Parse(replySource);
        Track(600,aerial.RootElement.GetProperty("animation"));
    }
    if(intercepts && i==1)
    {
        using var extra=JsonDocument.Parse(interceptSource);
        Tracks(extra.RootElement.GetProperty("motion"));
    }
    if(closePursuit && i==1)
    {
        using var set=JsonDocument.Parse(choices);
        Track(201,set.RootElement.GetProperty("normalSet").GetProperty("profiles")[2].GetProperty("normalAttack"));
    }
    if(i==0)
    {
        if(pursuit)
        {
            using var airDoc=JsonDocument.Parse(airContact);
            Tracks(airDoc.RootElement.GetProperty("animations"));
        }
        if(walks)
        {
            using var retreatDoc=JsonDocument.Parse(retreat);
            Tracks(retreatDoc.RootElement.GetProperty("animations"));
        }
        if(exits)
        {
            using var routes=JsonDocument.Parse(p[11]);
            using var exit=JsonDocument.Parse(p[12]);
            Tracks(routes.RootElement.GetProperty("posture"));
            Track(11,exit.RootElement.GetProperty("animation"));
        }
        using var source=JsonDocument.Parse(File.ReadAllBytes(args[8]));
        Track(205,source.RootElement.GetProperty("normalSet").GetProperty("profiles")[1].GetProperty("normalAttack"));
    }
    Tracks(normal.GetProperty("settlement").GetProperty("groundHit").GetProperty("program").GetProperty("animations"));
    Tracks(launchDoc.RootElement.GetProperty(i==0?"receiver":"attacker").GetProperty("animations"));
    Tracks(i==0?cast.RootElement.GetProperty("air"):fall.RootElement.GetProperty("animations"));
}
static int Elem(int[] times,int age)
{
    for(int i=0;i<times.Length;i++)if(times[i]<0 || (age-=times[i])<0)return i+1;
    return 1;
}
static string Bool(bool x)=>x?"true":"false";
static int Code(InputBits x)=>x switch
{
    InputBits.Down|InputBits.LightPunch=>130,InputBits.Right=>8,InputBits.Left=>4,InputBits.LightPunch=>128,InputBits.Down=>2,
    InputBits.Down|InputBits.Left=>6,InputBits.Down|InputBits.Right=>10,_=>0
};

if(wall)
{
    if(reentry)WallCases.CheckReentry(args[^1],p[3],Code,LoadAt,Keys);
    else if(restart)WallCases.CheckReleaseCases(args[^1],p[3],Code);
    WallCases.Run(args[^1],Load,Keys,air,Elem,Code,Alter,splitWall,lateWall,recoveringOverlap && !afterWhiff,interrupt && !afterWhiff,reactionWhiff && !afterWhiff,afterWhiff,restart,reentry?LoadAt:null);
    return;
}

var (oldSubject,_)= SourceActualNeutralProgram.ParseLaunchSession(p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10]);
var (_,newPeer)=SourceActualNeutralProgram.ParseLaunchRoutes(p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11]);
Reject(()=>BattleSimulation.ForActualMixedSession(oldSubject,newPeer,new(-600,600,0,34)));
p[11][^2]^=1;
Reject(()=>Load(0,true));
p[11][^2]^=1;
if(exits)
{
    var (fresh,_)=SourceActualNeutralProgram.ParseCrouchExitSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12]);
    Reject(()=>BattleSimulation.ForActualMixedSession(fresh,newPeer,new(-600,600,0,34)));
    p[12][^2]^=1;
    Reject(()=>Load(0,true));
    p[12][^2]^=1;
}
if(lows)
{
    var (fresh,_)=SourceActualNeutralProgram.ParseLowNormalSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13]);
    var (_,peer)=SourceActualNeutralProgram.ParseCrouchExitSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12]);
    Reject(()=>BattleSimulation.ForActualMixedSession(fresh,peer,new(-600,600,0,34)));
    p[13][^2]^=1;
    Reject(()=>Load(0,true));
    p[13][^2]^=1;
}
if(changes)
{
    var (fresh,_)=SourceActualNeutralProgram.ParseGuardEdgeSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13]);
    var (_,peer)=SourceActualNeutralProgram.ParseLowNormalSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13]);
    Reject(()=>BattleSimulation.ForActualMixedSession(fresh,peer,new(-600,600,0,34)));
}
if(reversals)
{
    system[^1]^=1;
    Reject(()=>Load(0,true));
    system[^1]^=1;
    var (fresh,_)=SourceActualNeutralProgram.ParseGuardReversalSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system);
    var (_,peer)=SourceActualNeutralProgram.ParseGuardEdgeSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13]);
    Reject(()=>BattleSimulation.ForActualMixedSession(fresh,peer,new(-600,600,0,34)));
    if(standing)
    {
        var (_,standingPeer)=SourceActualNeutralProgram.ParseStandingReversalSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system);
        Reject(()=>BattleSimulation.ForActualMixedSession(fresh,standingPeer,new(-600,600,0,34)));
        if(contactRelease)
        {
            var (edge,_)=SourceActualNeutralProgram.ParseContactReleaseSession(
                p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system);
            Reject(()=>BattleSimulation.ForActualMixedSession(edge,standingPeer,new(-600,600,0,34)));
            if(guardStart)
            {
                var (_,startPeer)=SourceActualNeutralProgram.ParseGuardStartSession(
                    p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system);
                Reject(()=>BattleSimulation.ForActualMixedSession(edge,startPeer,new(-600,600,0,34)));
                if(retake)
                {
                    var (owner,_)=SourceActualNeutralProgram.ParseGuardRetakeSession(
                        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system);
                    Reject(()=>BattleSimulation.ForActualMixedSession(owner,startPeer,new(-600,600,0,34)));
                }
            }
        }
    }
}
int blocks=0,pushes=0,phaseChecks=0,keyChecks=0,tapChecks=0;
if(walks)
{
    if(pursuit)
    {
        var (_,original)=SourceActualNeutralProgram.ParseNeutralRetreatSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat);
        var (candidate,_)=SourceActualNeutralProgram.ParseRetreatContactSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact);
        Reject(()=>BattleSimulation.ForActualMixedSession(candidate,original,new(-600,600,0,34)));
        if(closePursuit)
        {
            var (_,near)=SourceActualNeutralProgram.ParseClosePursuitSession(
                p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices);
            Reject(()=>BattleSimulation.ForActualMixedSession(candidate,near,new(-600,600,0,34)));
            if(airReplies)
            {
                var (airborne,_)=SourceActualNeutralProgram.ParseAirReplySession(
                    p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,replySource);
                Reject(()=>BattleSimulation.ForActualMixedSession(airborne,near,new(-600,600,0,34)));
                if(intercepts)
                {
                    var (_,runner)=SourceActualNeutralProgram.ParseAirInterceptSession(
                        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                        system,retreat,airContact,choices,replySource,interceptSource);
                    Reject(()=>BattleSimulation.ForActualMixedSession(airborne,runner,new(-600,600,0,34)));
                    if(airPush)
                    {
                        var (flyer,_)=SourceActualNeutralProgram.ParseAirPushSession(
                            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                            system,retreat,airContact,choices,replySource,interceptSource);
                        Reject(()=>BattleSimulation.ForActualMixedSession(flyer,runner,new(-600,600,0,34)));
                        if(airBrake)
                        {
                            var (_,braking)=SourceActualNeutralProgram.ParseAirBrakeSession(
                                p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                system,retreat,airContact,choices,replySource,interceptSource);
                            Reject(()=>BattleSimulation.ForActualMixedSession(flyer,braking,new(-600,600,0,34)));
                            if(runWhiff)
                            {
                                var (far,_)=SourceActualNeutralProgram.ParseRunWhiffSession(
                                    p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                    system,retreat,airContact,choices,replySource,interceptSource);
                                Reject(()=>BattleSimulation.ForActualMixedSession(far,braking,new(-600,600,0,34)));
                                if(walkIntercept)
                                {
                                    var (_,extended)=SourceActualNeutralProgram.ParseWalkInterceptSession(
                                        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                        system,retreat,airContact,choices,replySource,interceptSource);
                                    Reject(()=>BattleSimulation.ForActualMixedSession(far,extended,new(-600,600,0,34)));
                                    if(thirdScan)
                                    {
                                        var (latest,_)=SourceActualNeutralProgram.ParseThirdScanSession(
                                            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                            system,retreat,airContact,choices,replySource,interceptSource);
                                        Reject(()=>BattleSimulation.ForActualMixedSession(latest,extended,new(-600,600,0,34)));
                                        if(activeIntercept)
                                        {
                                            var (activeFlyer,activeRunner)=SourceActualNeutralProgram.ParseActiveInterceptSession(
                                                p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                                system,retreat,airContact,choices,replySource,interceptSource);
                                            Reject(()=>BattleSimulation.ForActualMixedSession(latest,activeRunner,new(-600,600,0,34)));
                                            if(runBrake)
                                            {
                                                var (flyer213,runner213)=SourceActualNeutralProgram.ParseRunBrakeSession(
                                                    p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                                    system,retreat,airContact,choices,replySource,interceptSource);
                                                Reject(()=>BattleSimulation.ForActualMixedSession(activeFlyer,runner213,new(-600,600,0,34)));
                                                Reject(()=>BattleSimulation.ForActualMixedSession(flyer213,activeRunner,new(-600,600,0,34)));
                                                if(pushRecheck)
                                                {
                                                    var (walker,idle)=SourceActualNeutralProgram.ParsePushRecheckSession(
                                                        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                                        system,retreat,airContact,choices,replySource,interceptSource);
                                                    Reject(()=>BattleSimulation.ForActualMixedSession(walker,runner213,new(-600,600,0,34)));
                                                    Reject(()=>BattleSimulation.ForActualMixedSession(flyer213,idle,new(-600,600,0,34)));
                                                    Reject(()=>BattleSimulation.ForActualMixedSession(walker,idle,new(-600,160,0,34)));
                                                    if(separation)
                                                    {
                                                        var (follow,away)=SourceActualNeutralProgram.ParseGroundSeparationSession(
                                                            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],
                                                            system,retreat,airContact,choices,replySource,interceptSource);
                                                        Reject(()=>BattleSimulation.ForActualMixedSession(walker,away,new(-600,600,0,34)));
                                                        Reject(()=>BattleSimulation.ForActualMixedSession(follow,idle,new(-600,600,0,34)));
                                                        Reject(()=>BattleSimulation.ForActualMixedSession(follow,away,new(-600,160,0,34)));
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    interceptSource[^2]^=1;
                    Reject(()=>Load(0,true));
                    interceptSource[^2]^=1;
                }
                var drift=replySource.ToArray();
                drift[^1]^=1;
                Reject(()=>SourceActualNeutralProgram.ParseAirReplySession(
                    p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,choices,drift));
            }
            var altered=choices.ToArray();
            altered[^1]^=1;
            Reject(()=>SourceActualNeutralProgram.ParseClosePursuitSession(
                p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,airContact,altered));
        }
        var bad=airContact.ToArray();
        bad[^1]^=1;
        Reject(()=>SourceActualNeutralProgram.ParseRetreatContactSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat,bad));
    }
    if(neutral)
    {
        var (motion,_)=SourceActualNeutralProgram.ParseNeutralRetreatSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat);
        var (_,guard)=SourceActualNeutralProgram.ParseGuardMotionSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat);
        Reject(()=>BattleSimulation.ForActualMixedSession(motion,guard,new(-600,600,0,34)));
    }
    if(fullControl)
    {
        var (next,_)=SourceActualNeutralProgram.ParseGuardMotionSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat);
        var (_,old)=SourceActualNeutralProgram.ParseGuardWalkSession(
            p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat);
        Reject(()=>BattleSimulation.ForActualMixedSession(next,old,new(-600,600,0,34)));
    }
    retreat[^2]^=1;
    Reject(()=>Load(0,true));
    retreat[^2]^=1;
    var (owner,_)=SourceActualNeutralProgram.ParseGuardWalkSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system,retreat);
    var (_,priorPeer)=SourceActualNeutralProgram.ParseGuardRetakeSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],p[10],p[11],p[12],p[13],system);
    Reject(()=>BattleSimulation.ForActualMixedSession(owner,priorPeer,new(-600,600,0,34)));
}
else if(retake)TapChecks.Exercise(args[^1],Check,Reject);
const int press=590;
foreach(var name in cases)
for(int seat=0;seat<2;seat++)
try
{
    var prior=Load(seat,false);
    var s=prior.CreatePublicOpeningStart(-60,60,1);
    ContactCase? contactCase=contactRelease?contacts[name]:null;
    ReversalCase? reply=contactCase!=null?contactCase.Reply:reversals?replies[name]:null;
    bool walkOut=!airBrake && closePursuit && name is "carry" or "resume";
    bool airHit=closePursuit?name is not ("outside" or "ground" or "landed") &&
        !(seat==1 && name is "split" or "delay"):pursuit && name is "early" or "held" or "opening" or "near" or "last";
    bool misses=!thirdScan && runWhiff && contactCase!.Plan.Second>=0;
    int red=separation?contactCase!.BackFrom:pushRecheck?name switch
    {
        "ff-stop" or "ff-edge" or "ff-coast" or "ff-clear"=>-2,
        "ff-two"=>745,"ff-one"=>746,"ff-tight"=>748,"ff-slide" or "ff-short"=>750,
        "ff-three" or "ff-five"=>762,"ff-four"=>763,
        "ff-crowd" or "ff-hold" or "ff-long" or "ff-late"=>747,
        _=>throw new InvalidDataException("Unclassified Q213 boundary")
    }:runBrake?(contactCase!.RunAt==690?689:699):activeIntercept?687:thirdScan?686:walkIntercept?(name=="ff-carry"?695:685):runWhiff?contactCase!.FirstForward:airBrake?contactCase!.RunUntil:airPush?name switch
    {
        "edge" or "mid" or "push" or "cross"=>684,
        "double" or "shift" or "brake"=>694,
        "nearer" or "skirt" or "late"=>695,
        "small"=>696,
        _=>-2
    }:intercepts?682:airReplies?contactCase!.AirButton:closePursuit?621:pursuit?(contactCase!.Approach>0?616:contactCase.PeerPress):neutral?contactCase!.Backs.First(r=>r.From>615 || r.From==613).From:fullControl?contactCase!.Action:walks?(contactCase!.Double>0?contactCase.Double:contactCase.Retake>0?contactCase.Retake:611):retake?(contactCase!.Retake>0?contactCase.Retake:-1):guardStart?contactCase!.ParentBoundary:contactCase!=null?contactCase.OldBoundary:reply!=null?reply.PriorRejection:changes?EdgeCase.All[name].FirstRejected:lows?589:exits?Math.Min(641,CrouchCase.Cases[name].Release):name switch{"stand" or "near" or "raise"=>591,"both"=>760,_=>590};
    if(red==-2)
    {
        for(int t=0;t<940;t++)s=prior.Step(s,Keys(name,t,seat)).State;
        Console.WriteLine($"BASE {name} seat{seat} prior accepted");
    }
    else if(red>=0)
    {
        for(int t=0;t<red;t++)s=prior.Step(s,Keys(name,t,seat)).State;
        Reject(()=>prior.Step(s,Keys(name,red,seat)));
        Console.WriteLine($"RED {name} seat{seat} prior rejects at t{red}");
    }
    else
    {
        // Holding through contact is already legal in the parent.
        for(int t=0;t<=593;t++)s=prior.Step(s,Keys(name,t,seat)).State;
        Check(s.Fighter(seat).SourceActualNeutralHost!.Root.State==(contactCase?.Miss==true?140:150),"lost prior contact or guard exit");
    }
    var sim=Load(seat,true);
    s=sim.CreatePublicOpeningStart(-60,60,1);
    var frozen=Load(seat,true);
    Reject(()=>sim.CreatePublicOpeningStart(-60,60,2));
    Reject(()=>prior.Step(s,FrameInput.Empty(0)));
    var records=File.ReadLines(Path.Combine(args[^1],$"{(runWhiff?name[3..]:name)}-{seat}.log"))
        .Where(x=>x.Length!=0).Select(x=>x.Split(' ')).ToLookup(x=>x[0]);
    string[][] Rows(string key)=>records[key].OrderBy(r=>int.Parse(r[1])).ToArray();
    ILookup<int,string> Events(string key)=>records[key].ToLookup(r=>int.Parse(r[1]),r=>r[2]);
    var rows=Rows("STEP");
    var motion=Rows("FALL");
    var flags=Rows("LEDGER");
    var lift=Rows("LIFT");
    var order=Events("ORDER");
    bool missedGround=thirdScan && !order[802].Any();
    // The observer only classifies assertions. Keys and Step never read it.
    bool emptyReply=activeIntercept && !Enumerable.Range(684,36).Any(t=>order[t].Any());
    var push=Events("PUSH");
    var lowHit=Events("LOW");
    var activeCommands=Events("ACTIVE");
    var actionGuard=Events("ACTION");
    var readyGuard=Events("READY");
    var updatedGuard=Events("UPDATE");
    var eligible=Events("ELIGIBLE");
    var observedKeys=Events("KEYS");
    var taps=Events("TAP");
    var dust=Events("DUST");
    var exitMotion=Events("EXIT");
    var pre=Events("PRE");
    var body=Events("RUN");
    var late=Events("POST");
    var maps=Events("MAPS");
    var plus=Events("PLUS");
    var nest=Events("NEST");
    var read=Events("READ");
    var chosen=Events("CHOICE");
    var ranges=Events("RANGE");
    var armed=Events("ARM");
    var effects600=Events("EFFECT");
    var flight600=Events("FLIGHT");
    var boxes600=Events("BOX");
    var strike600=Events("STRIKE");
    var distance=Events("BODY");
    var overlap=Events("AIR");
    var direct=Events("REQUEST");
    var live=new BattleSession(s,simulation:sim);
    var rng=new SourceRandomFrame(SourceRandomState.Begin(1));
    int paid=0,blocked=0,launchSpark=0;
    using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    for(int t=0;t<940;t++)
    {
        label=$"{name} seat{seat} t{t}";
        var row=rows[t];
        var input=Keys(name,t,seat);
        Check(int.Parse(row[1])==t && int.Parse(row[2])==Code(seat==0?input.Player1:input.Player2) &&
            int.Parse(row[3])==Code(seat==1?input.Player1:input.Player2),"physical input");
        var priorRoot=s.Fighter(seat).SourceActualNeutralHost!.Root;
        var beforePeerPosition=s.Fighter(1-seat).SourceActualNeutralHost!.Root.PositionX;
        var before=BattleCheckpoint.Write(s);
        if(changes && t>=590 && t<(pursuit?720:neutral?675:640))
        {
            for(int i=0;i<2;i++)
            {
                var raw=i==0?input.Player1:input.Player2;
                var back=i==0?InputBits.Left:InputBits.Right;
                var keys=$"{56+i}/{Bool((raw&back)!=0)}/{Bool((raw&InputBits.Down)!=0)}/{Bool(walks && i==seat && (neutral?contactCase!.Jumps.Contains(t):contactCase!.Double==t))}/{Bool((raw&InputBits.LightPunch)!=0)}";
                Check(observedKeys[t].Contains(keys),"native command sample "+keys);
                keyChecks++;
            }
        }
        if(neutral && s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!.Neutral is {} freeBefore)
        {
            FrameInput Edge(InputBits key,InputBits peer=0)=>new(t,seat==0?key:peer,seat==0?peer:key);
            var back=seat==0?InputBits.Left:InputBits.Right;
            void Forge(SourceNeutralMotion? changed)=>Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{
                Chain=c.Chain! with{Sequence=c.Chain!.Sequence! with{Neutral=changed}}}),input));
            if(pursuit)
            {
                if(closePursuit)
                {
                    if(airReplies && t==contactCase!.AirButton)
                    {
                        Reject(()=>sim.Step(s,Edge(InputBits.LightPunch,InputBits.LightPunch)));
                        Reject(()=>sim.Step(s,Edge(InputBits.LightPunch|back)));
                        Reject(()=>sim.Step(s,Edge(InputBits.LightKick)));
                    }
                    if(pushRecheck && freeBefore.End>=0 && t<=contactCase!.Plan.First)
                    {
                        var sequence=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!;
                        void Rewrite(SourceNormalSequence changed)=>Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{
                            Chain=c.Chain! with{Sequence=changed}}),input));
                        var forward=seat==0?InputBits.Right:InputBits.Left;
                        if(sequence.Push is {} shove)
                        {
                            Rewrite(sequence with{Push=null});
                            Rewrite(sequence with{Push=shove with{Overlap=shove.Overlap^1u}});
                            Rewrite(sequence with{Push=shove with{Left=shove.Left^1u}});
                            Rewrite(sequence with{Push=shove with{Right=shove.Right^1u}});
                            Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                            if(!separation)Reject(()=>sim.Step(s,Edge(forward,forward)));
                            Reject(()=>sim.Step(s,Edge(0,back)));
                        }
                        if(separation)
                        {
                            int backPress=contactCase.BackFrom,release=backPress+contactCase.BackLength;
                            SourceBackRun? expected=t<=backPress?null:new(backPress,t<=release?-1:release,null);
                            Check(sequence.Withdrawal==expected,"independent physical Back edges");
                            if(t==747)Reject(()=>sim.Step(s,Edge(forward,forward)));
                            if(t==backPress || t==backPress+1 || t==release || t==release+1 || t==contactCase.Plan.First)
                            {
                                Rewrite(sequence with{CanGroundSeparation=false});
                                if(expected!=null)
                                {
                                    Rewrite(sequence with{Withdrawal=null});
                                    Rewrite(sequence with{Withdrawal=expected with{Press=backPress-1}});
                                    Rewrite(sequence with{Withdrawal=expected with{Earlier=new(backPress-4,backPress-3,null)}});
                                    Rewrite(sequence with{Withdrawal=expected with{Release=release-1}});
                                    Reject(()=>sim.Step(Alter(s,f=>f.Facing!=priorRoot.Facing?
                                        f with{AirTime=f.AirTime+1}:f),input));
                                }
                            }
                            if(t==backPress+1 || t==backPress+8)Reject(()=>sim.Step(s,Edge(0)));
                            if(t==backPress+2 || t==release+1)Reject(()=>sim.Step(s,Edge(forward,forward)));
                            if(t==release+1 || t==backPress+20 || t==contactCase.Plan.First)
                                Reject(()=>sim.Step(s,Edge(0,forward)));
                            if(t==press+4 || t==release || t==release+1)
                                Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                        }
                        if(t==contactCase.Plan.First)
                        {
                            Rewrite(sequence with{CanPushRecheck=false});
                            Reject(()=>sim.Step(s,Edge(forward)));
                            Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                            foreach(int facing in new[]{1,-1})
                                Reject(()=>sim.Step(Alter(s,f=>f.Facing==facing?f with{AirTime=f.AirTime+1}:f),input));
                        }
                        if(t==freeBefore.End+34 && priorRoot.State==20)
                            Reject(()=>sim.Step(s,Edge(forward)));
                        Check(before.SequenceEqual(BattleCheckpoint.Write(s)),"push rejection changed snapshot");
                    }
                    if(runBrake && (name=="ff-six" || pushRecheck && name=="ff-crowd") && t==679)
                    {
                        // FF expires, seventh scan, early release, hold past
                        // the verified extra update, and a fresh walking tap.
                        foreach(var (first,second,length,stop) in new[]{
                            (679,690,7,689),(682,691,7,690),(682,690,5,695),
                            (682,689,12,700),(682,690,12,701),(685,690,7,685)})
                        {
                            var branch=BattleCheckpoint.Read(before);
                            var sample=contactCase! with{FirstForward=first,RunAt=second,RunUntil=second+length};
                            for(int j=t;j<stop;j++)branch=sim.Step(branch,sample.Keys(j,seat)).State;
                            Reject(()=>sim.Step(branch,sample.Keys(stop,seat)));
                        }
                    }
                    if(runBrake && (name=="ff-four" && t==696 || name=="ff-during" && t==697))
                        Reject(()=>sim.Step(s,Edge(0,back)));
                    if(runBrake && name=="ff-front" && t==747)
                    {
                        Reject(()=>sim.Step(s,Edge(seat==0?InputBits.Right:InputBits.Left)));
                        Check(before.SequenceEqual(BattleCheckpoint.Write(s)),"unbound push published");
                    }
                    if(!runBrake && activeIntercept && name=="ff-four" && t==677)
                    {
                        foreach(var (first,second,length,stop) in new[]{
                            (677,688,8,687),(678,689,7,688),(682,690,7,689),(685,689,7,685),
                            (682,688,7,695),(682,689,6,695),(682,688,9,696),(682,689,11,699)})
                        {
                            var branch=s;
                            var sample=contactCase! with{FirstForward=first,RunAt=second,RunUntil=second+length};
                            for(int j=t;j<stop;j++)branch=sim.Step(branch,sample.Keys(j,seat)).State;
                            Reject(()=>sim.Step(branch,sample.Keys(stop,seat)));
                        }
                    }
                    if(activeIntercept && t==contactCase!.Plan.Start+contactCase.Plan.Steps)
                    {
                        Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                        Check(before.SequenceEqual(BattleCheckpoint.Write(s)),"unproved X published");
                    }
                    if(thirdScan && name=="ff-more" && t==676)
                    {
                        // Expired prefix, later starts, short hold, continuing
                        // through impact and a fresh walk-origin FF.
                        foreach(var (first,second,length,stop) in new[]{
                            (676,687,9,686),(682,688,8,687),(682,689,7,687),
                            (682,687,7,694),(682,687,10,696),(685,687,9,685)})
                        {
                            var branch=s;
                            var sample=contactCase! with{FirstForward=first,RunAt=second,RunUntil=second+length};
                            for(int j=t;j<stop;j++)branch=sim.Step(branch,sample.Keys(j,seat)).State;
                            Reject(()=>sim.Step(branch,sample.Keys(stop,seat)));
                        }
                    }
                    if(thirdScan && name=="ff-more" && t is 745 or 746 or 750)
                    {
                        // A close-to-release X cannot publish an action now
                        // and leave a checkpoint that fails on the next tick.
                        Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                        Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                        Check(before.SequenceEqual(BattleCheckpoint.Write(s)),"rejected X changed the session");
                    }
                    if(thirdScan && t==809)
                    {
                        var choice=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!.Last!;
                        void WrongOrigin(SourceNormalChoice edit)=>Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{
                            Chain=c.Chain! with{Sequence=c.Chain!.Sequence! with{Last=edit}}}),input));
                        if(activeIntercept)WrongOrigin(choice with{State=choice.State==205?200:205});
                        WrongOrigin(choice with{AttackerX=choice.AttackerX^1u});
                        WrongOrigin(choice with{DefenderX=choice.DefenderX^1u});
                        WrongOrigin(choice with{IdleAirTime=choice.IdleAirTime-1});
                        WrongOrigin(choice with{Motion=choice.Motion! with{Time=choice.Motion!.Time-1}});
                        WrongOrigin(choice with{Motion=choice.Motion! with{Forward=choice.Motion!.Forward+1,Time=choice.Motion.Time-1}});
                    }
                    if(thirdScan && t==860 && !missedGround && !emptyReply)
                        Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                    if(walkIntercept && name=="ff-expired" && t==673)
                    {
                        // Native controls. A command completed during the attack,
                        // a continuous hold and late unproved edges stay excluded.
                        foreach(var (first,second,length,stop) in new[]{
                            (673,685,9,673),(681,683,9,683),(682,684,9,684),
                            (684,685,10,685),(682,687,9,686),(682,686,7,693),
                            (682,685,12,696),(674,685,13,697)})
                        {
                            var branch=s;
                            var sample=contactCase! with{FirstForward=first,RunAt=second,RunUntil=second+length};
                            for(int j=t;j<stop;j++)branch=sim.Step(branch,sample.Keys(j,seat)).State;
                            Reject(()=>sim.Step(branch,sample.Keys(stop,seat)));
                        }
                    }
                    if(!thirdScan && runWhiff && name=="ff-wide" && t==674)
                    {
                        // Alter only the two edges. Includes the native
                        // expired, locked, early, joined and missing taps.
                        foreach(var (first,second,stop) in new[]{
                            (674,685,685),(681,683,683),(682,684,684),(683,684,685),
                            (682,-1,685),(682,686,685),(684,686,685),(682,685,695)})
                        {
                            var trial=s;
                            var sample=ContactCase.FarRun(0,first,1,12) with{RunAt=second,RunUntil=second+12};
                            for(int j=t;j<stop;j++)trial=sim.Step(trial,sample.Keys(j,seat)).State;
                            Reject(()=>sim.Step(trial,sample.Keys(stop,seat)));
                        }
                    }
                    if(airBrake)
                    {
                        if(name=="early" && t==616)
                        {
                            // Fork the shared prefix with actual physical keys.
                            // Far 200, a late X, and a hit before 101 are distinct
                            // native routes. Reject at the first unlinked step.
                            foreach(var (plan,cutoff) in new[]{
                                (ContactCase.Catch(0,684,685,694),682),
                                (ContactCase.Catch(9,690,685,694),685),
                                (ContactCase.Catch(12,684,686,695),695)})
                            {
                                var branch=s;
                                for(int j=t;j<cutoff;j++)branch=sim.Step(branch,plan.Keys(j,seat)).State;
                                Reject(()=>sim.Step(branch,plan.Keys(cutoff,seat)));
                            }
                        }
                        if(name=="stop" && t==contactCase!.RunUntil)
                        {
                            // Hold Forward one sample longer. A neutral release
                            // at the source threshold still enters idle 101.
                            var held=sim.Step(s,Edge(0,back)).State;
                            var neutralHit=sim.Step(held,FrameInput.Empty(t+1)).State;
                            Check(neutralHit.Fighter(1-seat).SourceActualNeutralHost!.Root is
                                {State:5000,PreviousState:101,Animation:101,VelocityX:0},"threshold release");
                            var paidOnce=sim.Step(neutralHit,FrameInput.Empty(t+2)).State;
                            Check(paidOnce.Fighter(seat).Power==55 && paidOnce.Fighter(1-seat) is
                                {Power:204,Health:907},"threshold payment");
                        }
                        int delta=t-contactCase!.RunAt;
                        if((activeIntercept?t==695:delta==7) && !(walkIntercept && misses))Reject(()=>sim.Step(s,Edge(0)));
                        if(runBrake && delta==11)Reject(()=>sim.Step(s,Edge(0,back)));
                        if(delta==10)
                        {
                            // A renewed forward edge or a counter-punch can change
                            // the native pre-contact state. Neither is a 101 hit.
                            if((!runBrake || t>contactCase.RunUntil) && (!walkIntercept || !misses && name!="ff-carry"))
                                Reject(()=>sim.Step(s,Edge(0,back)));
                            Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                            Reject(()=>sim.Step(s,Edge(0,InputBits.Down)));
                        }
                    }
                    if(airPush && name=="push")
                    {
                        if(t==683)Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                        if(t==683)Reject(()=>sim.Step(s,Edge(0,back)));
                        if(t==684)Reject(()=>sim.Step(s,Edge(0,back)));
                        if(t==693)
                        {
                            Reject(()=>sim.Step(s,Edge(0,seat==0?InputBits.Right:InputBits.Left)));
                            Reject(()=>sim.Step(s,Edge(0,0)));
                        }
                    }
                    if(airPush && name=="double" && t==694)
                        Reject(()=>sim.Step(s,Edge(0,seat==0?InputBits.Right:InputBits.Left)));
                    if(intercepts && name=="catch")
                    {
                        if(t==616)
                        {
                            // Replay physical controls from the same committed prefix.
                            // Native also hits below the host's retained separation limit.
                            foreach(var (plan,stop) in new[]{
                                (ContactCase.Catch(10,684,685,696),695),
                                (ContactCase.Catch(12,684,684,696),684),
                                (ContactCase.Catch(9,684,686,695,true),695),
                                (ContactCase.Catch(12,684,0,696),684),
                                (ContactCase.Catch(5,684,685,696),682)})
                            {
                                var branch=s;
                                for(int j=t;j<stop;j++)branch=sim.Step(branch,plan.Keys(j,seat)).State;
                                Reject(()=>sim.Step(branch,plan.Keys(stop,seat)));
                            }
                        }
                        if(t==682)Reject(()=>sim.Step(s,Edge(0,seat==0?InputBits.Right:InputBits.Left)));
                        if(t is 681 or 683 or 696)Reject(()=>sim.Step(s,Edge(0,back)));
                        if(t is 688 or 695)Reject(()=>sim.Step(s,Edge(0,0)));
                        if(t==696)Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                    }
                    if(airReplies && name=="first")
                    {
                        if(t==665)
                        {
                            // A delayed pursuit whiffs. The same X now sees
                            // the retreat or its landing, never a paid 5040.
                            var miss=contactCase! with{PeerPress=672,AirButton=-1};
                            var branch=BattleCheckpoint.Read(before);
                            for(int j=t;j<=684;j++)
                            {
                                if(j is 666 or 684)
                                {
                                    var rootBefore=branch.Fighter(seat).SourceActualNeutralHost!.Root;
                                    Check(rootBefore.State==(j==666?105:106) && rootBefore.Pursuit?.Hit==null,
                                        "retreat without an air hit");
                                    var key=(miss with{AirButton=j}).Keys(j,seat);
                                    Reject(()=>sim.Step(branch,key));
                                }
                                if(j<684)branch=sim.Step(branch,miss.Keys(j,seat)).State;
                            }
                        }
                        if(t is 666 or 683 or 685 or 689 or 698)Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                        if(t==684)
                        {
                            var noReply=s;
                            for(int j=t;j<704;j++)noReply=sim.Step(noReply,FrameInput.Empty(j)).State;
                            Check(noReply.Fighter(seat).SourceActualNeutralHost!.Root.State==52,"late button setup");
                            Reject(()=>sim.Step(noReply,new(704,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0)));
                        }
                    }
                    if(name=="delay" && t==628)Reject(()=>sim.Step(s,Edge(0,back)));
                    if(name=="close" && t is 683 or 684)Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                    if(name=="close" && t==683)Reject(()=>sim.Step(s,Edge(seat==0?InputBits.Right:InputBits.Left)));
                }
                if(name=="held" && t==621)Reject(()=>sim.Step(s,Edge(0,back)));
                if(name=="held" && t==662)
                {
                    var singleBack=s;
                    for(int i=t;i<665;i++)singleBack=sim.Step(singleBack,FrameInput.Empty(i)).State;
                    Reject(()=>sim.Step(singleBack,Keys(name,665,seat)));
                }
                if(priorRoot.Pursuit is {Press:>=0} attack)
                {
                    void Change(SourcePursuit? edit)=>Reject(()=>sim.Step(Alter(s,f=>f with{Pursuit=edit}),input));
                    if(intercepts && attack.Run is {} sprint)
                    {
                        void Replace(SourceReplyRun? value)=>Change(attack with{Run=value});
                        if(runWhiff && sprint.Far is {} buffer)
                        {
                            if(activeIntercept && (t==sprint.Second+1 || t is 696 or 698 or 702 or 800))
                            {
                                if(runBrake)
                                {
                                    Replace(sprint with{Far=buffer with{ActiveTick=buffer.ActiveTick==3?2:3}});
                                    Replace(sprint with{Far=buffer with{ActiveTick=4}});
                                    Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                        Sequence=c.Chain!.Sequence! with{CanRunBrake=false}}}),input));
                                }
                                Replace(sprint with{Far=buffer with{ActiveTick=buffer.ActiveTick==1?2:1}});
                                Replace(sprint with{Second=sprint.Second-1});
                                Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                    Sequence=c.Chain!.Sequence! with{CanActiveIntercept=false}}}),input));
                                if(sprint.Body is {} pose)
                                {
                                    Replace(sprint with{Body=pose with{X=pose.X^1u}});
                                    Replace(sprint with{Body=pose with{Time=pose.Time+1}});
                                }
                            }
                            if(t==sprint.First+1 || t==sprint.Second+1 || t==800)
                            {
                                if(walkIntercept)
                                {
                                    if(thirdScan)
                                    {
                                        Replace(sprint with{Far=buffer with{LateStart=!buffer.LateStart}});
                                        Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                            Sequence=c.Chain!.Sequence! with{CanThirdScan=false}}}),input));
                                    }
                                    Replace(sprint with{Far=buffer with{Walking=!buffer.Walking}});
                                    Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                        Sequence=c.Chain!.Sequence! with{CanWalkIntercept=false}}}),input));
                                }
                                Replace(sprint with{Far=null});
                                Replace(sprint with{Far=buffer with{Clock=buffer.Clock with{Timer=buffer.Clock.Timer+1}}});
                                Replace(sprint with{Far=buffer with{FirstHold=buffer.FirstHold with{Frame=buffer.FirstHold.Frame-1}}});
                                Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                    Sequence=c.Chain!.Sequence! with{CanRunWhiff=false}}}),input));
                            }
                            if(walkIntercept && buffer.Walking && buffer.Returned<0)
                            {
                                Replace(sprint with{Far=buffer with{Returned=t-1}});
                                Replace(sprint with{Far=buffer with{Clock=buffer.Clock with{Pending=buffer.Clock.Pending<0?sprint.Second:-1}}});
                                Reject(()=>sim.Step(Alter(s,f=>f.State==20?f with{AirTime=f.AirTime+1}:f),input));
                                Reject(()=>sim.Step(Alter(s,f=>f.State==20?f with{PositionX=f.PositionX^1u}:f),input));
                                Reject(()=>sim.Step(Alter(s,f=>f.State==20?f with{VelocityX=f.VelocityX^1u}:f),input));
                                Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                                Reject(()=>sim.Step(s,Edge(0,seat==0?InputBits.Right:InputBits.Left)));
                            }
                            if(sprint.Body is {State:101} braking)
                            {
                                Replace(sprint with{Body=braking with{AirTime=braking.AirTime-1}});
                                Replace(sprint with{Body=braking with{Vx=1u}});
                                Replace(sprint with{Far=buffer with{Returned=t-1}});
                                Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                                Reject(()=>sim.Step(s,Edge(0,back)));
                            }
                            if(buffer.Returned==t-1 && t>sprint.Second)
                                Replace(sprint with{Far=buffer with{Returned=-1}});
                        }
                        if(airBrake && sprint.Release is {} released &&
                            (t==released.Frame+1 || t==sprint.Impact?.Boundary.Frame+1 || t==800))
                        {
                            Replace(sprint with{Release=null});
                            Replace(sprint with{Release=released with{Frame=released.Frame-1}});
                            Replace(sprint with{Release=released with{BackFrom=-2}});
                            Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                Sequence=c.Chain!.Sequence! with{CanAirBrake=false}}}),input));
                        }
                        if(airPush && sprint.Push is {} shove && (t==shove.Frame+1 || t==735 || t==800))
                        {
                            void Distort(SourceAirPush? value)=>Replace(sprint with{Push=value});
                            Distort(null);
                            Distort(shove with{Frame=shove.Frame+1});
                            Distort(shove with{GroundHurt=shove.GroundHurt+1});
                            Distort(shove with{AirElement=shove.AirElement+1});
                            Distort(shove with{Before=shove.Before with{Left=shove.Before.Left^1u}});
                            Distort(shove with{Before=shove.Before with{Right=shove.Before.Right^1u}});
                            Distort(shove with{Before=shove.Before with{Overlap=shove.Before.Overlap^1u}});
                            if(shove.Previous!=null)Distort(shove with{Previous=null});
                            Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                                Sequence=c.Chain!.Sequence! with{CanAirPush=false}}}),input));
                        }
                        if(t==sprint.First+1 || t==sprint.Second+1)
                        {
                            Replace(null);
                            Replace(sprint with{First=sprint.First-1});
                            Replace(sprint with{Second=sprint.Second+1});
                        }
                        if(sprint.Impact is {} strike && (strike.Boundary.Frame+1==t ||
                            strike.Boundary.Frame+2==t || strike.Returned+1==t || t==800))
                        {
                            void Corrupt(SourceReplyImpact value)=>Replace(sprint with{Impact=value});
                            Replace(sprint with{Body=sprint.Body! with{X=sprint.Body.X^1u}});
                            Replace(sprint with{Back=sprint.Back+1});
                            if(walkIntercept)Corrupt(strike with{HitBeforeBrake=!strike.HitBeforeBrake});
                            Corrupt(strike with{Age=strike.Age+1});
                            Corrupt(strike with{Damage=strike.Damage+1});
                            Corrupt(strike with{Give=strike.Give+1});
                            Corrupt(strike with{Gain=strike.Gain+1});
                            Corrupt(strike with{Pause=strike.Pause+1});
                            Corrupt(strike with{Boundary=strike.Boundary with{HurtBox=99}});
                            Corrupt(strike with{Boundary=strike.Boundary with{OverlapX=strike.Boundary.OverlapX+1}});
                            Corrupt(strike with{Returned=strike.Returned+1});
                            if(strike.Ground is {} hitClock)Corrupt(strike with{Ground=hitClock with{Shake=hitClock.Shake+1}});
                            if(strike.Guard is {} guardClock)Corrupt(strike with{Guard=guardClock with{Hit=guardClock.Hit+1}});
                        }
                    }
                    if(t==attack.Press+1)
                    {
                        Change(null);
                        Change(attack with{Press=t});
                        if(attack.Choice is {} sample)
                        {
                            Change(attack with{Choice=null});
                            Change(attack with{Choice=sample with{State=sample.State==201?200:201}});
                            Change(attack with{Choice=sample with{TargetX=sample.TargetX^1u}});
                            Change(attack with{Choice=sample with{TargetState=0}});
                            Change(attack with{Choice=sample with{Front=sample.Front+1}});
                            Change(attack with{Choice=sample with{Site=sample.Site+1}});
                            Change(attack with{Choice=sample with{Distance=sample.Distance+1}});
                        }
                        Change(attack with{Edge=attack.Edge! with{VelocityX=1}});
                        Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                    }
                    if(attack.Hit is {Reply:{} move} paidAir &&
                       (t==move.Press+1 || paidAir.Pose is {State:52,Time:1} || t==contactCase!.Plan.Start))
                    {
                        void ForgeReply(SourceAirReply? replacement)=>Change(attack with{Hit=paidAir with{Reply=replacement}});
                        ForgeReply(null);
                        ForgeReply(move with{Press=t});
                        ForgeReply(move with{Age=move.Age+1});
                        ForgeReply(move with{Site=move.Site+1});
                        ForgeReply(move with{Y=move.Y^1u});
                        ForgeReply(move with{Vy=move.Vy^1u});
                        if(move.Attack is {} armedReply)
                        {
                            ForgeReply(move with{Attack=null});
                            ForgeReply(move with{Attack=armedReply with{HitDefSite=armedReply.HitDefSite+1}});
                            ForgeReply(move with{Attack=armedReply with{ActivatedFrame=t}});
                        }
                    }
                    if(attack.Drive is {} drive && t is 706 or 707 or 708)
                    {
                        Change(attack with{Drive=drive with{Press=attack.Press}});
                        Change(attack with{Drive=drive with{Release=t}});
                        Change(attack with{Drive=drive with{Walk=t}});
                    }
                    if(attack.Hit is {} hit && (t==hit.Boundary.Frame+1 || t==hit.Boundary.Frame+2 ||
                       hit.Pose is {State:52,Time:1} || t==contactCase!.Plan.Start))
                    {
                        Change(attack with{Hit=null});
                        Change(attack with{Hit=hit with{Pose=hit.Pose with{Vy=hit.Pose.Vy^1u}}});
                        Change(attack with{Hit=hit with{Interrupted=hit.Interrupted with{Y=0}}});
                        Change(attack with{Hit=hit with{Boundary=hit.Boundary with{Frame=hit.Boundary.Frame+1}}});
                        Change(attack with{Hit=hit with{Damage=hit.Damage+1}});
                        Change(attack with{Hit=hit with{Give=hit.Give+1}});
                    }
                }
            }
            if(t==red)
            {
                Forge(null);
                Forge(freeBefore with{Clock=freeBefore.Clock with{Frame=t}});
                Forge(freeBefore with{LastBack=freeBefore.LastBack-1});
                if(!pursuit || t==616)Reject(()=>sim.Step(s,Edge(0,InputBits.LightPunch)));
                Reject(()=>sim.Step(s,Edge(back|InputBits.LightPunch)));
                Reject(()=>sim.Step(s,Edge(back|InputBits.Down)));
            }
            if(freeBefore.Dash is {} dash && (t==dash.Press+4 || t==dash.Land+1))
            {
                Forge(freeBefore with{Dash=dash with{Lift=dash.Press}});
                Forge(freeBefore with{Dash=dash with{Land=dash.Land+1}});
                Forge(freeBefore with{Dash=dash with{Press=dash.Press+1}});
                Forge(freeBefore with{Runs=freeBefore.Runs! with{Press=dash.Press-1}});
                Reject(()=>sim.Step(s,Edge(InputBits.LightPunch)));
                Reject(()=>sim.Step(s,Edge(seat==0?InputBits.Right:InputBits.Left)));
                if(!freeBefore.Clock.Held)Reject(()=>sim.Step(s,Edge(back)));
            }
            if(name=="held" && t==contactCase!.Backs.Last().To)Reject(()=>sim.Step(s,Edge(back)));
            if(t==contactCase!.Plan.Start)
            {
                Forge(freeBefore with{End=t-1});
                if(freeBefore.First is {} jump)Forge(freeBefore with{First=jump with{Lift=jump.Lift+1}});
                if(freeBefore.Second!=null)
                {
                    Forge(freeBefore with{Second=freeBefore.First});
                    Forge(freeBefore with{First=null});
                    Reject(()=>sim.Step(s,Edge(back)));
                }
            }
            if(t==contactCase.Plan.Start+1)Reject(()=>sim.Step(s,Edge(back)));
        }
        if(!lows && t==press-1)
        {
            // Two steps do not establish this release.
            Reject(()=>sim.Step(s,Keys(name,press,seat) with{Frame=t}));
        }
        if(t==press)
        {
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.LightPunch)));
            Reject(()=>sim.Step(s,new(t,InputBits.Down,InputBits.Down)));
        }
        if(!lows && (t==press+1 || t==press+16))
        {
            Reject(()=>sim.Step(s,new(t,InputBits.Down,0)));
            Reject(()=>sim.Step(s,new(t,0,InputBits.LightPunch)));
        }
        if(lows && t is >=589 and <=605)
        {
            FrameInput LowInput(InputBits k=0,InputBits peer=0)=>new(t,seat==0?k:peer,seat==0?peer:k);
            var back=seat==0?InputBits.Left:InputBits.Right;
            if(t==589)Reject(()=>sim.Step(s,LowInput(peer:InputBits.Down|InputBits.LightPunch)));
            if(t==590)
                foreach(var key in new[]{InputBits.None,InputBits.LightPunch,InputBits.Down})
                    Reject(()=>sim.Step(s,LowInput(peer:key)));
            if(t==591 || t==596 && !changes)
                foreach(var key in new[]{back,InputBits.Down,InputBits.LightPunch})
                    if(!standing || key!=back)Reject(()=>sim.Step(s,LowInput(key)));
            if(standing && t==603 && name=="lift-edge")Reject(()=>sim.Step(s,LowInput(back|InputBits.Down)));
            if(standing && !contactRelease && t==605)
            {
                Reject(()=>sim.Step(s,LowInput(InputBits.Down)));
                if(reply!.BackUp<t)Reject(()=>sim.Step(s,LowInput(back)));
            }
            if(contactCase!=null)
            {
                if(retake && !neutral)
                {
                    if(name=="expired" && t is 601 or 602 || name=="held" && t==602 ||
                       name=="outside" && t==603 || name=="tap" && t==605)
                        Reject(()=>sim.Step(s,LowInput(back)));
                    if(name=="keep" && t==601)
                    {
                        var lifted=sim.Step(s,LowInput()).State;
                        Reject(()=>sim.Step(lifted,LowInput(back) with{Frame=t+1}));
                    }
                }
                if(guardStart)
                {
                    if(t==601 && name=="edge" || t==602 && name=="impact" ||
                       t==594 && name is "after" or "none" || t==593 && name=="miss" && !fullControl)
                        Reject(()=>sim.Step(s,LowInput(back)));
                    if(t==592 && contactCase.Start!=591)Reject(()=>sim.Step(s,LowInput(InputBits.LightPunch)));
                }
                if(!guardStart && t==591 && !contactCase.Before)Reject(()=>sim.Step(s,LowInput()));
                if(t==591 && contactCase.Before)Reject(()=>sim.Step(s,LowInput(back)));
                if(t==592)Reject(()=>sim.Step(s,LowInput(back|InputBits.Down)));
                if(!walks && t is 601 or 602 && name=="renew")Reject(()=>sim.Step(s,LowInput(back)));
                if(t==605 && name=="after")Reject(()=>sim.Step(s,LowInput(back)));
                if(t==605 && contactCase.Before)Reject(()=>sim.Step(s,LowInput(InputBits.LightPunch)));
            }
            if(!contactRelease && t==592 && (changes || LowCase.All[name].Hold>0))Reject(()=>sim.Step(s,LowInput()));
            if(t==605 && name=="shake")Reject(()=>sim.Step(s,LowInput(back|InputBits.Down)));
        }
        if(walks && t is >=602 and <=619)
        {
            var back=seat==0?InputBits.Left:InputBits.Right;
            FrameInput Change(InputBits key)=>new(t,seat==0?key:0,seat==0?0:key);
            if(name=="nested" && t==609 || !neutral && name=="late" && t==619 || name=="reply" && t==602)
                Reject(()=>sim.Step(s,Change(back)));
            if(name=="direct" && t==611)
            {
                var wait=sim.Step(s,Change(InputBits.None)).State;
                Reject(()=>sim.Step(wait,Change(back) with{Frame=t+1}));
            }
            if(fullControl && name=="button" && t==605)
            {
                // Replay the two native controls only through the true
                // release into State 0. The same BB from idle needs its own
                // owner of direction history and possibly braking velocity.
                foreach(bool brake in new[]{false,true})
                {
                    var wait=BattleCheckpoint.Read(before);
                    int decision=brake?613:616;
                    for(int i=t;i<decision;i++)
                    {
                        bool held=brake?i==611:i is 606 or 607;
                        wait=sim.Step(wait,Change(held?back:0) with{Frame=i}).State;
                    }
                    var idle=wait.Fighter(seat).SourceActualNeutralHost!.Root;
                    Check(idle.State==0 && idle.PreviousState==(brake?20:140) &&
                        (idle.VelocityX!=0)==brake,"idle prefix before unsupported BB");
                    Reject(()=>sim.Step(wait,Change(back) with{Frame=decision}));
                }
            }
            if(fullControl && t==615 && name=="end")
            {
                // 140's terminal body is preemptible. Waiting here moves
                // into idle, whose new directional command is not linked.
                var wait=sim.Step(s,Change(InputBits.None)).State;
                Check(wait.Fighter(seat).SourceActualNeutralHost!.Root.State==0,"guard not released");
                Reject(()=>sim.Step(wait,Change(back) with{Frame=t+1}));
            }
            if(t is >=609 and <=611 || fullControl && t is >=612 and <=615)
            {
                Reject(()=>sim.Step(s,Change(back|InputBits.LightPunch)));
                Reject(()=>sim.Step(s,Change(back|InputBits.Down)));
                Reject(()=>sim.Step(s,Change(InputBits.LightKick)));
            }
        }
        if(reply!=null && t is >=608 and <=612)
        {
            var back=seat==0?InputBits.Left:InputBits.Right;
            FrameInput Defend(InputBits key)=>new(t,seat==0?key:0,seat==0?0:key);
            foreach(var key in new[]{InputBits.LightKick,InputBits.LightPunch|back,InputBits.LightPunch|InputBits.Down})
                Reject(()=>sim.Step(s,Defend(key)));
            if(t==608 || t>reply.Press)Reject(()=>sim.Step(s,Defend(InputBits.LightPunch)));
            if(!standing && t is 608 or 609)Reject(()=>sim.Step(s,FrameInput.Empty(t)));
        }
        if(!reversals && changes && t is >=593 and <=620)
        {
            var back=seat==0?InputBits.Left:InputBits.Right;
            FrameInput Defend(InputBits key)=>new(t,seat==0?key:0,seat==0?0:key);
            if(t is 596 or 609 or 610)
            {
                // Includes a native non-cancel and a real late cancel for
                // which this program does not own the second selection.
                Reject(()=>sim.Step(s,Defend(InputBits.LightPunch)));
                Reject(()=>sim.Step(s,Defend(InputBits.Down|(seat==0?InputBits.Right:InputBits.Left))));
            }
            if(t==598 && name=="renew") // both released, no continuous Down proof
                Reject(()=>sim.Step(s,Defend(InputBits.Down|back)));
            if(t==606 && name=="slide-toggle")Reject(()=>sim.Step(s,Defend(back)));
            if(t==608 && name=="short") // would repeat Back a second time
                Reject(()=>sim.Step(s,Defend(InputBits.Down|back)));
            if(t==610 && name=="shake-toggle") // would repeat Down a second time
                Reject(()=>sim.Step(s,Defend(InputBits.Down)));
            if(t==611 && name=="keep-down")
            {
                Reject(()=>sim.Step(s,Defend(InputBits.None)));
                Reject(()=>sim.Step(s,Defend(InputBits.Down|back)));
            }
            if(t==611 && name=="keep-back")Reject(()=>sim.Step(s,Defend(back)));
            if(t==619 && name=="long-retreat")Reject(()=>sim.Step(s,Defend(back)));
            if(t==613 && name is "retreat" or "long-retreat")
            {
                Reject(()=>sim.Step(s,Defend(InputBits.Down|back)));
                Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                    Sequence=c.Chain!.Sequence! with{Launch=CrouchCase.MoveStart(c.Chain.Sequence.Launch!)}}}),input));
            }
        }
        if(lows && !reversals && name=="held" && t is 611 or 615 or 620)
        {
            var back=seat==0?InputBits.Left:InputBits.Right;
            foreach(var key in new[]{back,InputBits.Down,InputBits.LightPunch})
                Reject(()=>sim.Step(s,new(t,seat==0?key:0,seat==0?0:key)));
            if(t<=615)Reject(()=>sim.Step(s,FrameInput.Empty(t)));
        }
        // A whiff retires before the post-shake sample. Mutate the last
        // live cursor on that route, and the first slide cursor otherwise.
        if(fullControl && contactCase!.Again>0 && t==contactCase.Again+1 ||
           walks && contactCase!.Double>0 && (fullControl?t==contactCase.Double+6 || t==contactCase.Double+20:t is 616 or 631) || (contactCase?.Miss==true ? t is 593 or 597 or 603 :
           lows ? reversals && t is 611 or 612 || changes && t==610 || t==593 || t==(name=="outside"?603:604) : t==press+18 || t==press+31))
        {
            void Corrupt(Func<SourceLaunch,SourceLaunch> edit)
            {
                Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                    Sequence=c.Chain!.Sequence! with{Launch=edit(c.Chain!.Sequence!.Launch!)}}}),input));
            }
            Corrupt(q=>q with{Route=q.Route! with{ActiveDamage=q.Route.ActiveDamage+1}});
            Corrupt(q=>q with{Vy=q.Vy^1});
            // Recompute both integrity checks. Source clocks, geometry and
            // damage must independently reject the internally consistent edit.
            SourceLaunch Reseal(SourceLaunch q)
            {
                var bare=q with{Route=q.Route! with{Seal=null}};
                var stamp=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(bare)));
                return bare with{Route=bare.Route! with{Seal=stamp}};
            }
            Corrupt(q=>Reseal(q with{Route=q.Route! with{ActiveDamage=q.Route.ActiveDamage+1}}));
            if(lows)
            {
                var sample=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!.Launch!;
                if(contactCase!=null)
                {
                    var observed=sample.Route!.GuardSample!;
                    void Wrong(SourceGuardSample changed)=>Corrupt(q=>Reseal(q with{
                        Route=q.Route! with{GuardSample=changed}}));
                    Wrong(observed with{ActionGuard=!observed.ActionGuard});
                    Wrong(observed with{UpdatedGuard=!observed.UpdatedGuard});
                    Wrong(observed with{Previous=observed.Previous+1});
                    Wrong(observed with{Animation=observed.Animation+1});
                    Wrong(observed with{Back=!observed.Back});
                    if(guardStart)
                    {
                        Wrong(observed with{AirTime=observed.AirTime+1});
                        Wrong(observed with{State=observed.State==120?130:120});
                        Corrupt(q=>Reseal(q with{Route=q.Route! with{BackAfterHit=!q.Route.BackAfterHit}}));
                        Corrupt(q=>Reseal(q with{Route=q.Route! with{GuardStart=q.Route.GuardStart==591?592:591}}));
                        if(sample.Route.Guard is {ActiveTicks:0} g)
                            Corrupt(q=>Reseal(q with{Route=q.Route! with{Guard=g with{
                                Reaction=g.Reaction with{Animation=g.Reaction.Animation==120?130:120}}}}));
                    }
                    Corrupt(q=>Reseal(q with{Route=q.Route! with{BackStep=!q.Route.BackStep}}));
                    if(retake)
                    {
                        void Replace(SourceDoubleTapClock? timer)=>Corrupt(q=>Reseal(q with{
                            Route=q.Route! with{BackClock=timer}}));
                        if(sample.Route.BackClock is {} clock)
                        {
                            Replace(null);
                            Replace(clock with{Frame=clock.Frame-1});
                            Replace(clock with{Timer=clock.Timer+1});
                            Replace(clock with{Pending=clock.Pending<0?clock.Frame:-1});
                            Replace(clock with{Window=clock.Window+1});
                            Replace(clock with{Held=!clock.Held});
                        }
                        else Replace(SourceDoubleTapClock.Begin(10,592));
                    }
                    if(fullControl && sample.Route.Exit is {Renewed:{} renewal} exit)
                    {
                        void ChangeWalk(SourceGuardExit changed)=>Corrupt(q=>Reseal(q with{Route=q.Route! with{Exit=changed}}));
                        ChangeWalk(exit with{Walk=exit.Walk-1});
                        ChangeWalk(exit with{Renewed=null});
                        ChangeWalk(exit with{Renewed=renewal with{Lift=renewal.Press}});
                    }
                    if(walks && sample.Route.Dash is {} dash)
                    {
                        void BadDash(SourceGuardDash? edited)=>Corrupt(q=>Reseal(q with{
                            Route=q.Route! with{Dash=edited}}));
                        BadDash(null);
                        BadDash(dash with{Y=dash.Y^1});
                        BadDash(dash with{Vy=dash.Vy^1});
                        // At floor height an invented landing also violates
                        // FighterState's generic airborne invariant. Check the
                        // source landing clock in flight and after touchdown.
                        if(t>=616)BadDash(dash with{Land=dash.Land+1});
                        BadDash(dash with{Lift=dash.Press});
                        BadDash(dash with{Press=dash.Press+1});
                    }
                    if(sample.Route.BackGap is {} gap)
                        Corrupt(q=>Reseal(q with{Route=q.Route! with{BackGap=gap with{
                            Press=retake?q.Route.GuardStart+10:gap.Lift+9}}}));
                }
                if(reversals && sample.Route?.Reversal is {} w)
                {
                    void Bad(SourceGuardReversal swap)=>Corrupt(q=>Reseal(q with{Route=q.Route! with{Reversal=swap}}));
                    Bad(w with{PreviousControl=!w.PreviousControl});
                    Bad(w with{GotHit=!w.GotHit});
                    Bad(w with{NestedReads=w.NestedReads+1});
                    Bad(w with{DirectReads=w.DirectReads+1});
                    Bad(w with{Return=w.Return+1});
                    if(standing)Bad(w with{LockedDistance=(w.LockedDistance??0)+1});
                    Bad(w with{BodyDistance=(w.BodyDistance??0)+1});
                    Bad(w with{Origin=(w.Origin??0)^1});
                }
                if(sample.First is {} paidLow)
                {
                    Corrupt(q=>Reseal(q with{First=paidLow with{Paid=!paidLow.Paid}}));
                    Corrupt(q=>Reseal(q with{First=paidLow with{Boundary=paidLow.Boundary with{OverlapY=0}}}));
                    Corrupt(q=>Reseal(q with{First=paidLow with{AttackPower=paidLow.AttackPower+1}}));
                    Corrupt(q=>Reseal(q with{First=null}));
                }
                if(sample.Route!.Guard is {} impact)
                {
                    Corrupt(q=>Reseal(q with{Route=q.Route! with{Guard=impact with{ActiveTicks=impact.ActiveTicks+1}}}));
                    Corrupt(q=>Reseal(q with{Route=q.Route! with{Raised=592}}));
                    if(changes && t==610)
                    {
                        Corrupt(q=>Reseal(q with{Route=q.Route! with{BackGap=new(602,602)}}));
                        Corrupt(q=>Reseal(q with{Route=q.Route! with{DownGap=new(600,611)}}));
                        if(sample.Route.DownGap is {Lift:<=603,Press:>603})
                            Corrupt(q=>Reseal(q with{Route=q.Route! with{DownGap=null}}));
                        if(!walks && name=="renew")
                            Corrupt(q=>Reseal(q with{Route=q.Route! with{BackGap=new(605,607)}}));
                    }
                }
            }
            else if(s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!.Launch!.Second!=null)
            {
                Corrupt(q=>q with{Second=q.Second! with{Paid=!q.Second.Paid}});
                Corrupt(q=>q with{Second=q.Second! with{Damage=q.Second.Damage+1}});
                Corrupt(q=>Reseal(q with{Second=q.Second! with{Boundary=q.Second.Boundary with{OverlapY=0}}}));
                Corrupt(q=>Reseal(q with{Second=q.Second! with{AttackerX=q.Second.AttackerX^1}}));
            }
        }
        if(exits && !lows && t is 591 or 635 or 641 or 642 or 646 or 756)
        {
            FrameInput Receiver(InputBits k)=>new(t,seat==0?k:0,seat==0?0:k);
            var back=seat==0?InputBits.Left:InputBits.Right;
            var forward=seat==0?InputBits.Right:InputBits.Left;
            if(t is 591 or 635)
            {
                foreach(var bad in new[]{InputBits.Down,back,InputBits.None})
                    Reject(()=>sim.Step(s,Receiver(bad)));
            }
            var host=s.Fighter(seat).SourceActualNeutralHost!;
            if(host.PublicRound!.Cast!.Chain!.Sequence!.Launch?.Route?.Exit!=null)
            {
                Reject(()=>sim.Step(s,Receiver(InputBits.LightPunch)));
                Reject(()=>sim.Step(s,Receiver(InputBits.Down|forward)));
                if(t==756 && name=="long")Reject(()=>sim.Step(s,Receiver(back)));
                if(t==646 && name is "back-up" or "down-up" or "together")
                    Reject(()=>sim.Step(s,Receiver(back|InputBits.Down)));
                Reject(()=>sim.Step(Alter(s,f=>f.Facing==host.Root.Facing?f with{AirTime=f.AirTime+1}:f),input));
                Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                    Sequence=c.Chain!.Sequence! with{Launch=CrouchCase.MoveStart(c.Chain.Sequence.Launch!)}}}),input));
            }
        }
        if(guardStart && t is 594 or 604 && priorRoot.State is 150 or 151 or 5000 or 5001)
            Reject(()=>sim.Step(Alter(s,f=>f.Facing==priorRoot.Facing?f with{PreviousState=f.PreviousState+1}:f),input));
        if(fullControl && reply!=null && t==reply.Press+1)
        {
            var seq=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!;
            var selected=seq.Last!;
            Check(selected.Frame==reply.Press && selected.Earlier is {State:205,Earlier:null} &&
                selected.IdleAirTime==reply.Press-612+1,"one reply and original peer clock");
            void Edited(SourceNormalChoice change)=>Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{
                Chain=c.Chain! with{Sequence=seq with{Last=change}}}),input));
            Edited(selected with{IdleAirTime=selected.IdleAirTime+1});
            Edited(selected with{Earlier=selected});
        }
        if(reply is {Lands:true} && t==reply.Press+3)
        {
            // An ordinary hit is pending. Marking it paid here would
            // suppress the receiver's first damage and energy transfer.
            Reject(()=>sim.Step(Alter(s,f=>f.Hit is {} hit?f with{Hit=hit with{Paid=true}}:f),input));
            Reject(()=>sim.Step(Alter(s,f=>f.Hit is {} hit?f with{Hit=hit with{Damage=hit.Damage+1}}:f),input));
        }
        if(reversals && t==800)
        {
            Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                Sequence=c.Chain!.Sequence! with{CanReverse=false}}}),input));
            if(fullControl)Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                Sequence=c.Chain!.Sequence! with{CanGuardMotion=false}}}),input));
            if(walks)Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                Sequence=c.Chain!.Sequence! with{CanGuardWalk=false}}}),input));
            if(retake)Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                Sequence=c.Chain!.Sequence! with{CanGuardRetake=false}}}),input));
            if(guardStart)Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                Sequence=c.Chain!.Sequence! with{CanGuardStart=false}}}),input));
            if(contactRelease)Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                Sequence=c.Chain!.Sequence! with{CanContactRelease=false}}}),input));
            if(standing)Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                Sequence=c.Chain!.Sequence! with{CanStandReverse=false}}}),input));
        }
        if(t==800)
        {
            Reject(()=>sim.Step(Alter(s,f=>f with{CompletedLaunch=null}),input));
            Reject(()=>sim.Step(Alter(s,f=>f with{CompletedLaunch=f.CompletedLaunch! with{EntryGain=lows?1:0}}),input));
        }
        if(t==930 && !(thirdScan && paid<5) && (airHit || name is "stand" or "both" || reply is {Lands:true}))
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,0))); // seventh contact
        live.StepExact(1,_=>input);
        var result=live.LastCommittedStep!;
        Check(live.CurrentState==result.State && live.Scheduler.TotalSteps==t+1,"commit");
        var replay=frozen.Step(BattleCheckpoint.Read(before),input);
        var requests=result.PublicOpeningRequests!;
        var after=BattleCheckpoint.Write(result.State);
        Check(after.SequenceEqual(BattleCheckpoint.Write(replay.State)) &&
            result.Events.SequenceEqual(replay.Events) && requests.SequenceEqual(replay.PublicOpeningRequests!) &&
            BattleCheckpoint.Write(s).SequenceEqual(before),"replay");
        digest.AppendData(after);
        s=result.State;
        var data=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        var current=data.Chain!.Sequence!.Launch;
        var q=current??s.Fighter(seat).SourceActualNeutralHost!.Root.CompletedLaunch;
        if(closePursuit && t>=contactCase!.PeerPress && t<720)
        {
            var me=s.Fighter(seat).SourceActualNeutralHost!;
            var peer=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
            var chase=peer.Pursuit!;
            var sample=chase.Choice!;
            int id=57-seat;
            if(t==chase.Press)
            {
                var range=$"{id}/{sample.TargetState}/{(sample.TargetState==105?4:1)}/{peer.PositionX:x8}/{sample.TargetX:x8}/18/{sample.Front}/{sample.Distance}";
                Check(ranges[t].SequenceEqual([range]) && chosen[t].Contains($"{id}/{sample.State}/171") &&
                    peer.State==sample.State && requests.Count(x=>x.Kind=="start" && x.Seat==1-seat &&
                    x.State==sample.State && x.Site==sample.Site)==1,"ordered X sample "+range);
            }
            bool near=sample.State==201;
            int site=near?1143:1101;
            if(t==chase.Press+2)
            {
                var offsets=near?"-5/-80":"0/-73";
                Check(armed[t].SequenceEqual([$"{id}/23/7/1/5/{offsets}/10/10"]) &&
                    peer.Attack is {HitDefActive:true} active && active.ActivatedFrame==t && active.HitDefSite==site &&
                    requests.Count(x=>x.Kind=="hitdef" && x.State==sample.State && x.Site==site)==1,"armed near/far");
                Check((chase.Hit!=null)==airHit && (!airHit || requests.Any(x=>x.State==sample.State &&
                    x.Site==site && x.Aux is {Kind:"hit-spark"} spark && $"{spark.B}/{spark.C}"==offsets)),
                    "air overlap, guard or spark");
            }
            if(t==chase.Press+3 && airHit)
                Check(result.Events.Single(e=>e.Type==BattleEventType.Hit).MoveId=="source-state-"+sample.State,
                    "air payment owner");
            if(airReplies && t>=contactCase.AirButton)
            {
                var action=chase.Hit!.Reply!;
                var received=chase.Run?.Impact;
                int age=t-action.Press-(received==null?0:Math.Min(received.Age,received.Pause));
                bool stopped=priorRoot.ContactFreeze>0;
                int ownerId=56+seat;
                Check(action.Press==contactCase.AirButton && action.Site==1240 &&
                    me.Punch!.LastPressFrame==action.Press && me.Punch.Held==(age==0),"air reply press");
                if(age==0)
                {
                    bool nested=priorRoot.State==5030;
                    Check(priorRoot.State is 5030 or 5040 &&
                        nest[t].Contains($"{ownerId}/5040/0/true/true/true/0/0/1/true/false")==nested &&
                        late[t].Contains(nested?$"{ownerId}/5040/5030/0/5040/true":$"{ownerId}/600/5040/0/600/false") &&
                        chosen[t].Contains($"{ownerId}/600/41"),"recovery slot");
                }
                if(intercepts && chase.Run is {} running)
                {
                    if(runWhiff)
                    {
                        var prefix=running.Far!;
                        if(t==contactCase.AirButton)
                            Check(pre[t].Contains($"{id}/200/0/10/200/false") &&
                                body[t].Contains($"{id}/200/0/10/200/false") &&
                                late[t].Contains($"{id}/0/200/0/0/true") &&
                                peer is {State:0,PreviousState:200,Time:1} && running.Second<0,"far return after -1");
                        if(thirdScan && t>contactCase.AirButton && t<contactCase.RunAt)
                            Check(peer.State==0 && peer.Time==t-contactCase.AirButton+1 &&
                                running.Second<0 && prefix.Clock.Pending==running.First && !prefix.LateStart &&
                                prefix.Clock.Timer==t-running.First,"pending FF during startup");
                        if(thirdScan && t==contactCase.RunAt)
                            Check(running.Second==t && prefix.LateStart && !prefix.Walking && me.Root.State==600,
                                "buffered edge");
                        if(activeIntercept && t==contactCase.RunAt)
                            Check(prefix.ActiveTick==age-3 && age>=4 && age<=(runBrake?6:5) &&
                                strike600[t].Any() && me.Root.Pursuit!.Hit!.Reply!.Attack!=null,
                                "run entered on a live aerial element");
                        int brakeAt=Math.Max(contactCase.RunAt+10,contactCase.RunUntil);
                        if(emptyReply && t>=697 && t<=brakeAt+3)
                        {
                            Check(action.Attack==null && received==null && !order[t].Any() &&
                                me.Root.ContactFreeze==0 && me.Root.State==(t<701?52:0) &&
                                peer.State==(t<brakeAt?100:t<brakeAt+3?101:0),"continued empty approach");
                            if(runBrake)
                            {
                                Check(running.Release==(t<contactCase.RunUntil?null:new SourceRunRelease(contactCase.RunUntil)),
                                    "physical Forward release receipt");
                                if(t<brakeAt)
                                    Check(peer.VelocityX!=0 && peer.Time==t-running.Second+1 &&
                                        late[t].Contains($"{id}/100/20/{peer.Time-1}/100/false") &&
                                        !requests.Any(x=>x.Seat==1-seat && x.Aux?.Kind=="stopsnd"),"held run before brake");
                            }
                            if(t==brakeAt)
                                Check(body[t].Contains($"{id}/100/20/{t-running.Second}/100/false") &&
                                    late[t].Contains($"{id}/101/100/0/101/true") &&
                                    requests.Count(x=>x.Seat==1-seat && x.Aux?.Kind=="stopsnd")==1,
                                    "brake without threat");
                            if(peer.State==101)
                                Check(peer.VelocityX==0 && peer.AirTime==peer.Time &&
                                    exitMotion[t].Contains($"{id}/101/100/{peer.Time-1}/101/{peer.Time-4}/1/1/true/false"),
                                    "authored idle brake");
                            if(t==brakeAt+3)Check(prefix.Returned==t && peer is {PreviousState:101,Time:1,AirTime:1} &&
                                body[t].Contains($"{id}/101/100/3/101/true"),"idle after brake");
                        }
                        if(walkIntercept && misses && t>=running.Second && running.Second>=0)
                        {
                            bool held=t<contactCase.RunUntil;
                            int released=held?-1:contactCase.RunUntil;
                            int sampleTick=held?t:released;
                            Check(prefix.Walking && prefix.Returned==released && running.Body==null &&
                                prefix.Clock.Frame==sampleTick && prefix.Clock.Held==held &&
                                prefix.Clock.Pending==(sampleTick-running.Second>=10?-1:running.Second) &&
                                peer.State==(held?20:0) && peer.PreviousState==(held?0:20) &&
                                peer.Time==t-(held?running.Second:released)+1 && peer.AirTime==peer.Time &&
                                received==null && !chosen[t].Contains($"{id}/100/192") &&
                                !requests.Any(r=>r.Seat==1-seat && r.State==100),"expired walk clock");
                            if(t==running.Second)
                                Check(pre[t].Contains($"{id}/20/0/0/0/true") &&
                                    body[t].Contains($"{id}/20/0/0/0/true") &&
                                    late[t].Contains($"{id}/20/0/0/20/true"),"ordinary walk, no FF");
                            if(t==released)
                                Check(pre[t].Contains($"{id}/0/20/0/20/true") &&
                                    body[t].Contains($"{id}/0/20/0/20/true") &&
                                    late[t].Contains($"{id}/0/20/0/0/true") && peer.VelocityX==0,"walk stop");
                        }
                        else if(t==running.Second)
                            Check(prefix.Clock is {Pending:-1,Held:true,Timer:0} && prefix.Clock.Frame==t &&
                                prefix.FirstHold.Frame==contactCase.FirstForward+contactCase.FirstLength-1,"physical FF buffer");
                        if(misses && peer.State==101)
                        {
                            int age101=peer.Time-1;
                            Check(peer.PreviousState==100 && peer.VelocityX==0 && peer.AirTime==peer.Time &&
                                exitMotion[t].Contains($"{id}/101/100/{age101}/101/{age101-3}/1/1/true/true") &&
                                !order[t].Any() && received==null && me.Root.ContactFreeze==0,"finite brake without contact");
                        }
                        if(misses && !walkIntercept && prefix.Returned==t)
                            Check(body[t].Contains($"{id}/101/100/3/101/true") &&
                                late[t].Contains($"{id}/0/101/0/0/true") &&
                                peer is {State:0,PreviousState:101,Time:1,AirTime:1,VelocityX:0} &&
                                me.Root.State==52 && received==null,"brake completion");
                    }
                    if(t==running.Second && running.Far?.Walking!=true)
                        Check(pre[t].Contains($"{id}/20/0/0/0/true") && chosen[t].Contains($"{id}/100/192") &&
                            body[t].Contains($"{id}/100/20/0/100/false") && peer.State==100 &&
                            requests.Count(r=>r.Seat==1-seat && r.Site==1154 && r.Kind=="start")==1,"FF slot");
                    if(received is {Age:0} impact)
                    {
                        Check(impact.Boundary.Frame==t && impact.Boundary.SourceSite==703 &&
                            impact.Blocked==contactCase.Brake && impact.Damage==(impact.Blocked?0:20) &&
                            impact.Gain==(impact.Blocked?7:14) && impact.Give==(impact.Blocked?6:12) &&
                            impact.Pause==7 && me.Root.ContactFreeze==7 && peer.Time==0 &&
                            requests.Count(x=>x.Site==703 && x.Seat==seat && x.State==600)==2 &&
                            requests.Any(x=>x.Site==703 && x.Aux is {B:-15,C:-60} effect &&
                                effect.Kind==(impact.Blocked?"guard-spark":"hit-spark")),"air contact");
                        if(impact.Blocked)
                            Check(body[t].Contains($"{id}/100/20/10/100/false") &&
                                late[t].Contains($"{id}/101/100/0/101/true") &&
                                exitMotion[t].Contains($"{id}/120/101/0/120/-2/1/1/true/true") &&
                                peer is {State:150,PreviousState:120,VelocityX:0} &&
                                requests.Count(x=>x.Aux?.Kind=="stopsnd" && x.Seat==1-seat)==1,"brake into guard");
                        else if(walkIntercept)
                        {
                            int runAge=t-running.Second;
                            Check(body[t].Contains($"{id}/100/20/{runAge}/100/false") &&
                                late[t].Contains($"{id}/100/20/{runAge}/100/false") &&
                                peer is {State:5000,PreviousState:100,Animation:100,VelocityX:not 0} &&
                                impact.HitBeforeBrake==(contactCase.RunUntil<=t) &&
                                me.Root.Signals is {Countered:1,MoveHit:1,InGuardDistance:true} &&
                                !requests.Any(x=>x.Aux?.Kind=="stopsnd" && x.Seat==1-seat),
                                "running hit before the brake controller");
                        }
                        else if(airBrake)
                            Check(body[t].Contains($"{id}/100/20/10/100/false") &&
                                late[t].Contains($"{id}/101/100/0/101/true") &&
                                exitMotion[t].Contains($"{id}/101/100/0/101/-3/1/1/true/true") &&
                                peer is {State:5000,PreviousState:101,Animation:101,VelocityX:0} &&
                                me.Root.Signals is {Countered:0,MoveHit:1,InGuardDistance:false} &&
                                requests.Count(x=>x.Aux?.Kind=="stopsnd" && x.Seat==1-seat)==1,"idle brake interrupted");
                        else Check(peer is {State:5000,PreviousState:100,Animation:100},"run interrupted");
                    }
                    if(stopped)
                    {
                        Check(priorRoot.Pursuit!.Hit!.Reply==action && !flight600[t].Any() &&
                            boxes600[t].SequenceEqual([$"{ownerId}/600/600/2/1/{(contactCase.Brake?2:1)}/68"]) &&
                            strike600[t].SequenceEqual(["10/-112/43/-75"]) &&
                            me.Root.ContactFreeze==priorRoot.ContactFreeze-1,"frozen sweep");
                    }
                    var events=result.Events.Where(e=>e.MoveId=="source-state-600" &&
                        e.Type is BattleEventType.Blocked or BattleEventType.Hit).ToArray();
                    Check(received is {Age:1}?events.Length==1 && events[0].SourceFighterId==seat &&
                        events[0].Type==(received.Blocked?BattleEventType.Blocked:BattleEventType.Hit) &&
                        events[0].Amount==received.Damage:events.Length==0,"one-time aerial publication");
                }
                if(action.Age==age+1 && !stopped)
                {
                    bool liveStrike=action.Attack!=null;
                    Check(flight600[t].SequenceEqual([$"{ownerId}/{age}/{action.X:x8}/{action.Y:x8}/{action.Vx:x8}/{action.Vy:x8}/68/23/5/3/20/0/8/9"]) &&
                        exitMotion[t].Contains($"{ownerId}/600/5040/{age}/600/{age+1}/4/4/false/{Bool(priorRoot.Signals!.InGuardDistance)}"),"600 pre-landing physics");
                    Check(s.Fighter(seat).AuthoredAirMotion==liveStrike &&
                        (liveStrike?me.Root.State==600 && action.Attack is
                            {HitDefActive:true,HitDefSite:703,Juggle:8,SpritePriority:2} a600 &&
                            a600.EntryFrame==action.Press && a600.ActivatedFrame==action.Press:
                            me.Root is {State:52,PreviousState:600,Time:1,Animation:47}),"automatic landing");
                    int element=Elem(air[0][600],age);
                    int hurt=walkIntercept && peer.Animation==0?3:peer.Animation==101?4:received is {Paid:true,Blocked:false}?1:chase.Run is {Second:>=0}?2:3;
                    string visible=liveStrike?$"600/600/{element-1}/{(element==3?1:0)}/{hurt}/68":$"52/40/0/0/{hurt}/0";
                    Check(boxes600[t].SequenceEqual([$"{ownerId}/{visible}"]) &&
                        strike600[t].SequenceEqual(liveStrike && element==3?["10/-112/43/-75"]:Array.Empty<string>()),
                        "committed attack box");
                    string[] ops=age==0?["hitDef"]:age==4?["playSnd","playSnd"]:[];
                    int[] sites=age==0?[1240,703]:age==4?[693,698]:[];
                    Check(effects600[t].SequenceEqual(ops.Select(kind=>$"{ownerId}/{age}/{kind}")) &&
                        requests.Where(r=>r.State==600 && r.Seat==seat && (!intercepts || received is not {Age:0})).Select(r=>r.Site).SequenceEqual(sites),
                        "600 controller order");
                    if(!intercepts)Check(!result.SourceContactWrites!.Any() && me.Root.Power==41 && peer.Power==192,"aerial whiff payment");
                }
                else Check(!flight600[t].Any() && !effects600[t].Any() && (stopped || action.Attack==null),"retired aerial reply");
            }
            if(me.Root is {State:5040,Time:1})
                Check(nest[t].Contains($"{56+seat}/5040/0/true/true/true/0/0/1/true/false"),"controlled recovery -1");
            if(contactCase.Advancing(t))
                Check(me.LastForwardFrame==t && me.LastDirection==1 &&
                    chase.Drive?.Press==contactCase.RecoveryForward.From,"held recovery direction");
            if(walkOut && t==707)
                Check(chase.Drive?.Walk==t && pre[t].Contains($"{56+seat}/20/52/0/47/true") &&
                    me.Root is {State:20,PreviousState:52,Time:1,Animation:20},"landing walk prepare");
        }
        if(contactCase!=null && t==592)
        {
            string tag=$"{56+seat}/";
            var sample=q!.Route!.GuardSample!;
            string cursor=$"{tag}{sample.State}/{Bool(sample.Back)}/{Bool(sample.State is 120 or 130 or 140)}/";
            Check(actionGuard[t].Contains(cursor+Bool(sample.ActionGuard)) &&
                readyGuard[t].Contains(cursor+Bool(sample.ActionGuard)) &&
                updatedGuard[t].Contains(cursor+Bool(sample.UpdatedGuard)),"action/update guard flags");
            if(guardStart && contactCase.Start!=591)
            {
                string idle=$"{tag}{priorRoot.State}/{priorRoot.PreviousState}/{priorRoot.Time}/{priorRoot.Animation}/true";
                Check(priorRoot.State==0 && pre[t].Contains(idle) && body[t].Contains(idle) && late[t].Contains(idle)
                    && plus[t].Contains($"{tag}{sample.State}/{(sample.State==120?0:priorRoot.Time)}/true/true/false/0/1/0/true/false"),
                    "idle body before late eligibility");
            }
            else Check(late[t].Contains($"{tag}{sample.State}/{sample.Previous}/{sample.AirTime-1}/{sample.Animation}/true"),
                "source posture before contact");
            string allowed=Bool(sample.UpdatedGuard);
            Check(contactCase.Miss?!eligible[t].Any():
                eligible[t].SequenceEqual([$"{tag}{sample.State}/{allowed}/{allowed}/7"]),"collision eligibility");
            Check(sample.Frame==t && sample.State==(contactCase.Hit?0:contactCase.Start==t?120:contactCase.Up==t?140:130) &&
                sample.UpdatedGuard!=contactCase.Hit,"first active sample");
            phaseChecks++;
        }
        if(guardStart && t>=590 && t<=(fullControl?623:614) && contactCase is {} physical)
        {
            var host=s.Fighter(seat).SourceActualNeutralHost!;
            bool held=physical.Held(t);
            int expectedBack=held?t:(physical.Double>0 || physical.Again>0) && t>=physical.Stop?physical.Stop-1:t>=physical.FinalUp && physical.FinalUp>0?physical.FinalUp-1:t>=physical.Up && physical.Up>0?physical.Up-1:-1;
            if(neutral && !held)expectedBack=physical.Backs.Where(x=>x.To<=t).Select(x=>x.To-1).DefaultIfEmpty(t<592?-1:592).Last();
            Check(host.LastDirection==(held?-1:0) && (expectedBack<0?host.LastBackFrame<590:host.LastBackFrame==expectedBack),
                "physical Back history");
            if(retake && t is >=592 and <=611)
            {
                var cursor=q!.Route!.BackClock;
                if(physical.Miss)Check(cursor==null,"miss started a contact clock");
                else
                {
                    TapChecks.Compare(cursor!.Value,t,seat,taps[t],t==physical.Double,Check);
                    tapChecks++;
                }
            }
            if(t is 592 or 593 && !physical.Miss)
                Check(q!.First!.Paid==(t==593) && q.First.Boundary.Frame==592,"strike payment clock");
        }
        if(separation && t>=contactCase!.BackFrom && t<contactCase.Plan.First)
        {
            var peerRoot=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
            int start=contactCase.BackFrom,end=start+contactCase.BackLength;
            bool held=t<end;
            int id=57-seat;
            int age=t-(held?start:end),anim=held?21:0;
            int state=held?20:0,prev=20-state;
            int incoming=age==0?(held?0:21):anim;
            Check(peerRoot.State==state && peerRoot.PreviousState==prev && peerRoot.Time==age+1 &&
                peerRoot.Animation==anim && peerRoot.AirTime==age+1 && (peerRoot.VelocityX!=0)==held &&
                pre[t].Contains($"{id}/{state}/{prev}/{age}/{incoming}/true") &&
                body[t].Contains($"{id}/{state}/{prev}/{age}/{incoming}/true") &&
                late[t].Contains($"{id}/{state}/{prev}/{age}/{anim}/true"),"withdrawal source order");
            if(t==end)Check(peerRoot.PositionX==beforePeerPosition,"receiver coast after authored VelSet");
        }
        if(thirdScan && t is >=800 and <=808)
        {
            var attacker=s.Fighter(seat);
            var receiver=s.Fighter(1-seat);
            var h=attacker.SourceActualNeutralHost!;
            var entry=h.PublicRound!.Cast!.Chain!.Sequence!.Last!;
            int bodyDistance=(int)(h.Root.Facing*(BitConverter.UInt32BitsToSingle(entry.DefenderX)-
                BitConverter.UInt32BitsToSingle(entry.AttackerX))-16-18);
            if(activeIntercept && t==800)
            {
                Check(ranges[t].SequenceEqual([$"{56+seat}/0/1/{entry.AttackerX:x8}/{entry.DefenderX:x8}/16/18/{bodyDistance}"]) &&
                    chosen[t].Contains($"{56+seat}/{entry.State}/{attacker.Power}") &&
                    requests.Count(x=>x.Kind=="start" && x.State==entry.State && x.Seat==seat)==1,
                    "standing distance and selected source body");
            }
            if(activeIntercept && t==803 && !missedGround)
                Check(result.Events.Single(e=>e.Type==BattleEventType.Hit).MoveId=="source-state-"+entry.State,
                    "standing payment owner");
            Check(entry.Frame==800 && entry.Attacker==seat && entry.State==(activeIntercept && bodyDistance<18?205:200) &&
                entry.Motion?.Forward==contactCase!.Plan.Start+contactCase.Plan.Steps-1 &&
                h.Root.PositionX==entry.AttackerX,"recovered far punch");
            if(missedGround)
                Check(!order[t].Any() && !overlap[t].Any() && attacker.Power==(separation?41:55) &&
                    receiver.Power==(separation?192:204) && receiver.Health==(separation?927:907) &&
                    (t==808?h.Root is {State:0,PreviousState:200,Attack:null}:h.Root.State==200),
                    "empty punch recovery");
        }
        if(contactCase!=null && t==(neutral?contactCase.Plan.Start-1:fullControl?639:636))
        {
            var k=s.Fighter(seat);var other=s.Fighter(1-seat);
            Check(s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0) &&
                k.Health==(airHit?970:contactCase.Hit?975:1000),"return after contact");
            if(misses || emptyReply)Check(k.Power==41 && other.Power==192 && other.Health==927,"no aerial settlement");
            else if(intercepts)Check(k.Power==(contactCase.Brake?48:55) && other.Power==(contactCase.Brake?198:204) &&
                other.Health==(contactCase.Brake?927:907),"aerial payment");
            else if(walks && reply==null)Check(k.Power==(airHit?41:23) && other.Power==(airHit?192:171) && other.Health==927,"block paid once");
            else if(reply==null)Check(k.SourceActualNeutralHost!.Root.Power==(contactCase.Hit?31:16) &&
                other.SourceActualNeutralHost!.Root.Power==(contactCase.Hit?180:163),"unguarded settlement");
        }
        if(walks && reply==null && t>=610 && t<=(walkOut?706:pursuit?719:neutral?contactCase!.Plan.Start-1:fullControl?639:635))
        {
            var r=q!.Route!;
            var root=s.Fighter(seat).SourceActualNeutralHost!.Root;
            var jump=neutral?(contactCase!.Jumps.Contains(t)?t:0):contactCase!.Double;
            var free=data.Chain.Sequence.Neutral;
            if(neutral && free!=null && t>r.End)
            {
                Check(q==priorRoot.CompletedLaunch && r.Dash==null && free.Clock.Frame==t &&
                    free.Clock.Held==contactCase.Held(t),"retired guard or neutral input drift");
                if(t==jump)
                    Check(priorRoot.State==0 && pre[t].Contains($"{56+seat}/20/0/0/0/true") &&
                        root.VelocityX==priorRoot.VelocityX,"prepare, -1 and retained speed");
                if(root.State is 105 or 106)
                    Check(free.Dash!=null && free.Dash.Press==contactCase.Jumps.Last(x=>x<=t),"air owner");
                if(contactCase.Backs.Any(x=>x.From==t) && jump==0)
                    Check(root.State==20 && root.Time==1 && root.Animation==21 && !chosen[t].Any(),"new walking prefix");
            }
            if((!neutral || current!=null || r.End==t) && (t<=612 || fullControl && t<=r.Reversal!.Return+5))
            {
                var tag=$"{56+seat}/";
                var w=r.Reversal!;
                Check(w.Return==610 && nest[t].Count(x=>x.StartsWith(tag))==(t==w.Return?1:0) &&
                    maps[t].Single(x=>x.StartsWith(tag)).EndsWith($"/{(w.PreviousControl?1:0)}/0/true/{Bool(jump==610 && t==610)}"),
                    "recovery maps");
            }
            if(fullControl && !neutral && t==contactCase.Action)
            {
                Check(pre[t].Contains($"{56+seat}/20/140/0/140/true"),"walk before regular -1");
                if(jump==0)Check(root.State==20 && root.Animation==21 && root.Time==1 &&
                    !chosen[t].Any(),"expired or fresh Back must walk");
            }
            if(t==jump)
            {
                Check(chosen[t].Where(x=>!pursuit || x.StartsWith($"{56+seat}/")).SequenceEqual([$"{56+seat}/105/23"]) && root.State==105 &&
                    root.PreviousState==(t==610?140:20) && requests.Count(x=>x.Kind=="start" && x.Seat==seat && x.State==105 && x.Site==1080)==1,
                    "actual BB selection");
            }
            if(current!=null || r.End==t || neutral)
            {
                if(t>=612)
                {
                    TapChecks.Compare(free?.Clock??r.BackClock!.Value,t,seat,taps[t],t==jump,Check);
                    tapChecks++;
                }
                if(t>610 && jump==0 && r.Exit==null && root.State==140)
                    Check(root.PreviousState==130 && root.Time==t-609,"idle guard release");
                if(root.State is 105 or 106)
                {
                    Check(s.Fighter(seat).AuthoredAirMotion==(root.State==105),"air projection");
                    int physics=root.State==105?4:1;
                    int time=root.State==105?root.Time:root.Time-1-air[0][106].Sum();
                    Check(exitMotion[t].Contains($"{56+seat}/{root.State}/{root.PreviousState}/{root.Time-1}/{root.Animation}/{time}/{physics}/{physics}/false/{Bool(priorRoot.Signals!.InGuardDistance)}"),
                        "retreat AIR and physics");
                }
                if(pursuit && root.Pursuit?.Hit?.Pose is {State:>0,Time:>0} impact &&
                   impact.State!=600 && impact is not {Previous:600,Time:1})
                {
                    bool landed=impact.State==52;
                    int time=impact.State==5040?impact.Time:impact.AirTime-1-air[0][impact.Animation].Sum();
                    string state=$"{56+seat}/{root.State}/{root.PreviousState}/{root.Time-1}/{root.Animation}/{time}";
                    Check(exitMotion[t].Contains(state+$"/{(landed?1:4)}/{(landed?1:16)}/{Bool(impact.Control)}/{Bool(priorRoot.Signals!.InGuardDistance)}"),
                        "air response AIR, physics or eligibility");
                }
                var makedust=requests.Where(x=>x.Aux?.Kind=="makedust")
                    .Select(x=>$"{56+x.Seat}/{x.Aux!.Value.A}/{x.Aux.Value.B}/0/{x.Aux.Value.C}");
                Check(makedust.SequenceEqual(dust[t]),"source landing dust");
            }
            phaseChecks++;
        }
        if(reply!=null && t>=592 && t<=(fullControl?reply.Press:612))
        {
            var w=q!.Route!.Reversal!;
            string id=(56+seat).ToString();
            string tag=id+"/";
            string Row(ILookup<int,string> values)=>values[t].Single(x=>x.StartsWith(tag));
            string MapFlags(bool ctrl,bool hurt)=>$"/{(ctrl?1:0)}/{(hurt?1:0)}/true/";
            var flagsBefore=priorRoot.CompletedLaunch?.Route?.Reversal ??
                BattleCheckpoint.Read(before).Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!
                    .Chain!.Sequence!.Launch?.Route?.Reversal ?? new SourceGuardReversal();
            Check(Row(plus).EndsWith(MapFlags(flagsBefore.PreviousControl,flagsBefore.GotHit)+"false") &&
                  Row(maps).EndsWith(MapFlags(w.PreviousControl,w.GotHit)+Bool(w.Entry==w.Return && w.Entry==t)),
                "system map handoff");
            Check(nest[t].Count(x=>x.StartsWith(tag))==(t==w.Return?1:0),"nested RunState count");
            if(t==w.Return)
                Check(Row(plus)==tag+"140/0/true/true/false/0/0/1/true/false" &&
                    Row(nest)==tag+"140/0/true/true/true/0/0/1/true/false" &&
                    Row(late)==tag+"140/130/0/140/true","guard body before +1");
            if(t==reply.Press)
            {
                bool lockout=t==609, nested=t==610;
                string reception=standing && t<=610?$"151/{(reply.Direct?150:152)}/{t-603}/150/false":t switch
                {
                    609=>"153/152/6/151/false",610=>"153/152/7/151/false",_=>$"140/130/{t-610}/140/true"
                };
                Check(Row(pre)==tag+reception &&
                    Row(body)==tag+(lockout||nested?reception:"200/140/0/200/false"),"first -1 and body");
                Check(w.Press==t && read[t].Count(x=>x==tag+"x")==w.DirectReads+w.NestedReads &&
                    w.DirectReads==(t>610?2:4) && w.NestedReads==(nested?2:0),"physical X reads");
                if(standing)
                    Check(activeCommands[t].Contains(tag+"true/true/0") &&
                        distance[t].SequenceEqual(new[]{w.LockedDistance,w.BodyDistance}
                            .Where(x=>x!=null).Select(x=>tag+x)),"ordered command distances");
                if(lockout)
                    Check((standing || !distance[t].Any()) && !chosen[t].Any() && w.Entry==-1,"X ignored in hit state");
                else
                    Check((standing || Row(distance)==tag+w.BodyDistance) && Row(chosen)==tag+"200/"+priorRoot.Power &&
                        Row(exitMotion).StartsWith(tag+"200/140/0/200/-8/") && w.Entry==t &&
                        w.Origin==priorRoot.PositionX,"distance read, command and initial animation");
            }
            var triggers=requests.Where(x=>x.Seat==seat && x.Kind is "start" or "hitdef")
                .Select(x=>(x.Kind,x.State,x.Site));
            Check(triggers.SequenceEqual(t==w.Entry?[("start",200,1101),("hitdef",200,18)]:[]),
                "ordinary command and HitDef order");
            phaseChecks++;
        }
        if(fullControl && reply!=null && t>=612 && t<=reply.Press)
        {
            TapChecks.Compare(q!.Route!.BackClock!.Value,t,seat,taps[t],false,Check);
            tapChecks++;
        }
        if(reply!=null && t>=613 && t<=(fullControl?640:636))
        {
            var host=s.Fighter(seat).SourceActualNeutralHost!;
            var peer=s.Fighter(1-seat).SourceActualNeutralHost!;
            bool landed=reply.Lands && t>=reply.Press+3;
            Check(host.Root.Power==(landed?39:23) && peer.Root.Power==(landed?184:171) &&
                  s.Fighter(1-seat).Health==(landed?904:927),"one guard and one hit payment");
            if(fullControl && reply.Lands && t==reply.Press+24)
                Check(peer.Root.State==0 && peer.Root.PreviousState==5001 &&
                    peer.Root.Hit is {Paid:true,Clock.Reaction.TerminalRequested:true},"terminal receipt");
            if(fullControl && reply.Lands && t==reply.Press+25)
                Check(peer.Root.Hit==null && peer.Root.Session!.Count(h=>h.Paid && h.Boundary.Frame==reply.Press+2)==1 &&
                    host.Root.Session!.SequenceEqual(peer.Root.Session!),"retire to shared ledger once");
            if(t==(fullControl?640:636))
                Check(host.Root.State==0 && peer.Root.State==0 && peer.Root.Hit==null,"both recovered");
        }
        if(airPush && s.Fighter(seat).SourceActualNeutralHost!.Root.Pursuit?.Run is
            {Push:{} bump,Body:{} runner} closing && bump.Frame==t)
        {
            var hit=s.Fighter(seat).SourceActualNeutralHost!.Root.Pursuit!.Hit!;
            CheckPush(bump.Before);
            Check(hit.Pose.State==600 && hit.Reply!.X==(seat==0?bump.Before.Left:bump.Before.Right) &&
                hit.Pose.X!=hit.Reply.X && closing.Impact is null or {Age:0,Blocked:false} &&
                runner.State is 100 or 5000 && data.Chain.Sequence.Push==null,"air push publication");
        }
        else if(current?.Route?.Push is {} moved && moved.Frame==t)
            CheckPush(moved.Before);
        else if(data.Chain.Sequence.Push is {} slid && q!=null)CheckPush(slid);
        else Check(!push[t].Any(),"unpublished body displacement");
        void CheckPush(SourceBodyPush receipt)
        {
            var x=s.Fighter(0).SourceActualNeutralHost!.Root.PositionX;
            var y=s.Fighter(1).SourceActualNeutralHost!.Root.PositionX;
            string expected=$"56/57/{receipt.Left:x8}/{receipt.Right:x8}/{receipt.Overlap:x8}/{x:x8}/{y:x8}/0.5/0.5/100/100";
            Check(push[t].SequenceEqual([expected]),"body displacement "+expected);
            pushes++;
        }
        if(lows && t is >=589 and <=610)
        {
            int attacker=57-seat,defender=56+seat;
            if(t is 589 or 590)
            {
                string a=t==589?"10/0/0/0/true":"10/0/1/10/true";
                string b=t==589?"10/0/0/10/true":"400/10/0/400/false";
                Check(pre[t].Contains($"{attacker}/{a}") && body[t].Contains($"{attacker}/{b}") &&
                      late[t].Contains($"{attacker}/{b}"),"crouch and -1 selection");
                phaseChecks++;
            }
            if(current?.Route?.Guard is {} impact)
            {
                var r=impact.Reaction;
                var f=s.Fighter(seat);
                var root=f.SourceActualNeutralHost!.Root;
                Check(f.LogicState==FighterLogicState.Blockstun && !r.Control,"guard projection");
                // EXIT precedes contact. Both guards still show the pre-impact AIR.
                int posture=r.Posture=="C"?2:1,physics=r.Physics switch{"C"=>2,"S"=>1,"N"=>16,_=>-1};
                string line=t==592 && contactCase?.Start==t?$"{defender}/120/0/0/120/-1/1/1/true/true":
                    t==592 && contactCase?.Up==t?$"{defender}/140/130/0/140/-5/1/1/true/true":
                    t==592 && reply is {Direct:true}?$"{defender}/130/120/0/130/1/1/1/true/true":
                    t==592?$"{defender}/131/120/0/131/1/2/2/true/true":
                    $"{defender}/{r.State}/{root.PreviousState}/{r.Time-1}/{r.Animation}/{(r.State is 150 or 152?1:r.Time)}/{posture}/{physics}/false/{Bool(priorRoot.Signals!.InGuardDistance)}";
                Check(exitMotion[t].Contains(line),"guard phases "+line);
                phaseChecks++;
            }
            if(t==610 && (!contactRelease || reply!=null) && reply?.Press!=610 && (changes || LowCase.All[name].Hold>0))
            {
                var f=s.Fighter(seat);
                var root=f.SourceActualNeutralHost!.Root;
                Check(f.LogicState!=FighterLogicState.Blockstun && root.State==140 &&
                    late[t].Contains($"{defender}/140/{root.PreviousState}/0/{root.Animation}/true"),"guard handoff");
                phaseChecks++;
            }
        }
        if(exits && q?.Route?.Exit!=null && (!lows || t!=q.Route.Exit.Start) && (current!=null || q.Route.End==t))
        {
            var root=s.Fighter(seat).SourceActualNeutralHost!.Root;
            CrouchCase.CheckPhase(t,seat,priorRoot,root,air[0][root.Animation],pre[t],body[t],late[t],exitMotion[t]);
            phaseChecks++;
        }
        if(current?.Route is {Low:true} guard && (guard.GuardStart==t || !exits && guard.Raised==t))
        {
            int from=t==guard.GuardStart?0:131;
            int state=from==0?10:12;
            string start=$"{56+seat}/{state}/{from}/0/";
            Check(pre[t].Contains(start+from+"/true") && body[t].Contains(start+state+"/true") &&
                late[t].Contains(start+state+"/true"),"posture ownership order");
        }
        int limit=128;
        while(rng.State.Seed!=int.Parse(row[4]) && limit-->0)rng.Next();
        Check(s.SourceRandom==rng.State,$"random {s.SourceRandom} native {rng.State}");
        Check(row[7]==(data.Helper==null?"2":"3"),"queue");
        Check((q!=null)==(t>=(lows?press-1:press)),"launch entry");
        foreach(var request in requests)
            if(request.Aux is {Kind:"launch-spark" or "guard-spark"} spark)launchSpark=spark.A;
        if(lows)
        {
            var gaps=requests.Where(r=>r.Aux?.Kind=="missing-sprite").ToArray();
            Check(row[9].Contains("7000=-1/12,")?
                gaps.Length==1 && gaps[0].Seat==1-seat && gaps[0].Aux is {A:7000,B:11}:
                gaps.Length==0,"missing 7000 element");
        }
        missing+=requests.Count(r=>r.Aux?.Kind=="missing-sprite");
        var cues=requests.Where(x=>x.Aux?.Kind is "afterimage" or "forcefeedback")
            .Select(x=>$"{x.Seat}/{x.Aux!.Value.Kind}/{x.Aux.Value.A}");
        Check(cues.SequenceEqual(direct[t]),"requests "+string.Join(',',cues)+" expected "+string.Join(',',direct[t]));
        for(int role=0;role<2;role++)
        {
            int id=role==0?seat:1-seat;
            var f=s.Fighter(id);
            var h=f.SourceActualNeutralHost!;
            var root=h.Root;
            var clock=h.PublicRound!;
            var parts=row[8+role].Split(':');
            var times=air[role][root.State==191?191:root.Animation];
            var response=role==0 && root.Pursuit?.Drive is not {Walk:>=0} && root.Pursuit?.Hit?.Pose is {State:>0} airPose?airPose:null;
            var view=$"{root.State}/{root.PreviousState}/{root.Time}/{root.Animation}/{Bool(response?.Control==true || clock.Countdown==0 && root.State is 0 or 10 or 11 or 12 or 20 or 101 or 120 or 130 or 131 or 140)}/{root.PositionX:x8}/{root.VelocityX:x8}/{f.Health}/{root.Power}/{f.HitstopRemainingFrames}/{root.Facing}/{Elem(times,root.AirTime)}/{Elem(times,root.AirTime-1)}";
            Check(view==parts[0],$"role {role} {view} native {parts[0]}");
            Check(parts[1]==string.Concat(root.Variables.Select((v,j)=>v==0?"":$"{j}={v},")),"variable bank");
            var effects=parts[2].Split(',',StringSplitOptions.RemoveEmptyEntries).ToList();
            if(clock.OverlayAge!=0)Check(effects.Remove($"191=0/{clock.OverlayAge}"),"overlay");
            if(role==0)for(var e=data.Effects;e!=null;e=e.Next)
                Check(effects.Remove($"{e.Animation}={e.Id}/{e.Age}"),"cast effect");
            if(clock.SparkAge!=0)Check(effects.Remove($"{(clock.BlockSparkDuration>0?launchSpark:sparks[role])}=-1/{clock.SparkAge}"),"normal spark");
            Check(effects.Count==clock.MeterCount && effects.All(x=>x.StartsWith("6000=6000/")),"effects");
            if(q==null)continue;
            var c=q.Recovery;
            bool receiver=role==0;
            var retreatAir=data.Chain.Sequence.Neutral?.Dash??q.Route?.Dash;
            string vertical=receiver?$"{response?.Y??retreatAir?.Y??c?.PositionY??0:x8}/{response?.Vy??retreatAir?.Vy??c?.VelocityY??0:x8}":$"{q.Y:x8}/{q.Vy:x8}/3eb33333/c0900000";
            Check(motion[t][role+2]==vertical,$"role {role} motion {vertical} expected {motion[t][role+2]}");
            string Target(int target)=>target<0?"0/-1":$"1/{56+target}";
            var sig=root.Signals!;
            int move=response?.State==5040?32768:root.State is 150 or 151 or 152 or 153 or >=5000 and <5120?65536:root.State is 100 or 600 or 200 or 201 or 205 or 202 or 203 or 204 or 400?131072:32768;
            int posture=root.State switch
            {
                120 when root.Animation==121=>2,140 when root.Animation==141=>2,10 or 11 or 131 or 400=>2,
                151 when intercepts && !receiver=>1,151 or 152 or 153 when lows=>current!.Route!.Guard!.Value.Reaction.Posture=="C"?2:1,105 or 203 or 600 or 5020 or 5030 or 5040 or 5035 or 5050=>4,>=5100=>8,
                5000 when current?.Second!=null && root.Time>0=>4,_=>1
            };
            var last=q.Second??q.First;
            var reaction=!receiver && root.Pursuit?.Run?.Impact is {Returned:<0} liveHit?liveHit:null;
            int pending=reaction is {Paid:false}?reaction.Damage:receiver && root.Pursuit?.Hit is {Paid:false} airborne?airborne.Damage:root.Hit is {Paid:false} waiting?waiting.Damage:receiver && last is {Paid:false}?last.Damage:0;
            int shake=reaction?.Ground?.Shake??reaction?.Guard?.Shake??response?.Shake??root.Hit?.Clock.Shake??(receiver?q.Shake:0);
            int hit=reaction?.Ground?.Hit??reaction?.Guard?.Hit??response?.Hit??root.Hit?.Clock.Hit??(receiver?q.Hit:-1);
            var line=$"{sig.MoveHit}/{sig.MoveHit+sig.MoveGuarded}/{sig.MoveGuarded}/{sig.Countered}/{Bool(sig.InGuardDistance)}/{Bool(sig.Guarded)}/{Target(sig.TargetSeat)}/{Target(sig.TargetedBySeat)}/{pending}/{sig.ReceivedHits}/{shake}/{hit}/{posture}/{move}/{(receiver?c?.GroundSpeed??0:data.Recovery!.Cursor!.GroundSpeed)}";
            Check(line==flags[t][2+role],$"role {role} ledger {line} native {flags[t][2+role]}");
            if(current==null)
            {
                var boundary=reaction is {Paid:false}?reaction.Boundary:root.Hit is {Paid:false} ordinary?ordinary.Boundary:
                    receiver && root.Pursuit?.Hit is {Paid:false} impact?impact.Boundary:null;
                if(boundary is {} b)
                {
                    string contact=$"{56+b.Attacker}/{56+b.Defender}/{BitConverter.SingleToUInt32Bits(b.OverlapX):x8}/{BitConverter.SingleToUInt32Bits(b.OverlapY):x8}";
                    Check(overlap[t].SequenceEqual([contact]),"normal geometry "+contact);
                }
                continue;
            }
            if(!receiver)continue;
            bool falling=q.Second!=null && root.State is >=5000 and <5120;
            var ghv=$"{q.Shake}/{q.Hit}/{q.FallTime}/{c?.FallCount??0}/{Bool(falling)}/false/{c?.DownTime??50}/{c?.GroundSpeed??0}";
            var liftRow=lift[t][2].Split('/');
            Check(ghv==string.Join('/',liftRow.Take(8)),$"fall {ghv} native {lift[t][2]}");
            if(c!=null)
            {
                int thrown=int.Parse(liftRow[9])==9344?int.Parse(liftRow[8]):0;
                int immune=Math.Max(int.Parse(liftRow[9])==7?int.Parse(liftRow[8]):0,int.Parse(liftRow[10]));
                Check(c.ThrowImmune==thrown && c.AllImmune==immune,"immunity");
            }
            var def=lift[t][3].Split('/');
            if(q.Route!.ActiveDamage>0)
                Check(int.Parse(def[0])==q.Route.ActiveDamage,"armed damage before collision");
            float defence=float.Parse(def[5],System.Globalization.CultureInfo.InvariantCulture);
            Check(int.Parse(def[6])==q.Width && def[4]=="1" && q.DefenceScale==BitConverter.SingleToUInt32Bits(defence),
                "width/multipliers "+lift[t][3]);
            if(last!=null && !last.Paid)
            {
                var b=last.Boundary;
                string contact=$"{57-seat}/{56+seat}/{BitConverter.SingleToUInt32Bits(b.OverlapX):x8}/{BitConverter.SingleToUInt32Bits(b.OverlapY):x8}";
                Check(overlap[t].SequenceEqual([contact]),"geometry "+contact);
                if(lows)
                {
                    Check(lowHit[t].SequenceEqual(["7/0/8/7/10/10/7/7/7/c0b00000/-5/-55/7020/7000/10/7/2"]) &&
                        lift[t][3].StartsWith("25/17/15/3/") && last.State==400 && last.Boundary.SourceSite==1818 &&
                        last.Freeze==9 && last.InitialShake==10 &&
                        (last.Damage==0 ? last is {AttackPower:8,ReceivePower:7,InitialHit:7} :
                            last is {Damage:25,AttackPower:17,ReceivePower:15,InitialHit:11}),"owned HitDef");
                }
                else Check(last.Damage==0?
                    lift[t][3].StartsWith($"{int.Parse(def[0])}/{2*last.AttackPower}/{2*last.ReceivePower}/4/"):
                    lift[t][3].StartsWith($"{last.Damage}/{last.AttackPower}/{last.ReceivePower}/4/"),"source payment");
            }
            else Check(!overlap[t].Any(),"extra contact");
        }
        string sounds=string.Concat(requests.Where(r=>r.Kind=="sound" || r.Aux?.Kind=="commonsound")
            .Select(r=>r.Aux is {} cue?$"{r.Seat}/{cue.A}/{cue.B}/{cue.C},":$"{r.Seat}/{r.Group}/{r.Sample}/{r.Channel},"));
        Check(row[10]==sounds+"-","sound "+sounds+" native "+row[10]);
        var payments=result.Events.Where(e=>e.Type==BattleEventType.Hit).ToArray();
        var writes=result.SourceContactWrites!;
        string Format(SourceContactWrite w)=>w.Kind=="touch"
            ?$"touch/{(w.Helper?w.ActorId:w.Seat+56)}/{w.Target+56}/{w.Priority}/{w.Value}"
            :$"{w.Kind}/{w.Seat+56}/{w.Value}";
        Check(writes.SequenceEqual(replay.SourceContactWrites!) && writes.Select(Format).SequenceEqual(order[t]),
            $"collision or payment order {string.Join(" ",writes.Select(Format))} native {string.Join(" ",order[t])}");
        Check(writes.Where(w=>w.Kind=="damage").Select(w=>(w.Seat,w.Value))
            .SequenceEqual(payments.Select(p=>(1-p.SourceFighterId,p.Amount))),"published damage order");
        if(current!=null && payments.Length>0)Check(payments.Single().MoveId=="source-state-"+(current.Second??current.First)!.State,"payment owner");
        foreach(var e in result.Events.Where(e=>e.Type==BattleEventType.Blocked))
        {
            if(intercepts && e.MoveId=="source-state-600")
            {
                Check(e.Amount==0 && e.SourceFighterId==seat && priorRoot.Pursuit?.Run?.Impact is
                    {Paid:false,Blocked:true} guardHit && guardHit.Boundary.Frame==t-1,"air guard event");
                blocked++;
                continue;
            }
            var strike=q!.Second??q.First!;
            Check(e.Amount==0 && strike.Damage==0 && e.MoveId=="source-state-"+strike.State &&
                strike.Boundary.Frame==t-1 && strike.Paid,"guard event");
            blocked++;
        }
        paid+=payments.Length;
        steps++;
    }
    Reject(()=>sim.Step(s,FrameInput.Empty(940)));
    var final=s.Fighter(seat).SourceActualNeutralHost!.Root.CompletedLaunch!;
    if(exits && !lows)
    {
        var proofCase=CrouchCase.Cases[name];
        var r=final.Route!;
        Check(r.Exit is {} e && r.Raised==proofCase.DownUp && r.Released==proofCase.BackUp &&
            (e.Held>=0)==(name!="early-both") && (e.Walk>=0)==(name is "down-up" or "long") &&
            r.End<proofCase.Punch && (name is not ("back-up" or "during") || r.End+1==proofCase.Punch),
            "unverified crouch handoff or standing input");
    }
    if(contactCase!=null)
    {
        var route=final.Route!;
        Check(route.BackStep==contactCase.Before && route.BackAfterHit==(contactCase.Start==593) &&
            route.GuardStart==(contactCase.Hit?-1:contactCase.Start) &&
            (neutral || route.BackGap==(contactCase.Retake==0?null:new SourceGuardGap(contactCase.Up,contactCase.Retake))) &&
            s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"final guard history");
    }
    if(neutral)
    {
        var plan=contactCase!;
        var k=s.Fighter(seat);
        var other=s.Fighter(1-seat);
        var receipt=k.SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!.Neutral!;
        var completed=new[]{receipt.First,receipt.Second}.OfType<SourceGuardDash>().ToArray();
        Check(receipt.End==(walkOut?707:plan.Plan.Start) && receipt.Dash==null &&
            (airHit?k.SourceActualNeutralHost.Root.Pursuit!.Hit is {Paid:true} impact && impact.Pose.State==(walkOut?52:0) &&
                impact.Interrupted.Press==plan.Jumps.Single() && impact.Interrupted.Land<0 && completed.Length==0:
                completed.Select(x=>x.Press).SequenceEqual(plan.Jumps)) &&
            completed.All(x=>x.Land==x.Press+18 && x.Y==0 && x.Vy==0) &&
            final.Route is {Dash:null,Reversal:{Return:610,Press:-1}} &&
            final.First is {Damage:0,Paid:true} && (separation && missedGround?
            emptyReply && paid==3 && blocked==1 && k.Health==970 && k.Power==41 &&
            other.Health==927 && other.Power==192:emptyReply?
            !missedGround && paid==4 && blocked==1 && k.Health==970 && k.Power==57 &&
            other.Health==904 && other.Power==205:
            missedGround?
            blocked==1 && other.Health==907 && (plan.Plan.Second<0?
                paid==4 && k.Health==970 && k.Power==55 && other.Power==204:
                paid==5 && k.Health==940 && k.Power==73 && other.Power==225):
            intercepts && !misses?
            paid==(plan.Brake?4:5) && blocked==(plan.Brake?2:1) && k.Health==970 && k.Power==(plan.Brake?64:71) &&
            other.Health==(plan.Brake?904:884) && other.Power==(plan.Brake?211:217):
            paid==(airHit?5:4) && blocked==1 &&
            k.Health==(airHit?940:970) && k.Power==(airHit?75:57) && other.Health==904 && other.Power==(airHit?226:205)),
            "retired guard, independent motion and subsequent payments");
    }
    else if(walks && reply==null)
    {
        var r=final.Route!;
        if(fullControl && contactCase!.Double==0)
            Check(r.Exit?.Walk==contactCase.Action && r.Exit.Renewed==(contactCase.Again==0?null:
                new SourceGuardGap(contactCase.FinalUp,contactCase.Again)),"controlled walk edges");
        Check(paid==4 && blocked==1 && final.First is {Paid:true,Damage:0} && r.End<645 &&
            r.Reversal is {Press:-1,Entry:-1,Return:610} && r.Released==contactCase!.LastUp &&
            (contactCase.Double==0?r.Dash==null && r.End==Math.Max(contactCase.LastUp,contactCase.LastUp>611?612:615):
             r.Dash is {Y:0,Vy:0} dash && dash.Lift==contactCase.FinalUp && dash.Press==contactCase.Double &&
             dash.Land==dash.Press+18 && r.End==dash.Land+4),"walk or retreat receipt");
    }
    else if(contactCase!=null && reply==null)
        Check(paid==(contactCase.Hit?5:4) && blocked==0 && final.Route!.Reversal==null &&
            (contactCase.Hit?final.First is {Damage:25,Paid:true}:final.First==null),"direct hit or whiff");
    else if(reply!=null)
    {
        bool hit=reply.Lands;
        var r=final.Route!;
        Check(paid==(hit?5:4) && blocked==1 && final is {Crouched:true,First:{Damage:0,Paid:true},Second:null} &&
            (!standing || r.Low!=reply.Direct && r.Released==reply.BackUp && r.Raised==(reply.Direct?-1:reply.DownUp)) &&
            r.Reversal!.Entry==(reply.Press==609?-1:reply.Press) && r.Reversal.Press==reply.Press &&
            r.End<645 && s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"reversal retirement");
    }
    else if(changes)
    {
        var test=EdgeCase.All[name];
        var r=final.Route!;
        Check(paid==4 && blocked==1 && final is {Crouched:true,First:{Damage:0,Paid:true},Second:null} &&
            r.Released==test.BackUp && r.Raised==test.DownUp && r.BackGap==test.Back && r.DownGap==test.Down &&
            r.End<645 && s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"guard edge retirement");
    }
    else if(lows)
    {
        var test=LowCase.All[name];
        Check(paid==(name=="hit"?5:4) && blocked==(test.Hold>0?1:0) && final.Crouched &&
            final.Second==null && (final.First!=null)==(name!="outside") &&
            (test.Hold==0 || final.Route!.Released==591+test.Hold) &&
            s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"low retirement and follow-ups");
    }
    else Check(paid==4+(name switch{"both"=>2,"late" or "second"=>1,_=>0}) &&
        blocked==(name switch{"stand"=>2,"cover" or "raise"=>1,_=>0}) &&
        (final.First!=null)==(name is "both" or "stand") &&
        (final.Second==null)==(exits || name is "low" or "outside" or "near") &&
        s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"standing return");
    hits+=paid;blocks+=blocked;draws+=rng.State.Draws;
    Console.WriteLine($"{name} seat={seat} steps={s.Frame} hits={paid} blocks={blocked} touches={final.First?.Boundary.Frame},{final.Second?.Boundary.Frame} exit={final.Route!.End} draws={rng.State.Draws} checkpoints={Convert.ToHexString(digest.GetHashAndReset())}");
}
catch(Exception e){throw new InvalidDataException(label,e);}
if(separation)
{
    Check(steps==15040 && hits==58 && blocks==16 && keyChecks==4160 && pushes==48,"withdrawal totals");
    Console.WriteLine($"Q217 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(pushRecheck)
{
    Check(steps==30080 && hits==136 && blocks==32 && keyChecks==8320 && pushes==118,"ground push totals");
    Console.WriteLine($"Q215 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(runBrake)
{
    Check(steps==37600 && hits==166 && blocks==40 && keyChecks==10400 && pushes==0,"run brake totals");
    Console.WriteLine($"Q213 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(activeIntercept)
{
    Check(steps==30080 && hits==136 && blocks==32 && keyChecks==8320 && pushes==0,"active scan totals");
    Console.WriteLine($"Q211 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(thirdScan)
{
    Check(steps==26320 && hits==134 && blocks==28 && keyChecks==7280 && pushes==0,"third scan totals");
    Console.WriteLine($"Q209 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(walkIntercept)
{
    Check(steps==28200 && hits==150 && blocks==30 && keyChecks==7800 && pushes==0,"walk and run totals");
    Console.WriteLine($"Q207 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(runWhiff)
{
    Check(steps==26320 && hits==140 && blocks==28 && keyChecks==7280 && pushes==0,"far run totals");
    Console.WriteLine($"Q205 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(airBrake)
{
    Check(steps==30080 && hits==148 && blocks==44 && keyChecks==8320 && pushes==2,"air brake totals");
    Console.WriteLine($"Q203 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(airPush)
{
    Check(steps==26320 && hits==136 && blocks==32 && keyChecks==7280 && pushes==22,"aerial body totals");
    Console.WriteLine($"Q201 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(intercepts)
{
    Check(steps==15040 && hits==74 && blocks==22 && keyChecks==4160,"air intercept totals");
    Console.WriteLine($"Q195 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(airReplies)
{
    Check(steps==20680 && hits==110 && blocks==22 && keyChecks==5720,"aerial reply totals");
    Console.WriteLine($"Q193 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(closePursuit)
{
    Check(steps==22560 && hits==112 && blocks==24 && keyChecks==6240,"pursuit choices");
    Console.WriteLine($"Q192 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(pursuit)
{
    Check(steps==16920 && hits==82 && blocks==18 && keyChecks==4680,"pursuit totals");
    Console.WriteLine($"Q190 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(neutral)
{
    Check(steps==18800 && hits==80 && blocks==20 && keyChecks==3400,"neutral totals");
    Console.WriteLine($"Q187 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(fullControl)
{
    Check(steps==20680 && hits==92 && blocks==22 && keyChecks==2200,"motion counts");
    Console.WriteLine($"Q186 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(walks)
{
    Check(steps==26320 && hits==116 && blocks==28 && keyChecks==2800,"walk totals");
    Console.WriteLine($"Q185 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(retake)
{
    Check(steps==24440 && hits==122 && blocks==24 && tapChecks==480 && keyChecks==2600,"retake counts");
    Console.WriteLine($"Q184 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks} taps={tapChecks}");
    return;
}
if(guardStart)
{
    Check(steps==26320 && hits==130 && blocks==22 && pushes==26 && missing==32 && keyChecks==2800 &&
        draws==689868 && phaseChecks==948,"guard start totals");
    Console.WriteLine($"Q183 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks}");
    return;
}
if(contactRelease)
{
    Check(steps==24440 && hits==120 && blocks==20 && pushes==16 && missing==30 && keyChecks==2600,"contact release totals");
    Console.WriteLine($"Q181 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks}");
    return;
}
if(standing)
{
    Check(steps==28200 && hits==134 && blocks==30 && pushes==32 && missing==30 && keyChecks==3000,"standing totals");
    Console.WriteLine($"Q180 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks}");
    return;
}
if(reversals)
{
    Check(steps==16920 && hits==76 && blocks==18 && pushes==18 && missing==18 && keyChecks==1800,"reversal totals");
    Console.WriteLine($"Q179 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks}");
    return;
}
if(changes)
{
    Check(steps==28200 && hits==120 && blocks==30 && pushes==0 && missing==30 && keyChecks==3000,"guard edge totals");
    Console.WriteLine($"Q178 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks} keys={keyChecks}");
    return;
}
if(lows)
{
    Check(steps==15040 && hits==66 && blocks==12 && pushes==0 && missing==18,"low totals");
    Console.WriteLine($"Q177 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks}");
    return;
}
if(exits)
{
    Check(steps==13160 && hits==56 && pushes==168 && blocks==0 && missing==0,"exit totals");
    Console.WriteLine($"Q176 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals} phases={phaseChecks}");
    return;
}
Check(missing==8 && steps==16920 && hits==80 && blocks==8 && pushes==32,"route totals");
Console.WriteLine($"Q175 steps={steps} restores={steps} payments={hits} blocks={blocks} pushes={pushes} missing={missing} draws={draws} negatives={refusals}");
