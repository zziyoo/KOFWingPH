using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Simulation;

public enum SourceImportedContactKind { Miss, Hit, Guard, Unlinked }
public sealed record SourceImportedContactDecision(SourceImportedContactKind Kind,string? Reason=null,SourceImportedContactReceipt? Receipt=null);

/// <summary>Native first-contact consequences at the post-collision boundary. Damage and
/// power are pending until the next verified update; a receiver transfer is a route, not
/// an executed receiver controller. Animation ownership is independent of state ownership.</summary>
public sealed record SourceImportedJuggleCharge(int Limit,int Before,int Cost,int After,bool Falling,bool Bypassed)
{
    internal bool Valid=>Limit is >=0 and <=100000&&Before<=Limit&&Cost is >=0 and <=100000&&
        (long)After==((Falling&&!Bypassed)?(long)Before-Cost:Before);
}
public sealed record SourceImportedMeterDamage(int Dizzy,int Guard);
public sealed record SourceImportedContactReceipt(int Frame,int AttackerSeat,int ReceiverSeat,
    string AttackerOwner,string ReceiverOwner,string AttackerArchive,string ReceiverArchive,int AttackerState,int AttackerTime,int HitDefId,int Priority,
    int ReceiverState,int ReceiverStateOwnerSeat,string ReceiverStateOwner,int ReceiverAnimationOwnerSeat,string ReceiverAnimationOwner,int ReceiverPriorAnimation,int ReceiverFacing,float ReceiverX,float ReceiverY,
    bool Guarded,int Damage,int ReceiverLifeBefore,int ReceiverLifeAfter,
    int AttackerPowerBefore,int AttackerPowerAfter,int ReceiverPowerBefore,int ReceiverPowerAfter,
    int AttackerFreeze,int ReceiverShake,int HitTime,int SlideTime,int ControlTime,
    float XVelocity,float YVelocity,float XAcceleration,float YAcceleration,
    bool Fall,int AnimType,int GroundType)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceImportedJuggleCharge? Juggle {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceImportedMeterDamage? MeterDamage {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public int? ProjectileInstance {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public int? ProjectileDefinitionSeat {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRootHelperBirth? Helper {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool GuardKo {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool GuardPoint {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool RetainedGuardPoint {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public int AirType {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceActionFallFacts? FallFacts {get;init;}
    // Explicit source-proven zero-count capture. Null preserves legacy receipts.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public int? NeutralHoldNext {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public int? NeutralHoldEntryFrame {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public int? NeutralHoldReleaseFrame {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool ConditionalHelperHold {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool ConditionalHelperRepeat {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal int HitCountContribution=>NeutralHoldNext.HasValue&&!NeutralHoldEntryFrame.HasValue?0:1;
}

internal static class SourceImportedContactResolver
{
    private static SourceImportedContactDecision Unlinked(string why)=>new(SourceImportedContactKind.Unlinked,why);
    private static SourceImportedContactDecision Miss(string why)=>new(SourceImportedContactKind.Miss,why);
    private static bool GuardState(int state)=>state is 120 or >=130 and <=132 or 140;
    private static bool Flag(string flags,string posture)=>posture switch
    {
        "S"=>flags.Contains('H')||flags.Contains('M'),
        "C"=>flags.Contains('L')||flags.Contains('M'),
        "A"=>flags.Contains('A'),
        "L"=>flags.Contains('D'),
        _=>false
    };
    private static int Reaction(string name)=>name switch
    {
        "LIGHT"=>0,"MEDIUM"=>1,"HARD"=>2,"BACK"=>3,"UP"=>4,"DIAGUP"=>5,
        _=>throw new InvalidOperationException("Unknown reaction animation type.")
    };
    private static int AddPower(int before,int award,int max)=>(int)Math.Min((long)before+award,max);

    internal static SourceImportedContactDecision Resolve(SourceImportedContact contact,
        SourceUnifiedRootCursor attackRoot,SourceUnifiedRootCursor defenseRoot,
        SourceActionBank attackerBank,SourceActionBank receiverBank,SourceCommandKeys receiverHeld,bool? nativeGuardFlag=null,int? receiverLife=null,bool activeReaction=false,bool priorGuarded=false,bool airToGround=false,SourceImportedContactReceipt? prior=null,bool metered=false,bool suppressDizzy=false,bool reversedReceiver=false,SourceRootHelper? helper=null,SourceActionBank? projectileBank=null,SourceActionEffect? priorityDefeated=null,SourceImportedThrowCapture? captured=null)
    {
        if(contact.Layer==SourceImportedContactLayer.Throw)return Unlinked("Unlinked authored/native throw settlement.");
        var a=helper?.Cursor??attackRoot.Action;var d=defenseRoot.Action;var projectile=contact.Projectile;
        if(contact.Helper!=helper?.Birth||helper!=null&&(projectile!=null||!attackerBank.OwnsPositiveHelperBirth(helper.Birth)||!attackerBank.OwnsHelperHit(contact.Activation)))return Unlinked("Unbound helper contact.");
        int face=projectile?.Facing??a.Facing;
        bool contestedReceiver=priorityDefeated!=null&&d.ActiveHit==priorityDefeated&&receiverBank.OwnsRootHit(priorityDefeated)&&
            d.Execution.MoveType=="A"&&d.Execution.StateType is "S" or "C"&&d.CurrentHit is {Fault:SourceHitDefFault.None}&&
            d.InheritedHit==null&&d.ActiveReversal==null&&d.BorrowedAnimation==null&&d.BorrowedStateOwner==null;
        var definition=projectileBank??attackerBank;
        if(a.Identity!=attackerBank.Identity||d.Identity!=receiverBank.Identity||contact.AttackerOwner!=a.Identity||
           contact.ReceiverOwner!=d.Identity||(projectile==null?(a.ActiveHit!=contact.Activation||a.CurrentHit is not {Fault:SourceHitDefFault.None}):projectile.Owner!=a.Identity||projectile.DefinitionOwner!=definition.Identity||!definition.OwnsProjectileSite(contact.Activation)))
            return Unlinked("Unbound captured HitDef.");
        if(projectile==null&&a.Execution.MoveType!="A"||(contact.Layer!=SourceImportedContactLayer.GuardPoint&&d.Execution.MoveType!="I"&&!(activeReaction&&d.Execution.MoveType=="H")&&!(reversedReceiver&&d.Execution.MoveType=="A"&&d.ActiveHit==null&&d.ActiveReversal==null)&&!contestedReceiver)||projectile==null&&!(a.Execution.StateType is "S" or "C"&&a.Y==0||helper!=null&&a.Execution.StateType=="A"&&a.Y==0||airToGround&&a.Execution.StateType=="A"&&(a.Y<0||SourceImportedRoundProgram.AuthoredAirMotion(a,attackerBank)))||
            !(d.Execution.StateType is "S" or "C"&&d.Y==0||airToGround&&d.Execution.StateType=="A"&&d.Y<=0)||face!=-d.Facing)
            return Unlinked("First grounded uncontested root contact only.");
        bool capturedStrike=captured!=null&&captured.Valid&&captured.AttackerSeat==contact.AttackerSeat&&
            captured.AttackerBefore.Identity==a.Identity&&captured.ReceiverBefore.Identity==d.Identity&&
            a.State==captured.AttackerState&&d.State==captured.ReceiverState&&d.BorrowedStateOwner==a.Identity&&
            d.BorrowedAnimation?.Owner==a.Identity&&a.ActiveHit==contact.Activation&&attackerBank.OwnsRootHit(contact.Activation);
        if(captured!=null&&!capturedStrike)return Unlinked("Unbound captured secondary strike.");
        bool aerialReceiver=d.Execution.StateType=="A";
        if(aerialReceiver&&activeReaction&&(!airToGround||prior?.Juggle==null&&!capturedStrike))return Unlinked("Unlinked repeated airborne reception.");
        var v=contact.Activation.Values;
        string Text(string key,string fallback)=>v.TryGetValue(key,out var x)?x.Text??throw new InvalidOperationException("Expected native flag "+key):fallback;
        int Int(string key,int fallback)=>v.TryGetValue(key,out var x)?x.AsInt:fallback;
        float Real(string key,float fallback)=>v.TryGetValue(key,out var x)?x.AsFloat:fallback;
        bool Enabled(string key)=>Int(key,0)!=0;
        try
        {
            var attr=Text("attr","").Split(',');
            if(attr.Length!=2||(projectile!=null?attr[1]!="SP":helper!=null?attr[1]!="SP"&&!(attr[0]=="A"&&attr[1]=="HP")&&!(attr[0]=="S"&&attr[1]=="HP"&&attackerBank.OwnsConditionalHelperReceiverEffect(contact.Activation)):attr[1] is not ("NA" or "SA" or "HA")))return Unlinked("Unlinked throw/projectile attribute.");
            var hitFlag=Text("hitflag","HLAF");
            if(!Flag(hitFlag,d.Execution.StateType)||hitFlag.Contains('+')&&(!activeReaction||priorGuarded)||
                receiverLife!=null&&hitFlag.Contains('-')&&activeReaction)
                return Miss("Native first-contact hitflag excludes receiver posture/history.");
            // WinMugen/Mugen 1.x use the attacker's current posture rather than
            // the authored HitDef SCA bits for nonprojectile HitBy qualification.
            if(contact.ReceiverHitBy?.Any(x=>!x.Allows(projectile!=null?attr[0]:a.Execution.StateType,attr[1]))==true)
                return Miss("Native receiver HitBy slot excludes attack.");
            bool forceGp=false;
            SourceGuardPointRule? retained=null;
            if(contact.Layer==SourceImportedContactLayer.GuardPoint)
            {
                if(contact.GuardPointSite is not {} gp)return Unlinked("Unlinked authored guard point response.");
                if(!airToGround||aerialReceiver||activeReaction||helper!=null||d.BorrowedStateOwner!=null||d.BorrowedAnimation!=null||d.ActiveReversal!=null)
                    return Unlinked("Unlinked guard point domain.");
                var pose=receiverBank.ReadAir(gp.Animation,gp.Clock,gp.Element).Pose;
                var rule=pose.Frame.GuardPointRule;
                if(rule==null||gp.Element!=contact.ReceiverElement||gp.Animation!=d.Animation||receiverBank.AdvanceProjectileAir(gp.Animation,gp.Clock)!=d.AirTime||
                    receiverBank.CollisionLayers(pose.Frame,receiverBank.PlayerBox(d.Execution.StateType)).GuardPoint is not {} boxes||
                    contact.HurtIndex<0||contact.HurtIndex>=boxes.Count)return Unlinked("Unbound guard point frame.");
                var local=boxes[contact.HurtIndex];
                var box=new SourceActionLocalBox(d.X+(d.Facing==1?local.Left:-local.Right),d.Y+local.Top,
                    d.X+(d.Facing==1?local.Right:-local.Left),d.Y+local.Bottom);
                if(box!=contact.Hurt||contact.Attack.Left>box.Right||box.Left>contact.Attack.Right||contact.Attack.Top>box.Bottom||box.Top>contact.Attack.Bottom)
                    return Unlinked("Unbound guard point contact geometry.");
                if(!rule.Allows(projectile!=null?attr[0]:a.Execution.StateType,attr[1])||!Flag(Text("guardflag",""),d.Execution.StateType)||
                    (projectile?.ReflectedFrame!=null?false:attackRoot.Assertions.HasFlag(SourceRootAssertions.Unguardable)))
                    return Miss("Authored guard point rule excludes attack.");
                forceGp=true;
                if(rule.Mode=="retainGuard"){if(projectile!=null||d.Execution.MoveType!="A")return Unlinked("Unlinked retained GP receiver.");retained=rule;}
            }
            if(v.ContainsKey("nochainid"))
            {
                // Only the previous paid uninterrupted root strike has known
                // GetHitVar.hitid and player ownership. All other contact
                // histories remain explicitly unsupported.
                if(!activeReaction||prior==null||prior.Guarded||prior.Helper!=null||prior.ProjectileInstance!=null||
                    prior.AttackerSeat!=contact.AttackerSeat||prior.ReceiverSeat!=contact.ReceiverSeat||
                    prior.AttackerOwner!=a.Identity||prior.ReceiverOwner!=d.Identity||helper!=null||projectile!=null)
                    return Unlinked("Unlinked NoChainID receiver history.");
                if(prior.HitDefId==Int("nochainid",-1))return Miss("Native NoChainID excludes the last same-owner hit.");
            }
            // The exact ordinary capture HitDef transfers state only on a hit.
            // On real grounded guard, its native zero-hit guarded receipt is ordinary.
            bool captureGuard=projectile==null&&helper==null&&captured==null&&!aerialReceiver&&!forceGp&&
                !activeReaction&&(SourceActionBank.IsGroundStrikingCapture(contact.Activation)||attackerBank.OwnsGroundGuardableStateTransfer(contact.Activation));
            // MISS only suppresses a contest. Without a counter HitDef or
            // reversal the native priority comparison has no competing source.
            bool uncontestedMiss=Text("priority.type","HIT")=="MISS"&&projectile==null&&helper==null&&
                d.ActiveHit==null&&d.ActiveReversal==null&&d.Execution.MoveType is "I" or "H"&&!forceGp;
            if(!captureGuard&&(!uncontestedMiss&&Text("priority.type","HIT")!="HIT"||Int("p1stateno",-1)>=0)||Int("chainid",-1)!=-1||
               Enabled("keepstate")||v.Keys.Any(k=>k.StartsWith("snap",StringComparison.Ordinal)||k.StartsWith("mindist",StringComparison.Ordinal)||k.StartsWith("maxdist",StringComparison.Ordinal))||
               Enabled("p1getp2facing")||Int("p1facing",0)<0)
                return Unlinked("Unlinked contact priority, chaining, binding or facing override.");
            int attackBase=definition.Profile.DataAttack??throw new InvalidOperationException("Unknown native attack base.");
            int defenseBase=receiverBank.Profile.DataDefence??throw new InvalidOperationException("Unknown native defense base.");
            float attack=helper!=null?1f:projectile?.AttackMultiplier??attackRoot.Attack?.Value??1f;
            double defense=(defenseRoot.Defense??new SourceRootDefense(1f,false)).FinalDefense(defenseBase,1f,1f,d.Execution.MoveType);
            int hitDamage=Int("damage",0),guardDamage=Int("guarddamage",0);
            if(hitDamage<0||guardDamage<0||attackBase<0)return Unlinked("Unlinked negative hit payment.");
            int life=receiverLife??receiverBank.Profile.Life;
            if(life<=0||life>receiverBank.Profile.Life)return Unlinked("Unbound continuous receiver life.");
            int Compute(int raw,bool kill)
            {
                float factor=attack*(attackBase/100f);
                if(!float.IsFinite(factor)||factor<0)throw new InvalidOperationException("Unproved attack factor.");
                if(raw==0||factor==0)return 0;
                double number=raw*((double)factor/defense);
                if(number>0&&number<1)number=1;
                number=Math.Min(life,number);
                if(!kill&&number>=life)number=life-1;
                return checked((int)Math.Round(number,MidpointRounding.AwayFromZero));
            }
            bool heldBack=receiverHeld.HasFlag(d.Facing==1?SourceCommandKeys.Left:SourceCommandKeys.Right)&&
                          !receiverHeld.HasFlag(d.Facing==1?SourceCommandKeys.Right:SourceCommandKeys.Left);
            // The native hardcoded guard entry may change AIR before collision.
            // No guard can be inferred from an idle/standing pose if the player
            // is trying to block and that hardcoded state has not been linked.
            // NewKOF deliberately disables airborne guarding. Holding back while airborne
            // does not block or veto an otherwise valid hit.
            if(!forceGp&&!aerialReceiver&&nativeGuardFlag==null&&heldBack&&d.Control&&!GuardState(d.State))
                return Unlinked("Guard input requires the native guard-entry pose.");
            bool guarded=forceGp||contact.Layer!=SourceImportedContactLayer.Body&&!aerialReceiver&&!(helper?.Unguardable??(projectile?.ReflectedFrame!=null?false:attackRoot.Assertions.HasFlag(SourceRootAssertions.Unguardable)))&&(!activeReaction||priorGuarded)&&(nativeGuardFlag??GuardState(d.State))&&Flag(Text("guardflag",""),d.Execution.StateType);
            if(contact.Layer==SourceImportedContactLayer.Guard&&!guarded)return Miss("Independent guard geometry is not a legal guard or body hit.");
            if(retained?.Chip=="none")guardDamage=0;
            bool guardKo=guarded&&Compute(guardDamage,Int("guard.kill",1)!=0)>=life;
            bool kill=Int(guarded?"guard.kill":"kill",1)!=0;
            if(forceGp&&guardKo)return Unlinked("Unlinked guard point KO.");
            if(captureGuard&&(!guarded||guardKo))return Unlinked("Capture guard requires an actual nonlethal grounded guard.");
            if(guardKo)guarded=false;
            int damage=Compute(guarded?guardDamage:hitDamage,kill);
            if(damage>=life&&!airToGround)return Unlinked("Unlinked KO and guard-KO outcome.");
            if(guardKo&&damage<life)return Unlinked("Unlinked native guard KO with nonlethal hit damage.");
            int Power(string key,bool super,bool attacker)
            {
                if(v.TryGetValue(key,out var explicitValue))return explicitValue.AsInt;
                var c=definition.Profile.ContactPower??throw new InvalidOperationException("Unknown source power default.");
                float multiplier=attacker?(super?c.SuperAttack:c.NormalAttack):(super?c.SuperReceive:c.NormalReceive);
                return checked((int)(multiplier*hitDamage));
            }
            bool super=attr[1][0]=='H';
            SourceImportedMeterDamage? meterDamage=null;
            if(metered)
            {
                var defaults=definition.Profile.ContactMeters??throw new InvalidOperationException("Unproved source meter defaults.");
                var receive=receiverBank.Profile.ContactMeters??throw new InvalidOperationException("Unproved receiver meter defaults.");
                int Debit(string key,float multiplier)
                {
                    int raw=Int(key,checked((int)(multiplier*hitDamage)));
                    if(raw<0)throw new InvalidOperationException("Unlinked negative meter damage.");
                    double number=raw*((double)(attack*(attackBase/100f))/defense);
                    if(number>0&&number<1)number=1;
                    return checked((int)Math.Round(number,MidpointRounding.AwayFromZero));
                }
                meterDamage=new(!guarded&&!suppressDizzy&&receive.EnableDizzy?Debit("dizzypoints",super?defaults.SuperDizzy:defaults.NormalDizzy):0,
                    guarded&&receive.EnableGuard?Debit("guardpoints",super?defaults.SuperGuard:defaults.NormalGuard):0);
            }
            int get=Power("getpower",super,true),give=Power("givepower",super,false);
            if(guarded){get=Int("getpower.2",(int)(get*.5f));give=Int("givepower.2",(int)(give*.5f));}
            if(get<0||give<0)return Unlinked("Unlinked negative power receipt.");
            int pause=Int("hitpauseattacker",0),shake=Int("hitpausedefender",0);
            if(guarded){pause=Int("guardpauseattacker",pause);shake=Int("guardpausedefender",shake);}
            if(retained!=null)shake=retained.ReceiverPause=="none"?0:Math.Max(1,shake+(attackerBank.UsesMugen1HitPause?1:0))-1;
            int freeze=projectile!=null?0:Math.Max(1,pause+(attackerBank.UsesMugen1HitPause?1:0))-1;
            if(helper!=null&&freeze!=0)return Unlinked("Unlinked independent helper freeze.");
            int groundTime=Int("ground.hittime",0),slide=Int("ground.slidetime",0),ctrl=groundTime;
            float x=Real("ground.velocity",0),y=Real("ground.velocity.2",0);
            bool fall=Enabled("fall");
            bool priorFall=capturedStrike||activeReaction&&prior?.Fall==true;
            if(guarded)
            {
                groundTime=Int("guard.hittime",slide);
                slide=Int("guard.slidetime",groundTime);ctrl=Int("guard.ctrltime",slide);
                x=Real("guard.velocity",x);y=Real("guard.velocity.2",0);fall=false;
            }
            else if(aerialReceiver)
            {
                fall=(priorFall&&!Enabled("forcenofall"))||Int("air.fall",fall?1:0)!=0;
                x=Real("air.velocity",0);y=Real("air.velocity.2",0);ctrl=Int("air.hittime",20);
            }
            else {fall=fall||priorFall&&!Enabled("forcenofall");if(fall&&y==0)y=-.001f;}
            SourceImportedJuggleCharge? juggle=null;
            if(airToGround&&definition.Profile.DataAirJuggle is int limit)
            {
                int remaining=activeReaction?prior?.Juggle?.After??limit:limit;
                int cost=projectile!=null?Int("air.juggle",0):a.Juggle;
                if(cost is <0 or >100000||remaining>limit)return Unlinked("Unlinked native juggle operands.");
                bool bypass=helper==null&&projectile?.ReflectedFrame==null&&attackRoot.Assertions.HasFlag(SourceRootAssertions.NoJuggleCheck);
                if(!bypass&&(projectile!=null||activeReaction)&&cost>remaining)return Miss("Native juggle points exhausted.");
                bool debit=!guarded&&(priorFall||fall);
                juggle=new(limit,remaining,cost,debit&&!bypass?checked(remaining-cost):remaining,debit,bypass);
            }
            int time=Math.Max(0,guarded?groundTime:aerialReceiver||y!=0?Int("air.hittime",20):groundTime);
            if(!guarded&&time>0)time=checked(time+1); // legacy CNS/Mugen 1.x compensating frame
            int ground=Text("ground.type","HIGH") switch{"HIGH"=>1,"LOW"=>2,"TRIP"=>3,_=>0};
            int airType=Text("air.type",Text("ground.type","HIGH")) switch{"HIGH"=>1,"LOW"=>2,"TRIP"=>3,_=>0};
            if(aerialReceiver&&airType==0)return Miss("Native hit type None.");
            if(!aerialReceiver&&ground==0)return Unlinked("Unlinked hit type None.");
            if(aerialReceiver&&airType is not (1 or 2))return Unlinked("Unlinked airborne trip.");
            SourceActionFallFacts? fallFacts=null;
            bool groundBorrowedTrip=airToGround&&helper==null&&projectile==null&&!guarded&&!aerialReceiver&&!fall&&ground==3&&d.Y==0&&
                contact.Proposal is {UseAttackerLibrary:true,KeepState:false} trip&&
                attackerBank.OwnsHistoricalGroundTripHitDef(contact.AttackerState,contact.Activation.Site,contact.Activation.Time,a.Time,trip.State,receiverBank);
            bool nonFallingLaunch=airToGround&&helper==null&&projectile==null&&!guarded&&!aerialReceiver&&!fall&&
                ground is 1 or 2&&d.Y==0&&y<0&&contact.Proposal==null&&
                attackerBank.OwnsHistoricalNonFallingLaunch(contact.AttackerState,contact.Activation.Site,contact.Activation.Time,a.Time,Int("id",0));
            bool latentHelperFall=airToGround&&helper!=null&&!guarded&&!fall&&!aerialReceiver&&d.Y==0&&
                contact.Proposal is {UseAttackerLibrary:true,KeepState:false} helperHold&&
                attackerBank.OwnsHistoricalConditionalHelperHold(helper.Birth,contact.AttackerState,contact.Activation.Site,contact.Activation.Time,a.Time,helperHold.State);
            if(airToGround&&(fall&&(aerialReceiver||ground is 1 or 2 or 3)||groundBorrowedTrip||nonFallingLaunch||latentHelperFall))
            {
                if(Int("fall.damage",0)!=0||receiverBank.Profile.LieDownTime is not int downTime)
                    return Unlinked("Unlinked fall damage/down timer.");
                fallFacts=new(Int("fall.recover",1)!=0,Math.Max(0,Int("fall.recovertime",4)),0,downTime,
                    v.ContainsKey("fall.xvelocity")?Real("fall.xvelocity",0):null,Real("fall.yvelocity",-4.5f));
                if(!fallFacts.Valid)return Unlinked("Unlinked fall operands.");
            }
            int groundAnim=Reaction(Text("animtype","LIGHT")),airAnim=Reaction(Text("air.animtype",Text("animtype","LIGHT")));
            int animation=fall?Reaction(Text("fall.animtype",airAnim>=4?Text("air.animtype",Text("animtype","LIGHT")):"BACK")):
                aerialReceiver?airAnim:groundAnim>=3&&y==0?2:groundAnim;
            int stateType=d.Execution.StateType=="S"?1:2;
            if(!guarded)
            {
                int forceStand=Int("forcestand",Real("ground.velocity.2",0)!=0?1:0);
                if(forceStand!=0&&stateType==2)stateType=1;
                else if(Enabled("forcecrouch")&&stateType==1)stateType=2;
            }
            int state=aerialReceiver?5020:guarded?(stateType==1?150:152):ground==3?5070:stateType==1?5000:5010;
            if(retained!=null){state=d.State;time=slide=ctrl=0;x=y=0;}
            bool useAttacker=!guarded&&Enabled("p2getp1state");
            if(!guarded&&contact.Proposal is {} proposal)
            {
                if(proposal.ActionOwner!=a.Identity||proposal.KeepState)return Unlinked("Unlinked receiver transfer.");
                state=proposal.State;useAttacker=proposal.UseAttackerLibrary;
            }
            int facing=guarded||Int("p2facing",0)==0?d.Facing:Int("p2facing",0)>0?-face:face;
            return new(guarded?SourceImportedContactKind.Guard:SourceImportedContactKind.Hit,Receipt:new(
                contact.Frame,contact.AttackerSeat,contact.ReceiverSeat,a.Identity,d.Identity,attackerBank.Archive,receiverBank.Archive,contact.AttackerState,projectile!=null?projectile.Birth.Time+1:a.Time,
                Int("id",0),Int("priority",4),state,useAttacker?contact.AttackerSeat:contact.ReceiverSeat,useAttacker?a.Identity:d.Identity,contact.ReceiverSeat,d.Identity,d.Animation,facing,d.X,d.Y,guarded,
                damage,life,life-damage,attackRoot.Action.Power,AddPower(attackRoot.Action.Power,get,attackRoot.Action.PowerMax),d.Power,AddPower(d.Power,give,d.PowerMax),
                freeze,Math.Max(0,shake),time,slide,ctrl,x*-face,y,Real("xaccel",0)*-face,Real("yaccel",.35f),fall,animation,ground){AirType=aerialReceiver?airType:0,FallFacts=fallFacts,ProjectileInstance=projectile?.Instance,ProjectileDefinitionSeat=projectile?.ReflectedFrame!=null?projectile.DefinitionSeat:null,Helper=helper?.Birth,Juggle=juggle,GuardKo=guardKo,GuardPoint=forceGp,RetainedGuardPoint=retained!=null,MeterDamage=meterDamage});
        }
        catch(Exception e)when(e is ArgumentException or ArithmeticException or InvalidOperationException)
        {return Unlinked(e.Message);}
    }
}
