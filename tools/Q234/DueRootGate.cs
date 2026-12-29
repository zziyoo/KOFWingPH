using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

// First due tick only. Native observations supply explicit exterior context,
// while the carried banks, RNG, first contact and receiver admission are owned.
public sealed record DueRootHandoff(SourceCrouchExchangeAttackFacts Attack,bool[] Known,SourceCrouchRootBankChain.QuietCarry Receiver,SourceCrouchPaid Paid,SourceCrouchChainCursor Admission);
public sealed class DueRootGate
{
    private readonly SourceCrouchRootBankChain program;
    private readonly RecoveryAbsenceProof? absence;
    private readonly Dictionary<string,SourcePrecontactFrontier> frontiers;
    private readonly SourceCrouchReceiverSequence chain;
    private readonly SourceGroundNormalBodyProgram body;
    private readonly Dictionary<string,JsonElement> rows;
    private int checks,roots,draws,restores,contacts,rejects,mutants,velocityMutants,maskedLate;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    private static int[] A(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    private static uint[] U(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    private static string L<T>(IEnumerable<T>x)=>string.Join(',',x);
    private void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
    private void Refuse(Action action,string reason){try{action();}catch(ArgumentException){rejects++;return;}throw new Exception(reason+" accepted");}
    public DueRootGate(string path,SourceCrouchRootBankChain p,Dictionary<string,SourcePrecontactFrontier> f,SourceCrouchReceiverShake shake,SourceCrouchReceiverSequence c,SourceGroundNormalBodyProgram b,RecoveryAbsenceProof? absence=null)
    {
        this.absence=absence;program=p;frontiers=f;chain=c;body=b;
        var raw=File.ReadAllBytes(path);
        Eq(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),"a10a63b72021cddd375b84a687fe298b0fd5f531f11d841d274389c1d8ef0e23","exact two native first-due observations");
        using var d=JsonDocument.Parse(raw);
        Eq(N(d.RootElement,"rounds"),2,"independent native captures");
        rows=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        Eq(rows.Count,24,"native first-contact due routes");
    }
    public DueRootHandoff Step(string route,SourceCrouchApproachExchangeCursor cursor)
    {
        route=route.Replace(".log.gz","");var scene=rows[route];var ex=cursor.Exchange;var pend=ex.Ledger.Pending??throw new Exception("No geometric pending contact");
        var receipt=ex.Receipt??throw new Exception("No geometric receiver receipt");
        var attack=ex.Attack??throw new Exception("No active attacker");
        var frontier=frontiers[route];var at=route+":"+ex.Tick;
        Eq(ex.Tick,pend.DueTick,at+" first payment time");Eq(ex.Tick,N(scene,"due"),at+" native due time");Eq(frontier.Tick+1,ex.Tick,at+" computed frontier continuity");
        Eq(ex.Pause,11,at+" computed attack freeze");Eq(ex.ContactAge,1,at+" computed first contact age");Eq(ex.Ledger.ActiveTarget,ex.Ledger.ReceiverId,at+" geometry target identity");
        var paid=new SourceCrouchPaid(pend.AttackerLife,Math.Min(pend.AttackerMax,checked(pend.AttackerPower+pend.GetPower)),checked(pend.ReceiverLife-pend.Damage),Math.Min(pend.ReceiverMax,checked(pend.ReceiverPower+pend.GivePower)));
        var rx=chain.Begin(ex.Tick,receipt.Attack,receipt.Hit,pend,paid,receipt.TargetType,receipt.AttackFacing,receipt.PeerFacing,receipt.PeerAnim,receipt.PeerPhysics,receipt.PeerX,receipt.PeerY,receipt.Var40);
        var sh=rx.Shake??throw new Exception("No receiver at first due");
        int seed=frontier.Seed;int attacker=route[0]-'0';
        SourceCrouchRootBankChain.QuietCarry? aBank=null,rBank=null;
        var obs=scene.GetProperty("roots").EnumerateArray().ToArray();
        foreach(var z in obs)
        {
            var n=z.GetProperty("pre");var peer=z.GetProperty("peer");var prior=z.GetProperty("prior");int seat=N(z,"seat");bool a=seat==attacker;string id=at+":"+seat;
            Eq(seed,N(n,"rng"),id+" global carried seed");var old=frontier.Seats[seat];
            var nv=A(prior,"var");var fv=U(prior,"fvarBits");
            for(int i=0;i<60;i++)if(old.Vars[i] is int val)Eq(val,nv[i],id+" carried prior int "+i);
            for(int i=0;i<40;i++)if(old.Floats[i] is float val)Eq(BitConverter.SingleToUInt32Bits(val),fv[i],id+" carried prior float "+i);
            var state=a?attack.State:sh.State;var time=a?attack.Time:sh.Time;var anim=a?attack.Anim:sh.Anim;var type=a?"C":sh.Type;var move=a?attack.Move:sh.Move;var face=a?attack.Facing:sh.Facing;
            var peerState=a?sh.State:attack.State;var peerTime=a?sh.Time:attack.Time;var peerType=a?sh.Type:"C";var peerMove=a?sh.Move:attack.Move;
            Eq(state,N(n,"state"),id+" computed state");Eq(time,N(n,"time"),id+" computed time");Eq(anim,N(n,"anim"),id+" computed anim");Eq(type,S(n,"typeText"),id+" computed type");Eq(move,S(n,"moveText"),id+" computed move");Eq(face,N(n,"face"),id+" computed facing");Eq(false,B(n,"ctrl"),id+" computed control");
            Eq(peerState,N(peer,"state"),id+" computed peer state");Eq(peerTime,N(peer,"time"),id+" computed peer time");Eq(peerType,S(peer,"typeText"),id+" computed peer type");Eq(peerMove,S(peer,"moveText"),id+" computed peer move");Eq(false,B(peer,"ctrl"),id+" computed peer control");
            int life=a?pend.AttackerLife:pend.ReceiverLife,power=a?pend.AttackerPower:pend.ReceiverPower,peerLife=a?pend.ReceiverLife:paid.AttackerLife;
            Eq(life,N(n,"life"),id+" prior unpaid own life");Eq(power,N(n,"power"),id+" prior unpaid own power");Eq(peerLife,N(peer,"life"),id+" ordered peer life");
            Eq(a?ex.ContactAge:0,N(n,"contact"),id+" contact age");Eq(a&&pend.Outcome==1?ex.ContactAge:0,N(n,"hit"),id+" hit age");Eq(a&&pend.Outcome==2?ex.ContactAge:0,N(n,"blocked"),id+" guard age");Eq(a?ex.Pause:0,N(n,"hitPause"),id+" source freeze");Eq(a,B(n,"frozen"),id+" frozen scheduler");
            float x=a?cursor.AttackX:rx.X,px=a?rx.X:cursor.AttackX;
            var v=U(n,"xyvvBits");var pv=U(peer,"xyvvBits");
            Eq(BitConverter.SingleToUInt32Bits(x),v[0],id+" computed own position");Eq(BitConverter.SingleToUInt32Bits(px),pv[0],id+" computed peer position");
            Eq(v[1],0u,id+" grounded root y");Eq(pv[1],0u,id+" grounded peer y");
            // Previous and receiver's previous animation time, physical command names
            // and neutral velocity are still admitted exterior observations.
            var expected=z.GetProperty("stages").GetProperty("pre-1");
            var f=new SourceCrouchRootBankFacts(state,N(n,"prev"),time,anim,a?body.AnimTime(attack.Anim,attack.Air):N(n,"animTime"),type,move,false,face,x,0,BitConverter.UInt32BitsToSingle(v[2]),BitConverter.UInt32BitsToSingle(v[3]),life,power,seed,
                old.Vars.Select(v=>v??0).ToArray(),old.Floats.Select(v=>v??0).ToArray(),peerState,peerTime,peerType,peerMove,false,peerLife,px,0,BitConverter.UInt32BitsToSingle(pv[3]),expected.GetProperty("names").EnumerateArray().Select(x=>x.GetString()!).ToArray(),old.Vars.Select(v=>v.HasValue).ToArray(),old.Floats.Select(v=>v.HasValue).ToArray());
            if(a)Eq(f.AnimTime,N(n,"animTime"),id+" source-owned attacker animation clock");
            var ctx=new SourceCrouchDueContactContext(a,a?ex.Pause:0,a?ex.ContactAge:0,a&&pend.Outcome==1?ex.ContactAge:0,a&&pend.Outcome==2?ex.ContactAge:0,a?1:0,receipt.Hit.Id,a?0:pend.Damage,a?0:rx.HitX,a?rx.HitX:0,a?0:sh.Shake);bool recZero=!a&&absence?.Covers(route,ex.Tick,seat)==true;
            if(recZero){Eq(old.Vars[4],0,id+" proven receiver prior recovery latch");ctx=ctx with{RecoveryHelperZero=true};}

            Eq(ctx.OwnDamage,N(prior,"pendingDamage"),id+" computed pending damage");
            Eq(BitConverter.SingleToUInt32Bits(ctx.OwnHitX),BitConverter.SingleToUInt32Bits(prior.GetProperty("hitX").GetSingle()),id+" computed hit velocity");
            Eq(A(z,"sites1").Contains(95),false,id+" exterior detector no-copy boundary");
            var (r,carry,maybeLate)=program.ExecuteFirstDue(f,ctx,true);
            Refuse(()=>program.ExecuteFirstDue(f,ctx,false),id+" missing detector boundary");
            Refuse(()=>program.ExecuteFirstDue(f with{Y=-1},ctx,true),id+" airborne root");
            Refuse(()=>program.ExecuteFirstDue(f with{Seed=0},ctx,true),id+" invalid seed");
            Refuse(()=>program.ExecuteFirstDue(f,ctx with{Pause=ctx.Pause+1},true),id+" wrong due clock");
            Refuse(()=>program.ExecuteFirstDue(f,ctx with{TargetCount=2},true),id+" foreign target count");
            var seeded=program.ExecuteFirstDue(f with{Seed=f.Seed==int.MaxValue-1?f.Seed-1:f.Seed+1},ctx,true);
            Eq(seeded.Carry.Seed!=carry.Seed,true,id+" mutated seed detected");mutants++;
            if(a){var shifted=program.ExecuteFirstDue(f,ctx with{PeerHitX=ctx.PeerHitX+1f},true);Eq(shifted.Carry.Floats[18]!=carry.Floats[18],true,id+" peer hit velocity mutation changes authored bank");velocityMutants++;}
            if(maybeLate.Length>0)maskedLate++;


            var ss=JsonSerializer.Serialize(f);var cs=JsonSerializer.Serialize(ctx);var restored=program.ExecuteFirstDue(JsonSerializer.Deserialize<SourceCrouchRootBankFacts>(ss)!,JsonSerializer.Deserialize<SourceCrouchDueContactContext>(cs)!,true);
            Eq(JsonSerializer.Serialize((r,carry,maybeLate),new JsonSerializerOptions{IncludeFields=true}),JsonSerializer.Serialize(restored,new JsonSerializerOptions{IncludeFields=true}),id+" actual negative restore");restores++;
            var actualLate=A(z,"sites1");
            Eq(carry.Writes.All(actualLate.Contains),true,id+" definite late writes");
            Eq(actualLate.All(k=>carry.Writes.Contains(k)||maybeLate.Contains(k)),true,id+" actual late writes covered");
            Eq(maybeLate.All(k=>k is 47 or 50 or 54),true,id+" only bounded helper-dependent var3 late guard");
            string mask=L(Enumerable.Range(0,60).Where(i=>!carry.Vars[i].HasValue));
            Eq(a?mask is "1,36,37" or "36,37":mask==(state is 150 or 152?recZero?"3,36,37":"3,4,36,37":recZero?"36,37":"4,36,37"),true,id+" explicit unresolved bank mask="+mask);if(recZero)Eq(carry.Vars[4],0,id+" derived receiver recovery latch");
            foreach(var (minus,yes,maybe,actual) in new[]{(-3,r.Fired3,r.Maybe3,A(z,"sites3")),(-2,r.Fired2,r.Maybe2,A(z,"sites2"))}){Eq(yes.All(k=>!program.DueTraceSite(minus,k)||actual.Contains(k)),true,id+" actual definite negative sites extra="+L(yes.Where(k=>program.DueTraceSite(minus,k)).Except(actual))+" expected="+L(actual));Eq(actual.All(k=>yes.Contains(k)||maybe.Contains(k)),true,id+" observed negative sites missing="+L(actual.Except(yes).Except(maybe)));}
            Eq(r.Seed,N(expected,"rng"),id+" computed root seed");
            var es=A(expected,"var");var ef=U(expected,"fvarBits");
            for(int i=0;i<60;i++)if(r.Vars[i] is int val)Eq(val,es[i],id+" computed root var "+i);
            for(int i=0;i<40;i++)if(r.Floats[i] is float val)Eq(BitConverter.SingleToUInt32Bits(val),ef[i],id+" computed root float "+i);
            Eq(L(r.Draws.Select(x=>x.Site)),a?"":"56,141,142",id+" source RNG sites");
            Eq(r.Floats.All(x=>x.HasValue),true,id+" no unknown float slots");
            var dd=z.GetProperty("draws").EnumerateArray().ToArray();
            Eq(r.Draws.Length,dd.Length,id+" RNG count");for(int i=0;i<dd.Length;i++){Eq(r.Draws[i].Before,dd[i][1].GetInt32(),id+" RNG before");Eq(r.Draws[i].After,dd[i][2].GetInt32(),id+" RNG after");}draws+=dd.Length;
            var prebody=z.GetProperty("stages").GetProperty("body");Eq(carry.Seed,N(prebody,"rng"),id+" actual positive entry seed");var bi=A(prebody,"var");var bf=U(prebody,"fvarBits");
            for(int i=0;i<60;i++)if(carry.Vars[i] is int val)Eq(val,bi[i],id+" computed positive input var "+i);
            for(int i=0;i<40;i++)if(carry.Floats[i] is float val)Eq(BitConverter.SingleToUInt32Bits(val),bf[i],id+" computed positive input float "+i);
            seed=carry.Seed;if(a)aBank=carry;else rBank=carry;roots++;
        }
        var ab=aBank??throw new Exception("Missing attacker roots");var rb=rBank??throw new Exception("Missing receiver roots");
        contacts++;
        return new(new(ab.Seed,new SourceOpeningBank(ab.Vars.Select(v=>v??0).ToArray(),ab.Floats.Select(v=>v??0).ToArray()),0,2),ab.Vars.Select(v=>v.HasValue).ToArray(),rb,paid,rx);
    }
    public SourceCrouchChainFacts LinkReceiver(DueRootHandoff d,SourceCrouchChainFacts old)
    {
        var r=d.Receiver;
        // The earlier shake-only adapter used seed=1 and var59=-1 placeholders
        // because no RNG or those slots are consumed on this first receiver body.
        // Actual native positive-entry seed and bank were already checked above.
        // Var1 is the only bank value actually used by the admitted shake body.
        Eq(r.Vars[1].HasValue&&r.Vars[59].HasValue&&r.Vars[55].HasValue,true,"known receiver selector and authored latches");
        Eq(r.Vars[1]!.Value,old.Var1,"computed receiver selector at first shake body");
        return old with{Seed=r.Seed,Var1=r.Vars[1]!.Value,Var59=r.Vars[59]!.Value,Var55=r.Vars[55]!.Value,Var4=r.Vars[4]??old.Var4};
    }
    public void Verify(DueRootHandoff d,SourceCrouchExchangeStep step)
    {
        Eq(step.Contact?.Paid,d.Paid,"actual host settlement exactly once");
        Eq(JsonSerializer.Serialize(step.ReceiverBefore),JsonSerializer.Serialize(d.Admission),"actual host admission matches source receipt");
    }
    public void Finish(){Eq(roots,48,"first due roots");Eq(contacts,24,"due routes");Eq(restores,48,"due restores");Eq(draws,72,"first-due RNG draws");Eq(rejects,240,"negative admission mutants refused");Eq(mutants,48,"altered seeds distinguished");Eq(velocityMutants,24,"altered peer hit velocities distinguished");Eq(maskedLate,12,"guard receiver helper-dependent late masks");Console.WriteLine($"Q234 DUE PASS: {roots} roots through {contacts} actual settlements, {draws} RNG draws, {restores} restores, {rejects} rejections, {mutants} seed mutants, {velocityMutants} hit velocity mutants, {maskedLate} explicitly masked late roots, {checks} checks.");}
}
