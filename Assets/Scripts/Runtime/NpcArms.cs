using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>
    /// How everybody but the player holds a weapon. The weapon is placed first: stock in the shoulder and sights before the eye, or across the chest. Then the arms bring the hands to grip and fore-end, with the palms turned to it.
    /// These bodies have no fingers to move, so whoever is armed wears a copy of the model with closed hands.
    /// </summary>
    public partial class HumanRig
    {
        /// <summary>The hands of a model, left and right, seen from the elbow: where a handle runs through the closed fist, which way the palm looks, the way to the fingertips, and the side of the thumb.</summary>
        class Fists { public Mesh near, far; public readonly Vector3[] c = new Vector3[2], n = new Vector3[2], a = new Vector3[2], w = new Vector3[2]; }
        static readonly Dictionary<PersonModel, Fists> fists = new(); Fists fist;
        /// <summary>Places of weapons in metres on a body of ordinary size.</summary>
        public static readonly float[] Grips = { -.062f, .082f, .055f,   /* 0 stock from the shoulder joint */ .125f, -.265f, .215f,   /* 3 grip before the chest when carried */ 28, -50, 6,   /* 6 how it is turned then */ .018f, .036f, .43f,   /* 9 pistol from the base of the neck */ -.026f, -.026f, .010f,   /* 12 other hand at the pistol */ 30, 11, -14,   /* 15 chest side-on, head down, head over */ .026f, .090f   /* 18 how tightly the fingers close, how long they are */ };
        static Vector3 G3(int i) => new(Grips[i], Grips[i + 1], Grips[i + 2]); public static void Forget() => fists.Clear();

        void Clench() { fist = null; if (Gun == null || hero) return; if (!fists.TryGetValue(Model, out fist)) fists[Model] = fist = Close(Model, scale); }

        static Fists Close(PersonModel m, float k)
        {
            var f = new Fists(); var v = m.near.vertices; var bw = m.near.boneWeights; var P = new Vector3[2]; float R = Grips[18] * k, L = Grips[19] * k; if (bw.Length != v.Length) return null; for (int s = 0; s < 2; s++)
            {
                int bone = s == 0 ? Skeleton.FArmL : Skeleton.FArmR; var J = m.joints[bone]; var ax = Palm(s); var hand = new List<Vector3>(); float tip = 0; for (int i = 0; i < v.Length; i++) if (bw[i].boneIndex0 == bone && bw[i].weight0 > .5f) { hand.Add(v[i] - J); tip = Mathf.Max(tip, Vector3.Dot(v[i] - J, ax)); }
                Vector3 Mid(float a, float b) { var c = Vector3.zero; int n_ = 0; foreach (var q in hand) { float d = tip - Vector3.Dot(q, ax); if (d >= a * k && d < b * k) { c += q; n_++; } } return n_ > 0 ? c / n_ : ax * (tip - (a + b) / 2 * k); } if (hand.Count < 30) return null;
                ax = (Mid(0, .06f) - Mid(.14f, .20f)).normalized; tip = 0; foreach (var q in hand) tip = Mathf.Max(tip, Vector3.Dot(q, ax));
                // the fingers lie side by side: the thin way through them is the way the palm looks, towards the body
                var u = Vector3.ProjectOnPlane(Vector3.right, ax).normalized; var t = Vector3.Cross(ax, u); var mid = Mid(0, .055f); float uu = 0, tt = 0, ut = 0; foreach (var q in hand) { if (tip - Vector3.Dot(q, ax) > .055f * k) continue; var d = q - mid; float x = Vector3.Dot(d, u), y = Vector3.Dot(d, t); uu += x * x; tt += y * y; ut += x * y; }
                float wide = .5f * Mathf.Atan2(2 * ut, uu - tt); var w = u * Mathf.Cos(wide) + t * Mathf.Sin(wide); if (w.z < 0) w = -w; var n = s == 0 ? Vector3.Cross(w, ax) : Vector3.Cross(ax, w); mid = Mid(0, .08f); P[s] = mid + ax * (tip - L - Vector3.Dot(mid, ax)); f.a[s] = ax; f.n[s] = n; f.w[s] = w; f.c[s] = P[s] + n * R;
            }
            Mesh Bend(Mesh from)
            {
                var g = Instantiate(from); g.name = from.name + "Fists"; var p = from.vertices; var nn = from.normals; var b = from.boneWeights; for (int i = 0; i < p.Length; i++)
                {
                    int s = b[i].boneIndex0 == Skeleton.FArmL ? 0 : b[i].boneIndex0 == Skeleton.FArmR ? 1 : -1; if (s < 0 || b[i].weight0 < .5f) continue; var J = m.joints[s == 0 ? Skeleton.FArmL : Skeleton.FArmR]; Vector3 d = p[i] - J - P[s], a = f.a[s], n = f.n[s], w = f.w[s]; float along = Vector3.Dot(d, a), high = Vector3.Dot(d, n), side = Vector3.Dot(d, w), thumb = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.036f, .062f, side / k)) * Mathf.InverseLerp(-.085f, -.05f, along / k); if (along <= 0 && thumb <= 0) continue; float turn = Mathf.Clamp(along / R, 0, 3.5f) * (1 - thumb * .7f), c = Mathf.Cos(turn), q = Mathf.Sin(turn), r = R - high; var to = along <= 0 ? P[s] + a * along + n * high : P[s] + n * R + (a * q - n * c) * r; p[i] = J + to + w * side + (n * .030f - w * .020f) * (thumb * k);
                    float na = Vector3.Dot(nn[i], a), nh = Vector3.Dot(nn[i], n); nn[i] = nn[i] - a * na - n * nh + a * (na * c - nh * q) + n * (nh * c + na * q);
                }
                g.vertices = p; g.normals = nn; g.UploadMeshData(true); return g;
            }
            f.near = Bend(m.near); f.far = m.far == m.near ? f.near : Bend(m.far); return f;
        }

        /// <summary>Puts a gun where it belongs, and the hands on it.</summary>
        void Armed_(Vector3 at, Quaternion hipQ, ref Quaternion chestQ, ref Quaternion headQ, float w, float dt, out Vector3 grip, out Quaternion point)
        {
            var J = Model.joints; var g = Gun; bool two = Long; kickN = Mathf.MoveTowards(kickN, 0, dt * 7); var aim = Quaternion.Euler(aimPitch, 0, 0); float hold_ = two ? 1 : w; chestQ = Quaternion.Slerp(chestQ, Quaternion.Inverse(hipQ) * Quaternion.Euler(aimPitch * .42f + 4 * w, two ? Mathf.Lerp(10, Grips[15], w) : 6, 0), Mathf.Max(w, two ? .5f : 0)); var cw = hipQ * chestQ;
            headQ = Quaternion.Slerp(headQ, Quaternion.Inverse(cw) * Quaternion.Euler(aimPitch * .85f + (two ? Grips[16] : 3), two ? -2 : 0, two ? Grips[17] : -2), w); if (two && w < 1) headQ = Quaternion.Slerp(headQ, Quaternion.Inverse(cw) * Quaternion.Euler(0, 0, 0), .5f * (1 - w));
            var chest = at + hipQ * (J[Skeleton.Chest] - J[Skeleton.Hips]); Vector3 S(int s) => chest + cw * (J[s == 0 ? Skeleton.UArmL : Skeleton.UArmR] - J[Skeleton.Chest]); var neck = (S(0) + S(1)) / 2 + cw * new Vector3(0, .05f * scale, 0); Vector3 pos;
            if (two)
            {
                var butt = new Vector3(g.grip.x, g.grip.y + .035f, g.mesh.bounds.min.z); float bob = Mathf.Clamp01(Mathf.Abs(speed) / 4), ph = phase * Mathf.PI * 2; var low = Quaternion.Euler(G3(6)) * Quaternion.Euler(3 * bob * Mathf.Sin(ph * 2), 4 * bob * Mathf.Sin(ph), 0);
                float gunDy = g.id == "Smg" ? -.036f : g.id == "Shotgun" ? .032f : g.id == "Rifle" ? -.018f : 0f;
                var a1 = S(1) + aim * (G3(0) + Vector3.up * gunDy) * scale - aim * butt; var a0 = neck + cw * (G3(3) + new Vector3(.018f * Mathf.Sin(ph), .014f * Mathf.Sin(ph * 2 + 1), 0) * bob) * scale - low * g.grip; point = Quaternion.Slerp(low, aim, w); pos = Vector3.Lerp(a0, a1, w);
            }
            else { point = aim; pos = neck + aim * G3(9) * scale - aim * g.grip; }
            grip = pos + point * g.grip; point *= Quaternion.Euler(-(two ? 1.6f : 5) * kickN, 0, 0); grip += aim * new Vector3(0, .004f, -.024f) * kickN; pos = grip - point * g.grip;
            Bend(1, S(1), grip, cw, two ? new Vector3(.75f, -.9f, -.25f) : new Vector3(.45f, -1, -.05f), hold_, point * Vector3.left);
            Vector3 other; if (!two) other = grip + point * G3(12); else { float room = ((J[Skeleton.FArmL] - J[Skeleton.UArmL]).magnitude + fist.c[0].magnitude) * .98f; other = default; for (float t = 0; t < .8f; t += .08f) { other = pos + point * Vector3.Lerp(g.fore, g.grip, t); if ((other - S(0)).magnitude < room) break; } }
            Bend(0, S(0), other, cw, two ? new Vector3(-.6f, -1, .05f) : new Vector3(-.5f, -1, -.05f), hold_, point * (two ? new Vector3(.25f, 1, 0) : Vector3.right));
        }
        /// <summary>Turns the forearm round itself until the palm looks along a direction. The upper arm takes a share, or the sleeve would wring at the elbow.</summary>
        void Twist(int side, ref Quaternion U, ref Quaternion F, Vector3 upper, Vector3 fore, Vector3 palm) { var now = Vector3.ProjectOnPlane(F * fist.n[side], fore); var to = Vector3.ProjectOnPlane(palm, fore); if (now.sqrMagnitude < .01f || to.sqrMagnitude < .01f) return; float a = Mathf.Clamp(Vector3.SignedAngle(now, to, fore), -130, 130); F = Quaternion.AngleAxis(a, fore) * F; U = Quaternion.AngleAxis(a * .4f, upper) * U; }
        /// <summary>The weapon in the closed right hand.</summary>
        void InFist(bool arms, Quaternion point)
        {
            var f = b[Skeleton.FArmR]; var palm = transform.InverseTransformPoint(f.TransformPoint(fist.c[1])); var turn = Quaternion.Inverse(transform.rotation) * f.rotation; var hang = turn * (Club ? Quaternion.LookRotation(Vector3.Slerp(fist.w[1], fist.a[1], .16f), -fist.a[1]) : Quaternion.LookRotation(fist.a[1], fist.w[1])); var r = !arms ? hang : Long ? point : Quaternion.Slerp(hang, point, Mathf.Max(aimW, Club ? Mathf.Clamp01(swing * 4) : 0)); gun.localRotation = r; gun.localPosition = palm - r * Gun.grip;
        }
    }
}
