namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    private sealed partial class Stepper
    {
        // The observer's -speedtest changes logic speed. Even with zoom
        // disabled the two sides of the view move independently in float32.
        // Rounding the centre alone loses the subpixel drift of the bounds.
        private float ScreenLeft => _w.Camera - 160f / _w.Scale;
        private float MinX => ScreenLeft + 15;
        private float MaxX => ScreenLeft + 320f / _w.Scale - 15;

        private int BackEdge(Actor a)
        {
            float distance = a.Facing > 0 ? a.X - MinX : MaxX - a.X;
            return (int)(distance - (a.Airborne ? .5f : a.Kind == "L" ? 1 : 0));
        }

        private float ClampX(Actor a, float x) => Math.Clamp(x,
            MinX + (a.Facing < 0 ? a.Edge : 0), MaxX - (a.Facing > 0 ? a.Edge : 0));

        private readonly record struct Tracking(float Left, float Right, float LeftSpeed, float RightSpeed);

        // Camera tracking sees the players before push separation. Hitpause
        // and PosFreeze suppress tracking velocity even when Vel X is nonzero.
        private Tracking Track()
        {
            static float Speed(Actor a) => a.Pause > 0 || a.Freeze ? 0 : a.Facing * a.Vx;
            var left = _w.Roots[0];
            var right = _w.Roots[1];
            return new(ClampX(left, left.X), ClampX(right, right.X), Speed(left), Speed(right));
        }

        private static float Follow(float current, float target, Tracking track)
        {
            const float factor = .01f, nudge = .1f * factor;
            float x = current;
            for (int pass = 0; pass < 3; ++pass) {
                x += (target - x) * .05f * factor;
                float gap = target - x;
                x = MathF.Abs(gap) <= nudge ? target : x + MathF.CopySign(nudge, gap);
                float travel = x - current;
                if (travel > 0 && travel < track.RightSpeed) x = Math.Min(current + track.RightSpeed, target);
                else if (travel < 0 && travel > track.LeftSpeed) x = Math.Max(current + track.LeftSpeed, target);
            }
            return x;
        }

        private void UpdateCamera(Tracking track)
        {
            const float tension = 50, width = 320;
            float oldLeft = ScreenLeft, oldRight = _w.Camera + 160 / _w.Scale;
            float left = oldLeft, right = oldRight;
            if (track.Left < left + tension) {
                left = Math.Max(track.Left - tension, -width);
                right = Math.Max(oldRight - (oldLeft - left), Math.Min(track.Right + tension, width));
            } else if (track.Right > right - tension) {
                right = Math.Min(track.Right + tension, width);
                left = Math.Min(oldLeft - (oldRight - right), Math.Max(track.Left - tension, -width));
            }
            if (width / (right - left) < 1) {
                float a = Math.Max(left + tension - track.Left, 0);
                float b = Math.Max(track.Right - (right - tension), 0);
                float excess = right - left - width;
                float shift = Math.Min(Math.Abs(a - b), excess);
                if (a > b) right -= shift;
                else left += shift;
                left += (excess - shift) / 2;
                right -= (excess - shift) / 2;
                float insetLeft = Math.Min(Math.Max(0, 15 - (track.Left - left)), left + width);
                float insetRight = Math.Min(Math.Max(0, 15 - (right - track.Right)), width - right);
                left -= insetLeft - insetRight;
                right -= insetLeft - insetRight;
            }
            left = Follow(oldLeft, left, track);
            right = Follow(oldRight, right, track);
            _w.Scale = Math.Min(1f, width / (right - left));
            _w.Camera = MathF.Ceiling((left + right) * 2 - .5f) / 4;
        }
    }
}
