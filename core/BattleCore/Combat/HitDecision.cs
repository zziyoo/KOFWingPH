using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Projection conditional on the native prefix reaching #190, with no -1
// override. This never supplies a destination to the ordinary root FSM.
internal sealed record HitDecision(HitRoot Before, int After190, int At192, bool Selected,
    HitRoot MinusOne, int? Initialized, int? Successor, int? Restart, HitRoot Collision)
{
    internal HitRoot End => Collision with { Time=Collision.Time+1,Clock=Collision.Clock+1 };
    internal bool Recovered => Successor==5200;

    internal static HitDecision Evaluate(HitRoot before, int palette, int life, bool recovery)
    {
        bool hurt=!before.Ctrl;
        if (life<=before.Damage || before.Shake!=(before.Pending ? 1 : 0) ||
            before.Number is not (0 or 5000 or 5001 or 5020 or 5050 or 5200) ||
            before.Pending && before.Number is not (5000 or 5020))
            throw new ArgumentException("Outside the live single-root hit window.");

        // The only attacker is still executing the strike. No guard, lying,
        // borrowed state, AI, pause or hitpause is admitted by this host.
        int after190 = before.V8 + (palette==12 && hurt ? before.Damage : 0);
        int value = palette==12 && !hurt ? 0 : after190;
        bool select = palette==12 && hurt && before.Number!=5050 &&
            (value*3>=1000 || value*5>=1000 && before.Hits>20);
        var root=before with { V8=value };
        if (select) root=root with { Number=5050,Time=0,Pending=true };
        // The negative -1 proof is only for these state numbers, Ctrl=0
        // and the independently observed v51 veto. Do not infer any other route.
        if (hurt && (root.Ctrl || root.Number is not (5000 or 5001 or 5050)))
            throw new NotSupportedException("Unproved -1 entry.");
        var minusOne=root;
        int? init=minusOne.Pending ? minusOne.Number : null;
        int? successor=null, restart=null;
        if (recovery && (!select || before.Hits!=21 || !before.Pending || before.Number!=5000))
            throw new NotSupportedException("Unobserved recovery input.");

        // Pending entry inherits the outgoing clock. A ChangeAnim in the
        // body (including one with the same number) starts again at zero.
        switch (root.Number)
        {
            case 0: break;
            case 5000:
                restart=root.Time==0 ? 5002 : root.Action;
                if (root.Shake==0) successor=5001;
                break;
            case 5001:
                if (root.Action==5002 && root.AnimTime==0) restart=5007;
                if (root.Time>=7) throw new NotSupportedException("Beyond the measured slide.");
                break;
            case 5050:
                if (root.Time==0)
                {
                    if (root.Action is not (5002 or 5050))
                        throw new NotSupportedException("Unproved inherited animation.");
                    restart=5050;
                }
                // Positive Y is down. Only the early, near-ground part was
                // witnessed. Velocity is retained when pending 5020 loses.
                int speed=root.FallSpeed+55;
                if (recovery && speed>0 && root.FallPosition>=-2000)
                {
                    successor=5200;
                    speed+=55; // second VelAdd in the same tick, no header animation
                }
                if (root.FallPosition>=1000)
                    throw new NotSupportedException("Recovery and landing exits are outside this probe.");
                root=root with { FallSpeed=speed,FallPosition=root.FallPosition+speed };
                break;
        }
        if (restart is int action) root=root with { Action=action,Clock=0 };
        if (successor is int body) root=root with { Number=body,Time=0 };
        root=root with { Damage=0,Shake=0,Pending=false };
        return new(before,after190,value,select,minusOne,init,successor,restart,root);
    }
}
