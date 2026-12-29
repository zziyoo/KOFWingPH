using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private sealed class ObjectCombatFrame(int frame)
    {
        internal readonly int Frame=frame;
        internal readonly List<SourceObjectInstance> Active=new();
        internal readonly Dictionary<int,SourceObjectCombatBody> Bodies=new();
        internal readonly List<SourceObjectContact> Receipts=new();
        internal List<TargetAcquisition>? Acquisitions;
        internal readonly SourceObjectContact?[] Outgoing=new SourceObjectContact?[2];
        internal readonly Dictionary<int,SourceActionState> Activated=new();
        internal readonly Dictionary<int,SourceObjectInstance?> Actors=new();
        internal readonly Dictionary<int,SourceObjectHitResponse> IncomingHits=new();
        internal HashSet<int>? IncomingOnlyHeld;
        internal FrameInput Input;
        internal int Scans;
        internal readonly int[] RootHitstop=new int[2];
    }

    private ObjectCombatFrame? PrepareObjectCombat(BattleState state,bool superPaused,SourceObjectPlan.GlobalFrame? globals,FrameInput input,SourceTargetFrame? targets,SourceRandomFrame? random)
    {
        if(superPaused || _sourceObjects is null || state.SourceObjects is not {CombatModel:true} domain)
            return null;
        if(!domain.Instances.Any(i=>i.Combat is not null))return null;
        var view=new ObjectCombatFrame(state.Frame){Input=input};
        foreach(var original in domain.Instances) {
            var item=targets?.ApplyBinding(targets.WithRequest(original))??original;
            if(item.Combat is not { } body || _sourceObjects.BodyProfile(item) is not { } profile)
                continue;
            if(_sourceObjects.HasHitStates(item)) {
                if(item.PendingTransfer is not null) {
                    if(body.HitstopRemaining>0) {
                        var held=body with {HitstopRemaining=body.HitstopRemaining-1};
                        var hit=item.GetHit;
                        if(hit is not null && hit.ShakeTime>0)hit=hit with {ShakeTime=hit.ShakeTime-1};
                        var frozen=item with {Combat=held,GetHit=hit};
                        view.Bodies.Add(item.InstanceId,held);view.Actors.Add(item.InstanceId,frozen);view.Active.Add(frozen);
                        continue;
                    }
                    item=_sourceObjects.ActivateTransfer(item,state.Frame);
                }
                if(body.HitstopRemaining>0 && item.Execution.MoveType!="H") {
                    view.Bodies.Add(item.InstanceId,body with {HitstopRemaining=body.HitstopRemaining-1});
                    view.Actors.Add(item.InstanceId,item);
                    continue;
                }
                var hitActor=_sourceObjects.AdvanceHitActor(item,domain,state.Fighters,_stage,state.Frame,ref view.Scans,targets,random);
                view.Actors.Add(item.InstanceId,hitActor);
                if(hitActor is null)continue;
                var b=hitActor.Combat!.Value;
                bool shake=body.HitstopRemaining>0;
                bool bound=item.TargetBinding is not null;
                var hitX=bound||shake?b.X:_stage.ClampX(b.X+b.VelocityX);var hitY=bound||shake?b.Y:b.Y+b.VelocityY;
                if(!bound && hitY<_stage.GroundY)hitY=_stage.GroundY;
                var moved=b with {HitstopRemaining=Math.Max(0,b.HitstopRemaining-1),X=hitX,Y=hitY,VelocityY=bound||shake?b.VelocityY:hitY==_stage.GroundY && b.VelocityY<=FixedPoint.Zero?FixedPoint.Zero:b.VelocityY-profile.Gravity};
                hitActor=hitActor with {Combat=moved};view.Actors[item.InstanceId]=hitActor;
                view.Bodies.Add(item.InstanceId,moved);view.Active.Add(hitActor);
                continue;
            }
            if(body.HitstopRemaining>0) {
                var held=body with {HitstopRemaining=body.HitstopRemaining-1};
                view.Bodies.Add(item.InstanceId,held);
                // Only the proved B2 incoming lane sees a physically held
                // body. Its coordinates, source clock and slot are unchanged;
                // do not run controllers/physics or emit its own attack.
                if(_sourceObjects.NeedsOwnPreContactPass(item)) {
                    (view.IncomingOnlyHeld??=new()).Add(item.InstanceId);
                    view.Active.Add(item with {Combat=held});
                }
                continue;
            }
            int tick=checked(body.Tick+1);
            // Integrate authoritative world motion. The ground ends the downwards
            // trajectory; the object's own hitstop alone suspends this local tick.
            FixedPoint x=_stage.ClampX(body.X+body.VelocityX);
            FixedPoint nextY=body.Y+body.VelocityY;
            FixedPoint y=nextY<_stage.GroundY?_stage.GroundY:nextY;
            FixedPoint vy=y==_stage.GroundY && body.VelocityY<=FixedPoint.Zero
                ? FixedPoint.Zero : body.VelocityY-profile.Gravity;
            var phase=profile.Phase(tick);
            bool newPhase=profile.Phase(body.Tick).FirstTick!=phase.FirstTick;
            var next=body with {X=x,Y=y,VelocityY=vy,Tick=tick,CombatState=phase.SourceState,
                HitGroups=newPhase?0:body.HitGroups};
            view.Bodies.Add(item.InstanceId,next);
            var actor=item with {Combat=next};
            if(_sourceObjects.NeedsOwnPreContactPass(actor) ||
               phase.SourceHitDefController.HasValue && tick==phase.Attacks.Min(a=>a.FirstActiveFrame)) {
                if(actor.StateTicks!=tick)throw new InvalidOperationException("Object attack and local controller clocks diverged.");
                var executed=_sourceObjects.PrepareActivation(actor,globals?.View??domain,ref view.Scans,targets,random);
                view.Activated.Add(actor.InstanceId,executed);
                if(executed.TerminalRequested)continue;
                actor=actor with {Execution=executed};
            }
            view.Active.Add(actor);
        }
        return view;
    }

    private static bool ContactsBox(AttackDefinition attack,FixedRect strike,FixedRect hurt)=>
        attack.ContactOnEdge ? strike.IntersectsOrTouches(hurt) : strike.Overlaps(hurt);

    private static SourceObjectContact ObjectImpact(SourceObjectInstance item,int attacker,int target,bool incoming,
        bool blocked,int damage,bool destroyed,FixedRect attack,FixedRect hurt)
    {
        static FixedPoint Center(FixedPoint lo,FixedPoint hi) =>
            FixedPoint.FromRaw((long)(((Int128)lo.RawValue+hi.RawValue)/2));
        static FixedPoint Max(FixedPoint a,FixedPoint b)=>a>b?a:b;
        static FixedPoint Min(FixedPoint a,FixedPoint b)=>a<b?a:b;
        return new(item.InstanceId,attacker,target,incoming,blocked,damage,destroyed,attack,
            Center(Max(attack.MinX,hurt.MinX),Min(attack.MaxX,hurt.MaxX)),
            Center(Max(attack.MinY,hurt.MinY),Min(attack.MaxY,hurt.MaxY)));
    }

    // The body/pose candidates and root boxes come from the same pre-settlement view.
    // Incoming and outgoing decisions can both succeed on the last live tick; removals
    // cascade in the committed object lifecycle, not midway through determining hits.
    private void ResolveObjectContacts(ObjectCombatFrame view,FighterState[] fighters,FighterCandidate[] candidates,
        CombatSettlement?[] outcomes,bool[] frozen,HitDefDefenseFrame hitDefense)
    {
        foreach(var item in view.Active) {
            // This paired subdomain only accepts receiver-owned, non-entry empty-collision AIR.
            // A pending request still displays the old AIR until its body is initialized.
            if(item.Flow?.BorrowedCorpus is not null)continue;

            var body=item.Combat!.Value;
            var phase=_sourceObjects!.ContactPhase(item);
            int owner=item.OwnerSeat,target=1-owner;
            var defender=fighters[target];
            if(view.IncomingOnlyHeld?.Contains(item.InstanceId)!=true &&
                outcomes[target] is null && defender.Health>0 && fighters[owner].Health>0 &&
                !frozen[target] &&
                !candidates[target].ProtectsAgainstStrike(defender,_roster.UsePlayerRecoveryRules) &&
                !IsMoveInvulnerable(_roster.Fighter(target),defender,HitImmunity.Strike)) {
                var hurtboxes=FighterBoxes.GetHurtboxes(defender,_roster.Fighter(target));
                foreach(var (attack,box) in _sourceObjects.HasHitStates(item) && item.StateNumber!=phase.SourceState?[]:SourceObjectCombatProfile.Strikes(item,phase)) {
                    ulong bit=SourceObjectCombatProfile.GroupBit(attack.ContactGroup);
                    if((body.HitGroups&bit)!=0 || !HitDetection.CanHitTarget(attack,defender,_roster.UsePlayerRecoveryRules))
                        continue;
                    foreach(var hurt in hurtboxes) {
                        if(!ContactsBox(attack,box,hurt))continue;
                        var origin=fighters[owner] with {PositionX=body.X,PositionY=body.Y,Facing=item.Facing,
                            MoveStartedFrame=-1,MaxModeRemainingFrames=0};
                        var settled=ResolveAttack(attack,item.DefinitionId,origin,defender,
                            candidates[target].BackHeld,candidates[target].DownHeld,0,0,null,_roster.Fighter(target),
                            item.Execution.EvaluatedHitDef,hitDefense.For(target),_roster.UseDirectionalCombatRules,_roster.DisableAirGuard) with {
                                SourceObjectId=item.InstanceId,ForceKnockdown=attack.ForceKnockdown,
                                ContactBox=new AttackContactBox(owner,item.DefinitionId,box,SourceObjectId:item.InstanceId),
                            };
                        settled=settled with {ContactBox=settled.ContactBox!.Value with {Blocked=settled.Blocked}};
                        if(_sourceObjects.KeepsReceiverState(item))throw new NotSupportedException("Object-to-root KeepState needs a separately proved root response adapter.");
                        outcomes[target]=settled;
                        if(_recordTargetAcquisitions)
                            (view.Acquisitions??=new()).Add(new(view.Frame,
                                owner,item.InstanceId,item.CreatedFrame,target,0,0,_sourceObjects.HasOwnedActorStates(item)?item.Execution.StartedFrame:item.CreatedFrame,phase.FirstTick,
                                attack.ContactGroup,item.Execution.ContactEpoch,item.DefinitionId,settled.Blocked,
                                phase.SourceHitDefController));
                        view.Outgoing[target]=ObjectImpact(item,owner,target,false,settled.Blocked,0,false,box,hurt);
                        var live=view.Bodies[item.InstanceId];
                        view.Bodies[item.InstanceId]=live with {HitGroups=live.HitGroups|bit,
                            HitstopRemaining=Math.Max(live.HitstopRemaining,settled.Hitstop.AttackerFrames)};
                        break;
                    }
                    if(outcomes[target] is not null)break;
                }
            }

            if(frozen[target] || defender.MoveStartedFrame<0 ||
                _roster.Fighter(target).FindMoveByIdOrNull(defender.MoveId) is not { } incoming)
                continue;
            var strikes=FighterBoxes.GetActiveHitboxesWithIndex(defender,_roster.Fighter(target));
            if(strikes.Count==0)continue;
            var wounds=_sourceObjects.CombatHurtboxes(item,phase);
            if(wounds.Count==0)continue;
            var ownFilter=_sourceObjects.PreparedOwnHitFilter(item);
            foreach(var strike in strikes) {
                var attack=incoming.Attacks[strike.AttackIndex];
                // Before contact ledgers, damage, freeze and receipts; a denied overlap does
                // not consume the contact group or erase the attacker's box.
                if(phase.SourceNotHitBy?.Excludes(body.Tick-phase.FirstTick,defender.SourceAction?.StateType,attack.SourceHitAttr)==true ||
                   ownFilter?.Excludes(defender.SourceAction?.StateType,attack.SourceHitAttr)==true)
                    continue;
                var captured=incoming.SourceProgram is null?null:defender.SourceAction?.EvaluatedHitDef;
                // Source captures are already integers. The legacy per-target character damage
                // model has no object armor/transform contract and is intentionally not lowered.
                if(attack.DynamicDamage is not null || attack.RetainedHitDef is not null ||
                    attack.RejectsFallingTargets && body.Y>_stage.GroundY && body.VelocityY<FixedPoint.Zero)
                    continue;
                var live=view.Bodies[item.InstanceId];
                int epoch=incoming.SourceProgram is null?0:defender.SourceAction?.ContactEpoch??0;
                ulong mask=live.IncomingAttackStart==defender.MoveStartedFrame && live.IncomingContactEpoch==epoch?live.IncomingGroups:0;
                ulong bit=SourceObjectCombatProfile.GroupBit(attack.ContactGroup);
                if((mask&bit)!=0)continue;
                bool accepted=false;
                foreach(var hurt in wounds) {
                    if(!ContactsBox(attack,strike.Box,hurt))continue;
                    bool canReact=_sourceObjects.HasHitStates(item);
                    if(_manageSourceTargets && !canReact)throw new NotSupportedException("An acquired object target needs its own get-hit lifecycle; legacy body receipts are not live Targets.");
                    if(canReact && (attack.ForceKnockdown || attack.LaunchVelocityY!=FixedPoint.Zero || attack.LaunchVelocityX!=FixedPoint.Zero ||
                        attack.GroundKnockback!=FixedPoint.Zero || attack.BlockKnockback!=FixedPoint.Zero || attack.LaunchReaction is not null))
                        throw new NotSupportedException("Object get-hit knockback/launch/knockdown requires an explicitly bound physical state graph.");
                    bool keep=incoming.SourceProgram?.KeepsReceiverState(defender.SourceAction)==true;
                    var hitOverride=_sourceObjects.HitOverride(item);
                    if(keep && (!canReact || hitOverride is not null))throw new NotSupportedException("KeepState needs a local receiver corpus and cannot be combined with unproved HitOverride semantics.");
                    if(hitOverride is not null && (defender.SourceAction?.StateType is not ("S" or "C" or "A") || attack.SourceHitAttr is null))throw new NotSupportedException("HitOverride lacks an actual source attribute/posture.");
                    var held=DirectionResolver.Resolve(view.Input.ForPlayer(owner),item.Facing);
                    // Owned actors have no imported ctrl grant. A held owner direction can
                    // sustain an authored guard state, not turn an attack into a guard.
                    bool ownedActor=_sourceObjects.HasOwnedActorStates(item) || _sourceObjects.HasTargetBinding;
                    bool guardEligible=!ownedActor || item.StateNumber is 120 or 130 or 131 or 132 or 140 or >=150 and <=155;
                    bool crouching=ownedActor?item.Execution?.StateType=="C":held.Down;
                    bool allowedHeight=ownedActor && item.Execution!.StateType=="A"? !attack.GroundGuardOnly :
                        attack.Height==AttackHeight.Low?crouching:attack.Height!=AttackHeight.High || !crouching;
                    bool blocked=canReact && hitOverride is null && guardEligible && held.Back && allowedHeight;
                    var computedStop=attack.ResolveMeleeHitstop(blocked);
                    var stop=captured?.ApplyStop(computedStop,blocked)??computedStop;
                    int native = blocked ? captured?.GuardDamage ?? attack.GuardDamage : captured?.Damage ?? attack.Damage;
                    var (hp, damage) = _roster.SettleAttackDamage(target, owner, live.Health, native);
                    view.Bodies[item.InstanceId]=live with {Health=hp,IncomingAttackStart=defender.MoveStartedFrame,
                        IncomingGroups=mask|bit,IncomingContactEpoch=epoch,HitstopRemaining=Math.Max(live.HitstopRemaining,stop.DefenderFrames)};
                    view.Receipts.Add(ObjectImpact(item,target,owner,true,blocked,damage,hp==0 && !canReact,strike.Box,hurt));
                    if(canReact)view.IncomingHits.Add(item.InstanceId,new(new(view.Frame,blocked?attack.BlockstunFrames:attack.HitstunFrames,blocked,stop.DefenderFrames),keep,hitOverride?.TargetState));
                    if(_recordTargetAcquisitions && hitOverride is null)
                        (view.Acquisitions??=new()).Add(new(view.Frame,target,0,0,owner,item.InstanceId,item.CreatedFrame,
                            defender.MoveStartedFrame,0,attack.ContactGroup,incoming.SourceProgram is not null?defender.SourceAction?.ContactEpoch??0:0,
                            incoming.MoveId,blocked,incoming.SourceProgram is not null && defender.SourceAction?.ActiveHitDef is >=0?defender.SourceAction.ActiveHitDef:null));
                    // Save attacker freeze as a post-resolution proposal. Simultaneous scans
                    // must see the same unchanged root state.
                    view.RootHitstop[target]=Math.Max(view.RootHitstop[target],stop.AttackerFrames);
                    accepted=true;
                    break;
                }
                if(accepted)break;
            }
        }
    }

    private static void CommitObjectReceipts(ObjectCombatFrame frame,CombatSettlement?[] outcomes,FighterState[] fighters)
    {
        for(int target=0;target<outcomes.Length;target++) {
            if(frame.Outgoing[target] is { } receipt && outcomes[target] is {SourceObjectId:not null} result)
                frame.Receipts.Add(receipt with {Damage=result.Damage});
            ApplyRemoteHitstop(fighters,target,frame.RootHitstop[target]);
        }
    }
}
