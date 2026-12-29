using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

// Deliberately partial receiver-tail boundary. Only the passive human's
// recovery request is source-owned. Actor order, position/edge queries,
// all other root-bank inputs and positive body admission remain exterior.
public sealed class ReceiverTailLatchGate
{
    readonly RecoveryRootGate recovery; readonly RecoveryAbsenceProof absence;
    readonly Dictionary<string,Dictionary<int,JsonElement>> rows;
    readonly Dictionary<string,int> next = new();
    int ticks,checks,ends,starts;
    public sealed record Handoff(string Route,int Tick,SourceCrouchChainFacts ReceiverInput);
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    void Eq<T>(T a,T b,string tag){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception(tag+": expected "+b+", got "+a);checks++;}
    public ReceiverTailLatchGate(string path,RecoveryRootGate recovery,RecoveryAbsenceProof absence)
    {
        this.recovery=recovery;this.absence=absence;
        var raw=File.ReadAllBytes(path);Eq(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),"a2c316f2f352ba60851c95c9d4a55f14799c22eedd9ddeb8af574fac2167a938","exact paired receiver-only tail evidence");
        using var d=JsonDocument.Parse(raw);Eq(N(d.RootElement,"rounds"),2,"independent native runs");rows=d.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(c=>S(c,"route"),c=>c.GetProperty("ticks").EnumerateArray().ToDictionary(t=>N(t,"tick"),t=>t.Clone()));Eq(rows.Count,14,"actual receiver-only routes");
    }
    public bool Applies(string route,int tick)=>rows.TryGetValue(route.Replace(".log.gz",""),out var r)&&r.ContainsKey(tick);
    public void Begin(RecoveryRootGate.Handoff h,SourceCrouchExchangeStep step)
    {
        if(!Applies(h.Route,h.Tick+1))return;
        Eq(step.Attack!.Attack,null,"actual normal returned");Eq(step.Next?.Receiver!=null,true,"actual receiver remains");
        var f=recovery.Export(h.Route,h.Tick+1);Eq(f.Receiver.Vars[4],0,"continuous derived receiver recovery latch");
        next.Add(h.Route,h.Tick+1);starts++;
    }
    public Handoff Step(string route,SourceCrouchApproachExchangeCursor cur,SourceCrouchChainFacts raw)
    {
        route=route.Replace(".log.gz","");int t=cur.Exchange.Tick,seat=1-(route[0]-'0');string tag=route+":"+t;
        Eq(next[route],t,tag+" contiguous latch custody");Eq(cur.Exchange.Attack,null,tag+" no more attack");Eq(cur.Exchange.Receiver!=null,true,tag+" actual receiver");Eq(absence.Covers(route,t,seat),true,tag+" direction-only helper proof");
        var z=rows[route][t].GetProperty("roots").EnumerateArray().Single(z=>N(z,"seat")==seat);
        // Human selector remains an explicitly exterior fact at this boundary.
        // All observed stages are checked, not used to supply the next latch.
        var prior=z.GetProperty("prior");var st=z.GetProperty("stages");
        var banks=new[]{prior,st.GetProperty("pre-1"),st.GetProperty("body"),st.GetProperty("postBody"),st.GetProperty("end")};
        foreach(var b in banks){var v=b.GetProperty("var");Eq(v[59].GetInt32() is -1 or 0,true,tag+" observed human selector");Eq(v[4].GetInt32(),0,tag+" independently expected zero recovery latch");}
        Eq(z.GetProperty("sites2").EnumerateArray().Any(x=>x.GetInt32()==36),false,tag+" recovery-set writer absent");
        Eq(st.GetProperty("pre-1").GetProperty("names").EnumerateArray().Any(x=>x.GetString()=="recovery"),false,tag+" native recovery command absent");
        Eq(raw.Var4,0,tag+" receiver body input independent comparison");
        // Site35 may reset zero; site36 cannot set6 absent x+a/helper
        // request in the human body, site37 cannot decrement zero. No
        // additional root facts or source edge admission are asserted.
        return new(route,t,raw with{Var4=0});
    }
    public void Verify(Handoff h,SourceCrouchExchangeStep step)
    {Eq(step.Attack,null,"no invented attack");Eq(step.Receiver!=null,true,"actual receiver body");next[h.Route]=h.Tick+1;ticks++;if(step.Next==null)ends++;}
    public void Finish(){Eq(ticks,242,"all receiver tail latches");Eq(starts,14,"real attack returns");Eq(ends,14,"actual receiver tails complete");Console.WriteLine($"Q244 LATCH PASS: {ticks} receiver-only scoped recovery latches, {starts} attack returns, {ends} receiver returns, {checks} checks; full tail root ownership remains exterior.");}
}
