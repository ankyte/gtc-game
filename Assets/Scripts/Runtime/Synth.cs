using System;
using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Short sounds made at start-up: steps, doors and interface. Recordings are in Sounds.cs.</summary>
    public static class Synth
    {
        const int SR = 44100; static readonly Dictionary<string, AudioClip> c = new();
        static AudioClip Make(string n, float len, Func<float, int, float> f) { if (c.TryGetValue(n, out var a) && a) return a; int N = (int)(SR * len); var d = new float[N]; for (int i = 0; i < N; i++) d[i] = Mathf.Clamp(f(i / (float)SR, i), -1, 1); a = AudioClip.Create(n, N, 1, SR, false); a.SetData(d, 0); return c[n] = a; }
        static readonly System.Random r = new(3); static float N() => (float)r.NextDouble() * 2 - 1; static float S(float x) => Mathf.Sin(x * Mathf.PI * 2);

        public static AudioClip Step => Make("step", .09f, (t, i) => N() * Mathf.Exp(-t * 60) * .5f + S(t * 90) * Mathf.Exp(-t * 45) * .5f);
        public static AudioClip Door => Sounds.Take("CarDoorClose") ?? Make("door", .22f, (t, i) => (N() * .4f + S(t * 110)) * Mathf.Exp(-t * 26) * .6f);
        public static AudioClip Cash => Sounds.Take("Cash") ?? Make("cash", .7f, (t, i) => { float a = 0; float[] f = { 880, 1174.7f, 1568 }; for (int k = 0; k < 3; k++) { float q = t - k * .085f; if (q > 0) a += S(q * f[k]) * Mathf.Exp(-q * 8) * .3f; } return a; });
        public static AudioClip Blip => Make("blip", .16f, (t, i) => S(t * (660 + 1500 * t)) * Mathf.Exp(-t * 16) * .35f);
        static float lp; static float Low(float x, float k) => lp += (x - lp) * k;
        public static AudioClip Boom => Make("boom", 2.4f, (t, i) => Low(N(), .05f + .2f * Mathf.Exp(-t * 7)) * Mathf.Exp(-t * 2.1f) * 3.4f + N() * Mathf.Exp(-t * 22) * .7f + S(t * 42) * Mathf.Exp(-t * 5) * .8f);
        public static AudioClip Click => Make("click", .07f, (t, i) => (N() * .5f + S(t * 1900) * .4f) * Mathf.Exp(-t * 90));
        public static AudioClip Reload => Sounds.Take("Reload") ?? Make("reload", .85f, (t, i) => { float a = 0; foreach (float q in new[] { .02f, .42f, .7f }) { float u = t - q; if (u > 0) a += (N() * .55f + S(u * 1300) * .3f + S(u * 310) * .3f) * Mathf.Exp(-u * 60); } return a; });
        public static AudioClip Punch => Sounds.Take("Punch") ?? Make("punch", .2f, (t, i) => S(t * (120 - 200 * t)) * Mathf.Exp(-t * 26) * .9f + N() * Mathf.Exp(-t * 80) * .5f);
        public static AudioClip Swish => Sounds.Take("Whoosh") ?? Make("swish", .22f, (t, i) => Low(N(), .3f) * Mathf.Sin(t / .22f * Mathf.PI) * .7f);
        public static AudioClip Ricochet => Sounds.Take("Ricochet") ?? Make("ricochet", .35f, (t, i) => S(t * (2600 - 2900 * t)) * Mathf.Exp(-t * 11) * .3f + N() * Mathf.Exp(-t * 90) * .4f);
        public static AudioClip Sting => Make("sting", 2.2f, (t, i) => (S(t * 110) + S(t * 130.8f) * .8f + S(t * 164.8f) * .6f + S(t * 55) * .9f) * Mathf.Exp(-t * 1.6f) * .28f);
        public static AudioClip Fanfare => Make("fanfare", 1.5f, (t, i) => { float a = 0; float[] f = { 392, 523.3f, 659.3f, 784 }; for (int k = 0; k < 4; k++) { float q = t - k * .13f; if (q > 0) a += (S(q * f[k]) + S(q * f[k] * 2) * .3f) * Mathf.Exp(-q * 3.2f) * .2f; } return a; });
        /// <summary>Metal folding and glass breaking.</summary>
        public static AudioClip Smash => Sounds.Take("CrashBig") ?? Make("smash", 1.5f, (t, i) => { float a = Low(N(), .22f) * Mathf.Exp(-t * 9) * 2.6f + S(t * 61) * Mathf.Exp(-t * 14) * .9f + (S(t * 387) + S(t * 611) * .7f + S(t * 947) * .5f) * Mathf.Exp(-t * 13) * .22f; if (t > .06f) { float u = t - .06f; a += N() * Mathf.Exp(-u * 6) * .3f * (.5f + .5f * S(u * 23)) + (S(u * 3150) * S(u * 41) + S(u * 4270) * S(u * 57)) * Mathf.Exp(-u * 4.5f) * .12f; } return a * .8f; });
        /// <summary>Four seconds of steady rain that can loop: the end fades into the beginning.</summary>
        public static AudioClip Rain { get { if (c.TryGetValue("rain", out var k) && k) return k; const int n = SR * 4, x = SR / 2; var d = new float[n + x]; float a = 0, b = 0; for (int i = 0; i < d.Length; i++) { float w = N(); a += (w - a) * .42f; b += (a - b) * .02f; d[i] = (a - b) * .34f + (r.NextDouble() < .0016 ? N() * .5f : 0); } for (int i = 0; i < x; i++) { float t = i / (float)x; d[i] = d[i] * Mathf.Sqrt(t) + d[n + i] * Mathf.Sqrt(1 - t); } Array.Resize(ref d, n); k = AudioClip.Create("rain", n, 1, SR, false); k.SetData(d, 0); return c["rain"] = k; } }
        public static AudioClip Thunder => Sounds.Take("Thunder") ?? Make("thunder", 6, (t, i) => { float e = Mathf.Clamp01(t * 5) * Mathf.Exp(-t * .62f) * (.55f + .45f * Mathf.Sin(t * 5.3f + Mathf.Sin(t * 2.1f) * 2)); return Low(N(), .018f + .05f * Mathf.Exp(-t * 2)) * e * 7 + N() * Mathf.Exp(-t * 9) * .12f; });
        static AudioClip Loop(string n, float len, Func<float, float> f) { if (c.TryGetValue(n, out var k) && k) return k; int N0 = (int)(SR * len), x = SR / 4; var d = new float[N0 + x]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)SR); for (int i = 0; i < x; i++) { float t = i / (float)x; d[i] = Mathf.Clamp(d[i] * Mathf.Sqrt(t) + d[N0 + i] * Mathf.Sqrt(1 - t), -1, 1); } Array.Resize(ref d, N0); k = AudioClip.Create(n, N0, 1, SR, false); k.SetData(d, 0); return c[n] = k; }
        /// <summary>Tyres and wind at speed.</summary>
        public static AudioClip Road { get { float a = 0, b = 0, d = 0; return Loop("road", 3f, t => { float w = N(); a += (w - a) * .11f; b += (a - b) * .012f; d += (w - d) * .5f; return (a - b) * 1.7f + d * .035f; }); } }
        /// <summary>Wheels on jointed rail: a low roar with the double knock of each bogie.</summary>
        public static AudioClip Bell => Loop("bell", 1f, t => { float a = 0; foreach (float q in new[] { 0f, .5f }) { float u = Mathf.Repeat(t - q, 1); a += (S(u * 1250) + .6f * S(u * 2870) + .3f * S(u * 4100)) * Mathf.Exp(-u * 9); } return a * .3f; });
        public static AudioClip Bark => Sounds.Take("Dog") ?? Make("bark", .55f, (t, i) => { float a = 0; foreach (float q in new[] { 0f, .27f }) { float u = t - q; if (u > 0) a += (Mathf.Sign(S(u * (470 - 700 * u))) * .35f + N() * .35f) * Mathf.Exp(-u * 21) * Mathf.Clamp01(u * 90); } return a * .6f; });
        public static AudioClip Moo => Sounds.Take("Cow") ?? Make("moo", 1.7f, (t, i) => { float f = 118 + 34 * Mathf.Sin(Mathf.Clamp01(t / 1.3f) * Mathf.PI), e = Mathf.Clamp01(t * 5) * Mathf.Clamp01((1.7f - t) * 2.4f), a = 0; for (int k = 1; k < 9; k++) a += S(t * f * k) * Mathf.Exp(-Mathf.Pow((k * f - 330) / 260, 2)); return a * e * .32f; });
        public static AudioClip Caw => Sounds.Take("Crow") ?? Make("caw", .9f, (t, i) => { float a = 0; foreach (float q in new[] { 0f, .42f }) { float u = t - q; if (u > 0 && u < .36f) { float e = Mathf.Sin(u / .36f * Mathf.PI); for (int k = 1; k < 7; k++) a += S(u * (560 - 260 * u) * k) / k * e * (.6f + .4f * S(u * 72)); } } return a * .24f; });
        public static AudioClip Meow => Sounds.Take("Cat") ?? Make("meow", .7f, (t, i) => { float e = Mathf.Sin(t / .7f * Mathf.PI), a = 0, f = 520 + 230 * Mathf.Sin(t / .7f * Mathf.PI); for (int k = 1; k < 5; k++) a += S(t * f * k) / (k * k); return a * e * .2f; });
        public static AudioClip Crash => Sounds.Take("Crash") ?? Make("crash", .55f, (t, i) => (N() * .7f + S(t * 74) * .6f + S(t * 431) * .15f) * Mathf.Exp(-t * 9));
    }
}
