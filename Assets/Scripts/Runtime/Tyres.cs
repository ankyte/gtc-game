using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Four wheels on springs. Each tyre has the grip that the weight on it gives: braking loads the front, a bend loads the outside. Past its limit a tyre slides, squeals, smokes and leaves a mark.</summary>
    public partial class Vehicle
    {
        readonly float[] lift = new float[4], was = new float[4], slide = new float[4]; readonly Vector3[] mark = new Vector3[4]; int gear = 1; float shiftT, squeal, thumpT, scrape, scrapeT; bool locked; AudioSource tyre, road; public float Rpm { get; private set; } = .16f; public int Gear => gear; /// <summary>The angle between where the car points and where it goes.</summary>
        public float SlipAngle { get; private set; } public float Squeal => squeal;
        /// <summary>Share of the top speed at which each gear runs out, and how hard it pulls.</summary>
        static readonly float[] Until = { 0, .21f, .39f, .60f, .82f, 1.12f }, Pull = { .9f, 1.08f, .94f, .80f, .69f, .60f };

        /// <summary>City roads are patched and full of dips. The same place is always equally bad.</summary>
        static float Rough(Vector3 p, float radius)
        {
            float bad = Game.I.world.Under(p) switch { Surface.Asphalt => .55f, Surface.Broken => 1.25f, Surface.Concrete => .75f, Surface.Earth => 1.35f, _ => 1.15f };   // good asphalt is only on the big roads
            float fine = (Mathf.PerlinNoise(p.x * 1.15f + 400, p.z * 1.15f + 400) - .5f) * .030f, wave = (Mathf.PerlinNoise(p.x * .21f + 90, p.z * .21f + 90) - .5f) * .055f, hole = Mathf.InverseLerp(.80f, .90f, Mathf.PerlinNoise(p.x * .47f + 700, p.z * .47f + 700)); return (fine + wave - hole * .055f) * bad * Mathf.Clamp(radius / .3f, .8f, 1.5f);
        }

        /// <summary>Sand and gravel give way: a wheel sinks into a heap, is lifted only a little, and has to work its way through.</summary>
        static float Heap(Vector3 above, float ground) { above.y = ground + 1.2f; return Physics.Raycast(above, Vector3.down, out var h, 1.2f, 1 << Layers.Heap) ? h.point.y - ground : 0; }

        void Tyres(float dt, bool hb, float fs, float tune, float gripUp, float brakeUp, float top)
        {
            const float g = 9.81f, sag = .095f; var up = transform.up; int n = 0, count = pts.Length; float totalW = spec.mass * g, fShare = Mathf.Clamp((rb.centerOfMass.z - zr) / Mathf.Max(zf - zr, .2f), .25f, .75f), loadF = totalW * fShare / Mathf.Max(nFront, 1), loadR = totalW * (1 - fShare) / Mathf.Max(count - nFront, 1), wet = Mathf.Lerp(1, .74f, Game.I.day.Wet), worst = 0; bool on = On; locked = hb && Mathf.Abs(fs) > 1; var flat = rb.linearVelocity; SlipAngle = Mathf.Abs(fs) > 2 ? Mathf.Clamp(Mathf.Atan2(Vector3.Dot(flat, transform.right), Mathf.Abs(fs)) * Mathf.Rad2Deg, -90, 90) * Mathf.Sign(fs) : 0;
            // gearbox: revs follow the wheels, and a change of gear takes the pull away for a moment
            float share = Mathf.Abs(fs) / top; if (shiftT > 0) shiftT -= dt; else if (fs > .5f && gear < 5 && share > Until[gear] * .97f) { gear++; shiftT = .20f; } else if (gear > 1 && share < Until[gear - 1] * .74f) { gear--; shiftT = .09f; } if (fs < -.5f) gear = 1; float lo = Until[gear - 1] * .55f, r = Mathf.Clamp01(Mathf.InverseLerp(lo, Until[gear], share)); Rpm = Mathf.Lerp(Rpm, on ? Mathf.Clamp(.16f + .84f * (gear == 1 ? Mathf.Max(r, Mathf.Abs(throttle) * .34f) : .25f + .75f * r), .16f, 1.04f) : 0, 1 - Mathf.Exp(-(shiftT > 0 ? 14 : 9) * dt));
            float drive = 0; if (on) { if (throttle > 0 && fs >= -.5f) drive = shiftT > 0 ? 0 : spec.accel * tune * throttle * Pull[gear] * Mathf.Clamp01(1.12f - Mathf.Pow(share, 3) * 1.12f); else if (throttle < 0 && fs <= .6f) drive = spec.accel * .6f * throttle * Mathf.Clamp01(1 + fs / 6); }
            float rollCenter = Mathf.Min(.24f, rb.centerOfMass.y * .55f);
            float antiF = count == 4 ? (lift[0] - lift[1]) * loadF * 3.8f : 0, antiR = count == 3 ? (lift[1] - lift[2]) * loadR * 3.5f : (lift[2] - lift[3]) * loadR * 4.2f;
            for (int i = 0; i < count; i++)
            {
                const float rise = .45f, travel = .17f; float wr = radii != null && i < radii.Length ? radii[i] : radius, load = front[i] ? loadF : loadR, cornerMass = load / g;
                var o = transform.TransformPoint(pts[i]) + up * (wr + rise); slide[i] = 0; if (!Physics.Raycast(o, -up, out var hit, rise + wr * 2 + travel, Layers.WorldMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .6f) { lift[i] = Mathf.Lerp(lift[i], -travel * .8f, dt * 12); mark[i] = Vector3.zero; continue; }
                n++; float bump = Mathf.Abs(fs) > .3f || rb.linearVelocity.sqrMagnitude > .1f ? Rough(hit.point, wr) : was[i]; was[i] = Mathf.Lerp(was[i], bump, .5f); float pile = Heap(o, hit.point.y), comp = wr + rise - hit.distance + sag + was[i] + pile * .38f; lift[i] = Mathf.Clamp(comp - sag, -travel, .13f);
                var pv = rb.GetPointVelocity(hit.point); float rate = Vector3.Dot(pv, up), anti = count == 3 ? (i == 1 ? antiR : i == 2 ? -antiR : 0) : (i == 0 ? antiF : i == 1 ? -antiF : i == 2 ? antiR : -antiR);
                float rawSus = load * comp / sag - rate * load * (rate < 0 ? .88f : 1.18f) + anti;
                if (comp > sag + .09f) rawSus += load * (comp - sag - .09f) * 14f - Mathf.Max(0, rate) * load * 1.4f;
                float sus = Mathf.Clamp(rawSus, 0, load * 4.4f); rb.AddForceAtPosition(up * sus, o); if (rate < -1.05f && comp > sag + .035f && thumpT <= 0 && driven) { thumpT = .22f; Game.I.combat.Sound(Sounds.Any("Thump"), hit.point, Mathf.Clamp01(-rate * .3f) * .7f, 18); }
                var fwd = Vector3.ProjectOnPlane(front[i] ? Quaternion.AngleAxis(steerNow, up) * transform.forward : transform.forward, hit.normal).normalized; var side = Vector3.Cross(hit.normal, fwd); float vs = Vector3.Dot(pv, side), vf = Vector3.Dot(pv, fwd), press = Mathf.Lerp(load, sus, .62f), loose = Game.I.world.Under(hit.point) switch { Surface.Earth => .84f, Surface.Verge => .80f, Surface.Broken => .95f, _ => 1 }, most = spec.grip * gripUp * wet * loose * press; if (Mathf.Abs(fs) > 4 && loose < .97f && (transform.position - Game.I.FocusPoint).sqrMagnitude < 60 * 60 && Random.value < dt * Mathf.Min(Mathf.Abs(fs), 14) * (1.3f - loose) * 3.4f) Game.I.combat.RoadDust(hit.point, pv * .22f, Mathf.Clamp01(Mathf.Abs(fs) / 14) * (1.25f - loose) * 3 * (1 - Game.I.day.Wet));
                float lon; if (on) lon = drive != 0 ? drive : throttle < 0 && vf > .6f ? spec.brake * .86f * brakeUp * throttle * (front[i] ? 1.18f : .82f) : throttle > 0 && vf < -.5f ? spec.brake * brakeUp : -Mathf.Clamp(vf * 2, -1, 1) * (.55f + .75f * Rpm); else lon = -Mathf.Clamp(vf * 4, -1, 1) * 5; bool lockd = hb && !front[i]; if (lockd) lon = -Mathf.Clamp(vf * 3, -1, 1) * spec.brake * .8f; if (pile > .03f) lon -= Mathf.Clamp(vf * .8f, -1, 1) * Mathf.Min(1.6f, pile * 6);
                // sideways: grip grows with the angle of the tyre up to about seven degrees, then lets go little by little
                float ang = Mathf.Atan2(Mathf.Abs(vs), Mathf.Abs(vf) + .8f) * Mathf.Rad2Deg, q = ang / 7.5f, curve = q < 1 ? q * (2 - q) : Mathf.Max(.74f, 1 - (q - 1) * .055f); if (lockd) curve = Mathf.Min(curve, .46f); float fl = lon * cornerMass, cap = lockd ? most * .62f : most * 1.04f; fl = Mathf.Clamp(fl, -cap, cap); float room = Mathf.Sqrt(Mathf.Max(most * most * .12f, most * most - fl * fl * .72f)), ls = Mathf.Min(Mathf.Abs(vs) * cornerMass / dt * .5f, room * curve);
                rb.AddForceAtPosition(side * (-Mathf.Sign(vs) * ls) + fwd * fl, hit.point + up * rollCenter);
                float slip = Mathf.Clamp01((q - 1.25f) / 2.4f) * Mathf.Clamp01((Mathf.Abs(vs) - 1.1f) / 2.5f); if (lockd) slip = Mathf.Max(slip, Mathf.Clamp01((Mathf.Abs(vf) - 1.5f) / 5)); if (throttle < 0 && vf > 7 && Mathf.Abs(lon) * cornerMass > most * .97f) slip = Mathf.Max(slip, .45f); if (!front[i] && drive > 0 && gear == 1 && vf < 3.4f && drive * cornerMass > most * .62f) slip = Mathf.Max(slip, .4f); slide[i] = slip; worst = Mathf.Max(worst, slip);
                if (slip > .12f && (transform.position - Game.I.FocusPoint).sqrMagnitude < 90 * 90) { Skids.Stroke(mark[i], hit.point, side, wr * .42f, slip * Mathf.Lerp(1, .25f, Game.I.day.Wet)); if (slip > .3f && Random.value < dt * 26 * slip) Game.I.combat.TyreSmoke(hit.point, pv * .12f, slip, Game.I.day.Wet > .4f); mark[i] = hit.point; } else mark[i] = Vector3.zero;
            }
            thumpT -= dt; squeal = Mathf.MoveTowards(squeal, worst, dt * (worst > squeal ? 7 : 4)); rb.AddTorque(Vector3.Cross(up, Vector3.up) * (n > 1 ? 8.5f : 14), ForceMode.Acceleration);
            grounded = n > 1; if (grounded) rb.AddForce(-up * spec.mass * Mathf.Abs(fs) * .05f - rb.linearVelocity * (spec.mass * .0009f * rb.linearVelocity.magnitude));
        }

        // ---- what the driver hears besides the engine
        void Noise(bool play, float dt)
        {
            if (!driven) { Hush(); return; } if (!tyre) { AudioSource S(AudioClip c) { var s = gameObject.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.playOnAwake = false; s.spatialBlend = .4f; s.minDistance = 5; s.volume = 0; return s; } tyre = S(Sounds.Any("Skid")); road = S(Synth.Road); }
            if (!road.isPlaying) { road.Play(); tyre.Play(); tyre.time = Random.value; } float s = rb.linearVelocity.magnitude, wet = Game.I.day.Wet, sq = spec.twoWheel ? Mathf.Clamp01((Mathf.Abs(Slide) - 7) / 18) * Mathf.Clamp01(s / 6) : squeal; tyre.volume = Mathf.Lerp(tyre.volume, play && grounded ? sq * Mathf.Lerp(.75f, .16f, wet) * Prefs.Effects : 0, dt * 14); tyre.pitch = Mathf.Lerp(tyre.pitch, .86f + .22f * Mathf.Clamp01(s / 22) + .08f * sq, dt * 6);
            road.volume = Mathf.Lerp(road.volume, play ? Mathf.Clamp01(s / 30) * (grounded ? .42f + wet * .25f : .12f) * Prefs.Effects : 0, dt * 6); road.pitch = .7f + s * .028f + wet * .15f;
        }
        void Hush() { if (tyre) { tyre.Stop(); road.Stop(); tyre.volume = road.volume = 0; } }

        /// <summary>Bodywork dragging along a wall or another car.</summary>
        void OnCollisionStay(Collision c)
        {
            if (c.contactCount == 0 || Time.time < scrapeT || spec.twoWheel && !fallen || c.gameObject.layer is Layers.Player or Layers.People or Layers.Fighter or Layers.Debris) return; var k = c.GetContact(0); if (Mathf.Abs(k.normal.y) > .75f && !fallen && transform.up.y > .5f) return; float v = Vector3.ProjectOnPlane(c.relativeVelocity, k.normal).magnitude; if (v < 2.4f) return; scrapeT = Time.time + .07f; var g = Game.I; if ((k.point - g.FocusPoint).sqrMagnitude > 60 * 60) return;
            g.combat.Sparks(k.point, rb.linearVelocity * .35f + k.normal * 1.2f, Mathf.Clamp((int)(v * .5f), 1, 5)); if (Time.time > scrape) { scrape = Time.time + .55f; g.combat.Sound(Sounds.Any("Scrape"), k.point, Mathf.Clamp01(v / 14) * .6f, 40); } if (driven) g.cam.Shake(Mathf.Clamp01(v / 40) * .05f);
        }
    }

    /// <summary>Black lines that tyres leave on the road: one mesh, the oldest pieces are used again.</summary>
    public class Skids : MonoBehaviour
    {
        const int N = 1400; static Skids me; Mesh m; readonly Vector3[] v = new Vector3[N * 4]; readonly Color32[] c = new Color32[N * 4]; int at; bool dirty; RenderParams rp;
        static Skids Get() { if (me) return me; me = new GameObject("Skids").AddComponent<Skids>(); var s = me; s.m = new Mesh { name = "Skids", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; s.m.MarkDynamic(); var uv = new Vector2[N * 4]; var t = new int[N * 6]; for (int i = 0; i < N; i++) { int k = i * 4, j = i * 6; uv[k] = new Vector2(.5f, .1f); uv[k + 1] = new Vector2(.5f, .9f); uv[k + 2] = new Vector2(.5f, .9f); uv[k + 3] = new Vector2(.5f, .1f); t[j] = k; t[j + 1] = k + 1; t[j + 2] = k + 2; t[j + 3] = k; t[j + 4] = k + 2; t[j + 5] = k + 3; } s.m.vertices = s.v; s.m.colors32 = s.c; s.m.uv = uv; s.m.triangles = t; s.m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); s.rp = new RenderParams(Game.I.world.smoke) { worldBounds = s.m.bounds, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off }; return s; }
        public static void Stroke(Vector3 a, Vector3 b, Vector3 side, float half, float dark)
        {
            if (a == Vector3.zero || (b - a).sqrMagnitude is < .0004f or > 9) return; var s = Get(); int k = s.at * 4; s.at = (s.at + 1) % N; var up = Vector3.up * .016f; side *= Mathf.Max(half, .06f); var dir = (b - a).normalized * .02f; s.v[k] = a - side + up - dir; s.v[k + 1] = a + side + up - dir; s.v[k + 2] = b + side + up; s.v[k + 3] = b - side + up; var col = new Color32(14, 13, 12, (byte)(Mathf.Clamp01(dark) * 165)); for (int i = 0; i < 4; i++) s.c[k + i] = col; s.dirty = true;
        }
        void LateUpdate() { if (dirty) { dirty = false; m.vertices = v; m.colors32 = c; } if (Game.I && Game.I.world) Graphics.RenderMesh(rp, m, 0, Matrix4x4.identity); }
    }
}
