using Godot;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;

namespace NewKOF;

public partial class BattleScene
{
    private IsolatedSourceObjectPlan? _isolatedObjectPlan;
    private bool _objectAudit;
    private SourceObjectVisualLayer? _sourceObjectVisuals;

    private void LoadIsolatedObjectPlans()
    {
        var args=OS.GetCmdlineUserArgs();
        _isolatedObjectPlan=SourceObjectPlanLoader.Load(Read(0,_duelP1Override),Read(1,_duelP2Override));
        if(_isolatedObjectPlan is not null) {
            _sourceObjectVisuals=new SourceObjectVisualLayer {Name="IsolatedSourceObjects"};
            AddChild(_sourceObjectVisuals);
            MoveChild(_sourceObjectVisuals,_projectileVisuals.GetIndex());
        }
        _objectAudit=_isolatedObjectPlan is not null && args.Contains("--source-object-audit",StringComparer.Ordinal);

        SourceObjectPlanDocument? Read(int seat,FighterCatalogEntry? isolated)
        {
            string prefix=$"--p{seat+1}-object-plan";
            var flags=args.Where(a=>a==prefix || a.StartsWith(prefix+"=",StringComparison.Ordinal)).ToArray();
            if(flags.Length==0)return null;
            if(flags.Length!=1 || flags[0].Length<=prefix.Length+1 || isolated is null ||
                args.Any(a=>a.StartsWith("--ui-",StringComparison.Ordinal)) || InjectedCatalog is not null)
                throw new ArgumentException($"{prefix} needs one explicit sidecar path and its matching isolated duel fighter-file.");
            string path=flags[0][(prefix.Length+1)..];
            using var file=Godot.FileAccess.Open(path,Godot.FileAccess.ModeFlags.Read);
            if(file is null || file.GetLength()>SourceObjectPlanLoader.MaxDocumentBytes)
                throw new ArgumentException($"{prefix}: unreadable or oversized object plan: {path}.");
            return new(isolated.Definition,file.GetAsText(),path);
        }
    }

    private static void PrintSourceObjectAudit(in PresentationFrame frame)
    {
        var state=frame.StateAfter;
        var domain=state.SourceObjects;
        if(domain is null)return;
        GD.Print($"[SourceObjectSet] frame={state.Frame} count={domain.Instances.Count} next={domain.NextInstanceId}");
        foreach(var c in frame.ObjectContacts)
            GD.Print($"[SourceObjectContact] frame={state.Frame} id={c.InstanceId} attacker={c.AttackerSeat} target={c.TargetSeat} " +
                $"incoming={c.Incoming} blocked={c.Blocked} damage={c.Damage} destroyed={c.Destroyed} x={c.X.RawValue} y={c.Y.RawValue}");
        foreach(var o in domain.Instances) {
            string vars=string.Join(",",o.Execution.Variables.OrderBy(kv=>kv.Key,StringComparer.Ordinal).Select(kv=>$"{kv.Key}:{kv.Value}"));
            GD.Print($"[SourceObjectAudit] frame={state.Frame} id={o.InstanceId} owner={o.OwnerSeat} source={o.SourceId} " +
                $"def={o.DefinitionId} programState={o.StateNumber} parent={o.ParentInstanceId?.ToString()??"-"} age={o.StateTicks} facing={o.Facing} vars={vars}");
        }
    }
}
