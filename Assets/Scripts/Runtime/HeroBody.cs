using System;
using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>One piece of motion capture with all 52 bones, for the player. Every frame has the turn of each bone from the T-pose, where the hips are, and how low the lower foot is. Made by Tools/moves.py.</summary>
    public class HeroMove
    {
        public const int N = 52; public string name; public int frames; public float fps, length; public bool loop; internal short[] q; internal float[] p; public float Secs => (frames - 1) / fps;
        static readonly int[] other = Other(); static int[] Other() { var o = new int[N]; for (int i = 0; i < N; i++) o[i] = i < 6 ? i : i < 10 ? i + 4 : i < 14 ? i - 4 : i < 18 ? i + 4 : i < 22 ? i - 4 : i < 37 ? i + 15 : i - 15; return o; }
        public void At(float x, bool mirror, Quaternion[] d, out Vector3 hip, out float low)
        {
            float f = Mathf.Clamp01(loop ? Mathf.Repeat(x, 1) : x) * (frames - 1); int i = Mathf.Min((int)f, Mathf.Max(0, frames - 2)); float t = f - i; int a = i * N * 4, b = a + (frames > 1 ? N * 4 : 0);
            for (int k = 0; k < N; k++) { int m = (mirror ? other[k] : k) * 4; float x0 = q[a + m], y0 = q[a + m + 1], z0 = q[a + m + 2], w0 = q[a + m + 3], x1 = q[b + m], y1 = q[b + m + 1], z1 = q[b + m + 2], w1 = q[b + m + 3], s = x0 * x1 + y0 * y1 + z0 * z1 + w0 * w1 < 0 ? -t : t, r = 1 - t; var o = new Quaternion(x0 * r + x1 * s, y0 * r + y1 * s, z0 * r + z1 * s, w0 * r + w1 * s); if (mirror) { o.y = -o.y; o.z = -o.z; } float l = 1 / Mathf.Sqrt(o.x * o.x + o.y * o.y + o.z * o.z + o.w * o.w); d[k] = new Quaternion(o.x * l, o.y * l, o.z * l, o.w * l); }
            int c = i * 4, e = c + (frames > 1 ? 4 : 0); hip = Vector3.Lerp(new Vector3(p[c], p[c + 1], p[c + 2]), new Vector3(p[e], p[e + 1], p[e + 2]), t); if (mirror) hip.x = -hip.x; low = Mathf.Lerp(p[c + 3], p[e + 3], t);
        }
    }
    public static class HeroMoves
    {
#pragma warning disable 0649
        [Serializable] class One { public string name; public int at, frames; public float fps, length; public bool loop; } [Serializable] class All { public One[] clips; }
#pragma warning restore 0649
        static Dictionary<string, HeroMove> clips;
        public static HeroMove Get(string n) { if (clips == null) Load(); return n != null && clips.TryGetValue(n, out var m) ? m : null; }
        static void Load()
        {
            clips = new(); var t = Resources.Load<TextAsset>("HeroMoves"); if (!t) return; var b = t.bytes; int n = BitConverter.ToInt32(b, 0); foreach (var c in JsonUtility.FromJson<All>(System.Text.Encoding.UTF8.GetString(b, 4, n)).clips) { var m = new HeroMove { name = c.name, frames = c.frames, fps = c.fps, length = c.length, loop = c.loop, q = new short[c.frames * HeroMove.N * 4], p = new float[c.frames * 4] }; int at = 4 + n + c.at; Buffer.BlockCopy(b, at, m.q, 0, m.q.Length * 2); Buffer.BlockCopy(b, at + m.q.Length * 2, m.p, 0, m.p.Length * 4); clips[c.name] = m; } Resources.UnloadAsset(t);
        }

        // ---- the same moment for the thirteen simple bones
        public static readonly int[] Of = { 0, 3, 5, 7, 8, 11, 12, 14, 15, 18, 19, 16, 20 }; static Quaternion[] fix; static readonly Quaternion[] D = new Quaternion[HeroMove.N];
        /// <summary>Takes an arm or leg that hangs straight down to where it is in the T-pose.</summary>
        public static Quaternion[] Fix { get { if (fix == null) { var J = HeroData.Get.joints; fix = new Quaternion[13]; for (int i = 0; i < 13; i++) fix[i] = i is >= 3 and <= 10 ? Quaternion.FromToRotation(Vector3.down, J[Of[i] + 1] - J[Of[i]]) : Quaternion.identity; } return fix; } }
        public static void Thirteen(HeroMove m, float x, bool mirror, Quaternion[] q, out Vector3 hip, out float low) { m.At(x, mirror, D, out hip, out low); for (int i = 0; i < 13; i++) q[i] = D[Of[i]] * Fix[i]; }
    }

    /// <summary>
    /// The player's own body. The thirteen simple bones stay underneath for everything the game does with them: seats, weapons, falling. On top of them sits the whole skeleton with its spine, shoulders, toes and fingers.
    /// It plays the recordings themselves, blends them by speed so that every step is as long as the ground that passes, and keeps the feet where they stand.
    /// </summary>
    public partial class HumanRig
    {
        const int N = HeroMove.N, Spine = 1, Spine2 = 3, Neck = 4, Skull = 5, ShL = 6, ArmL = 7, HandL = 9, ShR = 10, ArmR = 11, HandR = 13, LegL = 14, LegR = 18, FingL = 22, FingR = 37;
        static readonly int[] Up = Parents(); static int[] Parents() { var p = new int[N]; int[] a = { -1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 3, 10, 11, 12, 0, 14, 15, 16, 0, 18, 19, 20 }; for (int i = 0; i < 22; i++) p[i] = a[i]; for (int i = 22; i < N; i++) p[i] = (i - 22) % 3 > 0 ? i - 1 : i < FingR ? HandL : HandR; return p; }
        Transform[] h; SkinnedMeshRenderer full; Vector3[] HJ; Quaternion[] D, L, was, X1, X2; Vector3 hAt, wasAt; Quaternion wasRot; float hMix = 1, hMixT = .2f, armsW, callW, idleT, lookT = 12, lookW, legYaw, leanF, leanV, lastS, drop, airIdle; int hMode = -1; bool hero; public bool Hero => hero;
        /// <summary>Set by the player on foot: the feet look for the ground. heading: which way the legs go, seen from where the body faces, in degrees.</summary>
        public bool feet; public float heading; readonly Foot[] foot_ = { new(), new() }; class Foot { public bool on; public Vector3 at, off, from; public float t = 1, up; }
        public Transform Back => hero ? h[Spine2] : b[Skeleton.Chest]; public Transform Hand(int side) => hero ? h[side == 0 ? HandL : HandR] : b[side == 0 ? Skeleton.FArmL : Skeleton.FArmR];

        void Dress()
        {
            var d = HeroData.Get; if (!d) return; hero = true; HJ = (Vector3[])d.joints.Clone();
            // the download is very broad: its arms start 45 cm apart. Shorter collar bones bring them to what a man of this height has
            for (int s = 0; s < 2; s++) { int a = s == 0 ? ArmL : ArmR, f = s == 0 ? FingL : FingR; var inwards = (HJ[a - 1] - HJ[a]) * .16f; for (int i = a; i < a + 3; i++) HJ[i] += inwards; for (int i = f; i < f + 15; i++) HJ[i] += inwards; }
             D = new Quaternion[N]; L = new Quaternion[N]; was = new Quaternion[N]; X1 = new Quaternion[N]; X2 = new Quaternion[N]; h = new Transform[N]; for (int i = 0; i < N; i++) { var t = new GameObject("H" + i).transform; int p = Up[i]; t.SetParent(p < 0 ? transform : h[p], false); t.localPosition = p < 0 ? HJ[i] : HJ[i] - HJ[p]; h[i] = t; D[i] = L[i] = was[i] = Quaternion.identity; }
            var g = new GameObject("Hero"); g.transform.SetParent(transform, false); full = g.AddComponent<SkinnedMeshRenderer>(); full.sharedMesh = d.body; full.sharedMaterials = d.mats; full.bones = h; full.rootBone = h[0]; full.localBounds = new Bounds(Vector3.zero, new Vector3(2.2f, 2.4f, 2.2f)); smr.enabled = false; hAt = HJ[0];
        }

        // ---- the ground passes under the feet at the speed of the recordings
        static readonly string[] Paces = { "Walk", "Jog", "Run", "Sprint" }; static HeroMove[] pace; static float[] paceV;
        static void Learn() { if (pace != null) return; pace = Array.ConvertAll(Paces, HeroMoves.Get); paceV = Array.ConvertAll(pace, m => m.length / m.Secs); }
        /// <summary>Between which two paces this speed lies (for a leg of standard length).</summary>
        static void Between(float s, out int i, out float k) { Learn(); i = 0; while (i < 2 && s > paceV[i + 1]) i++; k = Mathf.Clamp01((s - paceV[i]) / (paceV[i + 1] - paceV[i])); k = k * k * (3 - 2 * k); }
        /// <summary>Metres to one full step cycle, left heel to left heel.</summary>
        float HeroStride(float s) { Between(s, out int i, out float k); float w = pace[0].length, l = Mathf.Lerp(pace[i].length, pace[i + 1].length, k); return s < paceV[0] ? w * Mathf.Lerp(.55f, 1, s / paceV[0]) : l; }

        /// <summary>Remembers how the body stands now, to go over from there into whatever comes next.</summary>
        void HeroBlend(float secs) { if (!hero) return; for (int i = 1; i < N; i++) was[i] = h[i].localRotation; wasRot = h[0].localRotation; wasAt = h[0].localPosition; hMix = 0; hMixT = Mathf.Max(.01f, secs); }

        void Paint(Vector3 at, bool arms, float dt)
        {
            int mode = Limp ? 3 : act != null ? 1 : pose == Pose.Move ? 0 : pose == Pose.Air ? 2 : 4; if (mode != hMode) { if (hMode >= 0 && hMix >= 1 && !Limp) HeroBlend(.22f); hMode = mode; foreach (var f in foot_) { f.on = false; f.t = 1; f.off = Vector3.zero; } } if (mode == 3) { FromSimple(true); Place(); return; }
            if (mode == 1) { var m = HeroMoves.Get(act.name); if (m == null) { FromSimple(false); } else { m.At(actX, actMirror, D, out _, out _); hAt = HJ[0] + (at - hips); if (act.name == "Hang") Toggles(); } }
            else if (mode == 0) Stride(dt);
            else if (mode == 2) { airIdle += dt; HeroMoves.Get("FallIdle").At(airIdle / .7f, false, D, out _, out _); hAt = HJ[0]; Lean(Quaternion.Euler(4, 0, 0)); }
            else { FromSimple(false); if (bars is { } bar) Bars(bar); if (pegs is { } peg && pose is Pose.Ride or Pose.Scoot) { Reach(LegR, peg); if (foot < .08f) Reach(LegL, new Vector3(-peg.x, peg.y, peg.z)); } }
            if (mode < 3 && !(mode == 1 && act != null && act.name is "Skydive" or "Hang" or "Crawl" or "Swim" or "Dive" or "Tread")) Relax();
            // the arms belong to a weapon, a box or the phone
            armsW = Mathf.MoveTowards(armsW, mode is 0 or 2 && (Gun == null ? arms || carrying : Long) ? 1 : 0, dt * 7); callW = mode == 0 ? Mathf.Clamp01(calling) : 0; if (Gun != null && mode is 0 or 2) Weapon(dt); else if (armsW > 0 && mode is 0 or 2) UpperBody(Mathf.SmoothStep(0, 1, armsW), true); if (callW > 0) Holding(callW);
            if (mode != 1 || !act.name.StartsWith("Up")) Grip();
            if (feet && mode == 0) Ground(dt); else { drop = Mathf.MoveTowards(drop, 0, dt); foreach (var f in foot_) f.up = 0; }
            // over from what was before
            L[0] = D[0]; for (int i = 1; i < N; i++) L[i] = Quaternion.Inverse(D[Up[i]]) * D[i]; hMix = Mathf.Min(1, hMix + dt / hMixT); if (hMix < 1) { float k = hMix * hMix * (3 - 2 * hMix); L[0] = Quaternion.Slerp(wasRot, L[0], k); for (int i = 1; i < N; i++) L[i] = Quaternion.Slerp(was[i], L[i], k); hAt = Vector3.Lerp(wasAt, hAt, k); }
            h[0].localPosition = hAt; for (int i = 0; i < N; i++) h[i].localRotation = L[i];
            if (mode is 0 or 1 or 2) ToSimple();
        }
        void Place() { L[0] = D[0]; for (int i = 1; i < N; i++) L[i] = Quaternion.Inverse(D[Up[i]]) * D[i]; for (int i = 0; i < N; i++) h[i].localRotation = L[i]; }

        /// <summary>The simple bones take over where the body really is, so that weapons, the phone and a fall start from there.</summary>
        void ToSimple()
        {
            D[0] = L[0]; for (int i = 1; i < N; i++) D[i] = D[Up[i]] * L[i]; for (int i = 0; i < 13; i++) { var q = D[HeroMoves.Of[i]] * HeroMoves.Fix[i] * build[i]; int p = Skeleton.Parent[i]; A[i] = q; cur[i] = p < 0 ? q : Quaternion.Inverse(A[p]) * q; b[i].localRotation = cur[i]; } b[0].localPosition = hAt - HJ[0] + hips;
        }
        /// <summary>The whole skeleton follows the simple one: in a seat, hanging in straps, or falling.</summary>
        void FromSimple(bool world)
        {
            var inv = Quaternion.Inverse(transform.rotation); for (int i = 0; i < 13; i++) A[i] = world ? inv * b[i].rotation : i == 0 ? cur[0] : A[Skeleton.Parent[i]] * cur[i]; for (int i = 0; i < 13; i++) D[HeroMoves.Of[i]] = A[i] * Quaternion.Inverse(HeroMoves.Fix[i] * build[i]);
            D[1] = Quaternion.Slerp(D[0], D[3], .33f); D[2] = Quaternion.Slerp(D[0], D[3], .67f); D[Neck] = Quaternion.Slerp(D[3], D[Skull], .5f); Shoulders(); for (int s = 0; s < 2; s++) { int a = s == 0 ? ArmL : ArmR, l = s == 0 ? LegL : LegR; D[a + 2] = D[a + 1]; D[l + 3] = D[l + 2]; } Fingers(0, 14); Fingers(1, 14);
            if (world) { h[0].position = b[0].position; } else hAt = b[0].localPosition - hips + HJ[0];
        }
        /// <summary>A raised arm takes the shoulder with it.</summary>
        void Shoulders() { for (int s = 0; s < 2; s++) { int a = s == 0 ? ArmL : ArmR; var arm = Quaternion.Inverse(D[Spine2]) * D[a]; float y = (arm * (HJ[a + 1] - HJ[a])).normalized.y; D[a - 1] = D[Spine2] * Quaternion.AngleAxis((s == 0 ? -1 : 1) * (y > 0 ? 24 * y : 17 * y), Vector3.forward); } }
        /// <summary>When an arm hangs, its shoulder sinks and the arm lies closer to the body. The recordings were made by others, who carry their shoulders higher.</summary>
        void Relax()
        {
            var inv = Quaternion.Inverse(D[Spine2]); for (int s = 0; s < 2; s++)
            {
                int a = s == 0 ? ArmL : ArmR, sg = s == 0 ? 1 : -1; float y = (inv * D[a] * (HJ[a + 1] - HJ[a])).normalized.y, down = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.15f, -.85f, y)); if (down <= 0) continue; var c = (inv * D[a - 1] * (HJ[a] - HJ[a - 1])).normalized; float drop_ = Mathf.Asin(Mathf.Clamp(-c.y, -1, 1)) * Mathf.Rad2Deg, more = Mathf.Clamp(37 - drop_, 0, 22) * down; D[a - 1] = D[Spine2] * Quaternion.AngleAxis(sg * more, Vector3.forward) * inv * D[a - 1];
                float hang = Mathf.InverseLerp(-.8f, -.95f, y) * 5; if (hang > 0) { var q = D[Spine2] * Quaternion.AngleAxis(sg * hang, Vector3.forward) * inv; for (int i = a; i < a + 3; i++) D[i] = q * D[i]; int f = s == 0 ? FingL : FingR; for (int i = f; i < f + 15; i++) D[i] = q * D[i]; }
            }
        }
        void Fingers(int side, float curl) { int f = side == 0 ? FingL : FingR, w = side == 0 ? HandL : HandR, sg = side == 0 ? 1 : -1; for (int i = 0; i < 15; i++) { bool thumb = i < 3; var r = thumb ? i == 0 ? Quaternion.AngleAxis(curl * .62f, Vector3.right) * Quaternion.AngleAxis(-sg * curl * .34f, Vector3.up) : Quaternion.AngleAxis(-sg * curl * .46f, Vector3.up) : Quaternion.AngleAxis(sg * curl * (i % 3 == 0 ? .85f : 1.15f) * (1 + (i / 3 - 1) * .06f), Vector3.forward); D[f + i] = D[i % 3 == 0 ? w : f + i - 1] * r; } }
        void Grip() { if (Gun != null) { Fingers(1, 64); if (!Club) { D[FingR + 3] = D[HandR] * Quaternion.AngleAxis(-24, Vector3.forward); for (int i = 4; i < 6; i++) D[FingR + i] = D[FingR + i - 1] * Quaternion.AngleAxis(-22, Vector3.forward); } if (hMode is 0 or 2 && (Long || aimW > .4f || clubW > .3f)) Fingers(0, Long ? 56 : 60); } else if (swing > 0) { Fingers(0, 78); Fingers(1, 78); } if (callW > .3f) Fingers(1, 26); if (hMode == 4 && bars != null) { Fingers(0, 66); Fingers(1, 66); } }
        void UpperBody(float w, bool both)
        {
            for (int i = 0; i < 13; i++) A[i] = i == 0 ? cur[0] : A[Skeleton.Parent[i]] * cur[i]; for (int i = 0; i < N; i++) X1[i] = D[i]; Quaternion Q(int i) => A[i] * Quaternion.Inverse(HeroMoves.Fix[i] * build[i]);
            if (both) { D[Spine2] = Quaternion.Slerp(D[Spine2], Q(1), w); D[1] = Quaternion.Slerp(D[0], D[3], .33f); D[2] = Quaternion.Slerp(D[0], D[3], .67f); } D[Skull] = Quaternion.Slerp(D[Skull], Q(2), w); D[Neck] = Quaternion.Slerp(D[Spine2], D[Skull], .5f); int from = both ? 0 : 1; for (int s = from; s < 2; s++) { int a = s == 0 ? ArmL : ArmR; D[a] = Quaternion.Slerp(D[a], Q(3 + s * 2), w); D[a + 1] = Quaternion.Slerp(D[a + 1], Q(4 + s * 2), w); }
            var keepL = D[ShL]; Shoulders(); if (!both) D[ShL] = keepL; for (int s = from; s < 2; s++) { int a = s == 0 ? ArmL : ArmR, f = s == 0 ? FingL : FingR; D[a + 2] = Quaternion.Slerp(X1[a + 2], D[a + 1], w); for (int i = 0; i < 15; i++) D[f + i] = D[a + 2] * Quaternion.Inverse(X1[a + 2]) * X1[f + i]; }
        }

        /// <summary>Standing, walking, running: the recordings themselves.</summary>
        void Stride(float dt)
        {
            Learn(); float s = Mathf.Abs(speed) / scale; Between(s, out int i, out float k); float w = Mathf.SmoothStep(0, 1, s / 1.05f); Vector3 hip = default;
            if (w > 0) { pace[i].At(phase, false, D, out hip, out _); if (k > 0) { pace[i + 1].At(phase, false, X1, out var h2, out _); for (int q = 0; q < N; q++) D[q] = Quaternion.Slerp(D[q], X1[q], k); hip = Vector3.Lerp(hip, h2, k); } }
            if (w < 1)
            {   // standing: breathing, and now and then a look around
                var id = HeroMoves.Get(habit != null ? habit.name : "Idle") ?? HeroMoves.Get("Idle"); idleT += dt / id.Secs; id.At(idleT, false, X1, out var h1, out _); var la = HeroMoves.Get("LookAround"); bool still = s < .05f && habit?.name == "Idle"; lookT = still ? lookT - dt : 12; if (lookT < -la.Secs) lookT = UnityEngine.Random.Range(9f, 17f); lookW = Mathf.MoveTowards(lookW, still && lookT < 0 && lookT > -la.Secs + 1 ? 1 : 0, dt / .9f);
                if (lookW > 0) { la.At(-lookT / la.Secs, false, X2, out var h2, out _); float m = Mathf.SmoothStep(0, 1, lookW); for (int q = 0; q < N; q++) X1[q] = Quaternion.Slerp(X1[q], X2[q], m); h1 = Vector3.Lerp(h1, h2, m); } if (w <= 0) { for (int q = 0; q < N; q++) D[q] = X1[q]; hip = h1; } else { for (int q = 0; q < N; q++) D[q] = Quaternion.Slerp(X1[q], D[q], w); hip = Vector3.Lerp(h1, hip, w); }
            }
            hAt = HJ[0] + hip * scale;
            // sideways: the hips turn towards the way the legs go, the chest stays with the eyes
            float to = speed < -.05f ? Mathf.DeltaAngle(180, heading) : heading; legYaw = Mathf.Lerp(legYaw, Mathf.Clamp(to, -80, 80) * w, 1 - Mathf.Exp(-9 * dt)); if (Mathf.Abs(legYaw) > .5f) { void Turn(int q, float a) => D[q] = Quaternion.AngleAxis(a, Vector3.up) * D[q]; Turn(0, legYaw); Turn(1, legYaw * .6f); Turn(2, legYaw * .3f); for (int q = LegL; q < LegL + 8; q++) Turn(q, legYaw); }
            // the body leans into a bend, and forward or back with every change of speed
            float a_ = dt > 0 ? (Mathf.Abs(speed) - lastS) / dt : 0; lastS = Mathf.Abs(speed); leanF = Mathf.SmoothDamp(leanF, Mathf.Clamp(a_ * 1.15f, -9, 8) * Mathf.Clamp01(s), ref leanV, .16f, 200, dt); if (Mathf.Abs(leanF) + Mathf.Abs(bank) > .1f) Lean(Quaternion.Euler(leanF, 0, -bank));
        }
        /// <summary>Under the parachute: how far each hand pulls its line down, 0 to 1.</summary>
        public Vector2 pulls;
        void Toggles()
        {
            hAt.y -= .28f * scale; for (int s = 0; s < 2; s++) { int a = s == 0 ? ArmL : ArmR, sg = s == 0 ? 1 : -1; float p = .16f + .84f * (s == 0 ? pulls.x : pulls.y); var o = Quaternion.AngleAxis(sg * 58 * p, Vector3.forward); var i = Quaternion.AngleAxis(-sg * 32 * p, Vector3.forward); D[a] = o * D[a]; D[a + 1] = i * D[a + 1]; D[a + 2] = i * D[a + 2]; for (int f = 0; f < 15; f++) D[(s == 0 ? FingL : FingR) + f] = i * D[(s == 0 ? FingL : FingR) + f]; }
            for (int q = 1; q < 6; q++) D[q] = Quaternion.AngleAxis(5, Vector3.right) * D[q]; D[Skull] = Quaternion.AngleAxis(12, Vector3.right) * D[Skull]; D[Neck] = Quaternion.AngleAxis(7, Vector3.right) * D[Neck];
        }
        /// <summary>Where the ball of a foot is, for checking that it does not slide.</summary>
        public Vector3 Sole(int side) => h[(side == 0 ? LegL : LegR) + 3].position;
        /// <summary>Tips the whole body about the feet.</summary>
        void Lean(Quaternion r) { for (int q = 0; q < N; q++) D[q] = r * D[q]; hAt = r * hAt; }

        Vector3 Ankle(int l, out Vector3 hip, out Vector3 knee) { hip = hAt + D[0] * (HJ[l] - HJ[0]); knee = hip + D[l] * (HJ[l + 1] - HJ[l]); return knee + D[l + 1] * (HJ[l + 2] - HJ[l + 1]); }
        void Reach(int l, Vector3 to)
        {
            var a = Ankle(l, out var hip, out var knee); Vector3 u = knee - hip, v = a - knee, d = to - hip; float A1 = u.magnitude, B1 = v.magnitude, m = Mathf.Clamp(d.magnitude, Mathf.Abs(A1 - B1) + .02f, (A1 + B1) * .9985f); d.Normalize(); var bend = Vector3.ProjectOnPlane(u, d); var fwd = Vector3.ProjectOnPlane(D[l] * Vector3.forward, d).normalized; bend = bend.magnitude < .02f ? fwd : Vector3.Slerp(fwd, bend.normalized, Mathf.InverseLerp(.02f, .08f, bend.magnitude)); float x = (A1 * A1 + m * m - B1 * B1) / (2 * m);
            var k = d * x + bend * Mathf.Sqrt(Mathf.Max(0, A1 * A1 - x * x)); var r1 = Quaternion.FromToRotation(u, k); var r2 = Quaternion.FromToRotation(r1 * v, d * m - k); D[l] = r1 * D[l]; D[l + 1] = r2 * r1 * D[l + 1];
        }
        /// <summary>A foot that carries weight stays where it was put, and both find the ground under them: a kerb, a step, a slope.</summary>
        void Ground(float dt)
        {
            var root = transform; float s = Mathf.Abs(speed) / scale, lowest = 0; var goal = new Vector3[2]; for (int i = 0; i < 2; i++)
            {
                int l = i == 0 ? LegL : LegR; var f = foot_[i]; var a = Ankle(l, out _, out _); float high = a.y - HJ[l + 2].y; var w = root.TransformPoint(a); bool down = high < (s > 3.4f ? .028f : .04f) * scale && hMix >= .6f;
                // held in place
                if (down && !f.on && f.t >= 1) { f.on = true; f.at = w; } var gap = (f.at - w).XZ().X0Z(); if (f.on && (!down || gap.magnitude > (s < .2f ? .2f : .13f))) { f.on = false; f.from = gap; f.t = 0; } float lift = 0; if (f.on) f.off = gap; else if (f.t < 1) { f.t = Mathf.Min(1, f.t + dt / (s < .3f ? .26f : .13f)); f.off = f.from * (1 - Mathf.SmoothStep(0, 1, f.t)); if (s < .3f) lift = Mathf.Sin(f.t * Mathf.PI) * f.from.magnitude * .3f; } else f.off = Vector3.zero;
                w += f.off; float g = 0; if (Physics.Raycast(new Vector3(w.x, root.position.y + .45f, w.z), Vector3.down, out var hit, .85f, Layers.GroundMask)) g = Mathf.Clamp(hit.point.y - root.position.y, -.32f, .32f); f.up = Mathf.Lerp(f.up, g, 1 - Mathf.Exp(-16 * dt)); goal[i] = root.InverseTransformPoint(w + Vector3.up * (f.up + lift)); lowest = Mathf.Min(lowest, f.up);
            }
            drop = Mathf.Lerp(drop, lowest, 1 - Mathf.Exp(-10 * dt)); hAt.y += drop; Reach(LegL, goal[0]); Reach(LegR, goal[1]);
        }
    }
}
