using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>An ordered predecessor fact and same-phase -2 operands, not a synthetic command.</summary>
internal sealed record SourceRootAutomatic(int Order,int From,int? Time,JsonElement Condition,int[] Prior,string[] Slots)
{
    internal static SourceRootAutomatic[] Read(JsonElement rows,int neutral){
        if(rows.ValueKind!=JsonValueKind.Array || rows.GetArrayLength() is <1 or >64)
            throw new ArgumentException("Invalid source automatic transition count.");
        var result=new List<SourceRootAutomatic>();
        foreach(var r in rows.EnumerateArray()){
            var keys=new[]{"order","fromState","atTime","condition","earlierCancelTargets"};
            if(r.ValueKind!=JsonValueKind.Object || r.EnumerateObject().Count()!=keys.Length ||
                !r.EnumerateObject().Select(p=>p.Name).ToHashSet().SetEquals(keys))throw new ArgumentException("Invalid automatic root fields.");
            int order=r.GetProperty("order").GetInt32(),from=r.GetProperty("fromState").GetInt32();
            var tm=r.GetProperty("atTime");int? time=tm.ValueKind==JsonValueKind.Null?null:tm.GetInt32();
            var pri=r.GetProperty("earlierCancelTargets");
            if(order<0 || result.Count!=0 && result[^1].Order>=order || from==neutral || from is <0 or >9_999_999 || time is <0 or >9_999_999 ||
               pri.ValueKind!=JsonValueKind.Array || pri.GetArrayLength()>128)throw new ArgumentException("Unproved automatic source order/state/time.");
            int[] prior=pri.EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            if(prior.Distinct().Count()!=prior.Length || prior.Any(v=>v==neutral || v is <0 or >9_999_999))
                throw new ArgumentException("Invalid automatic CMD competitors.");
            var guard=r.GetProperty("condition").Clone();var slots=new List<string>();Operands(guard,0);
            void Operands(JsonElement expr,int depth){
                if(depth>16||slots.Count>=16)throw new ArgumentException("Unbounded automatic-root expression.");
                string kind=expr.GetProperty("kind").GetString()!,op=expr.GetProperty("value").GetString()!;
                var a=expr.GetProperty("args");
                if(a.ValueKind!=JsonValueKind.Array || a.GetArrayLength()!=2)throw new ArgumentException("Invalid automatic operand.");
                if(kind=="group" && op=="&&"){Operands(a[0],depth+1);Operands(a[1],depth+1);return;}
                if(kind!="binary" || op is not ("=" or "!=" or ">" or ">=" or "<" or "<=") ||
                    a[0].GetProperty("kind").GetString()!="rootvar" || a[0].GetProperty("value").GetString()!="var" ||
                    a[0].GetProperty("args").GetArrayLength()!=3 || a[1].GetProperty("kind").GetString()!="number")
                    throw new ArgumentException("Unsupported automatic root provider.");
                var slot="var("+a[0].GetProperty("args")[0].GetProperty("value").GetString()+")";
                if(!SourceControllerProgram.IsSourceVariable(slot))throw new ArgumentException("Invalid automatic root slot.");
                slots.Add(slot);
            }
            result.Add(new(order,from,time,guard,prior,slots.Distinct().ToArray()));
        }
        return result.ToArray();
    }
}

internal sealed record SourcePrefixCopy(string Slot,string Source,int Order)
{
    internal static SourcePrefixCopy[] Read(JsonElement rows){
        if(rows.ValueKind!=JsonValueKind.Array || rows.GetArrayLength() is <1 or >16)throw new ArgumentException("Invalid -1 prefix count.");
        var result=new List<SourcePrefixCopy>();
        foreach(var r in rows.EnumerateArray()){
            if(r.ValueKind!=JsonValueKind.Object || r.EnumerateObject().Count()!=3 ||
               !r.EnumerateObject().Select(p=>p.Name).ToHashSet().SetEquals(["slot","source","order"]))
                throw new ArgumentException("Invalid -1 prefix fields.");
            var v=new SourcePrefixCopy(r.GetProperty("slot").GetString()!,r.GetProperty("source").GetString()!,r.GetProperty("order").GetInt32());
            if(v.Order!=result.Count || !SourceControllerProgram.IsSourceVariable(v.Slot) || !SourceControllerProgram.IsSourceVariable(v.Source)
                || v.Slot==v.Source || result.Any(p=>p.Slot==v.Slot))throw new ArgumentException("Invalid -1 prefix provider/ordering.");
            result.Add(v);
        }
        return result.ToArray();
    }
}

public sealed partial class SourceObjectPlan
{
    internal void ValidateAutomaticRoster(FighterDefinition f,int seat){
        if(f.SourceNeutral?.Automatic is not {Length:>0} ordered)return;
        if(!_scopes.TryGetValue(seat,out var scope))throw new ArgumentException("Automatic root transition requires the same seat's -2 provider.");
        if(!ReferenceEquals(_automaticPrograms[seat],f.SourceNeutral))throw new ArgumentException("Source automatic plan identity mismatch.");
        var ready=scope.Writes.Where(w=>!w.Add && w.Condition.GetProperty("kind").GetString()=="number" &&
                w.Condition.GetProperty("value").GetString()=="1").Select(w=>w.Slot).ToHashSet();
        foreach(var w in f.SourceNeutral.PrefixCopies){
            if(!scope.Slots.Contains(w.Slot) || scope.Writes.Any(v=>v.Slot==w.Slot) || !ready.Contains(w.Source) || !ready.Add(w.Slot))
                throw new ArgumentException("Unproved earlier provider for -1 prefix copy: "+w.Source);
        }
        foreach(var r in ordered){
            if(f.SourceNeutral.PrefixCopies.Length>r.Order)throw new ArgumentException("Automatic entry preempts prefix.");
            ValidateScopeExpression(scope,_defs.First().Value.Program,r.Condition);
            foreach(var slot in r.Slots)
                if(!ready.Contains(slot))
                    throw new ArgumentException("Missing unconditional -2 root initializer: "+slot);
        }
    }
    internal bool AutomaticReturn(BattleState state,int seat,FighterDefinition f,GlobalFrame frame,FighterActionTick proposal){
        var root=state.Fighter(seat);
        if(f.SourceNeutral?.Automatic is not {Length:>0} ordered || root.SourceAction is not { MoveId:not null } active ||
           active.MoveId!=root.MoveId || active.StartedFrame!=root.MoveStartedFrame ||
           f.FindMoveByIdOrNull(active.MoveId)?.SourceProgram is not {} body)return false;
        int? competing=proposal.ConsumedMatch is not null && proposal.MoveStartedFrame==state.Frame ?
            f.FindMoveByIdOrNull(proposal.MoveId)?.SourceProgram?.State:null;
        foreach(var r in ordered){
            frame.Charge(_controllerBudget);
            if(r.From!=body.State || r.Time is int time && time!=root.MoveElapsedFrames+1)continue;
            // The earlier winning -1 ChangeState terminates the negative block.
            if(competing is int earlier && r.Prior.Contains(earlier))return false;
            if(_defs.First().Value.Program.GlobalValue(r.Condition,state,seat,id=>frame.View.CountOwned(seat,id),frame.View.RootVariables![seat])!=0)return true;
        }
        return false;
    }
}
