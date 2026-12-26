using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// Seat 1 sees a reflection of the stage, even after crossing sides. This same projection is used for
/// capture, offline simulation and live inference. Never expose recognition buffers, pending commands,
/// random state, hidden hitboxes, future recovery lengths or the other player's keys.
/// </summary>
public static class Vision
{
    public const int Size = 66;
    public const string Schema = "nkai-vision-1;clamp[-1,1];seat1=flipX;integerUnits;" +
        "dx/320,abs(dx)/320,ceil(timer/60)/99,history4;" +
        "self,other:each[x/640,y/240,facing,hp/max,power/3000,max,crouch,run,aboveFloor,move," +
        "hit,guard,down,moveElapsed/60,dx4/48,dy4/48,move4];" +
        "nearestEnemyProjectile[present,dx/320,y/240],ownProjectile;" +
        "self,other:each[moveId:fnv1a32(utf16-units):8nibbles-lsb-first/7.5-1,none=0];" +
        "selfPrevious[U,D,L,R,LP,HP,LK,HK]";

    // Physical controller chords, not a list of moves. A legal chord can fail recognition, be blocked,
    // or do nothing during recovery, exactly as it would on the player input path.
    public static IReadOnlyList<InputBits> Legal { get; } = Array.AsReadOnly(
        Enumerable.Range(0, 256).Select(i => (InputBits)i).Where(IsLegal).ToArray());

    public static bool IsLegal(InputBits bits) =>
        (ushort)bits <= 255 && ((int)bits & 3) != 3 && ((int)bits & 12) != 12;

    public static InputBits Mirror(InputBits bits, int seat) => seat switch
    {
        0 => bits,
        1 => (bits & ~(InputBits.Left | InputBits.Right))
            | ((bits & InputBits.Left) != 0 ? InputBits.Right : InputBits.None)
            | ((bits & InputBits.Right) != 0 ? InputBits.Left : InputBits.None),
        _ => throw new ArgumentOutOfRangeException(nameof(seat))
    };

    public static float[] Read(BattleState state, int seat, InputBits previous, BattleState? past)
    {
        if (past is not null && past.Frame != state.Frame - 4)
            throw new ArgumentException("Expected the committed state from four ticks ago.", nameof(past));

        var keys = Mirror(previous, seat);
        int sign = seat == 0 ? 1 : -1;
        var self = state.Fighter(seat);
        var values = new float[Size];
        int cursor = 0;
        void Put(float value) => values[cursor++] = Math.Clamp(value, -1, 1);
        void Flag(bool flag) => Put(flag ? 1 : 0);

        float dx = (state.Fighter(1 - seat).PositionXUnits - self.PositionXUnits) * sign;
        Put(dx / 320);
        Put(MathF.Abs(dx) / 320);
        Put(MathF.Ceiling((state.RoundTimerRemainingFrames ?? 0) / 60f) / 99);
        Flag(past != null);
        AddFighter(seat);
        AddFighter(1 - seat);

        ProjectileState? closest = null;
        bool own = false;
        int distance = int.MaxValue;
        foreach (var shot in state.Projectiles)
        {
            if (shot.OwnerFighterId == seat) { own = true; continue; }
            int d = Math.Abs(shot.PositionX.ToIntTruncated() - self.PositionXUnits);
            if (d >= distance) continue;
            closest = shot;
            distance = d;
        }
        Flag(closest.HasValue);
        Put(closest is { } p ? (p.PositionX.ToIntTruncated() - self.PositionXUnits) * sign / 320f : 0);
        Put(closest is { } q ? q.PositionY.ToIntTruncated() / 240f : 0);
        Flag(own);
        AddMove(self);
        AddMove(state.Fighter(1 - seat));
        for (int bit = 0; bit < 8; bit++) Flag(((int)keys & (1 << bit)) != 0);
        return values;

        // Encode only a move already in progress. Ordinal GetHashCode would vary by process.
        void AddMove(FighterState fighter)
        {
            if (!fighter.IsInMove || fighter.MoveId is not { } move)
            {
                cursor += 8;
                return;
            }
            uint hash = 2166136261;
            foreach (char c in move) hash = unchecked((hash ^ c) * 16777619);
            for (int i = 0; i < 8; i++, hash >>= 4) Put((hash & 15) / 7.5f - 1);
        }

        void AddFighter(int index)
        {
            var current = state.Fighter(index);
            var old = past?.Fighter(index) ?? current;
            var pose = current.LogicState;
            Put(current.PositionXUnits * sign / 640f);
            Put(current.PositionYUnits / 240f);
            Put((int)current.Facing * sign);
            Put((float)current.Health / current.MaxHealth);
            Put((float)current.Power / FighterState.MaxPower);
            Flag(current.MaxModeActive);
            Flag(pose == FighterLogicState.Crouching);
            Flag(pose.IsRunningState());
            Flag(current.PositionYUnits > 0);
            Flag(current.IsInMove);
            Flag(pose is FighterLogicState.Hitstun or FighterLogicState.AirHitstun or FighterLogicState.Thrown);
            Flag(pose is FighterLogicState.Blockstun or FighterLogicState.AirBlockstun);
            Flag(pose is FighterLogicState.Knockdown or FighterLogicState.Wakeup);
            Put(current.MoveElapsedFrames / 60f);
            Put((current.PositionXUnits - old.PositionXUnits) * sign / 48f);
            Put((current.PositionYUnits - old.PositionYUnits) / 48f);
            Flag(past != null && old.IsInMove);
        }
    }
}
