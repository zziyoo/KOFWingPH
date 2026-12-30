using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private sealed partial class RoundPass
    {
        internal SourceActualNeutralFrame AdvanceSweep(SourceActualNeutralFrame f)
        {
            var receipt=Data.Sweep??throw new ArgumentException("Missing sweep receipt.");
            var clock=Session!.Ground!.Moves.SweepReaction(Data.Foreign);
            var c=clock.Step(receipt.Cursor);
            if(receipt.ActiveTicks==0)Aux(5070,0,"forcefeedback",12);
            if(receipt.Cursor.State==5071&&c.State==5110)
            {
                var profile=clock.Profile;
                int speed=clock.LandingSpeed(receipt.Cursor);
                int index=(speed>5?1:0)+(speed>14?1:0);
                if(profile.WakeBeforeReturn)
                {
                    int gain=profile.LandingSoundGain;
                    int volume=profile.LandingVolume*(100+(int)(gain*25f/128f))/100;
                    requests.Add(new(seat,5110,profile.LandingSoundSite,"sound",7,6,-1)
                        {Aux=new("volume",profile.LandingSoundSite,gain,volume,0,0)});
                }
                else Aux(5110,0,"commonsound",7,index,-1);
                Aux(5110,profile.LandingEffectSite,"gamemakeanim",60+index,speed<=14?1:0,0,0);
                Aux(5110,0,"forcefeedback",8);
            }
            if(c.Returned)
            {
                var match=Data.Match!;
                Data=Data with{Sweep=null,Control=true,Match=match with{SweepHistory=Array.AsReadOnly(
                    (match.SweepHistory??[]).Append(receipt with{ActiveTicks=receipt.ActiveTicks+1,Cursor=c}).ToArray())}};
                return f with{State=0,PreviousState=5120,Time=0,Animation=0,AirTime=0,
                    PositionX=c.PositionX,VelocityX=c.VelocityX};
            }
            Data=Data with{Sweep=receipt with{ActiveTicks=receipt.ActiveTicks+1,Cursor=c},Control=false};
            return f with{State=c.State,PreviousState=f.State==c.State?f.PreviousState:f.State,Time=c.Time,
                Animation=c.Animation,AirTime=c.AirTime,PositionX=c.PositionX,VelocityX=c.VelocityX};
        }
    }

    // Masks match the pinned native representation: SCA=7, all throws=9344.
    internal readonly record struct SweepProtection(int Mask0,int Time0,int Mask1,int Time1)
    {
        internal bool Body=>Mask0==7&&Time0>0||Mask1==7&&Time1>0;
        internal bool Throw=>Body||Mask0==9344&&Time0>0||Mask1==9344&&Time1>0;
        internal static SweepProtection Of(int mask0,int time0,int mask1=0,int time1=0)=>
            new(time0>0?mask0:0,Math.Max(0,time0),time1>0?mask1:0,Math.Max(0,time1));
    }

    private static SweepProtection ProjectSweepProtection(SourceGroundNormals? ground,SourceOwnedRound own,SourceOwnedRound enemy,int tick)
    {
        if(ground?.SweepOwner==null)return default;
        if(own.BorrowedNormal is {} borrowed)
        {
            var c=borrowed.Cursor;
            return SweepProtection.Of(c.Mask0,c.MaskTime0,c.Mask1,c.MaskTime1);
        }
        if(own.Match?.BorrowHistory?.LastOrDefault() is {} end)
        {
            var c=end.Cursor;
            int age=tick-end.ContactFrame-c.ActiveTicks;
            var result=SweepProtection.Of(c.Mask0,c.MaskTime0-age,c.Mask1,c.MaskTime1-age);
            if(age>=0&&(result.Time0>0||result.Time1>0))return result;
        }
        if(!own.Foreign&&enemy.Foreign&&ground.BorrowReceiver is {} borrower)
        {
            // The source-owned -2 wake exclusions are evaluated one action
            // before the victim's own return. The later AT overwrites SCA.
            var profile=ground.SweepReaction(true).Profile;
            if(enemy.BorrowedNormal is {Cursor.State:5120} wake&&borrower.WakeAnimTime(wake.Cursor.Time)==0)
                return SweepProtection.Of(9344,profile.WakeThrowProtection+1);
            if(enemy.Match?.BorrowHistory?.LastOrDefault() is {} returned)
            {
                int age=tick-returned.ContactFrame-returned.Cursor.ActiveTicks;
                if(age>=0&&age<profile.WakeThrowProtection)return SweepProtection.Of(9344,profile.WakeThrowProtection-age);
            }
        }
        if(own.Sweep is {Cursor.State:5120} active)
        {
            var p=ground.SweepReaction(own.Foreign).Profile;
            if(p.WakeBeforeReturn&&active.Cursor.Time==p.WakeDuration)
                return SweepProtection.Of(9344,p.WakeThrowProtection,7,p.WakeBodyProtection);
            return SweepProtection.Of(7,1);
        }
        if(own.Match?.SweepHistory?.LastOrDefault() is {} last)
        {
            int age=tick-last.ContactFrame-last.ActiveTicks;
            var p=ground.SweepReaction(own.Foreign).Profile;
            var result=p.WakeBeforeReturn?SweepProtection.Of(7,1-age,7,p.WakeBodyProtection-1-age):
                SweepProtection.Of(9344,p.WakeThrowProtection-age,7,p.WakeBodyProtection-age);
            if(age>=0&&(result.Time0>0||result.Time1>0))return result;
        }
        // The original Zero -2 wake exclusion writes SCA then AT in the
        // same slot. The later AT replaces SCA before global collision.
        if(!own.Foreign&&enemy.Foreign)
        {
            var p=ground.SweepReaction(true).Profile;
            if(enemy.Sweep is {Cursor.State:5120} waking&&waking.Cursor.Time==p.WakeDuration)
                return SweepProtection.Of(9344,p.WakeThrowProtection+1);
            if(enemy.Match?.SweepHistory?.LastOrDefault() is {} completed)
            {
                int age=tick-completed.ContactFrame-completed.ActiveTicks;
                if(age>=0)return SweepProtection.Of(9344,p.WakeThrowProtection-age);
            }
        }
        return default;
    }

    // Verification reads only the projected source protection; it is also
    // evaluated during contact, not an observation-fed state.
    internal SweepProtection InspectSweepProtection(SourceActualNeutralHostState own,SourceActualNeutralHostState enemy)=>
        ProjectSweepProtection(_session?.Ground?.Moves,own.OwnedRound!,enemy.OwnedRound!,own.Frame-1);

    private static SourceSweepReactionCursor ReplaySweep(SourceGroundNormals ground,bool victimForeign,SourceSweepReceipt receipt)
    {
        if(ground.SweepOwner==null||!ground.IsSweep(victimForeign,receipt.State)||
           receipt.ActiveTicks<0||receipt.ActiveTicks>240||receipt.ContactFrame<0)
            throw new ArgumentException("Unproved sweep receipt.");
        var clock=ground.SweepReaction(victimForeign);
        var expected=clock.Enter(receipt.OriginX,receipt.OriginVelocityX,receipt.Facing,receipt.OriginAnimation);
        for(int i=0;i<receipt.ActiveTicks;i++)expected=clock.Step(expected);
        if(expected!=receipt.Cursor)throw new ArgumentException("Sweep receiver replay mismatch.");
        return expected;
    }

    private static void ValidateSweepHistory(SourceGroundNormals ground,SourceActualNeutralHostState actor,SourceActualNeutralHostState target)
    {
        var d=actor.OwnedRound!;
        var enemy=target.OwnedRound!;
        var done=d.Match!.SweepHistory??[];
        var received=enemy.Match!.Normals!.Contacts.Where(c=>!c.Guarded&&ground.IsSweep(!enemy.Foreign,c.State)).ToArray();
        var receipts=d.Sweep is {} active?done.Append(active).ToArray():done.ToArray();
        if(received.Length!=receipts.Length||done.Count>50)
            throw new ArgumentException("Missing directed sweep receipt.");
        for(int i=0;i<receipts.Length;i++)
        {
            var r=receipts[i];
            var contact=received[i];
            if(r.ContactFrame!=contact.Frame||r.State!=contact.State||
               r.ContactFrame+r.ActiveTicks+1>actor.Frame||
               i<done.Count&&(!ReplaySweep(ground,d.Foreign,r).Returned||
                 i+1<receipts.Length&&r.ContactFrame+r.ActiveTicks>=receipts[i+1].ContactFrame)||
               i==done.Count&&r.Cursor.Returned)
                throw new ArgumentException("Unproved sweep return history.");
        }
    }

    private void ValidateSweep(SourceActualNeutralHostState h)
    {
        var d=h.OwnedRound!;
        if(d.Sweep is not {} receipt)return;
        var ground=_session!.Ground!.Moves;
        if(d.Match?.SweepOwner!=ground.SweepOwner||ground.SweepOwner==null||
           !ground.IsSweep(d.Foreign,receipt.State)||d.Duel!.OriginState!=receipt.State||
           d.Control||d.Reaction!=null||d.Guard!=null||d.GuardHit!=null||
           receipt.ActiveTicks<0||receipt.ActiveTicks>240||receipt.ContactFrame<0||
           receipt.ContactFrame+receipt.ActiveTicks+1!=h.Frame)
            throw new ArgumentException("Unproved sweep receipt.");
        var expected=ReplaySweep(ground,d.Foreign,receipt);
        var f=h.Root;
        if(expected!=receipt.Cursor||expected.Returned||f.State!=expected.State||
           f.Time!=expected.Time||f.Animation!=expected.Animation||f.PositionX!=expected.PositionX||
           f.VelocityX!=expected.VelocityX||f.Facing!=expected.Facing||
           receipt.ActiveTicks>0&&f.AirTime!=expected.AirTime)
            throw new ArgumentException("Sweep receiver checkpoint drift.");
    }
}
