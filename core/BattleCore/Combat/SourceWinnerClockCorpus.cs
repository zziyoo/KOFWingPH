using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Independent source-owner receipt retained by the generated fighter when its winner root can write a native bank.</summary>
public sealed class SourceWinnerClockCorpus {
    internal sealed record Origin(int State,int Animation,SourceWinnerIntegerWrite[] Writes);
    internal int Anchor {get;}
    internal int Terminal {get;}
    internal IReadOnlyDictionary<string,Origin> Origins {get;}
    private SourceWinnerClockCorpus(int anchor,int end,Dictionary<string,Origin> origins)=>(Anchor,Terminal,Origins)=(anchor,end,origins);

    internal static SourceWinnerClockCorpus Parse(JsonElement doc){
        static void Keys(JsonElement e,params string[] keys){
            if(e.ValueKind!=JsonValueKind.Object||!e.EnumerateObject().Select(p=>p.Name).Order(StringComparer.Ordinal)
               .SequenceEqual(keys.Order(StringComparer.Ordinal)))throw new ArgumentException("Invalid winner source corpus fields.");
        }
        static int Bounded(JsonElement e,string key,int maximum=int.MaxValue){
            if(!e.TryGetProperty(key,out var json)||json.ValueKind!=JsonValueKind.Number||!json.TryGetInt32(out int value)||
               value<0||value>maximum)throw new ArgumentException("Invalid winner source corpus operand: "+key);
            return value;
        }
        static JsonElement[] List(JsonElement e,string k,int max){
            var v=e.GetProperty(k);if(v.ValueKind!=JsonValueKind.Array||v.GetArrayLength()>max)throw new ArgumentException("Invalid winner corpus rows.");
            return v.EnumerateArray().ToArray();
        }
        Keys(doc,"anchor","terminal","branches");int anchor=Bounded(doc,"anchor"),end=Bounded(doc,"terminal");
        var out_=new Dictionary<string,Origin>(StringComparer.Ordinal);var occupied=new HashSet<int>{anchor};
        if(!occupied.Add(end))throw new ArgumentException("Winner source anchor aliases its end.");
        foreach(var b in List(doc,"branches",17)){
            Keys(b,"branch","state","animation","writes");if(b.GetProperty("branch").ValueKind!=JsonValueKind.String)throw new ArgumentException("Invalid winner source branch.");
            string key=b.GetProperty("branch").GetString()!;int state=Bounded(b,"state"),anim=Bounded(b,"animation");var ws=new List<SourceWinnerIntegerWrite>();
            foreach(var w in List(b,"writes",16)){
                Keys(w,"controller","slot","first","last","value");var write=new SourceWinnerIntegerWrite(Bounded(w,"controller"),Bounded(w,"slot",59),
                    Bounded(w,"first",3600),Bounded(w,"last",3600),Bounded(w,"value",1));
                if(write.Value!=1||write.First>write.Last||ws.Count>0&&ws[^1].Controller>=write.Controller)throw new ArgumentException("Invalid winner source write.");
                ws.Add(write);
            }
            if(!SourceObjectDefinition.ValidId(key)||!occupied.Add(state)||!out_.TryAdd(key,new(state,anim,ws.ToArray())))
                throw new ArgumentException("Ambiguous winner source branch, state or return.");
        }
        if(out_.Count==0)throw new ArgumentException("Missing actual winning-state branches in source corpus.");
        return new(anchor,end,out_);
    }
}

public sealed partial class SourceObjectPlan {
    internal void ValidateWinnerSourceCorpus(FighterDefinition fighter,int seat){
        var evidence=fighter.WinnerClockCorpus;
        if(evidence is null && !_resultBankSeat[seat])return;
        if(evidence is null || !_resultBankSeat[seat] || fighter.SourceNeutral is not {} neutral)
            throw new ArgumentException("Actual winner clock requires its paired source fighter and complete program.");
        var roots=_winnerRootBranches[seat];
        bool Matches(SourceWinnerRootBranch r){
            var e=evidence.Origins[r.Branch];
            return r.SourceState==e.State&&r.Animation==e.Animation&&(r.TimeWinIntegerWrites??[]).SequenceEqual(e.Writes);
        }
        if(evidence.Anchor!=_resultBankAnchor[seat] || evidence.Terminal!=_resultBankTerminal[seat] || !roots.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(evidence.Origins.Keys) || roots.Values.Any(r=>!Matches(r)))
            throw new ArgumentException("Winner state, animation or write belongs to a different fighter source branch.");
        var occupied=fighter.Moves.Where(m=>m.SourceProgram is not null).Select(m=>m.SourceProgram!.State).Append(neutral.State).ToHashSet();
        var ids=_rules.Where(r=>r.OwnerSeat==seat).Select(r=>r.TargetDefinitionId).ToHashSet(StringComparer.Ordinal);
        bool added;do{added=false;foreach(var r in _rules)if(r.ParentDefinitionId is {} parent && ids.Contains(parent))added|=ids.Add(r.TargetDefinitionId);}while(added);
        foreach(var id in ids)foreach(var p in _defs[id].Programs)occupied.Add(p.State);
        if(occupied.Contains(evidence.Anchor)||occupied.Contains(evidence.Terminal)||roots.Values.Any(r=>occupied.Contains(r.SourceState)))
            throw new ArgumentException("Winner root, entry or exit aliases another source actor in this seat.");
    }
}
