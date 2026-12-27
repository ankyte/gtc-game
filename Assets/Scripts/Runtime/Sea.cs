using System.Collections;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Where the land ends. Distances are measured from the sea wall, more than zero on the water's side.</summary>
    public static class Shore
    {
        public const float Level = -1.4f, Rocks = 5.6f, Far = 330;
        public static bool Stage;   // the tests film on a floor far out where the sea would be
        public static float Dist(Vector2 p, out Vector2 on, out Vector2 outward)
        {
            if (Stage && p.x < -1800) { on = p; outward = Vector2.left; return -99; }
            var R = Game.I.world.region; float best = 1e9f; on = p; outward = Vector2.up; for (int i = 0; i < R.Length; i++) { var a = R[i]; var d = R[(i + 1) % R.Length] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(.001f, d.sqrMagnitude)); var q = a + d * t; float m = (p - q).sqrMagnitude; if (m < best) { best = m; on = q; outward = new Vector2(d.y, -d.x).normalized; } }
            bool land = Game.I.world.Inside(p); if (Game.I.world.Inside(on + outward * .6f)) outward = -outward; return Mathf.Sqrt(best) * (land ? -1 : 1);
        }
        /// <summary>The height of the water here and now: the same swell as in Sea.shader.</summary>
        public static float Water(Vector3 p, float d)
        {
            float t = Time.time % 3600, over = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, 1, Game.I.day.Cloud)), h = Mathf.Sin(p.x * .21f + p.z * .11f + t * 1.05f) * .5f + Mathf.Sin(p.x * -.13f + p.z * .27f + t * 1.25f + 1) * .32f + Mathf.Sin(p.x * .34f - p.z * .22f + t * 1.6f + 2) * .18f; float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
            return Level + h * Mathf.Lerp(.10f, .34f, S(4, 60, d)) * (1 + over * .9f) * S(260, 120, d) + Mathf.Sin(d * .33f + t * 1.1f) * .10f * S(40, 8, d);
        }
        /// <summary>The slope of rock below the wall, then sand going down.</summary>
        public static float Bed(float d) => d < 9 ? .2f - .4f * d : d < 45 ? Mathf.Lerp(-3.4f, -7, (d - 9) / 36) : d < 140 ? Mathf.Lerp(-7, -11, (d - 45) / 95) : -11;
    }

    /// <summary>The sea floor, and what the world looks and sounds like from below the surface.</summary>
    public class SeaBed : MonoBehaviour
    {
        public static float Under { get; private set; } public static float Depth { get; private set; } MeshRenderer bed; AudioSource under, waves; static readonly float[] Rings = { 4.5f, 7, 10, 15, 22, 32, 45, 70, 100, 140, 220, 420 };
        void Start()
        {
            var R = Game.I.world.region; var c = Vector2.zero; foreach (var q in R) c += q / R.Length;
            // subdivide perimeter finely (~8 m) to match the coastal concrete apron with zero corner gaps/seams
            var peri = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < R.Length; i++)
            {
                var a = R[i]; var b = R[(i + 1) % R.Length]; int segs = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 8f));
                for (int k = 0; k < segs; k++) peri.Add(Vector2.Lerp(a, b, k / (float)segs));
            }
            int N = peri.Count; var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var n = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            foreach (float r in Rings) for (int i = 0; i < N; i++)
            {
                var e0 = (peri[i] - peri[(i + N - 1) % N]).normalized; var e1 = (peri[(i + 1) % N] - peri[i]).normalized;
                var n0 = new Vector2(e0.y, -e0.x); var n1 = new Vector2(e1.y, -e1.x);
                var o = (n0 + n1); o = o.sqrMagnitude > .01f ? o.normalized : n0;
                if (Vector2.Dot(o, peri[i] - c) < 0) o = -o;
                var p = peri[i] + (r < 60 ? o * r : o * 60 + (peri[i] - c).normalized * (r - 60));
                float y0 = Shore.Bed(r) - (r < 6 ? .35f : r < 9 ? .15f : 0) + (Mathf.PerlinNoise(p.x * .07f, p.y * .07f) - .5f) * (r > 9 ? .45f : .12f);
                v.Add(new Vector3(p.x, y0, p.y)); uv.Add(p / 6); n.Add(Vector3.up);
            }
            for (int r = 0; r + 1 < Rings.Length; r++) for (int i = 0; i < N; i++) { int a = r * N + i, b = r * N + (i + 1) % N, d = a + N, e = b + N; bool up = Vector3.Cross(v[d] - v[a], v[b] - v[a]).y > 0; t.AddRange(up ? new[] { a, d, b, b, d, e } : new[] { a, b, d, b, e, d }); }
            var m = new Mesh { name = "SeaBed", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); var g = new GameObject("SeaBed"); g.transform.parent = transform; g.AddComponent<MeshFilter>().sharedMesh = m; bed = g.AddComponent<MeshRenderer>(); bed.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // clean sandy seabed material (explicitly disables GTC_STREET so no grass/rubble/puddles render underwater)
            Material sand = null; foreach (var q in Game.I.world.cells) if (q.groundMats != null) foreach (var w in q.groundMats) if (w.name.Contains("Dirt")) sand = w;
            if (sand) { sand = new Material(sand) { name = "SeaBedSand" }; sand.DisableKeyword("GTC_STREET"); sand.DisableKeyword("GTC_WALL"); sand.DisableKeyword("GTC_CUT"); sand.SetFloat("_ClearCoatMask", 0); sand.SetColor("_BaseColor", new Color(.52f, .48f, .38f)); sand.SetFloat("_Smoothness", .12f); bed.sharedMaterial = sand; }
            bed.enabled = false;
            AudioSource S(string clip) { var s = gameObject.AddComponent<AudioSource>(); s.clip = Resources.Load<AudioClip>("Audio/" + clip); s.loop = true; s.volume = 0; s.spatialBlend = 0; s.playOnAwake = false; if (s.clip) { s.time = Random.value * s.clip.length * .8f; s.Play(); } return s; } under = S("Under"); waves = S("Waves");
        }
        float scan, near = 99, ambBubbleT;
        void LateUpdate()
        {
            var g = Game.I; if (!g || !g.cam || !g.day) return; var c = g.cam.transform.position; float dt = Time.unscaledDeltaTime; if ((scan -= dt) <= 0) { scan = .3f; near = Shore.Dist(c.XZ(), out _, out _); } bool room = g.home.Shown;
            float d = c.y < 1.5f && !room ? Shore.Dist(c.XZ(), out _, out _) : -9; float wl = d > 2 ? Shore.Water(c, d) : Shore.Level; bool below = d > 3 && c.y < wl; Under = below ? 1 : 0; Depth = below ? Mathf.Max(0, wl - c.y) : 0; bed.enabled = below || (d > 3 && c.y < wl + 2.5f); Shader.SetGlobalFloat("_GtcUnder", Under); Shader.SetGlobalFloat("_GtcUnderDepth", Depth); float k = 1 - Mathf.Exp(-dt * 6), open = room || g.state == GameState.Paused ? 0 : 1;
            if (below && g.Playing && (ambBubbleT -= Time.deltaTime) <= 0) { ambBubbleT = .28f; g.combat.Bubbles(c + g.cam.transform.forward * Random.Range(2f, 5.5f) + Random.insideUnitSphere * 1.8f + Vector3.down * .6f, 2); }
            under.volume = Mathf.Lerp(under.volume, below ? .8f * Prefs.City : 0, k); waves.volume = Mathf.Lerp(waves.volume, below ? .03f : open * .55f * Mathf.Clamp01(1 - (Mathf.Abs(near) - 6) / 65) * Mathf.Clamp01(1.3f - c.y / 60) * Prefs.City, k * .4f);
        }
    }

    /// <summary>Swimming: over the wall with a dive, strokes at the surface, down below for as long as the breath lasts, and back up over the rocks.</summary>
    public partial class Player
    {
        public bool Swimming { get; private set; } public float Breath { get; private set; } = 1; public bool Below => Swimming && depth > .9f; public float SubDepth => Swimming ? depth : 0; float depth, sink, strokeT, foamT, choke, rigY, diveHold; Vector3 swim; string how = ""; float wetT;
        /// <summary>The hands are full, the feet are not on the ground: no weapons, no doors.</summary>
        public bool Afloat => Swimming || Gliding;

        /// <summary>What can be done at the edge of the land.</summary>
        (string, System.Action)? AtShore()
        {
            if (vehicle || transform.position.y > 3 || Game.I.home.Inside) return null; float d = Shore.Dist(transform.position.XZ(), out var on, out var outw); if (d < -2.4f || d > 1) return null;
            var o = outw.X0Z(); if (Physics.SphereCast(transform.position + Vector3.up * 1.35f, .28f, o, out _, 3.2f, Layers.WorldMask | 1 << Layers.Prop)) return null;
            return ("Jump into the sea", () => Begin(DiveIn(on, outw)));
        }
        IEnumerator DiveIn(Vector2 on, Vector2 outw)
        {
            // run up, vault cleanly over the 0.95 m parapet, clear the tetrapods, and enter open water
            var o = outw.X0Z(); cc.enabled = false; rig.speed = 0; rig.feet = false; Unpack(); var p = transform.position; float d = Shore.Dist(p.XZ(), out _, out _); var r0 = transform.rotation; rig.Play("Dive", .95f, .10f, .74f, false, true, .16f); float run = 0; while (rig.Act == "Dive" && rig.ActAt < .40f && run < 1)
            {   // the run-up and upward push onto the wall
                float dt = Time.deltaTime; run += dt; transform.rotation = Quaternion.Slerp(r0, Quaternion.LookRotation(o), Mathf.SmoothStep(0, 1, run / .22f)); d = Shore.Dist(p.XZ(), out _, out _); if (d < -.65f) p += o * (Mathf.Lerp(2.2f, 4.2f, run * 3) * dt); p.y = Mathf.MoveTowards(p.y, .55f, dt * 1.8f); transform.position = p; yield return null;
            }
            face = o; transform.rotation = Quaternion.LookRotation(o); Game.I.combat.Sound(Sounds.Any("Cloth"), p, .5f, 15); au.PlayOneShot(Sounds.Step(p), 1); Game.I.cam.Dip(.05f);
            // ensure vault arc clears parapet (0.95 m at d=-0.25) and outer tetrapods (d <= 6.5 m)
            p.y = Mathf.Max(p.y, .85f); var v = o * 8.1f + Vector3.up * 6.0f;
            for (float t = 0; t < 2.6f; t += Time.deltaTime)
            {
                v.y -= 13 * Time.deltaTime; p += v * Time.deltaTime; d = Shore.Dist(p.XZ(), out _, out _);
                if (d < 1.0f) p.y = Mathf.Max(p.y, 1.08f);
                else if (d < Shore.Rocks) p.y = Mathf.Max(p.y, .25f - .34f * d + 1.1f);
                transform.position = p;
                if (d >= Shore.Rocks && p.y < Shore.Water(p, d) - .12f) break;
                yield return null;
            }
            IntoWater(new Vector3(o.x * 4.4f, -4.6f, o.z * 4.4f)); glide = .55f;
        }
        float glide; bool deep; /// <summary>deep: the player asked to go under, so looking down steers down. Otherwise one simply comes up again.</summary>
        /// <summary>From the air, off the wall, or thrown in.</summary>
        public void IntoWater(Vector3 vel)
        {
            var g = Game.I; if (rig.Limp) rig.Whole(); else if (rig.Act != "Dive") rig.StopAct(.3f); rising = false; stun = 0; Swimming = true; deep = false; glide = 0; diveHold = 0; Unpack(); rig.feet = false; inSea = 0; Breath = 1; depth = .5f; sink = Mathf.Max(0, -vel.y); swim = vel.XZ().X0Z(); cc.enabled = false; vy = 0; spd = 0; aiming = rig.aiming = false; how = ""; rigY = -.9f; var p = transform.position; float d = Shore.Dist(p.XZ(), out var on, out var outw); bool overWater = d >= Shore.Rocks - .5f; if (d < Shore.Rocks) { p = (on + outw * Shore.Rocks).X0Z(); d = Shore.Rocks; } p.y = Shore.Water(p, d); transform.position = p; if (overWater) g.combat.Splash(p, Mathf.Clamp(vel.magnitude * .14f, .5f, 1.6f)); g.cam.Dip(.12f); if (!seenSea) { seenSea = true; g.hud.Toast($"{GameInput.Name(Act.Fwd)} to swim, {GameInput.Name(Act.Run)} faster, {GameInput.Name(Act.Dive)} to dive"); }
        }
        bool seenSea; float inSea, crawlX, kickT;

        void Swim(Game g, float dt)
        {
            candidate = null; prompt = ""; var p = transform.position; float d = Shore.Dist(p.XZ(), out var on, out var outw), top = Shore.Water(p, d), bed = Shore.Bed(d) + .55f; var inp = g.Playing ? GameInput.Move : Vector2.zero; var cam = g.cam.transform; var f = cam.forward; var flat = f.XZ().X0Z().normalized; var r = Vector3.Cross(Vector3.up, flat); bool fast = GameInput.Sprint, down_ = g.Playing && GameInput.Dive, up = g.Playing && GameInput.JumpHeld;
            var want = flat * inp.y + r * inp.x; float mag = Mathf.Clamp01(want.magnitude), pace = mag * (fast ? 2.4f : 1.35f) * (Below ? 1.1f : 1); swim = Vector3.MoveTowards(swim, want.normalized * pace, dt * (glide > 0 ? .8f : pace > swim.magnitude ? 2.2f : 1.3f)); glide -= dt; if (down_) { deep = true; diveHold = .65f; } else if (up) { deep = false; diveHold = 0; } else if ((diveHold -= dt) <= 0 && !Below && depth < .5f) deep = false;
            // up and down: the dive key, the jump key, or simply the way one looks while already below
            float rise = glide > 0 ? .1f : (down_ || diveHold > 0) ? 1.35f : up ? -1.8f : Below && deep ? -f.y * inp.y * pace * .85f - (mag < .1f ? .22f : 0) : -1.3f; sink = Mathf.MoveTowards(sink, rise, dt * 6); depth = Mathf.Clamp(depth + sink * dt, 0, Mathf.Max(0, top - bed)); if (!Below && !down_ && diveHold <= 0 && depth > 0 && sink <= 0) depth = Mathf.MoveTowards(depth, 0, dt * .6f);
            p += swim * dt; float d2 = Shore.Dist(p.XZ(), out on, out outw); if (d2 < Shore.Rocks) { p = (on + outw * Shore.Rocks).X0Z(p.y); d2 = Shore.Rocks; } if (d2 > Shore.Far) { p = (on + (p.XZ() - on).normalized * Shore.Far).X0Z(p.y); if (Time.time > wetT) { wetT = Time.time + 9; g.hud.Toast("Aage sirf samundar hai, bhidu. Wapas chal"); } } p.y = Mathf.MoveTowards(transform.position.y, Shore.Water(p, d2) - depth, dt * 6); transform.position = p; spd = swim.magnitude;
            if (swim.sqrMagnitude > .05f) { var f0 = face; face = Vector3.Slerp(face, swim.normalized, 1 - Mathf.Exp(-2.8f * dt)); roll_ = Mathf.Lerp(roll_, Mathf.Clamp(Vector3.SignedAngle(f0, face, Vector3.up) / Mathf.Max(dt, .001f) * .22f, -24, 24), dt * 4); } else roll_ = Mathf.Lerp(roll_, 0, dt * 4); face.y = 0; bool go = spd > .45f; float tip = Below ? Mathf.Clamp(sink * 24, -48, 48) : 0; transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face) * Quaternion.Euler(glide > 0 ? Mathf.Clamp(sink * 9, -10, 40) : go ? tip : 0, 0, -roll_), 1 - Mathf.Exp(-5 * dt)); // front crawl at the surface, long strokes below, treading water when there is nowhere to go
            string clip = Below ? "Swim" : go ? "Crawl" : "Tread"; if (glide > 0) clip = "Dive"; else if (clip != how) { bool first = how == "" || how == "Dive"; how = clip; rig.Play(clip, 1, clip == "Swim" ? .1f : clip == "Crawl" ? .9f : 0, 1e9f, false, false, first ? .7f : .5f); } float lie = clip switch { "Swim" => -.64f, "Crawl" => -1.0f, "Dive" => -.95f, _ => -1.32f }; rigY = Mathf.Lerp(rigY, lie, 1 - Mathf.Exp(-4.5f * dt)); rig.transform.localPosition = Vector3.up * rigY; if (clip != "Dive") rig.Rate(clip == "Swim" ? Mathf.Lerp(.6f, fast ? 1.6f : 1.1f, Mathf.Clamp01(spd / 1.5f)) : clip == "Crawl" ? Mathf.Lerp(.7f, 1.42f, Mathf.InverseLerp(.5f, 2.4f, spd)) : 1); rig.speed = 0;
            // breath
            if (Below) { Breath = Mathf.Max(0, Breath - dt / 32); if (Breath <= 0 && (choke -= dt) <= 0) { choke = 1; Hurt(11, Vector3.zero); g.combat.Sound(Sounds.Any("Bubbles"), p, .7f, 20); } } else { if (Breath < .45f) g.combat.Sound(Sounds.Any("Gasp"), p, .8f, 20); Breath = Breath < .45f ? .46f : Mathf.Min(1, Breath + dt / 4); } if (!Swimming) return;
            if ((strokeT -= dt * Mathf.Lerp(.4f, fast ? 1.6f : 1, Mathf.Clamp01(spd))) <= 0) { strokeT = 1.05f; if (Below) { if (Random.value < .35f) g.combat.Sound(Sounds.Any("Bubbles"), p, .35f, 14); g.combat.Bubbles(p + face * .5f, 5); } else { g.combat.Sound(Sounds.Any("Stroke"), p, .2f + .35f * Mathf.Clamp01(spd / 2), 22); } }
            if (clip == "Crawl") { float x = Mathf.Repeat(rig.ActAt, 1), y = crawlX; crawlX = x; bool Past(float m) => (y < m && x >= m && x - y < .5f) || (y > x && (m > y || m <= x)); for (int i = 0; i < 2; i++) if (Past(i == 0 ? .985f : .485f)) { var hand = rig.Hand(i).position; hand.y = Shore.Water(hand, d2) + .02f; g.combat.Foam(hand, .55f); g.combat.Drop(hand + Vector3.up * .05f); } if ((kickT -= dt * (fast ? 1.6f : 1)) <= 0) { kickT = .17f; var toes = p - transform.forward * .95f; g.combat.Foam(toes + Vector3.Cross(Vector3.up, face) * Random.Range(-.16f, .16f), .42f + spd * .12f); if (fast) g.combat.Drop(toes + Vector3.up * .1f); } }
            if (!Below && go && (foamT -= dt) <= 0) { foamT = .13f; g.combat.Foam(p - face * .5f, .34f + spd * .1f); }
            inSea += dt; if (d2 < Shore.Rocks + 2.2f && depth < 1 && inSea > 1.4f) { prompt = "E   Climb out"; candidate = null; if (g.Playing && GameInput.Use) Begin(ClimbOut(on, outw)); }
        }
        IEnumerator ClimbOut(Vector2 on, Vector2 outw)
        {
            Swimming = false; var o = -outw.X0Z(); face = o; transform.rotation = Quaternion.LookRotation(o); var g = Game.I; float d0 = Shore.Dist(transform.position.XZ(), out _, out _); rig.Shift(transform, transform.position.XZ().X0Z(Mathf.Max(.2f - .4f * d0 - .35f, transform.position.y + rigY)), Quaternion.LookRotation(o)); rigY = 0; var a = transform.position; rig.StopAct(.45f); rig.speed = 1.1f; g.combat.Sound(Sounds.Any("Stroke"), a, .6f, 20); g.combat.Foam(a, .9f); how = "";
            // up the slope of rock on foot, a hand on the wall, over it, and down on the pavement
            var foot = (on + outw * 1.1f).X0Z(); for (float t = 0; t < 1; t += Time.deltaTime / 2.1f) { float k = Mathf.SmoothStep(0, 1, t); var p = Vector3.Lerp(a, foot, k); float dd = Shore.Dist(p.XZ(), out _, out _); p.y = Mathf.Max(Mathf.Lerp(a.y, .2f - .4f * dd, Mathf.Clamp01(k * 2.2f)), .2f - .4f * dd - .7f * (1 - k)); transform.position = p; rig.speed = 1.5f; Footfall(); yield return null; }
            var b = transform.position; var c = (on - outw * 1.0f).X0Z(.05f); rig.Play("JumpRun", 1.1f, .18f, .8f, false, true, .12f); g.combat.Sound(Sounds.Any("Cloth"), b, .5f, 15); for (float t = 0; t < 1; t += Time.deltaTime / .62f) { transform.position = Vector3.Lerp(b, c, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.05f); yield return null; }
            transform.position = c; rig.StopAct(.2f); rig.speed = 0; spd = 0; cc.enabled = true; vy = 0; Breath = 1; wet = 1; au.PlayOneShot(Sounds.Step(c));
        }
        float wet, roll_; /// <summary>Water runs off for a while after a swim.</summary>
        void Drip(float dt) { if (wet <= 0) return; wet -= dt / 9; if (Random.value < dt * 13 * wet) Game.I.combat.Drop(rig.Hip + Random.insideUnitSphere * .35f); }
        void OutOfWater() { Swimming = false; how = ""; depth = sink = rigY = 0; }
    }
}
