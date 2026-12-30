using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;
namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal static void RequireMixedNeutralOwners(SourceActualNeutralProgram first,SourceActualNeutralProgram second,bool whiff=false,bool contact=false,bool payment=false,bool recovery=false,bool session=false)
    {
        if(session&&!recovery||recovery&&!payment||payment&&!contact||contact&&!whiff||first.Owner==second.Owner||first._archiveSha256==second._archiveSha256||new[]{first,second}.Any(p=>p.HasNormalAttack!=whiff||whiff&&p.AttackState!=200&&!(p.HasClose&&p.HasQuietSource&&p.AttackState==205)||p.HasContactGeometry!=contact||p.HasContactSettlement!=payment||p.HasContactRecovery!=recovery||p.HasContactSession!=session||p.HasNormalSet||
            !p.HasHorizontalInputProof&&!p.HasQuietWalk||p.HasQuietSource&&!p.HasQuietWalk))
            throw new ArgumentException("Mixed neutral requires distinct source-certified walk owners.");
    }
    internal static SourceActualNeutralStep StepMixedNeutral(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,IEnumerable<string> p1Commands,IEnumerable<string> p2Commands,bool whiff=false,bool contact=false,bool payment=false,bool recovery=false,bool session=false,SourceWalkRelease? motion=null,SourceNormalSequence? sequence=null)
    {
        var wall=sequence?.Wall;
        RequireMixedNeutralOwners(first,second,whiff,contact,payment,recovery,session);
        // A same-action body push is recomputed from both pre-push
        // positions by SelectNext. Two rounded half-shifts can leave
        // a two-ULP residual in the difference of centre positions.
        float Gap(SourceActualNeutralFrame left,bool pushed)
        {
            float gap=contact?first.MixedGap(left):240;
            return pushed && first.HasRoutes && left.CompletedLaunch!=null
                ?MathF.BitDecrement(MathF.BitDecrement(gap)):gap;
        }
        if(pair.Frame<0||pair.Frame>=(session?(pair.P1.CompletedLaunch!=null || wall!=null?SourceLaunch.RouteLimit:first.HasRecast?SourceRecast.FrameLimit(first.CastPower,first.HasHitFunding):600):112)||pair.P1.Facing!=1||pair.P2.Facing!=-1||
            F(pair.P2.PositionX)-F(pair.P1.PositionX)<Gap(pair.P1,true))throw new ArgumentException("Unproved mixed neutral frame or separation.");
        var x=p1Commands.ToHashSet(StringComparer.Ordinal);var y=p2Commands.ToHashSet(StringComparer.Ordinal);
        if(first.HasCastSession && (pair.P1.Block!=null || pair.P2.Block!=null ||
            (!first.HasReselect || pair.P1.Attack!=null || pair.P2.Attack!=null) &&
            (x.Contains("holdback") || y.Contains("holdback"))))
            return StepStandingGuard(first,second,pair,x,y);
        if(session)
        {
            CheckMixedLedger(first,second,pair,sequence);
            if(sequence is {CanRecoveryOverlap:true,Wall.PeerStop:not null} &&
               (first.HasQuietSource?pair.P2:pair.P1).Hit is
                   {Paid:true,Clock.Reaction.TerminalRequested:false} previous &&
               (motion!=null || (first.HasQuietSource?pair.P1:pair.P2).Attack?.EntryFrame>previous.Boundary.Frame))
                return AdvanceOverlap(first,second,pair,sequence,x,y,previous,motion);
            if(pair.P1.Hit?.Origin?.Mutual==true || pair.P2.Hit?.Origin?.Mutual==true)
                return AdvanceTrade(first,second,pair,x,y);
            if((pair.P1.Hit??pair.P2.Hit) is {Clock.Reaction.TerminalRequested:true} completed)
            {
                var ledger=(pair.P1.Session??[]).Append(completed).ToArray();
                ValidateMixedCompleted(first,second,pair,completed);
                pair=pair with{P1=pair.P1 with{Hit=null,Session=ledger},P2=pair.P2 with{Hit=null,Session=ledger}};
            }
        }
        if(payment && (pair.P1.Hit??pair.P2.Hit) is {} pending)
        {
            var striker=pending.Boundary.Attacker==0?first:second;
            if(striker.WallHit(pending) && Math.Abs(F(pending.Origin!.ReceiverX))<Screen && wall?.PeerStop==null)
                throw new ArgumentException("Late wall hit without withdrawal history.");
            return PayMixedContact(first,second,pair,x,y,recovery,session);
        }
        void Check(SourceActualNeutralProgram p,SourceActualNeutralFrame f,HashSet<string> cmd)
        {
            if(wall!=null && !p.HasQuietSource && (pair.Frame==wall.Chord || f.State is 10 or 12))
            {
                if(!p.HasWallWalk || (pair.Frame==wall.Chord
                    ? !cmd.SetEquals([p.AttackEdge,p.AttackHold,"holddown"])
                    : cmd.Count!=0))throw new ArgumentException("Invalid posture sample.");
                return;
            }
            p.Validate(f);
            bool accepts=motion?.Command is {} name && cmd.Contains(p.AttackEdge) && p.HasRelease &&
                cmd.SetEquals(new[]{p.AttackEdge,p.AttackHold,name});
            if(contact&&!session&&(f.State is not(0 or 200)||f.Animation!=f.State||F(f.VelocityX)!=0||cmd.Any(c=>c is "holdfwd" or "holdback")))throw new ArgumentException("Unproved moving mixed contact.");
            if(f.Time>pair.Frame||f.State is not(0 or 20)&&!(whiff&&f.State==p.AttackState)||f.Power!=PriorPower(f)||f.Hit!=null||!whiff&&f.Attack!=null||!session&&f.Session!=null||f.ContactFreeze!=0||
                f.Attack is {} a&&a.EntryFrame+f.Time!=pair.Frame||
                !accepts&&cmd.Count>1&&!(whiff&&cmd.SetEquals(new[]{p.AttackEdge,p.AttackHold}))||
                !accepts&&cmd.Any(s=>s is not("holdfwd" or "holdback")&&!(whiff&&(s==p.AttackEdge||s==p.AttackHold)))||
                p.HasQuietSource&&(pair.Frame<2&&cmd.Count!=0||f.Variables[22]!=(pair.Frame>=2?p.SourceLife:0)))
                throw new ArgumentException("Unproved mixed neutral owner cursor.");
        }
        Check(first,pair.P1,x);Check(second,pair.P2,y);
        if(whiff)
        {
            bool aActive=pair.P1.Attack!=null||x.Contains(first.AttackEdge),bActive=pair.P2.Attack!=null||y.Contains(second.AttackEdge);
            bool counter=first.HasCastSession && (first.HasQuietSource
                ? x.Contains(first.AttackEdge) && pair.P2.Attack!=null
                : y.Contains(second.AttackEdge) && pair.P1.Attack!=null);
            if(aActive&&bActive&&!counter&&!first.HasContinuous||motion==null&&(aActive||bActive)&&(pair.P1.State==20||pair.P2.State==20||contact&&(F(pair.P1.VelocityX)!=0||F(pair.P2.VelocityX)!=0)||x.Concat(y).Any(s=>s is "holdfwd" or "holdback")))
                throw new ArgumentException("Unproved competing mixed attack or movement.");
        }
        SourceActualNeutralFrame PrepareSlot(SourceActualNeutralProgram owner,SourceActualNeutralFrame f,HashSet<string> keys)
        {
            if(wall==null || owner.HasQuietSource)return owner.Prepare(f,keys);
            if(wall.Chord==pair.Frame)return f with{State=10,PreviousState=0,Time=0};
            if(f.State==10)return f with{State=12,PreviousState=10,Time=0};
            return f.State==12?f:owner.Prepare(f,keys);
        }
        var a=PrepareSlot(first,pair.P1,x);var b=PrepareSlot(second,pair.P2,y);
        var random=new SourceRandomFrame(pair.Random);var trace=new ActualRunTrace();
        bool reverse=first.HasPublicEntry && RootPriority(pair.P2)>RootPriority(pair.P1);
        if(reverse)b=second.ActRoot(b,a,y,1,pair.Frame,null,first.SourceFront,random,trace,wallSlot:wall!=null && !second.HasQuietSource);
        a=first.ActRoot(a,b,x,0,pair.Frame,null,second.SourceFront,random,trace,wallSlot:wall!=null && !first.HasQuietSource);
        if(!reverse)b=second.ActRoot(b,a,y,1,pair.Frame,null,first.SourceFront,random,trace,wallSlot:wall!=null && !second.HasQuietSource);
        var push=first.HasReselect?ResolvePush(first,second,ref a,ref b,wall):null;
        if(wall?.PeerStop!=null && wall.Stop==pair.Frame)
            (first.HasQuietSource?first:second).RequireWallStop(first.HasQuietSource?b.PositionX:a.PositionX,push);
        // A prior symmetric push can leave rounded edges exactly equal
        // while the centre difference remains two ULPs below their sum.
        bool touching=TouchingFronts(first,second,a,b);
        if(F(b.PositionX)-F(a.PositionX)<Gap(a,push!=null || touching))throw new ArgumentException("Mixed neutral reaches unlinked contact domain.");
        return FinishMixed(first,second,pair,a,b,random,trace,contact,payment,recovery,session,push);
    }

    private static SourceActualNeutralStep FinishMixed(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,SourceActualNeutralFrame a,SourceActualNeutralFrame b,SourceRandomFrame random,
        ActualRunTrace trace,bool contact,bool payment,bool recovery,bool session,SourceBodyPush? push)
    {
        if(first.HasContinuous && a.Attack!=null && b.Attack!=null &&
            !IsStartupCounter(first,second,a,b,pair.Frame))
            return ResolveCompetition(first,second,pair,a,b,random,trace);
        // A resolved neutral push has no active HitDef on either root.
        bool walkingPush=first.HasRoutes && (a.CompletedLaunch!=null || first.HasWallWalk) && push!=null &&
            a.Attack==null && b.Attack==null;
        var collision=contact && !walkingPush?FindMixedContact(first,second,a,b,pair.Frame):null;
        if(a.Attack!=null && b.Attack!=null && collision==null)
            throw new ArgumentException("Unresolved simultaneous attacks.");
        if(collision is {} boundary)
        {
            if(!payment)throw new SourceActualContactBoundaryException(boundary);
            if(session&&ContactCount(a)>=first.MixedLimit)throw new ArgumentException("Actual mixed contact session limit reached.");
            var attacker=boundary.Attacker==0?a:b;var defender=boundary.Attacker==0?b:a;
            var owner=boundary.Attacker==0?first:second;var receiver=boundary.Attacker==0?second:first;
            bool rehit=CanStrikeReaction(receiver,defender,boundary.Frame);
            if(!owner.ActualActivationAtContact(attacker,boundary)||defender.State!=0&&!rehit&&!Startup(receiver,defender)||PriorDamage(defender)+owner._damage>=receiver.SourceLife)
                throw new ArgumentException("Unproved mixed payment eligibility.");
            attacker=attacker with{ContactFreeze=owner._pause-1};
            defender=defender with{State=5000,PreviousState=defender.State,Time=0,Attack=null,Hit=new(boundary,owner.BindActualHit(defender.Facing,receiver).Enter(false),owner._damage,owner._attackPower,owner._receivePower)
                {Origin=recovery?new(attacker.PositionX,defender.PositionX,rehit?0:defender.AirTime,owner._pause-1)
                    {Interrupted=defender.State==200,RehitFrom=rehit?defender.Hit!.Boundary.Frame:null}:null}};
            ValidateMixedReceiver(owner,receiver,defender);
            if(first.HasContinuous)trace.payments.Add(new("touch",boundary.Attacker,1,boundary.Defender,owner._strikePriority));
            if(owner._publicEntry is {} entry)
            {
                trace.requests.Add(entry.ContactSound(boundary,owner.AttackState));
                trace.requests.Add(entry.ContactSpark(boundary,owner.AttackState));
            }
            if(boundary.Attacker==0){a=attacker;b=defender;}else{a=defender;b=attacker;}
        }
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,
            (a.State!=pair.P1.State?1:0)+(b.State!=pair.P2.State?1:0)+trace.transfers,trace.animWrites){BodyPush=push,Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }
    private static void ValidateMixedReceiver(SourceActualNeutralProgram attack,SourceActualNeutralProgram receiver,SourceActualNeutralFrame f)
    {
        if(f.Owner!=receiver.Owner||f.State!=5000&&!(receiver.HasContactRecovery&&f.State is (5001 or 0))||f.Variables.Count!=60||f.Variables[20]!=0||
            f.Variables.Any(v=>v is < -1000000 or >1000000)||receiver.HasQuietSource&&(f.Variables[22]!=receiver.SourceLife||f.Variables.Where((v,i)=>i!=22&&!(receiver.HasQuietRecovery&&i==4)).Any(v=>v!=0)||receiver.HasQuietRecovery&&(f.Variables[4] is <0 or >30||!receiver.HasQuietSession&&(f.Hit==null||f.Hit.Clock.ActiveTicks<2)&&f.Variables[4]!=0))||
            !SourceFloat32.Finite(f.PositionX)||!SourceFloat32.Finite(f.VelocityX)||Math.Abs(F(f.PositionX))>600||
            !receiver.HasContactSession&&f.Session!=null||f.Hit is not {} h||h.Boundary.ReceiverOwner!=receiver.Owner||h.Boundary.Defender!=(f.Facing==1?0:1)||receiver.HasContactRecovery!=(h.Origin!=null))
            throw new ArgumentException("Unproved mixed receiver cursor.");
        attack.ValidateActualHit(f,receiver);
    }

    private static SourceActualNeutralStep PayMixedContact(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,HashSet<string> x,HashSet<string> y,bool recovery,bool session)
    {
        var hit=pair.P1.Hit??pair.P2.Hit??throw new ArgumentException("Missing mixed contact.");
        var c=hit.Boundary;
        if(c.Attacker is <0 or >1||c.Defender!=1-c.Attacker||x.Count!=0||y.Count!=0||hit.Clock.Reaction.TerminalRequested||
            !recovery&&(hit.Paid||pair.Frame!=c.Frame+1))
            throw new ArgumentException("Unproved mixed payment or recovery continuation.");
        var owner=c.Attacker==0?first:second;var receiver=c.Attacker==0?second:first;
        var attacker=c.Attacker==0?pair.P1:pair.P2;var defender=c.Attacker==0?pair.P2:pair.P1;
        owner.Validate(attacker);ValidateMixedReceiver(owner,receiver,defender);
        if(defender.Hit!=hit||attacker.Hit!=null||!session&&attacker.Session!=null)
            throw new ArgumentException("Unproved mixed pending attack.");
        SourceActualNeutralFrame contactA,contactD;
        if(recovery)
        {
            var origin=hit.Origin??throw new ArgumentException("Missing mixed contact origin.");
            if(c.AttackElement<1||c.AttackElement>owner._attackDurations.Length)
                throw new ArgumentException("Mixed recovery element drift.");
            int n=hit.Clock.ActiveTicks,elapsed=Math.Min(n,owner._pause-1),contactTick=owner._attackDurations.Take(c.AttackElement-1).Sum();
            int bodyTime=contactTick+1+n-elapsed;bool done=bodyTime>owner.Duration(owner.AttackState);
            if(pair.Frame!=c.Frame+1+n||attacker.ContactFreeze!=owner._pause-1-elapsed||
                attacker.Power!=PriorPower(attacker)+(hit.Paid?owner._attackPower:0)||attacker.PositionX!=owner.RecoilX(hit,receiver,out _)||attacker.VelocityX!=0||
                attacker.State!=(done?0:owner.AttackState)||attacker.Time!=(done?bodyTime-owner.Duration(owner.AttackState):bodyTime)||
                (!done&&(attacker.Attack?.EntryFrame!=c.Frame-contactTick||attacker.Attack.ActivatedFrame!=c.Frame-contactTick+owner._activationTick||attacker.AirTime!=bodyTime))||
                (done&&attacker.PreviousState!=owner.AttackState))
                throw new ArgumentException("Mixed recovery attacker clock drift.");
            contactA=attacker with{State=owner.AttackState,Animation=owner.AttackState,AirTime=contactTick+1,PositionX=origin.AttackerX,
                Attack=new(c.Frame-contactTick,owner._juggle,owner._priority,owner._hitSite,true,c.Frame-contactTick+owner._activationTick)};
            contactD=AtImpact(receiver,defender,origin,c.Frame);
            if(!owner.ActualActivationAtContact(contactA,c))throw new ArgumentException("Mixed recovery activation drift.");
        }
        else
        {
            if(attacker.Power!=0||attacker.ContactFreeze!=owner._pause-1||!owner.ActualActivationAtContact(attacker,c)||
                attacker.Attack is not {} active||active.EntryFrame+attacker.Time!=pair.Frame||
                defender.AirTime<1||defender.AirTime>receiver.Duration(0))
                throw new ArgumentException("Unproved mixed pending attack.");
            contactA=attacker;contactD=defender with{State=0,Time=defender.AirTime,Hit=null};
        }
        if(FindMixedContact(first,second,c.Attacker==0?contactA:contactD,c.Attacker==0?contactD:contactA,c.Frame)!=c)
            throw new ArgumentException("Mixed pending collision drift.");
        var random=new SourceRandomFrame(pair.Random);var trace=new ActualRunTrace();
        var a=pair.P1;
        var b=pair.P2;
        bool reverse=first.HasPublicEntry && RootPriority(b)>RootPriority(a);
        SourceActualNeutralFrame RunSecond()=>second.ActRoot(b,a,y,1,pair.Frame,hit,first.SourceFront,random,trace,c.Defender==1?owner:null);
        if(reverse)b=RunSecond();
        a=first.ActRoot(a,b,x,0,pair.Frame,hit,second.SourceFront,random,trace,c.Defender==0?owner:null);
        if(!reverse)b=RunSecond();
        if(owner.WallHit(hit))
        {
            var moved=owner.RecoilStep(attacker.PositionX,defender.PositionX,defender.VelocityX,
                defender.Facing,hit.Clock.ActiveTicks-hit.Origin!.InitialFreeze);
            if(c.Attacker==0)a=a with{PositionX=moved};
            else b=b with{PositionX=moved};
        }
        var afterA=c.Attacker==0?a:b;var afterD=c.Defender==0?a:b;
        owner.Validate(afterA);ValidateMixedReceiver(owner,receiver,afterD);
        if(afterA.Power!=PriorPower(afterA)+owner._attackPower||afterD.Hit is not {Paid:true}||
            !recovery&&(afterA.ContactFreeze!=owner._pause-2||afterD.PositionX!=defender.PositionX))
            throw new ArgumentException("Mixed debit drift.");
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }

    private static void CheckMixedLedger(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,SourceNormalSequence? sequence=null)
    {
        var a=pair.P1;var b=pair.P2;var ledger=a.Session??[];
        CheckEpoch(first,second,pair);
        if(pair.P1.CompletedLaunch is {} done)
        {
            var striker=done.Seat==0?first:second;
            var receiver=done.Seat==0?second:first;
            if(!striker.HasRoutes || !receiver.HasRoutes || done.Crouched!=striker.HasLowNormal || done.EntryGain!=(done.Crouched?0:striker._launch!.Gain))
                throw new ArgumentException("Directional ledger owner drift.");
            var pass=new LaunchPass(striker._launch!,striker,receiver,done,pair.Frame,new ActualRunTrace());
            pass.ValidateExitHistory();
            pass.ValidateReceipts(done.Seat==0?pair.P1:pair.P2,done.Seat==0?pair.P2:pair.P1);
        }
        if(ContactCount(a)>first.MixedLimit||!ledger.SequenceEqual(b.Session??[])||(a.Session is null)!=(b.Session is null)||a.Session is {Count:0})
            throw new ArgumentException("Mixed shared ledger drift.");
        int end=a.PrecedingHelper?.ReturnFrame??-1;
        // Only an identified startup across the preceding return may
        // touch in that return slot. A payment must still be later.
        SourceNormalChoice? overlapping=null;
        bool TooEarly(int contact)=>contact<end || contact==end && overlapping==null;
        bool Stale(SourceActualNeutralFrame f)=>f.Attack is {} attack && attack.EntryFrame<=end &&
            (overlapping?.Frame!=attack.EntryFrame || overlapping.Attacker!=Seat(f));
        for(int index=0;index<ledger.Count;index++)
        {
            var h=ledger[index];
            bool cut=!h.Clock.Reaction.TerminalRequested;
            if(cut)
            {
                var successor=index+1<ledger.Count?ledger[index+1]:a.Hit??b.Hit;
                if(!first.HasInterruptReaction || sequence is not {CanInterruptReaction:true,Wall.PeerStop:not null} ||
                   successor?.Origin?.RehitFrom!=h.Boundary.Frame || successor.Boundary.Attacker!=h.Boundary.Attacker ||
                   successor.Boundary.Frame!=h.Boundary.Frame+h.Clock.ActiveTicks)
                    throw new ArgumentException("Interrupted reaction missing consecutive impact.");
            }
            if(a.CompletedLaunch is {} archived && h.Boundary.Frame+1+h.Clock.ActiveTicks>=archived.Start &&
               (h.Boundary.Frame<archived.Route!.End || h.Boundary.Frame==archived.Route.End &&
                   !(archived.Route.Reversal is {Entry:>=0} answer && h.Boundary.Defender==archived.Seat &&
                     answer.Entry+(archived.Seat==0?second:first)._standard!.FirstStrike().Tick==h.Boundary.Frame)))
                throw new ArgumentException("Overlapping normal and directional payments.");
            if(TooEarly(h.Boundary.Frame))throw new ArgumentException("Mixed ledger order drift.");
            end=h.Boundary.Frame+h.Clock.ActiveTicks+(cut?0:1);
            if(end>=pair.Frame)throw new ArgumentException("Future mixed ledger receipt.");
            ValidateMixedCompleted(first,second,pair,h,false,cut);
            overlapping=null;
            if(sequence is {CanRecoveryOverlap:true,Wall.PeerStop:not null})
                for(var choice=sequence.Last;choice!=null;choice=choice.Earlier)
                    if(choice.RecoveringFrom==h.Boundary.Frame)
                    {
                        if(overlapping!=null || choice.Attacker!=h.Boundary.Attacker || choice.Frame>end)
                            throw new ArgumentException("Invalid overlapping recovery receipt.");
                        overlapping=choice;
                    }
            if(cut && overlapping==null)throw new ArgumentException("Missing overlapping input.");
        }
        if(first.HasContinuous)
        {
            end=Math.Max(end,CheckExchanges(first,second,pair));
            if(a.Block?.StartFrame<=end || b.Block?.StartFrame<=end ||
               Stale(a) || Stale(b))
                throw new ArgumentException("Stale attack after return.");
            if(a.Hit?.Origin?.Mutual==true || b.Hit?.Origin?.Mutual==true)
            {
                if(a.Hit==null || b.Hit==null || a.Block!=null || b.Block!=null ||
                   a.Hit.Boundary.Frame<=end || ContactCount(a)+2>first.MixedLimit)
                    throw new ArgumentException("Unpaired active trade.");
                VerifyMutual(first,second,pair,a.Hit,b.Hit,true);
                return;
            }
        }
        var active=a.Hit??b.Hit;
        if(active!=null&&(ContactCount(a)>=first.MixedLimit||TooEarly(active.Boundary.Frame)||active.Boundary.Frame>=pair.Frame))throw new ArgumentException("Mixed active contact order.");
        foreach(var f in new[]{a,b})
        {
            var seat=Seat(f);var program=seat==0?first:second;
            int expected=PriorPower(f)+(active is {Paid:true} h?(seat==h.Boundary.Attacker?h.AttackPower:h.ReceivePower):0);
            if((a.Block??b.Block) is {PaidFrame:>=0,Contact:{} guard})
            {
                var striker=guard.Attacker==0?first:second;
                expected+=(guard.Attacker==seat?striker._attackPower:striker._receivePower)/2;
            }
            if(f.Power!=expected||PriorDamage(f)+(f.Hit is {Paid:true} current?current.Damage:0)>=program.SourceLife)
                throw new ArgumentException("Mixed cumulative payment drift.");
            if(program.HasQuietSession)
            {
                var latest=LastOrdinaryHit(f);
                var reaction=f.Pursuit?.Hit;
                int voice=f.Hit?.VoiceRoll??(reaction!=null && reaction.Boundary.Frame>(latest?.Boundary.Frame??-1)
                    ?reaction.Voice:latest?.VoiceRoll??f.CompletedLaunch?.Route?.Voice??0);
                if(f.Variables[4]!=voice)throw new ArgumentException("Mixed receiver voice bank drift.");
            }
        }
    }

    private static void ValidateMixedCompleted(SourceActualNeutralProgram first,SourceActualNeutralProgram second,SourceActualNeutralPair pair,SourceActualHit hit,bool terminal=true,bool cut=false,bool verifyDisplacement=false)
    {
        var c=hit.Boundary;
        if(c.Attacker is <0 or >1||c.Defender!=1-c.Attacker||hit.Origin?.Mutual==true||!hit.Paid||cut==hit.Clock.Reaction.TerminalRequested||hit.Origin is not {} origin||hit.Clock.ActiveTicks is <1 or >600)
            throw new ArgumentException("Unproved mixed completed receipt.");
        if(first.HasReselect)SelectHistorical(ref first,ref second,c);
        var owner=c.Attacker==0?first:second;var receiver=c.Attacker==0?second:first;
        var a=c.Attacker==0?pair.P1:pair.P2;var d=c.Defender==0?pair.P1:pair.P2;
        if(c.SourceOwner!=owner.Owner||c.ReceiverOwner!=receiver.Owner||c.HitDefPayloadSha256!=owner._contactPayloadSha||
            hit.Damage!=owner._damage||hit.AttackPower!=owner._attackPower||hit.ReceivePower!=owner._receivePower||
            origin.InitialFreeze!=owner._pause-1||!ValidImpactAir(receiver,origin)||
            c.AttackElement<1||c.AttackElement>owner._attackDurations.Length||!SourceFloat32.Finite(origin.AttackerX)||!SourceFloat32.Finite(origin.ReceiverX)||
            (receiver.HasQuietSession?hit.VoiceRoll is null or <0 or >30:hit.VoiceRoll!=null))
            throw new ArgumentException("Mixed completed owner receipt drift.");
        var bound=owner.BindActualHit(d.Facing,receiver);var expected=bound.Enter(false);
        uint position=origin.ReceiverX;
        for(int i=0;i<hit.Clock.ActiveTicks;i++)
        {
            var step=bound.Step(expected,false);
            if(step.Reaction.ReturnState!=null)throw new ArgumentException("Mixed ledger crossed return.");
            if(verifyDisplacement)
            {
                uint dx=step.Reaction.LocalDisplacementX;
                position=SourceFloat32.Add(position,d.Facing==1?dx:SourceFloat32.Negate(dx));
            }
            expected=step.After;
        }
        if(verifyDisplacement && (owner.WallHit(hit) || position!=d.PositionX))
            throw new ArgumentException("Displaced ground reaction during cast.");
        if(cut)
        {
            if(terminal || !owner.WallHit(hit) || expected!=hit.Clock || expected.Reaction.State!=5001)
                throw new ArgumentException("Interrupted reaction clock drift.");
        }
        else
        {
            var last=bound.Step(expected,false);
            if(last.Reaction.ReturnState!=0||last.After!=hit.Clock)throw new ArgumentException("Mixed ledger receiver clock drift.");
        }
        int tick=owner._attackDurations.Take(c.AttackElement-1).Sum();
        var ca=a with{State=owner.AttackState,Animation=owner.AttackState,AirTime=tick+1,PositionX=origin.AttackerX,
            Attack=new(c.Frame-tick,owner._juggle,owner._priority,owner._hitSite,true,c.Frame-tick+owner._activationTick)};
        var cd=AtImpact(receiver,d,origin,c.Frame);
        if(!owner.ActualActivationAtContact(ca,c)||FindMixedContact(first,second,c.Attacker==0?ca:cd,c.Attacker==0?cd:ca,c.Frame)!=c)
            throw new ArgumentException("Mixed ledger contact geometry drift.");
        if(terminal)
        {
            owner.Validate(a);ValidateMixedReceiver(owner,receiver,d);
            if(d.Hit!=hit||a.Hit!=null||a.State!=0||a.PreviousState!=owner.AttackState||a.VelocityX!=0||a.PositionX!=owner.RecoilX(hit,receiver,out _)||a.ContactFreeze!=0||
                pair.Frame!=c.Frame+2+hit.Clock.ActiveTicks||a.Time!=tick+1+hit.Clock.ActiveTicks-(owner._pause-1)+1-owner.Duration(owner.AttackState))
                throw new ArgumentException("Mixed terminal retirement clock drift.");
        }
    }

    private static SourceActualContactBoundary? FindMixedContact(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,int frame,int? onlyAttacker=null)
    {
        int ai=first.ContactElement(a),bi=second.ContactElement(b);
        var aa=first._contactAir[a.Animation];var bb=second._contactAir[b.Animation];
        // Only a push-aware pair admits the exact front-to-front boundary.
        // Additionally refuse overlapping AIR hurt boxes unless both programs
        // supply the explicit fallback size proof.
        if(F(b.PositionX)-F(a.PositionX)<first.SourceFront+second.SourceFront && !TouchingFronts(first,second,a,b) ||
            !first.HasClose && F(b.PositionX)-F(a.PositionX)==first.SourceFront+second.SourceFront||
            (!first._sizeDisjoint||!second._sizeDisjoint)&&aa.Hurt[ai].Any(x=>bb.Hurt[bi].Any(y=>{var o=Overlap(x,a,y,b);return o.X>=0&&o.Y>=0;})))
            throw new ArgumentException("Unproved mixed player push scope.");
        if(onlyAttacker!=1 && a.Attack?.HitDefActive==true && !Startup(first,a))return Contact(first,second,a,b,aa,bb,ai,bi,0);
        if(onlyAttacker!=0 && b.Attack?.HitDefActive==true)return Contact(second,first,b,a,bb,aa,bi,ai,1);
        return null;
        SourceActualContactBoundary? Contact(SourceActualNeutralProgram owner,SourceActualNeutralProgram receiver,
            SourceActualNeutralFrame from,SourceActualNeutralFrame to,ContactAir fromAir,ContactAir toAir,int e,int h,int seat)
        {
            if(to.State!=0&&!CanStrikeReaction(receiver,to,frame)&&!(onlyAttacker!=null && receiver.HasContinuous && to.Attack!=null)&&!Startup(receiver,to)&&!(receiver.HasCastSession && to.State is 120 or 130 && to.Block!=null)||from.Owner!=owner.Owner||to.Owner!=receiver.Owner)
                throw new ArgumentException("Unproved mixed source receiver.");
            var attack=fromAir.Attack[e];var hurt=toAir.Hurt[h];
            for(int i=0;i<attack.Length;i++)for(int j=0;j<hurt.Length;j++)
            {
                var o=Overlap(attack[i],from,hurt[j],to);
                if(o.X>=0&&o.Y>=0)return new(frame,seat,1-seat,from.Attack!.HitDefSite,e+1,h+1,i,j,o.X,o.Y,owner.Owner,owner._contactPayloadSha){ReceiverOwner=receiver.Owner};
            }
            return null;
        }
    }
}
