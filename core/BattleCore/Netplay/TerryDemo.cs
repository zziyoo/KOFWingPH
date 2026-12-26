using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Netplay;

/// <summary>
/// Scripted physical inputs for a two-seat demonstration using the playable Terry forms.
/// Supply the target round frame (next frame + input delay), never a wall-clock tick.
/// Every supported delay fits in the neutral lead-in. Only the local seat sends its inputs.
/// </summary>
public static class TerryDemo
{
    public static InputBits Input(int frame, int seat) => seat switch
    {
        0 => frame switch
        {
            // 6A cancelled into 236A.
            10 or 12 => Right,
            11 or 15 => Right | LightPunch,
            13 => Down,
            14 => Right | Down,

            // Close heavy punch into guard, then step back in for the throw.
            >= 72 and < 105 or >= 159 and < 195 => Right,
            106 => HeavyPunch,
            195 => Right | HeavyPunch,
            >= 257 and < 320 or >= 368 and < 400 => Right,
            >= 400 and < 420 => Right | Up,

            // After crossing over, walk left. Release the stick around C to avoid throwing.
            >= 460 and < 490 => Left,
            >= 490 and < 795 => (frame % 72) switch
            {
                58 => HeavyPunch,
                >= 55 and < 63 => None,
                _ => Left
            },

            // Power Wave, walk forward and spend the earned meter on Buster Wolf.
            842 or 1000 or 1003 => Down,
            843 or 1001 or 1004 => Down | Left,
            844 => Left | LightPunch,
            >= 896 and < 977 or 1002 => Left,
            1005 => Left | HeavyPunch,
            >= 1146 and < 1150 => Right,

            // RB2 routes the same input into Double Kong. Finish the remaining HP with two kicks.
            >= 1160 and <= 1260 => frame % 60 == 0 ? HeavyKick : Left,
            _ => None
        },
        1 => frame switch
        {
            >= 16 and < 58 or >= 106 and < 137 => Right | Down,
            >= 85 and < 105 or >= 152 and < 195 or >= 280 and < 320 => Left,
            323 => HeavyKick,

            // Change inputs during hitstop, SuperPause and the KO outro as well.
            >= 512 and < 518 or >= 1010 and < 1016 or >= 1063 and < 1066 or >= 1146 and < 1150 => Down,
            _ => None
        },
        _ => throw new ArgumentOutOfRangeException(nameof(seat))
    };
}
