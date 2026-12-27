using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GheeTown
{
    /// <summary>One piece of motion capture. Every frame has the turn of each of the 13 bones in the room, where the hips are, and how low the lower foot is. Made by Tools/moves.py.</summary>
    public class Move
    {
        public string name; public int frames; public float fps, length; public bool loop, step; internal int at; internal HeroMove full; const int W = 56; public float Secs => (frames - 1) / fps;
        static readonly int[] other = { 0, 1, 2, 5, 6, 3, 4, 9, 10, 7, 8, 12, 11 };
        /// <summary>x is the share of the clip that has passed, 0 to 1. mirror swaps left and right.</summary>
        public void At(float x, bool mirror, Quaternion[] q, out Vector3 hip, out float low)
        {
            if (full != null) { HeroMoves.Thirteen(full, x, mirror, q, out hip, out low); return; } var d = Moves.data; float f = Mathf.Clamp01(loop ? Mathf.Repeat(x, 1) : x) * (frames - 1); int i = Mathf.Min((int)f, Mathf.Max(0, frames - 2)); float t = f - i; int a = at + i * W, b = a + (frames > 1 ? W : 0);
            for (int k = 0; k < 13; k++)
            {
                int m = (mirror ? other[k] : k) * 4; float x0 = d[a + m], y0 = d[a + m + 1], z0 = d[a + m + 2], w0 = d[a + m + 3], x1 = d[b + m], y1 = d[b + m + 1], z1 = d[b + m + 2], w1 = d[b + m + 3]; float s = x0 * x1 + y0 * y1 + z0 * z1 + w0 * w1 < 0 ? -t : t, r = 1 - t;
                var o = new Quaternion(x0 * r + x1 * s, y0 * r + y1 * s, z0 * r + z1 * s, w0 * r + w1 * s); if (mirror) { o.y = -o.y; o.z = -o.z; } q[k] = o.normalized;
            }
            hip = Vector3.Lerp(new Vector3(d[a + 52], d[a + 53], d[a + 54]), new Vector3(d[b + 52], d[b + 53], d[b + 54]), t); if (mirror) hip.x = -hip.x; low = Mathf.Lerp(d[a + 55], d[b + 55], t);
        }
    }
    public static class Moves
    {
        [Serializable] class One { public string name; public int at, frames; public float fps, length; public bool loop, step; } [Serializable] class All { public One[] clips; }
        internal static float[] data; static Dictionary<string, Move> clips;
        static void Load()
        {
            clips = new(); var t = Resources.Load<TextAsset>("Moves"); if (!t) return; var b = t.bytes; int n = BitConverter.ToInt32(b, 0); var j = JsonUtility.FromJson<All>(System.Text.Encoding.UTF8.GetString(b, 4, n)); data = new float[(b.Length - 4 - n) / 4]; Buffer.BlockCopy(b, 4 + n, data, 0, data.Length * 4);
            foreach (var c in j.clips) clips[c.name] = new Move { name = c.name, frames = c.frames, fps = c.fps, loop = c.loop, step = c.step, length = c.length, at = c.at / 4 }; Resources.UnloadAsset(t);
        }
        public static Move Get(string n) { if (clips == null) Load(); if (n == null) return null; if (clips.TryGetValue(n, out var m)) return m; var h = HeroMoves.Get(n); return clips[n] = h == null ? null : new Move { name = n, frames = h.frames, fps = h.fps, loop = h.loop, length = h.length, full = h }; }
    }

    /// <summary>The part of the rig that plays motion capture over the walking legs, and hands the body to physics when somebody is knocked down.</summary>
    public partial class HumanRig
    {
        // ---- fitting the recorded person to this one
        readonly Quaternion[] build = new Quaternion[Skeleton.Count]; static readonly Quaternion[] A = new Quaternion[13], B = new Quaternion[13], C = new Quaternion[13];
        void Measure()
        {
            var J = Model.joints; for (int i = 0; i < build.Length; i++) build[i] = Quaternion.identity;
            // people who stand with their arms well out keep a part of that, or the hands would go into wide hips
            for (int s = 0; s < 2; s++) { int u = s == 0 ? Skeleton.UArmL : Skeleton.UArmR; Vector3 a = (J[u + 1] - J[u]).normalized, b = Palm(s); build[u] = Quaternion.FromToRotation(a, Vector3.Slerp(Vector3.down, new Vector3(a.x, a.y, 0).normalized, .35f)); build[u + 1] = Quaternion.FromToRotation(b, Vector3.Slerp(Vector3.down, new Vector3(b.x, b.y, 0).normalized, .35f)); }
            build[Skeleton.ThighL] = straight[0]; build[Skeleton.ShinL] = straight[1]; build[Skeleton.ThighR] = straight[2]; build[Skeleton.ShinR] = straight[3]; build[Skeleton.FootL] = Y(ToesIn(0) * .7f); build[Skeleton.FootR] = Y(ToesIn(1) * .7f);
        }
        void Fit(Quaternion[] q) { for (int i = 3; i < 13; i++) q[i] *= build[i]; }
        /// <summary>How far the hips have to move so that the lower foot is as high as it was on the recorded person.</summary>
        float Plant(Quaternion[] q, Vector3 at, float low, bool seated = false)
        {
            var J = Model.joints; float Foot(int t, int f) => (at + q[0] * (J[t] - hips) + q[t] * (J[t + 1] - J[t]) + q[t + 1] * (J[f] - J[t + 1])).y - J[f].y;
            float minF = Mathf.Min(Foot(Skeleton.ThighL, Skeleton.FootL), Foot(Skeleton.ThighR, Skeleton.FootR));
            if (seated) return Mathf.Clamp(Mathf.Max(low * scale, .012f) - minF, -.06f, .18f);
            return Mathf.Clamp(low * scale - minF, -.12f, .12f);
        }

        // ---- standing about: everybody has a way of their own
        Move habit; float habitT, habitV = 1; public string Habit => habit?.name;
        public void Stand(string clip) { var m = Moves.Get(clip); if (m == habit || m == null) return; habit = m; habitT = Random.value; habitV = Random.Range(.9f, 1.1f); if (cur != null) Blend(.45f); }
        /// <summary>Lean into a turn while running, in degrees.</summary>
        public float bank; public bool terrified;
        /// <summary>Lays the recorded person over the walking legs: all of them when standing, chest, head and arms when moving.</summary>
        void Live(float moving, float s, ref Quaternion hipQ, ref Quaternion chestQ, ref Quaternion headQ, ref Vector3 at, float dt)
        {
            if (habit == null) { habit = Moves.Get("Idle"); habitT = Random.value; } if (habit == null) return; var J = Model.joints;
            if (moving > 0)
            {
                var walk = Moves.Get(terrified && s > 2.4f ? "Sprint" : Model.female ? "WalkF" : "Walk") ?? Moves.Get("Walk"); walk.At(phase, false, A, out _, out _); if (run > 0) { Moves.Get("Run").At(phase, false, B, out _, out _); float q = Mathf.InverseLerp(4.4f, 6, s); if (q > 0) { Moves.Get("Sprint").At(phase, false, C, out _, out _); for (int i = 0; i < 7; i++) B[i] = Quaternion.Slerp(B[i], C[i], q); } for (int i = 0; i < 7; i++) A[i] = Quaternion.Slerp(A[i], B[i], run); }
                var roll = Quaternion.AngleAxis(-bank, Vector3.forward); for (int i = 0; i < 7; i++) A[i] = roll * A[i]; Fit(A);
            }
            if (moving < 1)
            {
                habitT += dt * habitV / Mathf.Max(.1f, habit.Secs); habit.At(habitT, false, B, out var h, out float low); Fit(B); var stand = hips + h * scale; stand.y += Plant(B, stand, low, habit.name.StartsWith("Sit"));
                if (moving > 0) { for (int i = 1; i < 7; i++) A[i] = Quaternion.Slerp(B[i], A[i], moving); } else for (int i = 0; i < 7; i++) A[i] = B[i];
                for (int i = 7; i < 13; i++) want[i] = Quaternion.Slerp(Quaternion.Inverse(B[Skeleton.Parent[i]]) * B[i], want[i], moving); hipQ = Quaternion.Slerp(B[0], hipQ, moving); at = Vector3.Lerp(stand, at, moving);
            }
            chestQ = Quaternion.Inverse(hipQ) * A[1]; headQ = Quaternion.Inverse(A[1]) * A[2]; if (!carrying) { for (int u = 3; u < 7; u += 2) { want[u] = Quaternion.Inverse(A[1]) * A[u]; want[u + 1] = Quaternion.Inverse(A[u]) * A[u + 1]; } }
            if (calling > 0) { headQ = Quaternion.Slerp(headQ, Quaternion.Euler(24, 8, 0), calling); want[5] = Quaternion.Slerp(want[5], Quaternion.Euler(-38, 0, 4), calling); want[6] = Quaternion.Slerp(want[6], Quaternion.Euler(-78, 0, 0), calling); }
        }

        // ---- a clip that takes over the whole body
        Move act; float actX, actTo, actRate; bool actMirror, actStay; public bool Acting => act != null; public string Act => act?.name; public float ActAt => act != null ? actX : 1; public bool ActDone => act == null || actX >= actTo;
        readonly Quaternion[] snap = new Quaternion[Skeleton.Count]; Vector3 snapAt; float mix = 1, mixT = .2f; bool quick;
        void Blend(float secs) { for (int i = 0; i < snap.Length; i++) snap[i] = cur[i]; snapAt = b[0].localPosition; mix = 0; mixT = Mathf.Max(.01f, secs); HeroBlend(secs); }
        /// <summary>Plays from one share of a clip to another. stay: holds the last moment until something else happens.</summary>
        public bool Play(string clip, float rate = 1, float from = 0, float to = 1, bool mirror = false, bool stay = false, float fade = .16f)
        {
            var m = Moves.Get(clip); if (m == null || Limp) return false; Blend(fade); act = m; actX = from; actTo = to; actRate = rate; actMirror = mirror; actStay = stay; Went = carried = Vector3.zero; if (Carries(clip)) { m.At(from, mirror, C, out var h0, out _); carried = new Vector3(h0.x, 0, h0.z) * scale; } return true;
        }
        public void Rate(float r) => actRate = r;
        public void StopAct(float fade = .2f) { if (act == null) return; Blend(fade); act = null; }
        /// <summary>Where the hips of someone this size are at a moment of a clip, from the spot where it starts.</summary>
        public Vector3 HipIn(string clip, float x, bool mirror, out float yaw) { var m = Moves.Get(clip); m.At(x, mirror, C, out var h, out _); var f = C[0] * Vector3.forward; yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; return hips + h * scale; }
        public float Phase => phase; public Vector3 Hip => b[0].position; public float HipHeight => hips.y;
        /// <summary>Moves whoever carries this body while the body itself stays where it is in the room.</summary>
        public void Shift(Transform owner, Vector3 pos, Quaternion rot) { var p = b[0].position; var q = b[0].rotation; Vector3 hp = default; Quaternion hq = default; if (hero) { hp = h[0].position; hq = h[0].rotation; } owner.SetPositionAndRotation(pos, rot); transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity; b[0].SetPositionAndRotation(p, q); cur[0] = b[0].localRotation; if (hero) h[0].SetPositionAndRotation(hp, hq); }
        /// <summary>Ends a clip that has walked away from its starting point: the owner catches up with the body.</summary>
        public void Settle(Transform owner, float ground, float fade = .3f) { var f = b[0].rotation * Vector3.forward; f.y = 0; Shift(owner, new Vector3(b[0].position.x, ground, b[0].position.z), Quaternion.LookRotation(f.sqrMagnitude > .01f ? f : owner.forward)); act = null; Blend(fade); }
        /// <summary>Clips that move the player over the ground themselves. Went: how far during this frame, in the clip's own directions.</summary>
        public static bool Carries(string n) => n is "Turn180" or "RunStop" or "Roll"; public Vector3 Went { get; private set; } Vector3 carried; Vector3 h_(Vector3 at) => new(at.x - hips.x, 0, at.z - hips.z);
        bool Perform(float dt, ref Vector3 at)
        {
            if (act == null) return false; actX += dt * actRate / Mathf.Max(.05f, act.Secs); if (actX >= actTo) { if (!actStay) { Blend(.22f); act = null; return false; } actX = actTo; }
            act.At(actX, actMirror, A, out var h, out float low); Fit(A); at = hips + h * scale; if (act.name.StartsWith("Jump") || act.name == "Leap") at = new Vector3(hips.x, hips.y + Mathf.Min(0, h.y) * scale * .8f, hips.z); else if (act.name is "Swim" or "Tread" or "Crawl" or "FallIdle" or "Skydive" or "Hang" or "Flail") { } else if (act.name == "Dive") at = hips; else at.y += Plant(A, at, low); if (Carries(act.name)) { var o = h_(at); Went = o - carried; carried = o; at -= o; } want[0] = A[0]; for (int i = 1; i < 13; i++) want[i] = Quaternion.Inverse(A[Skeleton.Parent[i]]) * A[i]; return true;
        }

        // ---- knocked down: thirteen weights on joints, and nothing but physics
        public bool Limp { get; private set; } public static int Down { get; private set; } readonly Rigidbody[] rbs = new Rigidbody[Skeleton.Count]; float limpT, calm; bool frozen; public float LimpFor => limpT; public bool AtRest => Limp && (frozen || limpT > .8f && calm > .45f || limpT > 6);
        static readonly float[] Weight = { 14, 24, 5, 2.4f, 1.8f, 2.4f, 1.8f, 8, 3.6f, 8, 3.6f, 1, 1 }; static PhysicsMaterial skin;
        /// <summary>Lets go of the body with this speed. The blow lands on one bone, so that it turns as it falls.</summary>
        public void GoLimp(Vector3 vel, Vector3 blow = default, int bone = Skeleton.Chest)
        {
            if (Limp) { if (!frozen) rbs[bone].AddForce(blow, ForceMode.VelocityChange); return; } Hold(null); act = null; Limp = true; frozen = false; Down++; limpT = calm = 0; skin ??= new PhysicsMaterial { dynamicFriction = .75f, staticFriction = .8f, bounciness = .05f }; var J = Model.joints; float k = scale; b[0].SetParent(null, true);
            for (int i = 0; i < Skeleton.Count; i++)
            {
                var g = b[i].gameObject; g.layer = Layers.Debris; var r = rbs[i] = g.AddComponent<Rigidbody>(); r.mass = Weight[i]; r.linearDamping = .08f; r.angularDamping = .6f; r.interpolation = RigidbodyInterpolation.Interpolate; r.maxAngularVelocity = 14; r.solverIterations = 12; r.linearVelocity = vel; r.maxDepenetrationVelocity = 3; if (i < 3) r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                void Bone(Vector3 to, float radius) { var c = new GameObject("Hit") { layer = Layers.Debris }; c.transform.SetParent(g.transform, false); c.transform.localPosition = to / 2; c.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to); var q = c.AddComponent<CapsuleCollider>(); q.radius = radius * k; q.height = to.magnitude + radius * k; q.sharedMaterial = skin; }
                void Box(Vector3 mid, Vector3 size) { var q = g.AddComponent<BoxCollider>(); q.center = mid * k; q.size = size * k; q.sharedMaterial = skin; }
                switch (i) { case 0: Box(new Vector3(0, .02f, 0), new Vector3(.3f, .2f, .2f)); break; case 1: Box(new Vector3(0, .17f, .01f), new Vector3(.32f, .36f, .21f)); break; case 2: { var q = g.AddComponent<SphereCollider>(); q.center = new Vector3(0, .1f, .02f) * k; q.radius = .105f * k; q.sharedMaterial = skin; break; } case 3: case 5: case 7: case 9: Bone(J[i + 1] - J[i], i < 7 ? .045f : .07f); break; case 4: case 6: Bone(Palm(i == 4 ? 0 : 1) * (.34f * k), .038f); break; case 8: case 10: Bone(J[i == 8 ? 11 : 12] - J[i], .05f); break; default: Box(new Vector3(0, -.05f, .06f), new Vector3(.08f, .06f, .22f)); break; }
                if (i == 0) continue; var j = g.AddComponent<CharacterJoint>(); j.connectedBody = rbs[Skeleton.Parent[i]]; j.axis = Vector3.right; j.swingAxis = Vector3.forward; j.enableProjection = true; j.projectionDistance = .05f; j.projectionAngle = 25; j.enablePreprocessing = false;
                // backwards and forwards round the body's sideways axis, then how far to the sides
                var (lo, hi, sw, tw) = i switch { 1 => (-35f, 28f, 22f, 25f), 2 => (-42f, 35f, 28f, 45f), 3 or 5 => (-50f, 165f, 85f, 60f), 4 or 6 => (-2f, 140f, 6f, 30f), 7 or 9 => (-22f, 105f, 32f, 25f), 8 or 10 => (-135f, 2f, 4f, 6f), _ => (-22f, 32f, 12f, 12f) };
                j.lowTwistLimit = new SoftJointLimit { limit = lo }; j.highTwistLimit = new SoftJointLimit { limit = hi }; j.swing1Limit = new SoftJointLimit { limit = tw }; j.swing2Limit = new SoftJointLimit { limit = sw };
            }
            rbs[bone].AddForce(blow, ForceMode.VelocityChange); rbs[0].AddTorque(Random.insideUnitSphere * 2.5f, ForceMode.VelocityChange);
        }
        public Vector3 LimpSpeed => Limp && !frozen ? rbs[0].linearVelocity : Vector3.zero;
        void Fallen(float dt)
        {
            if (frozen) return; limpT += dt; calm = rbs[0].linearVelocity.sqrMagnitude < .12f && rbs[1].linearVelocity.sqrMagnitude < .2f ? calm + dt : 0; if (!thudded && limpT > .08f && Physics.CheckSphere(b[0].position, .3f, Layers.WorldMask)) { thudded = true; if (Game.I.combat) Game.I.combat.Sound(Sounds.Fall, b[0].position, .8f, 35); }
            // nobody sinks into the road
            if (b[0].position.y < transform.position.y - 1.2f && !Game.I.home.Inside) { var up = Vector3.up * (transform.position.y + .25f - b[0].position.y); for (int i = 0; i < 13; i++) { rbs[i].position += up; rbs[i].linearVelocity = Vector3.zero; } }
        }
        bool thudded;
        void Release() { if (rbs[0]) for (int i = Skeleton.Count - 1; i >= 0; i--) { if (b[i].TryGetComponent<CharacterJoint>(out var j)) DestroyImmediate(j); foreach (var c in b[i].GetComponents<Collider>()) Destroy(c); foreach (Transform t in b[i]) if (t.name == "Hit") Destroy(t.gameObject); DestroyImmediate(rbs[i]); rbs[i] = null; } if (Limp && !frozen) Down--; thudded = false; }
        /// <summary>For those who do not get up again: the body keeps its place and costs nothing more.</summary>
        public void Freeze() { if (!Limp || frozen) return; Release(); frozen = true; }
        /// <summary>Back on the feet at once, for a person who is used again somewhere else.</summary>
        public void Whole() { if (Limp) { Release(); Limp = false; frozen = false; b[0].SetParent(transform, false); b[0].localScale = Vector3.one; } act = null; mix = 1; quick = true; transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity; for (int i = 0; i < cur.Length; i++) { cur[i] = Quaternion.identity; b[i].localRotation = Quaternion.identity; } b[0].localPosition = hips; hMix = 1; hMode = -1; }
        /// <summary>Gets up from wherever the fall ended, off the back or off the stomach. Returns how long it takes.</summary>
        public float GetUp(Transform owner)
        {
            if (!Limp) return 0; Vector3 p = b[0].position; var q = b[0].rotation; bool back = (q * Vector3.forward).y > 0; string clip = back ? "UpFromBack" : "UpFromFront"; float x0 = back ? .36f : .19f, x1 = back ? .69f : .61f, rate = back ? 1.55f : 1.9f; Release(); Limp = false; frozen = false;
            var h = HipIn(clip, x0, false, out _); Vector3 u = q * Vector3.up, v = C[0] * Vector3.up; u.y = v.y = 0; float yaw = u.sqrMagnitude > .01f && v.sqrMagnitude > .01f ? Vector3.SignedAngle(v, u, Vector3.up) : owner.eulerAngles.y; var rot = Quaternion.Euler(0, yaw, 0); float ground = Physics.Raycast(p + Vector3.up * .5f, Vector3.down, out var hit, 3, Layers.WorldMask) ? hit.point.y : owner.position.y; var off = rot * h; owner.SetPositionAndRotation(new Vector3(p.x - off.x, ground, p.z - off.z), rot);
            transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity; b[0].SetParent(transform, true); b[0].localScale = Vector3.one; b[0].SetPositionAndRotation(p, q); if (hero) this.h[0].SetPositionAndRotation(p, q); for (int i = 0; i < cur.Length; i++) cur[i] = b[i].localRotation; Play(clip, rate, x0, x1, false, true, .5f); return Moves.Get(clip).Secs * (x1 - x0) / rate;
        }
        void OnDestroy() { if (Limp && !frozen) Down--; if (Limp && b != null && b[0]) Destroy(b[0].gameObject); }
        void OnDisable() { if (Limp && b[0]) b[0].gameObject.SetActive(false); } void OnEnable() { if (Limp && b != null && b[0]) b[0].gameObject.SetActive(true); }
    }
}
