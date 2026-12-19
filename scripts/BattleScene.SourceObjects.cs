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
    private ColorRect? _sourceRoundFade;

    private void LoadIsolatedObjectPlans()
    {
        var args=OS.GetCmdlineUserArgs();
        _isolatedObjectPlan=SourceObjectPlanLoader.Load(Read(0,_duelP1Override),Read(1,_duelP2Override));
        if(_isolatedObjectPlan is not null) {
            _sourceObjectVisuals=new SourceObjectVisualLayer {Name="IsolatedSourceObjects"};
            AddChild(_sourceObjectVisuals);
            MoveChild(_sourceObjectVisuals,_projectileVisuals.GetIndex());
            if(_isolatedObjectPlan.RoundExit is not null){
                var layer=new CanvasLayer{Name="SourceRoundFade",Layer=80};AddChild(layer);
                _sourceRoundFade=new ColorRect{Name="Fade",Color=Colors.Transparent,MouseFilter=Control.MouseFilterEnum.Ignore};
                layer.AddChild(_sourceRoundFade);
            }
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

    private void ApplySourceRoundFade(in PresentationFrame frame)
    {
        if(_sourceRoundFade is null || _isolatedObjectPlan?.RoundExit is not {} policy)return;
        var clock=frame.StateAfter.RoundOutro.SourceExit;
        float alpha=clock?.FadeTick is int tick?Math.Clamp((tick+1f)/policy.FadeTicks,0,1):0;
        _sourceRoundFade.Size=GetViewportRect().Size;_sourceRoundFade.Color=new Color(0,0,0,alpha);
        if(_objectAudit && clock is not null)GD.Print($"[SourceRoundExit] frame={frame.StateAfter.Frame} active={clock.ActiveTicks} fade={clock.FadeTick?.ToString()??"-"} alpha={alpha} matchOver={clock.MatchOver} cause={clock.Cause?.ToString()??"-"}");
    }

    private void ApplySourceObjectSounds(in PresentationFrame frame)
    {
        foreach(var signal in frame.StateAfter.SourceObjects?.Signals??[]) {
            if(signal.Frame!=frame.LogicFrame)continue;
            var source=(signal.Seat==0?_visual1:_visual2)?.SpriteSource;
            var sound=source?.SoundsFor($"sourceObjectSound_{signal.State}_{signal.Controller}").SingleOrDefault()
                ??throw new InvalidOperationException("Object PlaySnd requires its exact generated sound binding.");
            if(signal.Channel>=0)ChannelEffectSound?.Invoke(signal.Seat,sound.Sound,sound.VolumeDb,signal.Channel);
            else EffectSound?.Invoke(sound.Sound,sound.VolumeDb);
            if(_objectAudit)GD.Print($"[SourceObjectSound] frame={frame.LogicFrame} owner={signal.Seat} instance={signal.InstanceId} state={signal.State} controller={signal.Controller} channel={signal.Channel}");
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
