using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public readonly record struct SourceImportedRoundInput(int Frame,SourceCommandKeys Left,SourceCommandKeys Right);
public enum SourceImportedRoundStatus { Advanced, SourceRefused, ContactPending, PhysicalBoundary }

/// <summary>Geometric overlap of two live source-owned poses, not an admitted hit or guard.</summary>
public sealed record SourceImportedContact(int Frame,int AttackerSeat,int ReceiverSeat,string AttackerOwner,
    string ReceiverOwner,int AttackerState,int AttackerElement,int ReceiverElement,int AttackIndex,int HurtIndex,
    SourceActionLocalBox Attack,SourceActionLocalBox Hurt,SourceActionEffect Activation,SourceActionReceiverState? Proposal,
    IReadOnlyList<SourceCandidateHitBySlot>? ReceiverHitBy);
public sealed record SourceImportedRoundCursor(SourceUnifiedRootPairCursor Pair,SourceLiveStageBounds Stage,
    IReadOnlyList<SourceCandidateHitBySlot>? LeftHitBy=null,IReadOnlyList<SourceCandidateHitBySlot>? RightHitBy=null)
{
    [JsonIgnore] public SourceUnifiedRootCursor Left=>Pair.Left;
    [JsonIgnore] public SourceUnifiedRootCursor Right=>Pair.Right;
    internal void Validate()
    {
        if(!Stage.Valid||Stage.XMin!=-Stage.XMax||!SourceCandidateHitBySlot.ValidSlots(LeftHitBy)||!SourceCandidateHitBySlot.ValidSlots(RightHitBy))
            throw new ArgumentException("Unproved imported round checkpoint.");
    }
}
public static class SourceImportedRoundCheckpoint
{
    private sealed record Wire(int Format,byte[] Pair,SourceLiveStageBounds Stage,
        IReadOnlyList<SourceCandidateHitBySlot>? LeftHitBy,IReadOnlyList<SourceCandidateHitBySlot>? RightHitBy);
    private static readonly JsonSerializerOptions Options=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    public static byte[] Capture(SourceImportedRoundCursor state)
    {
        state.Validate();
        return JsonSerializer.SerializeToUtf8Bytes(new Wire(1,SourceUnifiedRootPairCheckpoint.Capture(state.Pair),state.Stage,state.LeftHitBy,state.RightHitBy),Options);
    }
    public static SourceImportedRoundCursor Restore(byte[] bytes)
    {
        if(bytes.Length is <1 or >48*1024*1024)throw new ArgumentException("Invalid imported round checkpoint length.");
        try
        {
            var w=JsonSerializer.Deserialize<Wire>(bytes,Options)??throw new ArgumentException("Missing imported round checkpoint.");
            if(w.Format!=1||w.Pair==null)throw new ArgumentException("Wrong imported round checkpoint version.");
            var result=new SourceImportedRoundCursor(SourceUnifiedRootPairCheckpoint.Restore(w.Pair),w.Stage,w.LeftHitBy,w.RightHitBy);
            result.Validate();return result;
        }
        catch(JsonException e){throw new ArgumentException("Invalid imported round checkpoint.",e);}
    }
}
public sealed record SourceImportedRoundStep(SourceImportedRoundStatus Status,SourceImportedRoundCursor After,
    IReadOnlyList<SourceImportedContact> Contacts,string? Reason=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedContactDecision>? Decisions {get;init;}
}

/// <summary>First-contact round boundary for two independently imported roots. The host owns
/// input, stage, life-before-contact and both root identities; no caller-supplied trigger facts.
/// Unsupported contact, push, wall and helper interaction stop the complete transaction.
/// This is not a full BattleSession, native collision parity or hit settlement.</summary>
public sealed class SourceImportedRoundProgram
{
    private readonly SourceUnifiedRootProgram[] _programs;
    private readonly SourceUnifiedRootPairProgram _pair;
    private readonly SourceLiveStageBounds _bounds;
    private const int LeftId=17,RightId=64;
    private static int ActorId(int seat)=>seat==0?LeftId:RightId;
    private static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    private static void Need(bool ok,string reason){if(!ok)throw new ArgumentException(reason);}

    public SourceImportedRoundProgram(SourceUnifiedRootProgram left,SourceUnifiedRootProgram right,SourceLiveStageBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(left);ArgumentNullException.ThrowIfNull(right);
        Need(bounds.Valid&&bounds.XMin==-bounds.XMax,"Unproved imported stage bounds.");
        Need(new[]{left,right}.All(r=>r.Actions.Profile.ScaleX==1f&&r.Actions.Profile.ScaleY==1f),
            "Unproved imported coordinate scale.");
        _programs=[left,right];_pair=new(left,right);_bounds=bounds;
    }

    private SourceActionFacts Facts(int seat,SourceActionCursor? self,SourceActionOpponent? opponent)
    {
        var b=_programs[seat].Actions;
        return new(0,default,opponent,[],b.Profile.Life,b.Profile.Life,2,1,self?.Frame??0,
            AutoTurn:false,CameraX:0,Alive:true,HitCounts:self?.HitCounts??new(0,0,0),NativeActorId:ActorId(seat))
        {TeamSide=seat+1,TeamMode=SourceRouteTeamMode.Single,NumEnemy=1,NumPartner=0,Win=false,WinKo=false,
            Lose=false,MatchOver=false,DrawGame=false,HitOver=true};
    }

    public SourceImportedRoundCursor Begin(float leftX,float rightX,int seed)
    {
        Need(float.IsFinite(leftX)&&float.IsFinite(rightX)&&leftX<rightX,"Invalid imported starting positions.");
        var random=SourceRandomState.Begin(seed);
        var cursors=new SourceUnifiedRootCursor[2];
        var masks=new IReadOnlyList<SourceCandidateHitBySlot>?[2];
        var coords=new[]{leftX,rightX};
        for(int seat=0;seat<2;seat++)
        {
            var p=_programs[seat];var b=p.Actions;var enemy=_programs[1-seat].Actions;int face=seat==0?1:-1;
            var otherBox=enemy.PlayerBox("S");
            var enemyFact=new SourceActionOpponent(coords[1-seat],0,-face,0,"S","I",enemy.Profile.Life,otherBox.Right,-otherBox.Left);
            var origin=new SourceActionOrigin(0,0,"S","I","N",true,face,coords[seat],0,0,0,0,b.Profile.PowerMax,
                Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,random);
            var entry=b.BeginSelected(new(b.Archive,b.CommandSource,0,Definition:b.Definition,DefinitionSource:b.DefinitionSource),
                origin,Facts(seat,null,enemyFact) with{SharedRandom=random});
            Need(!entry.Destroyed&&entry.After.State==0&&entry.After.CurrentHit==null&&entry.After.Frame==1&&entry.After.Y==0&&
                entry.After.Execution.MoveType=="I"&&entry.Effects.All(e=>e.Kind is "afterimage" or "playsnd" or "hitby" or "nothitby"),
                "Unproved imported standing entry.");
            masks[seat]=SourceCandidateHitBySlot.Advance(null,entry.Effects);
            random=entry.After.Random??random;
            cursors[seat]=p.Adopt(entry.After,p.Commands.Begin(),ActorId(seat));
        }
        var a=World(_programs[0].Actions.PlayerBox("S",cursors[0].Action.Width),cursors[0].Action);
        var d=World(_programs[1].Actions.PlayerBox("S",cursors[1].Action.Width),cursors[1].Action);
        Need(InStage(a)&&InStage(d)&&!Penetrates(a,d),"Imported start requires separated in-stage bodies.");
        return new(new(cursors[0],cursors[1],new SourceExplodsState(1,[],[]),random)
            {Helpers=new SourceRootHelpersState(1,RightId+1,128,[])},_bounds,masks[0],masks[1]);
    }

    private SourceLiveRouteActor Actor(int seat,SourceUnifiedRootCursor cursor,SourceExplodsState effects)
    {
        var p=_programs[seat];var b=p.Actions;var c=cursor.Action;
        var box=b.PlayerBox(c.Execution.StateType,c.Width);var air=b.ReadAir(c.Animation,c.AirTime,c.AirElement);
        var variables=Enumerable.Range(0,60).Select(i=>c.Execution.Variables[$"var({i})"]).ToArray();
        return SourceLiveRouteActor.FromHost(seat,b.Archive,
            new(new(c.Identity,c.State,c.PreviousState,c.Time,c.Animation,c.AirTime,c.Facing,Bits(c.X),Bits(c.VelocityX),c.Power,variables),c.Frame)
                {OwnedRound=new(Control:c.Control)},
            new(c.Execution.StateType,c.Execution.MoveType,box.Right,box.Left,c.Y,c.VelocityY,1f,b.Profile.PowerMax,b.Profile.Life,1,true,true)
            {Unbound=true,FlatGround=true,P2RootAuthority=true,CameraX=0,MoveReversed=0,RoundsExisted=0,RoundNo=1,TeamMode=SourceRouteTeamMode.Single,
                TeamSide=seat+1,Alive=true,GetHitDamage=0,GetHitTime=-1,GetHitVariables=new(0,0,0,0,false,.35f,0),
                ScreenLeft=_bounds.XMin,WinKo=false,MatchOver=false,Win=false,Lose=false,HitOver=true,
                EdgeBack=c.Width.EdgeBack,EdgeFront=c.Width.EdgeFront,LegacyEdgeBodyOffsets=true,
                GameWidth=_bounds.XMax-_bounds.XMin,GameHeight=240,RootDrawOffsetX=0,RootDrawOffsetY=0},
            new(b.OwnActions,air.Durations,c.AirTime,air.TotalTime),[],[],Enumerable.Range(0,60).ToArray(),
            c.Floats.ToDictionary(x=>x.Key,x=>Bits(x.Value)),ActorId(seat)) with
            {Labels=p.Labels,StageBounds=_bounds,TargetHitIds=[],Explods=effects,ProjectileHistory=new(null,null,null)};
    }
    private SourceActionOpponent Opponent(int seat,SourceActionCursor c)
    {
        var b=_programs[seat].Actions;var box=b.PlayerBox(c.Execution.StateType,c.Width);
        return new(c.X,c.Y,c.Facing,c.State,c.Execution.StateType,c.Execution.MoveType,b.Profile.Life,box.Right,-box.Left);
    }
    private static SourceActionLocalBox World(SourceActionLocalBox box,SourceActionCursor actor)
        =>new(actor.X+(actor.Facing==1?box.Left:-box.Right),actor.Y+box.Top,
            actor.X+(actor.Facing==1?box.Right:-box.Left),actor.Y+box.Bottom);
    private static bool Touches(SourceActionLocalBox a,SourceActionLocalBox b)
        =>a.Left<=b.Right&&b.Left<=a.Right&&a.Top<=b.Bottom&&b.Top<=a.Bottom;
    private static bool Penetrates(SourceActionLocalBox a,SourceActionLocalBox b)
        =>a.Left<b.Right&&b.Left<a.Right&&a.Top<b.Bottom&&b.Top<a.Bottom;
    private bool InStage(SourceActionLocalBox a)=>a.Left>=_bounds.XMin&&a.Right<=_bounds.XMax;

    public SourceImportedRoundStep Step(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,false);

    /// <summary>Classify first source collision and prepare native payment/reaction receipts.
    /// Known misses may advance. A hit/guard with an unlinked receiver clock is not committed.</summary>
    public SourceImportedRoundStep StepCombat(SourceImportedRoundCursor before,SourceImportedRoundInput input)
        =>StepCore(before,input,true);

    private SourceImportedRoundStep StepCore(SourceImportedRoundCursor before,SourceImportedRoundInput input,bool resolve)
    {
        before.Validate();
        Need(before.Stage==_bounds&&before.Left.Action.Frame==input.Frame&&before.Right.Action.Frame==input.Frame&&input.Frame>0&&
            before.Left.NativeActorId==LeftId&&before.Right.NativeActorId==RightId&&before.Pair.Helpers!=null&&before.Pair.Random!=null,
            "Stale or incomplete imported frame.");
        // The two ACT/CMD banks and native actor IDs are subsequently validated
        // by the pair program before any staged controller mutation.
        var l=before.Left.Action;var r=before.Right.Action;
        var left=Actor(0,before.Left,before.Pair.Explods);var right=Actor(1,before.Right,before.Pair.Explods);
        var result=_pair.Step(before.Pair,left,right,new(input.Left,l.Facing),new(input.Right,r.Facing),
            Facts(0,l,Opponent(1,r)),Facts(1,r,Opponent(0,l)));
        SourceImportedRoundStep Stop(SourceImportedRoundStatus kind,string reason,IReadOnlyList<SourceImportedContact>? contacts=null)
            =>new(kind,before,contacts??[],reason);
        if(result.Status!=SourceUnifiedRootStatus.Advanced)
            return Stop(SourceImportedRoundStatus.SourceRefused,$"seat {result.RefusedSeat}, {result.RefusedPhase}:{result.RefusedLine}: {result.Reason}");
        var next=result.After;var acts=new[]{result.Left!.Positive!,result.Right!.Positive!};
        if(acts.Any(x=>x.Destroyed||x.After.Execution.StateType is not ("S" or "C" or "A")||x.After.Execution.MoveType is not ("I" or "A")))
            return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked source root removal or reaction state.");
        var contacts=new List<SourceImportedContact>();
        IReadOnlyList<SourceCandidateHitBySlot>?[] masks;
        try{masks=[SourceCandidateHitBySlot.Advance(before.LeftHitBy,acts[0].Effects),
                   SourceCandidateHitBySlot.Advance(before.RightHitBy,acts[1].Effects)];}
        catch(InvalidOperationException e){return Stop(SourceImportedRoundStatus.SourceRefused,e.Message);}
        bool Transformed(SourceActionStep pose)=>pose.Display.Frame.Appearance.Angle!=0f||
            pose.Display.Frame.Appearance.ScaleX!=1f||pose.Display.Frame.Appearance.ScaleY!=1f;
        if((acts[0].After.ActiveHit!=null||acts[1].After.ActiveHit!=null)&&acts.Any(Transformed))
            return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked transformed source boxes.");
        for(int seat=0;seat<2;seat++)
        {
            var attacker=acts[seat];var defender=acts[1-seat];
            if(attacker.After.ActiveHit is not {} hit||attacker.After.CurrentHit==null)continue;
            for(int i=0;i<attacker.Local.Attack.Count;i++)
            {
                var attack=World(attacker.Local.Attack[i],attacker.After);
                for(int j=0;j<defender.Local.Hurt.Count;j++)
                {
                    var hurt=World(defender.Local.Hurt[j],defender.After);
                    if(!Touches(attack,hurt))continue;
                    contacts.Add(new(input.Frame,seat,1-seat,attacker.After.Identity,defender.After.Identity,
                        attacker.After.State,attacker.Display.Element,defender.Display.Element,i,j,attack,hurt,hit,attacker.After.HitState.ReceiverState,masks[1-seat]));
                }
                if(result.HelperSteps?.Any(h=>h.Birth.Seat!=seat&&
                    h.Action.Local.Hurt.Any(box=>Touches(attack,World(box,h.Action.After))))==true)
                    return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked helper contact.",contacts.AsReadOnly());
            }
        }
        IReadOnlyList<SourceImportedContactDecision>? decisions=null;
        if(contacts.Count!=0)
        {
            if(!resolve)return Stop(SourceImportedRoundStatus.ContactPending,"Source box overlap requires hit/guard and receiver settlement.",contacts.AsReadOnly());
            var candidates=contacts.GroupBy(c=>c.AttackerSeat).Select(g=>g.First()).ToArray();
            if(candidates.Length!=1)
                return Stop(SourceImportedRoundStatus.ContactPending,"Unlinked simultaneous hit priority.",contacts.AsReadOnly())
                    with{Decisions=[new(SourceImportedContactKind.Unlinked,"Competing root attacks.")]};
            var c=candidates[0];var roots=new[]{next.Left,next.Right};
            var decision=SourceImportedContactResolver.Resolve(c,roots[c.AttackerSeat],roots[c.ReceiverSeat],
                _programs[c.AttackerSeat].Actions,_programs[c.ReceiverSeat].Actions,c.ReceiverSeat==0?input.Left:input.Right);
            decisions=[decision];
            if(decision.Kind!=SourceImportedContactKind.Miss)
                return Stop(SourceImportedRoundStatus.ContactPending,decision.Reason??"Native payment prepared; receiver execution not linked.",contacts.AsReadOnly())
                    with{Decisions=decisions};
        }
        var a=World(acts[0].Local.Player,next.Left.Action);var b=World(acts[1].Local.Player,next.Right.Action);
        if(!InStage(a)||!InStage(b)||next.Left.Action.X>=next.Right.Action.X||Penetrates(a,b))
            return Stop(SourceImportedRoundStatus.PhysicalBoundary,"Unlinked wall, crossover or player push.") with{Decisions=decisions};
        return new(SourceImportedRoundStatus.Advanced,new(next,_bounds,masks[0],masks[1]),[]){Decisions=decisions};
    }
}
