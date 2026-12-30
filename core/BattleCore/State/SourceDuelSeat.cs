using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>Extra authority for the directed mixed match only. The previous
/// attack and struck state identify its receiver clock across re-entries.</summary>
public sealed record SourceDuelSeat(int Facing,bool Down=false,int FrozenTicks=0,int AttackPauseTicks=0,
    int OriginState=0,int OriginPrevious=0,int StruckState=0,uint StruckVelocityX=0)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int OriginSite {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? RollOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceCrossing? Crossing {get;init;}
}

public sealed record SourceCrossing(int Entry,uint Start,uint Opponent,int Facing,bool NoPush);

public sealed partial record SourceOwnedRound
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceDuelSeat? Duel {get;init;}

    private void CheckDuelSeat(SourceActualNeutralHostState h,FighterState fighter)
    {
        var d=Duel!;
        int n=h.Frame;
        int birth=Match?.MeterBirth??1;
        bool held=n==0||Match is {Clock.Number:2}&&Countdown>0&&!Foreign;
        bool ko=Match?.Lethal!=null;
        bool win=Match is {Clock.WinPose:<=0}&&!ko;
        var f=h.Root;
        var special=Match?.Special;
        bool casting=Foreign&&special?.Attack!=null&&f.State is 1010 or 1012;
        bool captured=!Foreign&&special!=null&&f.State==1013;
        bool throwing=!Foreign&&Match?.Capture?.Receipt!=null&&f.State is 1500 or 1501;
        bool borrowed=Foreign&&Match?.Capture!=null&&f.State is 1502 or 1406;
        bool swept=Sweep!=null;
        bool normalReceiver=BorrowedNormal!=null;
        if(normalReceiver&&(!Foreign||!SourceGroundNormals.HasBorrowOwner(Match?.BorrowOwner)||f.State is not(231 or 232 or 5120))||
           !normalReceiver&&f.Attack==null&&f.State is 231 or 232)
            throw new ArgumentException("Unowned borrowed normal projection.");
        // 5110 and 5120 are also used by other state-owning libraries.
        if(swept&&(Match?.SweepOwner!=SourceGroundNormals.SweepDigest||f.State is not(5070 or 5071 or 5110 or 5120))||
           !swept&&f.State is 5070 or 5071)
            throw new ArgumentException("Unowned sweep projection.");
        bool recovering=special?.Recovery!=null&&(!Foreign||Match?.Capture is {Landing:>=0});
        // The owner keeps the host frame origin while the meter continues
        // to tick during a global pause. Only the root loses these actions.
        int actorTicks=n-(Match?.Clock.Pause?.Frozen??0);
        int extraContacts=special==null?0:CheckSpecialSeat(h,fighter.Id,captured,recovering);
        var bank=Match?.Normals;
        bool normal=bank!=null&&!normalReceiver&&f.State is >=210 and <500;
        bool free=bank!=null&&Guard==null&&SourceCrouch.IsPose(f.State);
        bool ordered=bank?.Moves==SourceGroundNormals.ExchangeDigest;
        if(d.OriginSite<0||!ordered&&(d.OriginSite!=0||bank?.Filter!=null||bank?.Contacts?.Any(c=>c.Site!=null)==true))
            throw new ArgumentException("Unowned normal site.");
        if(bank!=null&&(bank.Commands!=SourceActualNeutralProgram.CommandsDigest||!ordered&&bank.Moves is not(SourceGroundNormals.Digest or SourceGroundNormals.MultiDigest)||
           bank.Crouch!=SourceCrouch.Digest||bank.Posture is not("C" or "S")||bank.Contacts==null||
           bank.Contacts.Count>Hits+Blocks||bank.Button is not(null or "a" or "b" or "x" or "y")||
           (bank.Button!=null)!=(normal&&f.Attack?.EntryFrame==n-1)))
            throw new ArgumentException("Invalid normal command or ownership.");
        if(ordered)
        {
            if(Match!.Capture==null||bank!.Contacts.Count>Match.ContactLimit||
                bank.Filter is {} filter&&(!Foreign||filter.Line<=0||filter.Mask!=7||filter.Time!=1||
                filter.Entry<Match.Clock.StartFrame||filter.Issued<filter.Entry||filter.Issued>=n))
                throw new ArgumentException("Unlinked exchange host.");
            // Only distinct, ordered sites within the same physical command
            // can contribute more than one contact. The library proves the
            // reachable order, air clocks and budgets before the next step.
            var paid=bank.Contacts.Where(r=>r.Site.HasValue).ToArray();
            if(paid.Any(r=>!Foreign||r.Site!.Value.Entry<Match.Clock.StartFrame||
                r.Site.Value.Entry>r.Site.Value.Activation||r.Site.Value.Activation>r.Frame||r.Site.Value.Line<=0)||
                paid.Select(r=>(r.Site!.Value.Entry,r.Site.Value.Line)).Distinct().Count()!=paid.Length)
                throw new ArgumentException("Duplicate or invalid normal site.");
            extraContacts+=paid.Length-paid.Select(r=>r.Site!.Value.Entry).Distinct().Count();
        }
        if(f==null||MixedOwner!=SourceActualNeutralProgram.SessionDigest||n<0||n>(Match?.FrameLimit??600)||
            f.Owner!=(Foreign?SourceActualNeutralProgram.ForeignReceiverOwner:SourceActualNeutralProgram.BattleDigest)||
            f.Facing!=d.Facing||f.Facing is not(-1 or 1)||f.Time<0||f.Time>n||f.AirTime<0||
            !SourceFloat32.Finite(f.PositionX)||!SourceFloat32.Finite(f.VelocityX)||
            d.RollOwner is not(null or SourcePeerRoll.Digest)||
            (f.State==850||f.Animation==5||d.Crossing!=null)&&d.RollOwner==null||
            f.State==850&&(d.Crossing==null||Control||f.Animation!=f.State||f.AirTime!=f.Time)||
            f.Animation==5&&(f.State!=0||!Control||f.AirTime is <1 or >4)||
            d.Crossing is {} c&&(!Foreign||c.Entry<0||c.Entry>=n||c.Facing!=f.Facing||
                !SourceFloat32.Finite(c.Start)||!SourceFloat32.Finite(c.Opponent)||
                f.State!=850&&(f.State!=0||f.PreviousState!=850||f.Time!=1||c.NoPush))||
            f.Hit!=null||f.Session!=null||f.ContactFreeze<0||f.ContactFreeze>(normal?43:casting&&f.State==1010?11:Match?.Jump?.Connected==true?10:9)||f.Variables.Count!=60||
            held!=(f.State==5900)||(normal||f.State is 200 or 201 or 205)!=(f.Attack!=null)||
            (ko?f.State is not(5000 or 5030 or 5035 or 5050 or 5100 or 5101 or 5110 or 5150): (f.State is 5000 or 5001)!=Reaction.HasValue)||(!free&&f.State is 10 or 11 or 12 or 120 or 130 or 131 or 140)!=Guard.HasValue||
            (f.State is 150 or 151 or 152 or 153)!=GuardHit.HasValue||
            Guard is {} pose&&(pose.State!=f.State||pose.Time!=f.Time||pose.Animation!=f.Animation||pose.ControlTick!=f.AirTime)||
            GuardHit is {} gh&&(gh.Reaction.State!=f.State||gh.Reaction.Time!=f.Time)||
            Reaction is {} rx&&(rx.Reaction.State!=f.State||rx.Reaction.Time!=f.Time)||
            SwitchAlive||SwitchTicks!=0||Countdown is <0 or >5||Countdown>0&&(Control||f.Power!=(Match?.OpeningPower??0)||Damage!=0||Starts!=0)||
            Starts<0||Starts>n||Cancels<0||Cancels>Starts||Hits<0||Blocks<0||(long)Hits+Blocks>Starts+extraContacts||
            Received<0||Blocked<0||LastContact>=n||LastContact< -1||(Hits+Blocks==0)!=(LastContact==-1)||
            d.FrozenTicks<0||d.FrozenTicks>n||d.AttackPauseTicks<0||d.AttackPauseTicks>(bank!=null?43:9)||
            d.Down&&h.LastDirection!=-1&&!(bank!=null&&h.LastDirection==0)||h.LastDirection is < -1 or >1||h.LastForwardFrame< -1||h.LastBackFrame< -1||
            h.LastForwardFrame>=n||h.LastBackFrame>=n||h.LastDirection==1&&h.LastForwardFrame!=n-1||
            h.LastDirection==-1&&h.LastBackFrame!=n-1||
            h.Punch==null||h.Punch.LastPressFrame>=n||h.Punch.LastPressFrame< -1||
            h!=new SourceActualNeutralHostState(f,n,h.LastDirection,h.LastForwardFrame,h.LastBackFrame){Punch=h.Punch,OwnedRound=this}||
            fighter.MaxHealth!=(Foreign?1200:1500)||fighter!=Project(h,fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Invalid mixed session root or input projection.");
        if(Foreign)
        {
            if(f.Owned!=null||f.Variables[20]!=0||(win?f.State!=184:!ko&&!normal&&!casting&&!borrowed&&!recovering&&!swept&&!normalReceiver&&f.State is not(5900 or 192 or 0 or 20 or 200 or 201 or 850 or 5000 or 5001
                or 10 or 11 or 12 or 120 or 130 or 131 or 140 or 150 or 151 or 152 or 153))||
                f.ContactFreeze>0&&f.Attack==null&&!(casting&&f.State==1010))
                throw new ArgumentException("Public pose or attack ownership drift.");
        }
        else if(f.Owned is not {} o||f.Variables[59]!=0||f.ContactFreeze!=0&&!normal&&Match?.Jump?.Connected!=true||
            d.FrozenTicks!=0&&bank==null&&Match?.AirHitFrame is not >=0||
            (!ko&&(win?f.State is not(181 or 182):Match?.Jump!=null?
                f.State is not(40 or 50 or 52)&&!(f.State==600&&(Match.Jump.HitDefActive||Match.Jump.Connected)):!normal&&!free&&!captured&&!recovering&&!swept&&!throwing&&f.State is not (5900 or 193 or 0 or 20 or 200 or 205 or 5000 or 5001 or 120 or 130 or 131 or 140 or 150 or 151 or 152 or 153)))||
            o.Ticks!=actorTicks||o.HelperId!=(n<=birth?0:8000)||o.HelperTime!=Math.Max(0,n-birth)||
            o.DisplayIds.Count!=(Match!=null?(Match.Clock.Phase==2?2+f.Power/1000:0):Countdown==0?2:0)||
            o.DisplayIds.Count>0&&(o.DisplayIds[0]!=4000+100*fighter.Id||o.DisplayIds[1]!=o.DisplayIds[0]+2||
                o.DisplayIds.Skip(2).Where((id,i)=>id!=o.DisplayIds[0]+3+i).Any())||
            o.Float1!=(n>birth?0x3f800000:0u)||(Match?.Defense==null?o.CustomDefense!=0x3f800000:
                !SourceFloat32.Finite(o.CustomDefense)||o.CustomDefense<0x3f800000||o.CustomDefense>0x41000000)||o.DefenseMulDelay!=(n>birth)||
            o.NoAirGuard!=(n>birth)||o.NoJuggleCheck!=(n>birth))
            throw new ArgumentException("Owned pose, global or display drift.");
    }

    // A successful TargetState changes state ownership on the acquisition
    // tick. Only the subsequent ChangeAnim2 grants foreign AIR authority.
    // The source host validates the precise controller and AIR clocks.
    private int CheckSpecialSeat(SourceActualNeutralHostState h,int seat,bool captured,bool recovering)
    {
        var m=Match!;
        var s=m.Special!;
        var f=h.Root;
        bool held=Foreign&&m.Capture!=null&&f.State==1502;
        bool flight=Foreign&&m.Capture!=null&&f.State==1406;
        bool away=captured||held||flight;
        bool borrowedAir=(captured||held)&&f.Time>0;
        if(m.Capture is {} cursor)
        {
            if(cursor.Owner!=SourceRootThrow.Digest||cursor.Input==null||m.Clock.Pause==null||
               cursor.BorrowedTicks<0||cursor.BorrowedTicks>h.Frame||
               cursor.Landing< -1||cursor.Landing>=h.Frame||cursor.ThrowImmune<0||
               !SourceFloat32.Finite(cursor.FallDefense)||cursor.FallDefense<0x3f800000||
               (Foreign?cursor.Receipt!=null||cursor.HelperAllowance!=0:
                  cursor.BorrowedTicks!=0||cursor.Landing!=-1||cursor.FallDefense!=0x3f800000)||
               held&&(f.Time!=cursor.BorrowedTicks||f.PreviousState!=5000||s.PositionY!=0||
                  (f.Time==0?f.Animation!=0:f.Animation is not (1503 or 1504))||s.Bound!=(f.Time==1))||
               flight&&(f.PreviousState!=1502||f.Time<1||f.Animation is not (5052 or 5050)||
                  s.Bound||s.AllImmune!=1||cursor.BorrowedTicks<=f.Time)||
               Foreign&&recovering&&s.Recovery!.ActiveTicks!=h.Frame-cursor.Landing)
                throw new ArgumentException("Invalid root capture authority or receiver clock.");
            if(cursor.Receipt is {} receipt&&
               (receipt.Entry<m.Clock.StartFrame||receipt.Entry>=h.Frame||Starts==0||
                receipt.Returned< -1||receipt.Returned>=h.Frame||
                (receipt.Returned<0)!=(f.State is 1500 or 1501)||
                receipt.Activation< -1||receipt.Activation>=h.Frame||
                receipt.Acquired< -1||receipt.Acquired>=h.Frame||
                receipt.Acquired>=0&&(receipt.Activation<receipt.Entry||receipt.Activation>receipt.Acquired)||
                receipt.Paid< -1||receipt.Paid>=h.Frame||receipt.Damage<0||
                (receipt.Paid>=0)!=(receipt.Damage>0)||receipt.Paid>=0&&(receipt.Acquired<0||receipt.Paid<=receipt.Acquired)||
                receipt.Released< -1||receipt.Released>=h.Frame||
                receipt.Released>=0&&(receipt.Paid<0||receipt.Paid>=receipt.Released)||
                f.State is 1500 or 1501&&(m.Clock.Phase!=2||m.Jump!=null||m.Lethal!=null||Duel!.Crossing!=null)))
                throw new ArgumentException("Invalid source throw receipt.");
        }
        if(m.Normals==null||s.Owner!=SourceSpecialBody.Digest||s.Seat!=seat||s.Command==null||
           s.StateOwner!=(away?1-seat:seat)||s.AirOwner!=(borrowedAir?1-seat:seat)||
           s.Bound&&!borrowedAir||s.Recovery!=null&&!recovering||
           s.Attack!=null&&!Foreign||s.AllImmune is <0 or >4||
           !SourceFloat32.Finite(s.PositionY)||!SourceFloat32.Finite(s.VelocityY)||
           !recovering&&!flight&&(s.VelocityY!=0||!captured&&s.PositionY!=0)||
           (away||recovering||f.State is 1010 or 1012)&&
              (Control||m.Clock.Phase!=2||m.Lethal!=null||m.Jump!=null||Duel!.Crossing!=null)||
           captured&&(f.Time==0?f.Animation is not (0 or 5011)||s.PositionY!=0:
              f.Animation!=1013||f.AirTime!=f.Time)||
           s.Recovery is {} r&&(f.State is not (5100 or 5101 or 5110 or 5120)||r.ActiveTicks<1||
              r.ActiveTicks>h.Frame||r.Facing!=f.Facing||r.PositionY!=s.PositionY||r.VelocityY!=s.VelocityY||
              r.AllImmune!=s.AllImmune||r.FallCount!=(f.State==5120?0:1)))
            throw new ArgumentException("Invalid special owner, borrowed animation or recovery cursor.");

        SourceTargetIdentity Root(int id)=>new(id,0,0,id,RoundSerial:m.Clock.Number);
        if(s.Relation is {} link&&(link.AcquiredFrame<m.Clock.StartFrame||link.AcquiredFrame>=h.Frame||
           link.AcquiredFrame>LastContact||link!=new SourceTargetRelation(Root(seat),Root(1-seat),link.AcquiredFrame)||
           link.AcquiredFrame!=m.Normals.Acquisition(LastContact)&&
           !(s.Attack is {Origin:230,Contacts:[{Guarded:false}]}&&m.Normals.Contacts.LastOrDefault().Frame==link.AcquiredFrame||
             s.Attack is {Contacts:[{Guarded:true} first,{Guarded:true}]}&&first.Frame==link.AcquiredFrame)))
            throw new ArgumentException("Unproved special target relation.");
        if(s.Attack is not {} a)return 0;
        if(a.Entry<m.Clock.StartFrame||a.Entry>=h.Frame||a.Origin is not (12 or 230)||Starts<1||
           a.Released< -1||a.Released>=h.Frame||a.Contacts.Count>2||
           a.Contacts.Count==2&&a.Contacts.Any(c=>!c.Guarded)||
           a.Released>=0&&(a.Contacts.Count!=1||a.Contacts[0].Guarded||a.Released<=a.Contacts[0].Frame))
            throw new ArgumentException("Invalid special attack history.");
        int prior=a.Entry-1,guards=0;
        foreach(var c in a.Contacts)
        {
            if(c.Frame<=prior||c.Frame>=h.Frame||c.Site<=0||c.Tick<1)
                throw new ArgumentException("Unordered special contacts.");
            if(c.Guarded)guards++;
            prior=c.Frame;
        }
        if(guards>Blocks||a.Contacts.Count-guards>Hits||a.Contacts.Count>0&&LastContact!=prior)
            throw new ArgumentException("Special contact count or payment drift.");
        // Two separate guarded activations may share one special start.
        return a.Contacts.Count==2?1:0;
    }

    private static void CheckDuelPair(SourceActualNeutralHostState a,SourceActualNeutralHostState b)
    {
        var x=a.OwnedRound!;var y=b.OwnedRound!;
        if(x.Duel==null||y.Duel==null||x.Foreign==y.Foreign||x.Duel.RollOwner!=y.Duel.RollOwner)
            throw new ArgumentException("Mixed seat or crossing authority.");
        float gap=(BitConverter.UInt32BitsToSingle(b.Root.PositionX)-BitConverter.UInt32BitsToSingle(a.Root.PositionX))*a.Root.Facing;
        var (capture,_)=GrappleGeometry(a,b);
        if(capture)return;
        // After SelfState the attacker is still facing away until its first
        // idle action. Both roots have already recovered normal push widths.
        var peer=x.Foreign?a:b;
        var receiver=x.Foreign?b:a;
        if(peer.Root.State==1012&&receiver.OwnedRound!.Match?.Special?.Recovery!=null)
        {
            if(peer.Root.Facing!=receiver.Root.Facing||(x.Foreign?-gap:gap)<34)
                throw new ArgumentException("Unproved post-release orientation or spacing.");
            return;
        }
        if((x.Foreign?x:y).Duel!.Crossing is {} cursor)
        {
            if((x.Foreign?b:a).Root.PositionX!=cursor.Opponent||!cursor.NoPush&&Math.Abs(gap)<34)
                throw new ArgumentException("Missing push suppression or moving opponent.");
        }
        else if(a.Root.Facing!=-b.Root.Facing||gap<34)
            throw new ArgumentException("Mixed orientation or push overlap.");
    }
}
