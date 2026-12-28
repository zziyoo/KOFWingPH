using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

static class RecoveryComponentCheck
{
    static void Check(bool valid,string reason){if(!valid)throw new InvalidDataException(reason);}
    static JsonElement[] Raw(string path,string prefix)=>File.ReadLines(path).Where(x=>x.StartsWith(prefix)).Select(x=>JsonDocument.Parse(x[prefix.Length..]).RootElement.Clone()).ToArray();
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    public static object Run(string path,SourceOpeningGraphState g,SourceOpeningContactProgram contact,string product)
    {
        var p=SourceOpeningRecoveryProgram.Parse(File.ReadAllBytes(product),SourceOpeningRecoveryProgram.Fingerprint);
        var hit=g.Contact!;int seat=hit.ReceiverSeat;
        var cursor=g.Session.Persistent!.Roots[seat];
        var motion=g.Roots[seat].Motion!;
        int facing=seat==0?1:-1;
        // Explicit isolated component boundary: the prior graph is real Core
        // state, while the next positive-pass seed is observed because this
        // test does not yet run the subsequent global negative passes.
        var pos=Raw(path,"Q149POS ").Single(x=>N(x,"tick")==332&&N(x,"seat")==seat&&S(x,"stage")=="pre");
        int seed=N(pos,"seed");
        var bank=g.Session.Session.Roots[seat];
        cursor=contact.BeginGroundRecovery(cursor,new(bank.Vars,bank.Floats),hit,facing,-facing);
        Check(cursor.State==5001&&cursor.Time==0&&cursor.Air==0&&cursor.AnimTime==-5,"5000 must transfer to 5001 with reset AIR");
        var steps=new List<object>();int? dust=null;
        for(int t=332;t<=342;t++){
            // Roundtrip every input checkpoint; reproduce the component
            // result against a distinct object, never the native result.
            var cp=JsonSerializer.SerializeToUtf8Bytes(new ComponentCheckpoint(cursor,motion,hit,dust,seed));
            var restored=JsonSerializer.Deserialize<ComponentCheckpoint>(cp)!;
            Check(cp.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(restored)),"Component canonical checkpoint");
            var a=p.Run(cursor,motion,hit,facing,5000,dust,seed);
            var b=p.Run(restored.Cursor,restored.Motion,restored.Hit,facing,5000,restored.Dust,restored.Seed);
            Check(JsonSerializer.Serialize(a)==JsonSerializer.Serialize(b),"Component deterministic restore");
            Check(cp.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(new ComponentCheckpoint(cursor,motion,hit,dust,seed))),"Component input immutable");
            void Reject(Action f){try{f();}catch(ArgumentException){return;}throw new InvalidDataException("Unproved recovery accepted");}
            Reject(()=>p.Run(cursor with{Air=cursor.Air+1},motion,hit,facing,5000,dust,seed));
            Reject(()=>p.Run(cursor,motion,hit with{ReceiverHitShake=1},facing,5000,dust,seed));
            Reject(()=>p.Run(cursor,motion,hit,facing,0,dust,seed));
            var next=a.Returned?a.Body:a.Body with{Time=a.Body.Time+1,Air=a.Body.Air+1,AnimTime=p.AnimTime(a.Body.Anim,a.Body.Air+1)};
            steps.Add(new{tick=t,x=a.Motion.X,vx=a.Motion.Vx,hitTime=a.HitTime,dustAge=a.DustAge,defenseReset=a.DefenseReset,mask=a.Mask,state=next.State,time=next.Time,animation=next.Anim,air=next.Air,actionAnimationTime=a.Body.AnimTime,ctrl=next.Ctrl,move=a.Returned?"I":"H",physics="S",seedBefore=seed,seedAfter=a.Seed,fired=a.Fired});
            Check(a.Returned==(t==342),"Unexpected recovery transfer");
            cursor=next;motion=a.Motion;hit=hit with{ReceiverHitTime=a.HitTime};dust=a.DustAge;seed=a.Seed;
        }
        return new{path=Path.GetFileName(path),seat,steps};
    }
    private sealed record ComponentCheckpoint(SourceOpeningOwnedCursor Cursor,SourceOpeningGroundMotion Motion,SourceOpeningContactPending Hit,int? Dust,int Seed);
}
