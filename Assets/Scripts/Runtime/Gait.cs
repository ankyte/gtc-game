using UnityEngine;

namespace GheeTown
{
    /// <summary>
    /// Where the ankle is through one full cycle of walking or running, for a leg of standard length (hip to ankle .84).
    /// The curves are joint angles of real people, 20 per cycle from heel strike to heel strike. While the foot carries weight it is locked to the ground.
    /// </summary>
    public class Gait
    {
        const float Leg = .84f, Seg = .42f, Heel = -.06f, Ball = .13f; readonly float[] thigh, knee, foot; readonly float down;   // down: part of the recorded cycle spent on the ground
        Gait(float down, float[] thigh, float[] knee, float[] foot) { this.down = down; this.thigh = thigh; this.knee = knee; this.foot = foot; }

        static readonly Gait walk = new(.62f,
            new float[] { 23, 22, 19, 15, 10, 5, 0, -5, -10, -14, -16, -15, -9, 0, 10, 18, 24, 27, 27, 25 },
            new float[] { 4, 10, 16, 18, 17, 14, 11, 8, 7, 9, 14, 24, 38, 52, 60, 60, 50, 34, 16, 5 },
            new float[] { 17, 6, 0, 0, 0, 0, 0, -2, -6, -13, -23, -34, -45, -52, -46, -34, -20, -7, 5, 14 });
        static readonly Gait run = new(.38f,
            new float[] { 33, 30, 24, 15, 5, -6, -16, -23, -25, -21, -12, 0, 13, 26, 37, 45, 48, 47, 43, 38 },
            new float[] { 18, 28, 36, 39, 37, 31, 24, 20, 26, 42, 62, 82, 98, 105, 103, 92, 73, 50, 30, 19 },
            new float[] { 8, 0, 0, 0, -3, -15, -35, -55, -72, -85, -95, -100, -98, -88, -72, -52, -32, -14, 0, 7 });

        /// <summary>One sample: ankle ahead of the hip and above the ground, foot tilt in degrees (toes up is positive).</summary>
        public struct Step { public float z, y, tilt; public static Step Lerp(Step a, Step b, float t) => new() { z = Mathf.Lerp(a.z, b.z, t), y = Mathf.Lerp(a.y, b.y, t), tilt = Mathf.Lerp(a.tilt, b.tilt, t) }; }

        static float Curve(float[] a, float x)
        {
            int n = a.Length; float u = Mathf.Repeat(x, 1) * n; int i = (int)u; float q = u - i, A = a[(i + n - 1) % n], B = a[i % n], C = a[(i + 1) % n], D = a[(i + 2) % n]; return B + .5f * q * (C - A + q * (2 * A - 5 * B + 4 * C - D + q * (3 * (B - C) + D - A)));
        }

        // shape of the stride for a speed
        float stride, st, z0, high, bob, mid, clear, H;
        void Set(float v, float ankle)
        {
            H = ankle; if (this == walk) { v = Mathf.Clamp(v, .7f, 2.6f); stride = .62f + .52f * v; st = .56f; z0 = stride * st / 2 - .07f; high = .92f - .015f * Mathf.Max(0, v - 1.4f); bob = .017f; mid = .29f; clear = .02f; }
            else { v = Mathf.Clamp(v, 2.4f, 7.5f); stride = 2.05f + .42f * (v - 3); st = .86f / stride; z0 = .27f; high = .875f; bob = -.02f; mid = st / 2 + .02f; clear = 0; }
            high += H - .09f;
        }
        float Hip(float x) => high + bob * Mathf.Cos(4 * Mathf.PI * (x - mid));
        float Warp(float x) => x <= st ? x / st * down : down + (x - st) / (1 - st) * (1 - down);
        Vector2 Planted(float x)
        {
            float f = Curve(foot, Warp(x)) * Mathf.Deg2Rad, p = f > 0 ? Heel : Ball, c = Mathf.Cos(f), s = Mathf.Sin(f); return new Vector2(z0 - stride * x + p - (p * c + H * s), H * c - p * s);   // rolls over the heel, then over the ball
        }
        Vector2 Swung(float x) { float w = Warp(x), t = Curve(thigh, w) * Mathf.Deg2Rad, s = t - Curve(knee, w) * Mathf.Deg2Rad; return new Vector2(Seg * (Mathf.Sin(t) + Mathf.Sin(s)), Hip(x) - Seg * (Mathf.Cos(t) + Mathf.Cos(s))); }
        Step At(float x)
        {
            x = Mathf.Repeat(x, 1); Vector2 p; if (x <= st) p = Planted(x); else { float u = (x - st) / (1 - st), e = u * u * (3 - 2 * u); p = Swung(x) + Vector2.Lerp(Planted(st) - Swung(st), Planted(0) - Swung(.99999f), e); p.y += clear * Mathf.Sin(Mathf.PI * u); }
            return new Step { z = p.x, y = p.y, tilt = Curve(foot, Warp(x)) };
        }

        /// <summary>Both ankles and the hip height at a moment of the cycle. 0 is the left heel strike, .5 the right one. Lengths are for the standard leg.</summary>
        public static void Sample(float phase, float speed, float running, float moving, float ankle, out Step left, out Step right, out float hip, out float stride)
        {
            left = right = new Step { z = -.025f, y = ankle }; hip = Leg * .9975f + ankle; stride = 1; if (moving <= 0) return; Step l = default, r = default; float h = 0;
            if (running < 1) { walk.Set(speed, ankle); l = walk.At(phase); r = walk.At(phase + .5f); h = walk.Hip(phase); stride = walk.stride; }
            if (running > 0) { run.Set(speed, ankle); var l2 = run.At(phase); var r2 = run.At(phase + .5f); float h2 = run.Hip(phase); if (running < 1) { l = Step.Lerp(l, l2, running); r = Step.Lerp(r, r2, running); h = Mathf.Lerp(h, h2, running); stride = Mathf.Lerp(stride, run.stride, running); } else { l = l2; r = r2; h = h2; stride = run.stride; } }
            left = Step.Lerp(left, l, moving); right = Step.Lerp(right, r, moving); hip = Mathf.Lerp(hip, h, moving);
        }
    }
}
