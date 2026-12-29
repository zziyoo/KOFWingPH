using NewKOF.BattleCore.Combat;
using System.Security.Cryptography;
using System.Text.Json;
var selector=SourceCrouchNormalSelector.Parse(File.ReadAllBytes(args[0]),SourceCrouchNormalSelector.Fingerprint);
var body=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[1]),SourceGroundNormalBodyProgram.CrouchFingerprint);
var posture=SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[2]));
var geometry=SourceCrouchGeometry.Parse(File.ReadAllBytes(args[3]),SourceCrouchGeometry.Fingerprint);
var receiver=SourceCrouchReceiverShake.Parse(File.ReadAllBytes(args[4]),SourceCrouchReceiverShake.Fingerprint);
var chain=SourceCrouchReceiverSequence.Parse(File.ReadAllBytes(args[6]),receiver,SourceCrouchGroundRecovery.Parse(File.ReadAllBytes(args[7])),SourceCrouchGuardRecovery.Parse(File.ReadAllBytes(args[8])),SourceCrouchTripFlight.Parse(File.ReadAllBytes(args[9])),SourceCrouchTripBounce.Parse(File.ReadAllBytes(args[10])),SourceCrouchTripDown.Parse(File.ReadAllBytes(args[11])),SourceCrouchGuardRelease.Parse(File.ReadAllBytes(args[12])));
var oracle=new ChainOracle(chain,args.Skip(13).ToArray());
var contact=new SourceCrouchContactGate();var clock=new SourceCrouchAttackClock(selector,body,new SourceAuthoredPostureHost(posture));
int checks=0,contacts=0,ticks=0,transfers=0,replays=0,ground=0,guard=0,trip=0;
void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
void Refuse(Action a,string why){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted "+why);}
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
int[] Ints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
uint[] Uints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
string L<T>(IEnumerable<T>x)=>string.Join(',',x);
var damaged=File.ReadAllBytes(args[4]);damaged[^2]^=1;
Refuse(()=>SourceCrouchReceiverShake.Parse(damaged,SourceCrouchReceiverShake.Fingerprint),"mutated source");
if(args.Length==20)
{
    byte[] bytes=File.ReadAllBytes(args[5]);
    Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),"c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f","exact native receiver projection");

    using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
    Eq(S(d,"parentContact"),"45e3282abe0814862d17b8c18135203482cbdb4f87fe6a771b49ee79eeed71c5","prior exact contact proof");
    Eq(S(d,"receiverNativeDigest"),"c06d00a0ff07d91a9a28a430ff9336b695cd01e6366dd314d1aeeb3c809ca897","authentic native proof");
    foreach(var epoch in d.GetProperty("epochs").EnumerateArray())
    {
        (JsonElement Frame,SourceOpeningNormalHitDef Hit,SourceCrouchPending Pending,int Attack,SourceCrouchContactFacts Facts)? queued=null;
        var e=epoch.GetProperty("entry");var frames=epoch.GetProperty("frames");var first=frames[0].GetProperty("contact");
        var ledger=contact.Begin(N(first,"tick"),N(first,"attackerId"),N(first,"receiverId"));
        var f=new SourceCrouchSelectorFacts(N(e,"state"),S(e,"type"),B(e,"control"),N(e,"roundState"),N(e,"var59"),N(e,"var2"),B(e,"hitpause"),B(e,"prefixAccepted"),
            e.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToArray(),e.GetProperty("helperBank").ValueKind==JsonValueKind.Null?null:Ints(e,"helperBank"));
        var cursor=clock.Begin(f,N(e,"facing"));
        foreach(var frame in frames.EnumerateArray())
        {
            var n=frame.GetProperty("native");var geo=frame.GetProperty("geometry");var c=frame.GetProperty("contact");string id=$"{S(n,"route")}:{N(n,"seat")}:{N(n,"tick")}";
            var ext=new SourceCrouchAttackExternal(N(n,"seed"),new SourceOpeningBank(Ints(n,"vars"),Uints(n,"fvarBits").Select(BitConverter.UInt32BitsToSingle).ToArray()),
                0,N(n,"roundState"),S(n,"peerMove"),B(n,"hitpause"),N(n,"contact"),N(n,"hit"),N(n,"guarded"),N(n,"reversed"));
            var step=clock.Step(cursor??throw new Exception("Missing source attack clock"),ext);
            if(c.ValueKind==JsonValueKind.Null){contact.Finish(ledger,step.Body);break;}
            var ap=Uints(geo,"attackPos").Select(BitConverter.UInt32BitsToSingle).ToArray();var pp=Uints(geo,"peerPos").Select(BitConverter.UInt32BitsToSingle).ToArray();
            var g=geometry.Probe(step.Body.Anim,step.Body.Air,N(geo,"peerAnim"),N(geo,"peerDraw"),N(geo,"attackFace"),N(geo,"peerFace"),ap[0],ap[1],pp[0],pp[1]);
            var facts=new SourceCrouchContactFacts(N(c,"tick"),N(c,"attackerId"),N(c,"receiverId"),N(c,"attackerLife"),N(c,"attackerPower"),N(c,"receiverLife"),N(c,"receiverPower"),
                N(c,"attackerMax"),N(c,"receiverMax"),B(c,"frozen"),S(c,"targetType"),S(c,"targetMove"),B(c,"targetGuard"),B(c,"targetGettingHit"),B(c,"targetGuarded"),B(c,"autoGuard"),B(c,"unguardable"),B(c,"kill"),B(c,"guardKill"),
                BitConverter.UInt32BitsToSingle(c.GetProperty("mulBits").GetUInt32()),N(c,"attackBase"),c.GetProperty("defense").GetDouble());
            var r=contact.Step(ledger,step.Body,g,facts);
            if(r.Paid!=null){var q=queued??throw new Exception("Payment without contact");oracle.Run(q.Frame,q.Hit,q.Pending,r.Paid,q.Attack,q.Facts);queued=null;}
            if(r.Pending!=null)
            {
                if(queued.HasValue)throw new Exception("Duplicate contact custody");queued=(frame,r.ActiveBefore!,r.Pending,step.Body.State,facts);
                var expected=frame.GetProperty("receiver");var initial=expected.GetProperty("initial");
                var shake=receiver.Begin(step.Body.State,r.ActiveBefore!,r.Pending,facts.TargetType,N(geo,"peerFace"),N(expected,"previousAnim"),S(expected,"previousPhysics"));
                Eq(shake.State,N(initial,"state"),id+" native receiver admission");
                Eq(shake.Time,N(initial,"time"),id+" initial time");
                Eq(shake.Anim,N(initial,"anim"),id+" previous receiver animation kept");
                Eq(shake.Facing,N(initial,"face"),id+" entry facing");
                Eq(shake.Shake,N(initial,"shake"),id+" native entry shake");Eq(shake.HitTime,N(initial,"hitTime"),id+" native entry hit clock");
                Eq(shake.GroundType,N(initial,"hitType"),id+" actual ground type");
                Eq(shake.ReactionAnim,N(initial,"hitAnim"),id+" actual reaction anim type");
                Eq(shake.Fall,B(initial,"fall"),id+" actual fall flag");Eq(shake.Type,S(initial,"typeText"),id+" entry posture");
                Eq(shake.Physics,S(initial,"physicsText"),id+" entry physics");
                Eq(shake.Control,B(initial,"ctrl"),id+" initial control");Eq(shake.Move,S(initial,"moveText"),id+" raw receiver move type");
                if(shake.State==5070)trip++;else if(shake.State==5000)ground++;else guard++;
                Refuse(()=>receiver.Validate(shake with{Shake=-1}),id+" malformed shake");
                Refuse(()=>receiver.Validate(shake with{Time=-1}),id+" malformed time");
                Refuse(()=>receiver.Validate(shake with{HeaderLoaded=true}),id+" forged prematurely loaded header");
                foreach(var x in expected.GetProperty("timeline").EnumerateArray())
                {
                    var before=x.GetProperty("before");var end=x.GetProperty("end");
                    Eq(shake.State,N(before,"state"),id+" body state");Eq(shake.Time,N(before,"time"),id+" body clock");
                    Eq(shake.Anim,N(before,"anim"),id+" body anim");if(shake.Air.HasValue)Eq(shake.Air.Value,N(before,"air"),id+" body AIR");
                    Eq(shake.Facing,N(x,"ownFacing"),id+" live receiver facing");
                    var a=receiver.Step(shake,B(x,"heldDown"),N(x,"peerFacing"),N(x,"var1"));
                    var restored=JsonSerializer.Deserialize<SourceCrouchShakeCursor>(JsonSerializer.Serialize(shake))!;
                    Eq(JsonSerializer.Serialize(receiver.Step(restored,B(x,"heldDown"),N(x,"peerFacing"),N(x,"var1"))),JsonSerializer.Serialize(a),id+" source replay");replays++;
                    Eq(a.BeforeBody.Type,S(before,"typeText"),id+" deferred receiver header type");
                    Eq(a.BeforeBody.Physics,S(before,"physicsText"),id+" deferred receiver header physics");
                    Eq(a.BeforeBody.Move,S(before,"moveText"),id+" deferred body move type");
                    Eq(L(a.Sites),L(Ints(x,"sites")),id+" native ordered source sites");
                    int? target=x.GetProperty("target").ValueKind==JsonValueKind.Null?null:N(x,"target");
                    Eq(a.TargetState,target,id+" actual source transfer");
                    ticks++;
                    if(target.HasValue){Eq(a.Cursor,null,id+" explicit destination boundary");transfers++;break;}
                    shake=a.Cursor??throw new Exception("missing shake cursor");
                    Eq(shake.State,N(end,"state"),id+" end receiver state");Eq(shake.Time,N(end,"time"),id+" end Time");
                    Eq(shake.Anim,N(end,"anim"),id+" end animation");Eq(shake.Air,N(end,"air"),id+" end AIR");
                    Eq(shake.Shake,N(end,"shake"),id+" end hitshake countdown");Eq(shake.Move,S(end,"moveText"),id+" end receiver move");Eq(shake.HitTime,N(end,"hitTime"),id+" end hit clock");
                }
                contacts++;
            }
            ledger=r.Cursor;cursor=step.Attack;
        }
        Eq(queued.HasValue,false,"payment fully linked");
    }
    Eq(contacts,24,"actual contacts");Eq(ticks,312,"actual source hitshake body ticks");Eq(transfers,24,"actual destination requests");
    Eq(ground,8,"ground hits");Eq(guard,12,"guards");Eq(trip,4,"trips");
}
oracle.Finish();
Console.WriteLine(JsonSerializer.Serialize(new{checks,contacts,ticks,transfers,replays,ground,guard,trip,receiverShakeOnly=true,fullHost=false}));
