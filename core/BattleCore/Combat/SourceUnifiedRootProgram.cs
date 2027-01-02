using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceUnifiedRootCursor(string Identity,SourceActionCursor Action,SourceCommandBankCursor Commands,int FrameOffset,int? NativeActorId=null,SourceRootAssertions Assertions=SourceRootAssertions.None,SourceRootDefense? Defense=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceRootAttack? Attack {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Palette {get;init;}
}
public enum SourceUnifiedRootStatus { Advanced, Refused }
public sealed record SourceUnifiedRootStep(SourceUnifiedRootStatus Status,SourceUnifiedRootCursor After,
    string? RefusedPhase=null,string? Reason=null,SourceActionStep? Positive=null,SourceRouteChoice? Selection=null,SourceNegativeChoice? Negative=null,int? RefusedLine=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceExplodsState? ExplodsAfterControllers {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal (float X,float Y)? OrderedPosition {get;init;}
}

/// <summary>One digest-bound own-root input, negative, selection and positive transaction.
/// Inter-actor scheduling, effects and contact remain the responsibility of the match host.</summary>
public sealed class SourceUnifiedRootProgram
{
    private readonly string _identity;
    private readonly SourceOrderedSelection _selection;
    private readonly SourceOrderedNegative _negative;
    public SourceActionBank Actions {get;}
    public SourceCommandBank Commands {get;}
    public bool HasUncompiledRootPowerWrites=>_negative.HasUncompiledRootPowerWrites||_selection.HasUncompiledRootPowerWrites;
    public SourceLiveRootLabels? Labels {get;}
    private SourceUnifiedRootProgram(string identity,SourceCommandBank commands,SourceOrderedSelection selection,SourceOrderedNegative negative,SourceActionBank actions,SourceLiveRootLabels? labels)
        =>(_identity,Commands,_selection,_negative,Actions,Labels)=(identity,commands,selection,negative,actions,labels);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    public static SourceUnifiedRootProgram Parse(byte[] manifest,string expectedDigest,byte[] cmd,byte[] sel,byte[] neg,byte[] act)
    {
        string identity=Digest(manifest);
        Need(manifest.Length is >0 and <=65536&&identity.Equals(expectedDigest,StringComparison.OrdinalIgnoreCase),"Unified manifest digest mismatch.");
        try
        {
            using var doc=JsonDocument.Parse(manifest);
            var r=doc.RootElement;
            string Get(string key)=>r.GetProperty(key).GetString()!;
            Need(Get("schema")=="source-unified-root-v1"&&Get("engine")==SourceActionBank.Engine&&
                Get("scope")=="ordered-root-only"&&!r.GetProperty("battleAdmitted").GetBoolean(),"Wrong unified source scope.");
            var products=r.GetProperty("products");
            string[] names=["source-command-bank.json","source-ordered-selection.json","source-ordered-negative.json","source-action-bank.json"];
            byte[][] bytes=[cmd,sel,neg,act];
            string[] hashes=bytes.Select(Digest).ToArray();
            Need(products.EnumerateObject().Count()==names.Length&&names.Select((n,i)=>products.GetProperty(n).GetString()==hashes[i]).All(x=>x),"Unified source product digest mismatch.");
            var commands=SourceCommandBank.Parse(cmd,hashes[0]);
            var selection=SourceOrderedSelection.Parse(sel,hashes[1],commands);
            var negative=SourceOrderedNegative.Parse(neg,hashes[2],commands);
            var actions=SourceActionBank.Parse(act,hashes[3]);
            Need(commands.Archive==Get("archive")&&actions.Archive==commands.Archive&&commands.CommandSource==Get("commandSource")&&
                 actions.CommandSource==commands.CommandSource&&actions.Definition==Get("definition")&&actions.DefinitionSource==Get("definitionSource"),"Unified source owner mismatch.");
            SourceLiveRootLabels? labels=null;
            if(r.TryGetProperty("rootIdentity",out var info))
            {
                Need(info.EnumerateObject().Count()==2,"Unproved source label inventory.");
                labels=new(actions.Archive,actions.Identity,info.GetProperty("name").GetString()!,info.GetProperty("authorName").GetString()!);
            }
            return new(identity,commands,selection,negative,actions,labels);
        }
        catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        {throw new ArgumentException("Invalid unified manifest.",e);}
    }
    public SourceUnifiedRootCursor Adopt(SourceActionCursor action,SourceCommandBankCursor commands,int? nativeActorId=null,SourceRootDefense? defense=null,SourceRootAttack? attack=null)
    {
        Actions.ValidateCursor(action);_=Commands.ActiveNames(commands);
        Need(nativeActorId is null or >=0,"Invalid adopted native ID.");
        Need(defense is null||defense.Value.Valid,"Invalid adopted source defense.");
        Need(attack is null||attack.Value.Valid,"Invalid adopted source attack.");
        return new(_identity,action,commands,checked(action.Frame-commands.Frame),nativeActorId,Defense:defense){Attack=attack};
    }
    private static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    private static bool Same(float? x,float y)=>x is float value&&Bits(value)==Bits(y);
    internal void Validate(SourceUnifiedRootCursor cursor,SourceCommandSample input,SourceLiveRouteActor self,SourceLiveRouteActor peer,SourceActionFacts facts,SourceActionBank? peerBank=null)
    {
        var a=cursor.Action;var r=self.Root;var b=self.Body;
        Actions.ValidateCursor(a,peerBank);_=Commands.ActiveNames(cursor.Commands);
        Need((cursor.Palette is null||cursor.Palette is >=1 and <=12&&cursor.Palette==self.Body.Palette)&&cursor.Identity==_identity&&a.Frame-cursor.Commands.Frame==cursor.FrameOffset&&SourceRootAssertionRules.Valid(cursor.Assertions)&&(cursor.Defense is null||cursor.Defense.Value.Valid)&&(cursor.Attack is null||cursor.Attack.Value.Valid),"Mixed unified cursor.");
        Need(r.Owner==a.Identity&&self.Archive==Actions.Archive&&self.BoundaryTick==a.Frame&&peer.BoundaryTick==a.Frame&&
            r.State==a.State&&r.PreviousState==a.PreviousState&&r.Time==a.Time&&r.Animation==a.Animation&&r.AirTime==a.AirTime&&
            r.Facing==a.Facing&&input.Facing==a.Facing&&r.PositionX==Bits(a.X)&&r.VelocityX==Bits(a.VelocityX)&&r.Power==a.Power&&
            self.Round.Control==a.Control&&b.StateType==a.Execution.StateType&&b.MoveType==a.Execution.MoveType&&Same(b.PositionY,a.Y)&&Same(b.VelocityY,a.VelocityY)&&
            b.PowerMax==a.PowerMax&&r.ContactFreeze==facts.HitPause&&b.OwnState==facts.OwnState,"Contradictory root boundary.");
        bool heldBack=input.Held.HasFlag(input.Facing==1?SourceCommandKeys.Left:SourceCommandKeys.Right)&&
            !input.Held.HasFlag(input.Facing==1?SourceCommandKeys.Right:SourceCommandKeys.Left);
        Need(facts.GroundGuard==null||facts.GroundGuard.InGuardDistance==self.Round.InGuardDistance&&facts.GroundGuard.BackHeld==heldBack,"Contradictory source guard distance or physical input.");
        Need(b.Alive is null||facts.Alive is null||b.Alive==facts.Alive,"Contradictory native alive flag.");
        Need((facts.Win is null||facts.Win==b.Win)&&(facts.WinKo is null||facts.WinKo==b.WinKo)&&(facts.Lose is null||facts.Lose==b.Lose)&&(facts.MatchOver is null||facts.MatchOver==b.MatchOver)&&(facts.HitOver is null||facts.HitOver==b.HitOver)&&(facts.TeamSide is null||facts.TeamSide==b.TeamSide)&&(facts.NumPartner is null||
            b.TeamMode is SourceRouteTeamMode.Single or SourceRouteTeamMode.Turns&&facts.NumPartner==0),"Contradictory native team facts.");
        Need(self.Labels==Labels,"Contradictory own DEF labels.");
        bool singleEnemy=b.P2RootAuthority&&peer.Body.P2RootAuthority&&b.TeamMode==SourceRouteTeamMode.Single&&peer.Body.TeamMode==SourceRouteTeamMode.Single;
        Need(facts.TeamMode is null||facts.TeamMode==b.TeamMode,"Contradictory positive TeamMode.");
        Need(facts.NumEnemy is null||facts.NumEnemy>=0&&(!singleEnemy||facts.NumEnemy==1),"Contradictory positive NumEnemy.");
        Need(facts.DrawGame is null||facts.DrawGame==(facts.RoundState is >=0 and <3?false:b.DrawGame),"Contradictory positive DrawGame.");
        Need(cursor.NativeActorId==self.NativeActorId&&(facts.NativeActorId is null||facts.NativeActorId==self.NativeActorId),"Contradictory native actor ID.");
        Need(r.Variables.Count==60&&self.IntegerSlots is {} slots&&slots.All(i=>i is >=0 and <60)&&
            slots.Count==a.Execution.Variables.Count(k=>k.Key.StartsWith("var(",StringComparison.Ordinal))&&slots.Distinct().Count()==slots.Count&&
            slots.All(i=>a.Execution.Variables.TryGetValue($"var({i})",out int v)&&v==r.Variables[i]),"Mixed integer cells.");
        Need(self.FloatVariables is {} floats&&floats.Count==a.Floats.Count&&floats.All(v=>a.Floats.TryGetValue(v.Key,out float f)&&Bits(f)==v.Value),"Mixed float cells.");
        if(self.Air is {} air)
        {
            var actual=Actions.ReadCursorAir(a,peerBank);
            Need(air.CurrentTime==a.AirTime&&air.TotalTime==actual.TotalTime&&air.Durations.SequenceEqual(actual.Durations)&&(air.CurrentElement==null||air.CurrentElement==actual.Pose.Element)&&
                (Actions.OwnActions is null||air.OwnActions is null||air.OwnActions.Order().SequenceEqual(Actions.OwnActions.Order())),"Mixed root AIR cursor.");
        }
        Need(facts.RoundState is >=0 and <=4&&(facts.Life is null||facts.Life==Math.Max(0,b.LifeMax-self.Round.Damage))&&
            (facts.LifeMax is null||facts.LifeMax==b.LifeMax)&&(facts.PalNo is null||facts.PalNo==b.Palette),"Mixed root life or round facts.");
        Need(facts.Contact.Hit==(self.Round.Guarded?0:self.Round.MoveContact)&&
            facts.Contact.Guarded==(self.Round.Guarded?self.Round.MoveContact:0)&&
            (b.MoveReversed is null||facts.Contact.Reversed==b.MoveReversed),"Mixed root contact boundary.");
        Need(b.CameraX is null||Bits(facts.CameraX)==Bits(b.CameraX.Value),"Mixed camera boundary.");
        if(facts.Opponent is {} o)
            Need(Bits(o.X)==peer.Root.PositionX&&Same(peer.Body.PositionY,o.Y)&&o.Facing==peer.Root.Facing&&o.State==peer.Root.State&&
                o.StateType==peer.Body.StateType&&o.MoveType==peer.Body.MoveType&&(o.Name is null||o.Name==peer.Labels?.Name)&&o.Life==Math.Max(0,peer.Body.LifeMax-peer.Round.Damage),"Mixed opponent boundary.");
        Need(facts.Subjects?.TargetHitIds is null||self.TargetHitIds is {} knownTargets&&facts.Subjects.TargetHitIds.SequenceEqual(knownTargets),"Contradictory root target inventory.");
        Need(facts.PreparedPower==null&&(facts.PriorWrites?.Variables?.Count??0)==0&&(facts.PriorWrites?.Floats?.Count??0)==0,"Unified program owns prior writes.");
        if(facts.SharedRandom is {} shared){shared.Validate();Need(a.Random is null||shared.InitialSeed==a.Random.Value.InitialSeed&&shared.Draws>=a.Random.Value.Draws,"Mixed RNG cursor.");}
    }
    internal bool OwnsPause(SourceScriptPauseRequest request)=>request.Phase==0?Actions.OwnsPositivePause(request):_negative.OwnsPause(request);
    internal (SourceRouteChoice Choice,SourceRandomState? Random) SelectHelper(SourceCommandBankCursor clock,SourceRouteFacts facts,SourceRandomState? random)
        =>_selection.SelectTransaction(Commands,clock,facts,random);
    public SourceUnifiedRootStep Step(SourceUnifiedRootCursor cursor,SourceCommandSample input,SourceLiveRouteActor self,SourceLiveRouteActor peer,SourceActionFacts facts)
        =>StepOrdered(cursor,input,self,peer,facts,false);
    internal SourceUnifiedRootStep StepOrdered(SourceUnifiedRootCursor cursor,SourceCommandSample input,SourceLiveRouteActor self,SourceLiveRouteActor peer,SourceActionFacts facts,bool preserveExplodRemovals,SourceRootHelperTransaction? helperTransaction=null,SourceActionBank? peerBank=null,SourceActionCursor? peerAction=null,IReadOnlyCollection<string>? peerCommands=null,SourceActionWidth? peerCurrentWidth=null,(float X,float Y)? peerCurrentVelocity=null,(float X,float Y)? peerOrderedPosition=null,SourceTargetTransfer? targetTransfer=null,bool admitScriptedPause=false)
    {
        Validate(cursor,input,self,peer,facts,peerBank);
        SourceUnifiedRootStep Refuse(string phase,string? reason,int? line=null)=>new(SourceUnifiedRootStatus.Refused,cursor,phase,reason,RefusedLine:line);
        if(facts.GlobalPaused||!facts.OwnState&&cursor.Action.BorrowedStateOwner==null)return Refuse("host","Global pause or foreign state requires match scheduling.");
        if(self.Body.Scale!=peer.Body.Scale)return Refuse("host","Mixed source coordinate scales require match projection.");
        var route=SourceLiveRouteFacts.Build(Commands,self with{Body=self.Body with{Alive=self.Body.Alive??facts.Alive}},peer,facts.RoundState!.Value,false);
        if(facts.GameTime is int gameTime)
        {
            Need(gameTime>=0,"Invalid source game time.");
            var values=new Dictionary<string,int>(route.Integers,StringComparer.Ordinal){["gametime"]=gameTime};
            route=route with{Integers=values};
        }
        var constants=new Dictionary<string,int>(route.Integers,StringComparer.Ordinal);
        var scalarConstants=new Dictionary<string,float>(route.Floats,StringComparer.Ordinal);
        Actions.BindRouteConstants(constants,scalarConstants);
        // The positive source cursor already owns native system registers. The
        // negative scans must see that same boundary, including native zero initialization.
        for(int i=0;i<16;i++)constants[$"sysvar({i})"]=cursor.Action.Execution.Variables.GetValueOrDefault($"sysvar({i})");
        if(facts.ScriptedPauseTime is int observedPause)
        {
            Need(observedPause==0,"Unlinked executing root PauseTime.");
            constants["pausetime"]=observedPause;
        }
        if(peerBank!=null)
        {
            Need(peerBank.Archive==peer.Archive&&peerBank.Identity==peer.Root.Owner,"Unbound peer source constants.");
            peerBank.BindRouteConstants(constants,scalarConstants,"enemy(0),");
            peerBank.BindRouteConstants(constants,scalarConstants,"enemynear(0),");
        }
        var hitAttributes=new Dictionary<string,string>(StringComparer.Ordinal);
        if(Actions.BoundHitAttribute(cursor.Action,peerBank) is string ownAttr)hitAttributes["movetype"]=ownAttr;
        if(peerAction!=null)
        {
            Need(peerBank!=null&&peerAction.Frame==peer.BoundaryTick&&peerAction.Identity==peer.Root.Owner&&
                 peerAction.State==peer.Root.State&&peerAction.Time==peer.Root.Time&&peerAction.Execution.MoveType==peer.Body.MoveType,
                 "Unbound peer HitDefAttr boundary.");
            if(peerBank!.BoundHitAttribute(peerAction,Actions) is string peerAttr)
            {
                hitAttributes["enemy(0),movetype"]=peerAttr;hitAttributes["enemynear(0),movetype"]=peerAttr;
            }
        }
        var subjectCommands=peerCommands is null?null:new Dictionary<string,IReadOnlyCollection<string>>(StringComparer.Ordinal)
            {["enemy(0)"]=peerCommands,["enemynear(0)"]=peerCommands};
        route=route with{Integers=constants,Floats=scalarConstants,HitAttributes=hitAttributes,SubjectCommands=subjectCommands};
        var transaction=self.Explods==null?null:new SourceRootExplodTransaction(self,Actions,preserveExplodRemovals,peer,peerOrderedPosition);
        if(facts.Subjects?.ExplodIds is {} ids&&transaction is not null)Need(ids.SequenceEqual(transaction.Ids()),"Contradictory root Explod inventory.");
        if(helperTransaction!=null&&facts.Subjects?.Helpers!=null)return Refuse("host","Competing helper inventory supplied to candidate.");
        SourceRootWidthTransaction? width=null;
        if(peerAction!=null&&self.Body.Scale==1&&peer.Body.Scale==1&&self.Body.Front!=null&&self.Body.Back!=null&&self.Body.EdgeFront!=null&&self.Body.EdgeBack!=null&&peer.Body.Front!=null&&peer.Body.Back!=null&&peer.Body.EdgeFront!=null&&peer.Body.EdgeBack!=null)
            width=new(Commands,self,peer,cursor.Action.Width,peerAction.Width,peerCurrentWidth,facts.RoundState!.Value,peerOrderedPosition);
        var velocity=new SourceRootVelocityTransaction(cursor.Action.VelocityX,cursor.Action.VelocityY,peerCurrentVelocity??(peerAction is {} priorPeer?(priorPeer.VelocityX,priorPeer.VelocityY):null));
        route=route with{VelocityTransaction=velocity,WidthTransaction=width,ExplodTransaction=transaction,HelperTransaction=helperTransaction,HelperSeat=self.Seat,TargetTransfer=targetTransfer,AcceptRootPower=facts.RoundState==2&&self.Body.TeamMode==SourceRouteTeamMode.Single&&peer.Body.TeamMode==SourceRouteTeamMode.Single,AcceptRootGuardMask=facts.GroundGuard!=null,AcceptRootPresentationVisual=facts.AirAwareGroundGuard,AcceptRootReactionVisual=facts.Reaction!=null&&cursor.Action.Execution.MoveType=="H"};
        var clock=Commands.Step(cursor.Commands,input);
        var negative=_negative.Run(Commands,clock,route,facts.SharedRandom??cursor.Action.Random);
        if(negative.Status==SourceRouteStatus.Refused)return Refuse($"negative/{negative.RefusedPhase}",negative.Reason,negative.RefusedLine);
        if(negative.Pause is {} pause&&(!admitScriptedPause||pause.NativeActorId!=self.NativeActorId||!_negative.OwnsPause(pause)))
            return Refuse($"negative/{pause.Phase}","Unlinked scripted Pause match host.",pause.SourceLine);
        var ints=new Dictionary<string,int>(route.Integers,StringComparer.Ordinal);
        if(negative.PowerWrite is int power)ints["power"]=power;
        var writes=new Dictionary<int,int>(negative.VariableWrites);
        foreach(var v in writes)ints[$"var({v.Key})"]=v.Value;
        var floats=new Dictionary<string,float>(route.Floats,StringComparer.Ordinal);
        var floatWrites=new Dictionary<int,float>(negative.FloatWrites);
        foreach(var v in floatWrites)floats[$"fvar({v.Key})"]=v.Value;
        var selection=_selection.SelectTransaction(Commands,clock,route with{Integers=ints,Floats=floats},negative.Random);
        var choice=selection.Choice;
        if(choice.Status==SourceRouteStatus.Refused)return Refuse("selection/-1",choice.Reason,choice.SourceLine);
        foreach(var v in choice.FloatWrites)floatWrites[v.Key]=v.Value;
        SourceActionSelection? selected=null;
        if(choice.Status==SourceRouteStatus.Selected)
            selected=new(Actions.Archive,Actions.CommandSource,choice.State!.Value,choice.Animation,choice.Control,choice.VariableWrites,Actions.Definition,Actions.DefinitionSource);
        else foreach(var v in choice.VariableWrites)writes[v.Key]=v.Value;
        try
        {
            if(targetTransfer?.State is int transferred)
            {
                if(facts.Opponent is {} observed)facts=facts with{Opponent=observed with{State=transferred}};
                if(facts.Subjects is {} subjects)
                {
                    IReadOnlyList<SourceActionSubject>? Update(IReadOnlyList<SourceActionSubject>? a)=>a?.Select(s=>s with{State=transferred,Time=0}).ToArray();
                    facts=facts with{Subjects=subjects with{Enemies=Update(subjects.Enemies),NearestEnemies=Update(subjects.NearestEnemies),Targets=subjects.Targets?.Select(t=>t with{Actor=t.Actor with{State=transferred,Time=0}}).ToArray()}};
                }
            }
            var result=Actions.Step(cursor.Action,facts with{AdmitPositiveScriptedPause=admitScriptedPause,PositiveStageBounds=self.StageBounds,PositiveTargetTransfer=targetTransfer,RootLabels=Labels,BorrowedStateBank=peerBank,Commands=Commands.ActiveNames(clock).ToArray(),
                PreparedPower=choice.PowerWrite??negative.PowerWrite,PreparedVelocity=velocity.Current,PreparedPosition=width?.PositionChanged==true?width.CurrentPosition:null,PreparedWidth=width?.Current,Opponent=width is {} w&&facts.Opponent is {} opponent?opponent with{Front=w.PeerBody.Front,Back=-w.PeerBody.Back,X=w.PeerPosition?.X??opponent.X,Y=w.PeerPosition?.Y??opponent.Y}:facts.Opponent,PriorWrites=new(writes,floatWrites),SharedRandom=selection.Random,NativeActorId=self.NativeActorId,Alive=self.Body.Alive??facts.Alive,TeamSide=self.Body.TeamSide,TeamMode=self.Body.TeamMode,DrawGame=facts.RoundState is >=0 and <3?false:self.Body.DrawGame,NumEnemy=self.Body.P2RootAuthority&&peer.Body.P2RootAuthority&&self.Body.TeamMode==SourceRouteTeamMode.Single&&peer.Body.TeamMode==SourceRouteTeamMode.Single?1:facts.NumEnemy,NumPartner=self.Body.TeamMode is SourceRouteTeamMode.Single or SourceRouteTeamMode.Turns?0:null,HitOver=self.Body.HitOver,Win=self.Body.Win,WinKo=self.Body.WinKo,Lose=self.Body.Lose,MatchOver=self.Body.MatchOver,ExplodContext=transaction,RootHelperSpawner=helperTransaction,RootHelperSeat=self.Seat,Subjects=(facts.Subjects??new SourceActionSubjects()) with{TargetHitIds=self.TargetHitIds?.ToArray(),ExplodIds=transaction?.Ids()??facts.Subjects?.ExplodIds,Helpers=helperTransaction?.Subjects(self.Seat)??facts.Subjects?.Helpers}},selected);
            var assertions=(facts.HitPause>0&&!Actions.UsesMugen1HitPause?cursor.Assertions:SourceRootAssertions.None)|negative.Assertions|choice.Assertions;
            if(result.Effects.Any(e=>e.Kind=="assertspecial"&&e.Values.Values.Any(v=>v.Text=="UNGUARDABLE")))assertions|=SourceRootAssertions.Unguardable;
            var defense=result.Effects.Any(e=>e.Kind=="defencemulset")?new SourceRootDefense(1f,true):choice.DefenseWrite??negative.DefenseWrite??cursor.Defense;
            return new(SourceUnifiedRootStatus.Advanced,new(_identity,result.After,clock,cursor.FrameOffset,cursor.NativeActorId,assertions,defense){Attack=choice.AttackWrite??negative.AttackWrite??cursor.Attack,Palette=cursor.Palette},Positive:result,Selection:choice,Negative:negative){ExplodsAfterControllers=transaction?.Snapshot(),OrderedPosition=result.Effects.Any(e=>e.Kind=="bindtotarget")?(result.After.X,result.After.Y):width?.PositionChanged==true?width.CurrentPosition:null};
        }
        catch(SourceActionRefusedException e){return Refuse("positive",e.Message,e.Issue.Line);}
    }
}
