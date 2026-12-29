using NewKOF.BattleCore.Combat;
using System.Security.Cryptography;
using System.Text.Json;
var selector=SourceCrouchNormalSelector.Parse(File.ReadAllBytes(args[0]),SourceCrouchNormalSelector.Fingerprint);
var body=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[1]),SourceGroundNormalBodyProgram.CrouchFingerprint);
var posture=SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[2]));
var geometry=SourceCrouchGeometry.Parse(File.ReadAllBytes(args[3]),SourceCrouchGeometry.Fingerprint);
var contact=new SourceCrouchContactGate();
var clock=new SourceCrouchAttackClock(selector,body,new SourceAuthoredPostureHost(posture));
int checks=0,ticks=0,hits=0,guards=0,payments=0,noContact=0,clears=0,replays=0;
void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
void Refuse(Action a,string why){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted "+why);}
var synthetic=contact.Begin(100,56,57);
Eq(synthetic.Consumed,false,"fresh ledger");
Refuse(()=>contact.Begin(100,56,56),"same identity");
Refuse(()=>contact.Begin(-1,56,57),"negative chronology");
if(args.Length==5)
{
    byte[] data=File.ReadAllBytes(args[4]);
    Eq(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(),"45e3282abe0814862d17b8c18135203482cbdb4f87fe6a771b49ee79eeed71c5","exact native contact projection");
    using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
    int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    int[] Ints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    uint[] Uints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    string L<T>(IEnumerable<T> x)=>string.Join(',',x);
    Eq(N(d,"contactRounds"),2,"actual independent native runs");
    Eq(S(d,"contactNativeDigest"),"c06d00a0ff07d91a9a28a430ff9336b695cd01e6366dd314d1aeeb3c809ca897","native contact digest");
    Eq(S(d,"parentGeometry"),"9572c93f6d7b0d6a5936dce6763b059eaad9b8bd7f25b5c03b9a5b60a637e0f5","prior geometry");
    foreach(var epoch in d.GetProperty("epochs").EnumerateArray())
    {
        var e=epoch.GetProperty("entry");var frames=epoch.GetProperty("frames");
        var first=frames[0].GetProperty("contact");
        var ledger=contact.Begin(N(first,"tick"),N(first,"attackerId"),N(first,"receiverId"));
        var f=new SourceCrouchSelectorFacts(N(e,"state"),S(e,"type"),B(e,"control"),N(e,"roundState"),N(e,"var59"),N(e,"var2"),B(e,"hitpause"),B(e,"prefixAccepted"),
            e.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToArray(),e.GetProperty("helperBank").ValueKind==JsonValueKind.Null?null:Ints(e,"helperBank"));
        var cursor=clock.Begin(f,N(e,"facing"));
        foreach(var frame in frames.EnumerateArray())
        {
            var n=frame.GetProperty("native");var geo=frame.GetProperty("geometry");var c=frame.GetProperty("contact");string id=$"{S(n,"route")}:{N(n,"seat")}:{N(n,"tick")}";
            var external=new SourceCrouchAttackExternal(N(n,"seed"),new SourceOpeningBank(Ints(n,"vars"),Uints(n,"fvarBits").Select(BitConverter.UInt32BitsToSingle).ToArray()),0,N(n,"roundState"),S(n,"peerMove"),B(n,"hitpause"),N(n,"contact"),N(n,"hit"),N(n,"guarded"),N(n,"reversed"));
            var step=clock.Step(cursor??throw new Exception(id+" missing attack cursor"),external);
            if(c.ValueKind==JsonValueKind.Null)
            {
                Eq(step.Attack,null,id+" source return");contact.Finish(ledger,step.Body);cursor=step.Attack;continue;
            }
            var ap=Uints(geo,"attackPos").Select(BitConverter.UInt32BitsToSingle).ToArray();
            var pp=Uints(geo,"peerPos").Select(BitConverter.UInt32BitsToSingle).ToArray();
            var g=geometry.Probe(step.Body.Anim,step.Body.Air,N(geo,"peerAnim"),N(geo,"peerDraw"),N(geo,"attackFace"),N(geo,"peerFace"),ap[0],ap[1],pp[0],pp[1]);
            var incoming=new SourceCrouchContactFacts(N(c,"tick"),N(c,"attackerId"),N(c,"receiverId"),N(c,"attackerLife"),N(c,"attackerPower"),N(c,"receiverLife"),N(c,"receiverPower"),
                N(c,"attackerMax"),N(c,"receiverMax"),B(c,"frozen"),S(c,"targetType"),S(c,"targetMove"),B(c,"targetGuard"),B(c,"targetGettingHit"),B(c,"targetGuarded"),B(c,"autoGuard"),B(c,"unguardable"),B(c,"kill"),B(c,"guardKill"),
                BitConverter.UInt32BitsToSingle(c.GetProperty("mulBits").GetUInt32()),N(c,"attackBase"),c.GetProperty("defense").GetDouble());
            var r=contact.Step(ledger,step.Body,g,incoming);
            var restored=JsonSerializer.Deserialize<SourceCrouchContactCursor>(JsonSerializer.Serialize(ledger))!;
            Eq(JsonSerializer.Serialize(contact.Step(restored,step.Body,g,incoming)),JsonSerializer.Serialize(r),id+" ledger replay");replays++;
            Eq(r.ActiveBefore?.Attr??0,N(c,"attr"),id+" source active attr");
            Eq(r.ActiveBefore?.Damage??0,N(c,"rawDamage"),id+" active raw damage");
            Eq(r.ActiveBefore?.GuardDamage??0,N(c,"rawChip"),id+" active raw chip");
            Eq(L(r.BeforeTargets),L(Ints(c,"beforeLedger")),id+" prior HitDef target ledger");
            Eq(L(r.AfterTargets),L(Ints(c,"afterLedger")),id+" post HitDef target ledger");
            Eq(r.Pending?.Outcome??0,N(c,"nativeResult"),id+" native outcome (1 hit / 2 guard)");
            var expected=c.GetProperty("pending");
            if(expected.ValueKind!=JsonValueKind.Null)
            {
                var p=r.Pending??throw new Exception(id+" missing actual contact");
                Eq(p.Damage,N(expected,"damage"),id+" pending native damage");
                Eq(p.GetPower,N(expected,"getPower"),id+" pending attacker power");
                Eq(p.GivePower,N(expected,"givePower"),id+" pending victim power");
                Eq(p.AttackerPause,N(expected,"attackerPause"),id+" native pre-end pause");
                Refuse(()=>contact.Step(r.Cursor,step.Body,g,incoming),id+" reject duplicate contact tick");
                Refuse(()=>contact.Step(r.Cursor with{NextTick=r.Cursor.NextTick+1},step.Body,g,incoming with{Tick=incoming.Tick+2}),id+" reject forged due tick");
                if(p.Outcome==1)hits++;else guards++;
            }
            else{Eq(r.Pending,null,id+" no phantom contact");if(g.Overlap)noContact++;}
            var expectedPaid=c.GetProperty("payment");
            if(expectedPaid.ValueKind!=JsonValueKind.Null)
            {
                var p=r.Paid??throw new Exception(id+" missing next tick payment");
                Eq(L(new[]{p.AttackerLife,p.AttackerPower,p.ReceiverLife,p.ReceiverPower}),L(expectedPaid.EnumerateArray().Select(x=>x.GetInt32())),id+" exact next committed payment");
                Refuse(()=>contact.Step(r.Cursor,step.Body,g,incoming),id+" reject duplicate paid tick");payments++;
            }
            else Eq(r.Paid,null,id+" no repeated payment");
            clears+=step.Body.Hits.Count(h=>h.ClearsPriorHitDef);ticks++;
            ledger=r.Cursor;cursor=step.Attack;
        }
    }
    Eq(ticks,1016,"all chronological collision ticks");
    Eq(hits,12,"real native hits");Eq(guards,12,"real native guards");Eq(noContact,352,"overlap without new contact");
    Eq(payments,24,"one actual payment per accepted first contact");Eq(clears,28,"actual source HitDef clears");
}
Console.WriteLine(JsonSerializer.Serialize(new{checks,ticks,hits,guards,payments,noContact,clears,replays,scopedFirstContact=true,fullHost=false}));
