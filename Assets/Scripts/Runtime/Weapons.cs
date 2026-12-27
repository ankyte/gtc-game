using System;
using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>What each weapon does. Prices are for Bhangaar and Sons, the arms dealer.</summary>
    public class Gun
    {
        public string id, label; public float damage, rate, range, spread, kick, loud; public int clip, pellets = 1, price, pack, packPrice; public bool auto, melee, two;
        public static readonly Gun[] All =
        {
            new() { id = "Fists", label = "Fists", damage = 14, rate = 2.2f, range = 1.7f, melee = true },
            new() { id = "Bat", label = "Cricket bat", damage = 34, rate = 1.6f, range = 2.1f, melee = true, price = 150 },
            new() { id = "Pistol", label = "Pistol", damage = 26, rate = 4.5f, range = 70, spread = .7f, kick = .9f, loud = 60, clip = 12, price = 500, pack = 36, packPrice = 90 },
            new() { id = "Smg", label = "SMG", damage = 17, rate = 12, range = 60, spread = 1.7f, kick = .55f, loud = 65, clip = 30, auto = true, two = true, price = 1500, pack = 90, packPrice = 180 },
            new() { id = "Shotgun", label = "Shotgun", damage = 13, rate = 1.25f, range = 32, spread = 4.2f, kick = 2.8f, loud = 75, clip = 6, pellets = 9, two = true, price = 2200, pack = 18, packPrice = 180 },
            new() { id = "Rifle", label = "Rifle", damage = 32, rate = 8.5f, range = 120, spread = .8f, kick = .85f, loud = 85, clip = 30, auto = true, two = true, price = 4000, pack = 60, packPrice = 260 },
            new() { id = "Lathi", label = "Lathi", damage = 12, rate = 1.2f, range = 1.9f, melee = true },
        };
        public static Gun Of(string id) => Array.Find(All, g => g.id == id); public static int Index(string id) => Array.FindIndex(All, g => g.id == id); public const int Own = 6;   // the lathi is only for the police
    }

    /// <summary>Shots, blows, blasts and their effects, for everyone in the game.</summary>
    public class Combat : MonoBehaviour
    {
        const int Hit = 1 << Layers.World | 1 << Layers.Vehicle | 1 << Layers.Prop | 1 << Layers.People | 1 << Layers.Fighter | 1 << Layers.Player; public float hitMark, killMark; public int shots;
        ParticleSystem sparks, smoke, fire, chips; readonly List<(LineRenderer l, float t)> tracers = new(); readonly Stack<LineRenderer> spare = new(); Light flash, blast; float flashT, blastT, hitstopT, lastCrash; AudioSource subBlast; readonly RaycastHit[] hits = new RaycastHit[12];

        void Awake()
        {
            sparks = Make("Sparks", Game.I.world.fx, .25f, 1.2f, 300); chips = Make("Chips", Game.I.world.smoke, .5f, .9f, 300); smoke = Make("SmokeFx", Game.I.world.smoke, 2.6f, -.05f, 500); fire = Make("Fire", Game.I.world.fx, .55f, -.25f, 500);
            Light L(string n, float r) { var g = new GameObject(n); g.transform.parent = transform; var l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = r; l.color = new Color(1, .72f, .35f); l.enabled = false; return l; }
            Sounds.Ready(); _ = Synth.Reload; _ = Synth.Sting; _ = Synth.Fanfare; _ = Synth.Crash; _ = Synth.Smash; _ = Synth.Punch; _ = Synth.Ricochet; _ = Synth.Boom;   // made now, so that the first shot does not stutter
            flash = L("Flash", 9); blast = L("Blast", 34);
            var sb = new GameObject("SubBlast"); sb.transform.parent = transform; subBlast = sb.AddComponent<AudioSource>(); subBlast.playOnAwake = false; subBlast.spatialBlend = .65f; subBlast.dopplerLevel = 0; Sounds.Rolloff(subBlast, 12, 160, 4); var slp = sb.AddComponent<AudioLowPassFilter>(); slp.cutoffFrequency = 260f;
        }
        ParticleSystem Make(string n, Material m, float life, float gravity, int max)
        {
            var g = new GameObject(n); g.transform.parent = transform; var p = g.AddComponent<ParticleSystem>(); p.Stop(); var a = p.main; a.loop = false; a.playOnAwake = false; a.startLifetime = life; a.gravityModifier = gravity; a.maxParticles = max; a.simulationSpace = ParticleSystemSimulationSpace.World; var e = p.emission; e.enabled = false; var s = p.shape; s.enabled = false;
            var c = p.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.75f, .35f), new GradientAlphaKey(0, 1) }); c.color = gr; var z = p.sizeOverLifetime; z.enabled = life > .4f; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, life > 1 ? 1.9f : 1.1f));
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (n == "Sparks") { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .035f; r.lengthScale = 1; } p.Play(); return p;
        }
        static void Emit(ParticleSystem p, Vector3 at, Vector3 vel, float size, Color c, float life = 0) { var e = new ParticleSystem.EmitParams { position = at, velocity = vel, startSize = size, startColor = c, rotation = UnityEngine.Random.value * 360 }; if (life > 0) e.startLifetime = life; p.Emit(e, 1); }
        /// <summary>White rubber smoke, or spray on a wet road.</summary>
        /// <summary>What wheels stir up on earth and on the sandy sides of a road.</summary>
        public void RoadDust(Vector3 p, Vector3 vel, float k) { if (k > .05f) Emit(smoke, p + Vector3.up * .15f + UnityEngine.Random.insideUnitSphere * .15f, vel + Vector3.up * .45f + UnityEngine.Random.insideUnitSphere * .5f, UnityEngine.Random.Range(.7f, 1.5f) * (.6f + k), new Color(.70f, .60f, .47f, .05f + .11f * Mathf.Min(1, k)), 1.9f); }
        public void TyreSmoke(Vector3 p, Vector3 vel, float k, bool wet) => Emit(smoke, p + Vector3.up * .12f, vel + Vector3.up * .5f + UnityEngine.Random.insideUnitSphere * .5f, UnityEngine.Random.Range(.5f, 1.1f) * (.6f + k), wet ? new Color(.8f, .85f, .9f, .16f) : new Color(.86f, .85f, .83f, .1f + .16f * k), wet ? .7f : 1.7f);
        // ---- water
        public void Foam(Vector3 p, float k) { for (int i = 0; i < 3; i++) Emit(smoke, p + new Vector3(UnityEngine.Random.Range(-.25f, .25f), .04f, UnityEngine.Random.Range(-.25f, .25f)), new Vector3(0, .12f, 0), .22f + k * .45f, new Color(.94f, .97f, .98f, .13f), .8f); for (int i = 0; i < 2; i++) Drop(p + UnityEngine.Random.insideUnitSphere * .2f, 1.6f * k); }
        public void Drop(Vector3 p, float up = 0) => Emit(chips, p, UnityEngine.Random.insideUnitSphere * .5f + Vector3.up * (up + UnityEngine.Random.value * up), UnityEngine.Random.Range(.025f, .05f), new Color(.85f, .93f, .96f, .75f), .6f);
        public void Bubbles(Vector3 p, int n) { for (int i = 0; i < n; i++) Emit(smoke, p + UnityEngine.Random.insideUnitSphere * .22f, Vector3.up * UnityEngine.Random.Range(.8f, 1.7f), UnityEngine.Random.Range(.04f, .13f), new Color(.85f, .97f, 1, .55f), 1.5f); }
        public void Splash(Vector3 p, float k) { Sound(Sounds.Any("Splash"), p, Mathf.Clamp01(.4f + k * .45f), 90); int n = (int)(34 * k); for (int i = 0; i < n; i++) { var o = UnityEngine.Random.insideUnitCircle; Emit(chips, p + new Vector3(o.x, 0, o.y) * .4f, new Vector3(o.x * 2.6f, UnityEngine.Random.Range(2.4f, 6) * Mathf.Sqrt(k), o.y * 2.6f), UnityEngine.Random.Range(.04f, .12f), new Color(.88f, .95f, .98f, .85f), 1.1f); } for (int i = 0; i < n / 2; i++) { var o = UnityEngine.Random.insideUnitCircle * k; Emit(smoke, p + new Vector3(o.x, .1f, o.y), new Vector3(o.x * 1.6f, UnityEngine.Random.Range(.4f, 1.8f), o.y * 1.6f), UnityEngine.Random.Range(.5f, 1.2f) * k, new Color(.94f, .97f, .98f, .2f), .9f); } }
        public void Sparks(Vector3 p, Vector3 vel, int n) { for (int i = 0; i < n; i++) Emit(sparks, p, vel + UnityEngine.Random.insideUnitSphere * 1.6f + Vector3.up * .8f, .045f, new Color(1, .74f, .36f), UnityEngine.Random.Range(.2f, .45f)); }
        public void Smoke(Vector3 p, float size, float dark) => Emit(smoke, p, Vector3.up * 1.3f + UnityEngine.Random.insideUnitSphere * .5f, size, new Color(1 - dark, 1 - dark, 1 - dark, .4f));
        public void Flame(Vector3 p, float size) { Emit(fire, p + UnityEngine.Random.insideUnitSphere * .35f, Vector3.up * 1.8f, size, new Color(1, UnityEngine.Random.Range(.35f, .62f), .12f, .85f)); if (UnityEngine.Random.value < .4f) Smoke(p + Vector3.up * .6f, size * 1.3f, .85f); }

        /// <summary>Fires one round. The bullet leaves from the eye line, the tracer from the muzzle. The shooter is a Fighter, or null for the player.</summary>
        public void Shoot(Gun g, Vector3 from, Vector3 dir, Vector3 muzzle, Fighter by, float extra, float scale = 1)
        {
            shots++; for (int i = 0; i < g.pellets; i++)
            {
                float s = (g.spread + extra) * Mathf.Deg2Rad; var q = UnityEngine.Random.insideUnitCircle * Mathf.Tan(s); var rot = Quaternion.LookRotation(dir); var d = (dir + rot * new Vector3(q.x, q.y, 0)).normalized; var end = from + d * g.range; if (Trace(from, d, g.range, by, out var h)) { end = h.point; Struck(h, d, g.damage * scale * Mathf.Lerp(1, .55f, h.distance / g.range), by, g); }
                if (g.pellets < 2 || i % 3 == 0) Tracer(muzzle, end);
            }
            var at = by ? by.transform.position : Game.I.player.Pos; flash.transform.position = muzzle; flash.intensity = 26; flash.enabled = true; flashT = .05f; for (int i = 0; i < 3; i++) Emit(fire, muzzle + dir * (.06f + i * .07f), dir * 1.5f, .3f - i * .07f, new Color(1, .8f, .45f, 1), .06f); Emit(smoke, muzzle + dir * .2f, dir * .8f + Vector3.up * .4f, .25f, new Color(.8f, .8f, .8f, .22f), .7f);
            Sound(Sounds.Shot(g.id), muzzle, by ? .8f : .9f, 150, 32); if (!by || (at - Game.I.FocusPoint).sqrMagnitude < 25 * 25) Game.I.sound?.Duck(.22f, .25f); Game.I.crowd.Scare(at, g.loud * .55f); if (!by) Game.I.wanted.Heard(at, g.loud);
        }

        bool Trace(Vector3 from, Vector3 d, float range, Fighter by, out RaycastHit best)
        {
            best = default; float b = 1e9f; int n = Physics.RaycastNonAlloc(from, d, hits, range, Hit, QueryTriggerInteraction.Ignore); var p = Game.I.player;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i]; if (h.distance >= b) continue; int l = h.collider.gameObject.layer; if (l == Layers.Player && !by) continue; if (l == Layers.Fighter && by && h.collider.gameObject == by.gameObject) continue; if (!by && p.vehicle && h.rigidbody == p.vehicle.rb) continue; if (l == Layers.Fighter && h.collider.GetComponent<Fighter>().dead) continue;
                if (by && by.side == Side.Police && l == Layers.Vehicle && h.rigidbody && h.rigidbody.TryGetComponent<CopCar>(out _)) continue; if (l == Layers.People && h.collider.TryGetComponent<Walker>(out var w) && (w.Safe || by)) continue;   // the young, and people waiting for a ride, are never hit, and nobody but the player can hit bystanders
                b = h.distance; best = h;
            }
            return b < 1e8f;
        }

        void Struck(RaycastHit h, Vector3 d, float dmg, Fighter by, Gun g)
        {
            int l = h.collider.gameObject.layer; bool mine = !by; if (l == Layers.Player) { Game.I.player.Hurt(dmg, d); return; }
            if (l == Layers.Fighter) { var f = h.collider.GetComponent<Fighter>(); if (by && by.side == f.side) return; if (h.point.y - f.transform.position.y > 1.48f) dmg *= 2.2f; Puff(h.point, d); f.Hurt(dmg, d, mine, by); if (mine) Mark(f.dead); return; }
            if (l == Layers.People) { if (h.collider.TryGetComponent<Walker>(out var w)) { Puff(h.point, d); w.Hurt(dmg, d, mine); if (mine) Mark(w.outcold); } return; }
            for (int i = 0; i < 4; i++) Emit(l == Layers.Vehicle ? sparks : chips, h.point, (h.normal + UnityEngine.Random.insideUnitSphere * .8f) * UnityEngine.Random.Range(1.5f, 4), l == Layers.Vehicle ? .06f : .09f, l == Layers.Vehicle ? new Color(1, .8f, .4f) : new Color(.7f, .66f, .6f, .8f)); if (UnityEngine.Random.value < .35f) Sound(Synth.Ricochet, h.point, .3f, 40);
            if (l == Layers.Vehicle && h.rigidbody) { if (h.rigidbody.TryGetComponent<TrafficCar>(out var c)) { c.Shot(dmg * .26f, mine); if (mine) Mark(false); } else if (h.rigidbody.TryGetComponent<Vehicle>(out var v)) { if (v.driven && by) { v.Damage(dmg * .3f, false); if (UnityEngine.Random.value < (v.spec.showRider ? .55f : .3f)) Game.I.player.Hurt(dmg * .7f, d); } else { v.Damage(dmg * .26f, mine); if (v.TryGetComponent<CopCar>(out var cc)) cc.Shot(mine); if (mine) Mark(false); } } }
            else if (l == Layers.Prop && h.collider.TryGetComponent<PropRef>(out var r) && r.kind == PropKind.Light && dmg > 8) { var rb = Game.I.render.KnockLoose(r); rb.AddForceAtPosition(d * Mathf.Min(rb.mass, 90) * 2.2f, h.point, ForceMode.Impulse); }
        }
        void Mark(bool kill) { hitMark = .16f; if (kill) killMark = .35f; } void Puff(Vector3 p, Vector3 d) { for (int i = 0; i < 4; i++) Emit(chips, p, -d * 1.2f + UnityEngine.Random.insideUnitSphere, .1f, new Color(.5f, .42f, .36f, .7f)); }

        /// <summary>A punch or a swing of the bat: hits the nearest target in front, with hitstop and impact punch.</summary>
        public bool Blow(Gun g, Vector3 at, Vector3 fwd, Fighter by, float scale = 1)
        {
            bool any = false; at += Vector3.up; var fwd2 = fwd.XZ().normalized; float range = g.range + .15f;
            Fighter bestF = null; float bestD = range;
            foreach (var f in Fighter.All.ToArray())
            {
                if (f == by || f.dead || (by && by.side == f.side)) continue;
                var d = f.transform.position + Vector3.up - at; float mag = d.magnitude; var flat = d.XZ();
                if (mag < bestD && (flat.sqrMagnitude < .28f || Vector3.Dot(flat.normalized, fwd2) > .38f)) { bestD = mag; bestF = f; }
            }
            if (bestF)
            {
                bestF.Hurt(g.damage * scale, fwd, !by, by); any = true;
                Puff(bestF.transform.position + Vector3.up * 1.15f, fwd);
                if (!by) { Mark(bestF.dead); hitstopT = g.id == "Bat" ? .048f : .032f; if (Game.I.Playing && Time.timeScale > .9f) Time.timeScale = .14f; Game.I.cam.Shake(g.id == "Bat" ? .14f : .09f); Game.I.cam.Dip(.035f); }
            }
            if (by)
            {
                var p = Game.I.player; var d = p.Pos + Vector3.up - at; var flat = d.XZ();
                if (!any && !p.vehicle && d.magnitude < g.range + .25f && (flat.sqrMagnitude < .28f || Vector3.Dot(flat.normalized, fwd2) > .3f)) { p.Hurt(g.damage * scale, fwd); any = true; }
            }
            else if (!any)
            {
                Walker bestW = null; bestD = range;
                foreach (var w in Game.I.crowd.people)
                {
                    if (w.Safe || w.outcold) continue;
                    var d = w.transform.position + Vector3.up - at; float mag = d.magnitude; var flat = d.XZ();
                    if (mag < bestD && (flat.sqrMagnitude < .28f || Vector3.Dot(flat.normalized, fwd2) > .38f)) { bestD = mag; bestW = w; }
                }
                if (bestW)
                {
                    bestW.Hurt(g.damage, fwd); any = true; Mark(bestW.outcold);
                    Puff(bestW.transform.position + Vector3.up * 1.15f, fwd);
                    hitstopT = g.id == "Bat" ? .045f : .03f; if (Game.I.Playing && Time.timeScale > .9f) Time.timeScale = .14f; Game.I.cam.Shake(g.id == "Bat" ? .13f : .08f); Game.I.cam.Dip(.03f);
                }
            }
            if (!any && !by && Physics.Raycast(at, fwd, out var h, g.range, 1 << Layers.Vehicle | 1 << Layers.Prop | 1 << Layers.World)) { any = true; if (h.rigidbody && h.rigidbody.TryGetComponent<Vehicle>(out var v)) v.Damage(g.damage * .25f, true); else if (h.rigidbody && h.rigidbody.TryGetComponent<TrafficCar>(out var c)) c.Shot(g.damage * .2f, true); for (int i = 0; i < 4; i++) Emit(chips, h.point, UnityEngine.Random.insideUnitSphere, .08f, new Color(.7f, .66f, .6f, .7f)); }
            Sound(any ? Synth.Punch : Synth.Swish, at, any ? .8f : .35f, 30); return any;
        }

        public void Blast(Vector3 p, float radius, float dmg, bool byPlayer)
        {
            for (int i = 0; i < 26; i++) Emit(fire, p + UnityEngine.Random.insideUnitSphere * 1.2f, UnityEngine.Random.insideUnitSphere * 5 + Vector3.up * 3, UnityEngine.Random.Range(2.2f, 4.6f), new Color(1, UnityEngine.Random.Range(.35f, .7f), .15f, .52f), UnityEngine.Random.Range(.5f, 1.05f)); for (int i = 0; i < 16; i++) Emit(smoke, p + UnityEngine.Random.insideUnitSphere * 1.6f, UnityEngine.Random.insideUnitSphere * 2.4f + Vector3.up * 2, UnityEngine.Random.Range(2, 4.4f), new Color(.12f, .11f, .1f, .6f), UnityEngine.Random.Range(1.8f, 3.6f)); for (int i = 0; i < 30; i++) Emit(sparks, p, UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(5, 14), .1f, new Color(1, .7f, .3f), .7f);
            blast.transform.position = p + Vector3.up * 1.5f; blast.intensity = 210; blast.enabled = true; blastT = .5f; Sound(Sounds.Explosion, p, 1, 320, 8);
            if (subBlast) { subBlast.transform.position = p; subBlast.pitch = UnityEngine.Random.Range(.88f, 1.02f); subBlast.PlayOneShot(Synth.Boom, .92f * Prefs.Effects); }
            var g = Game.I; g.sound?.Duck(.62f, .95f); float pd = (g.player.Pos - p).magnitude; g.cam.Shake(Mathf.Clamp01(1.4f - pd / 45) * .5f); g.crowd.Scare(p, 60);
            var pAway = (g.player.Pos - p).XZ().X0Z(); pAway = pAway.sqrMagnitude > .01f ? pAway.normalized : Vector3.forward;
            if (pd < radius * 2.4f) g.cam.Impulse(pAway, Mathf.Clamp01(1.1f - pd / (radius * 2.4f)));
            float K(Vector3 q) => Mathf.Clamp01(1.15f - (q - p).magnitude / radius); float k = K(g.player.Pos);
            bool openRide = g.player.vehicle && g.player.vehicle.spec.showRider;
            if (k > 0 && (!g.player.vehicle || openRide))
            {
                if (pd < radius * 1.05f && !g.player.down && g.player.stun <= 0) g.player.Thrown(pAway * Mathf.Lerp(7.5f, 3.6f, pd / (radius * 1.05f)) + Vector3.up * 2.8f, dmg * k * (openRide ? .65f : 1f));
                else g.player.Hurt(dmg * k, pAway);
            }
            else if (!g.player.vehicle && !g.player.down && pd < radius * 2.2f) g.player.Stagger(pAway, Mathf.Clamp01(1f - (pd - radius) / (radius * 1.2f)));
            foreach (var f in Fighter.All.ToArray()) if (!f.dead && (k = K(f.transform.position)) > 0) f.Hurt(dmg * k, (f.transform.position - p).normalized, byPlayer, null);
            if (byPlayer) foreach (var w in g.crowd.people) if (!w.Safe && (k = K(w.transform.position)) > .2f) w.Hurt(dmg * k, (w.transform.position - p).normalized); foreach (var v in Vehicle.All.ToArray()) if (!v.wreck && (k = K(v.transform.position)) > 0) { v.Damage(dmg * k * .6f, byPlayer); v.rb.AddExplosionForce(v.spec.mass * 5, p, radius, .5f, ForceMode.Impulse); }
            foreach (var c in g.traffic.cars.ToArray()) if ((k = K(c.transform.position)) > 0) c.Shot(dmg * k * .6f, byPlayer);
        }

        readonly List<(Rigidbody rb, Renderer r, float t)> bits = new(); Material metal; int bit; MaterialPropertyBlock tint;
        /// <summary>Broken glass, sparks, dust and torn-off pieces where two vehicles meet.</summary>
        public void Wreckage(Vector3 at, Vector3 n, float v, Color paint)
        {
            var g = Game.I; if ((at - g.FocusPoint).sqrMagnitude > 90 * 90) return; if (Time.time - lastCrash > .12f) { lastCrash = Time.time; Sound(v > 7 ? Synth.Smash : Synth.Crash, at, Mathf.Clamp01(.25f + v / 14), 85, 48); if (v > 8.5f) Sound(Sounds.Any("Glass"), at, Mathf.Clamp01(v / 18) * .65f, 50, 56); if (v > 11) Sound(Sounds.Any("Debris"), at, .38f, 40, 64); } int k = Mathf.Clamp((int)(v * 2.1f), 6, 36); n.y = 0; for (int i = 0; i < k; i++) { Emit(sparks, at, (n * 3.0f + UnityEngine.Random.insideUnitSphere * 3.4f + Vector3.up * 1.6f) * UnityEngine.Random.Range(.55f, 1.55f), v > 9 ? .062f : .05f, i % 3 == 0 ? new Color(1, .94f, .72f) : new Color(1, .76f, .38f), .45f); Emit(chips, at, n * 1.8f + UnityEngine.Random.insideUnitSphere * 3.0f + Vector3.up * 1.8f, UnityEngine.Random.Range(.035f, .075f), i % 4 == 0 ? new Color(paint.r, paint.g, paint.b, .9f) : new Color(.8f, .9f, .92f, .85f), .95f); } for (int i = 0; i < Mathf.Max(2, k / 4); i++) Emit(smoke, at + UnityEngine.Random.insideUnitSphere * .45f, UnityEngine.Random.insideUnitSphere * 1.1f + Vector3.up * .6f, UnityEngine.Random.Range(.8f, 1.8f), new Color(.58f, .54f, .49f, .34f), 1.6f);
            if (v < 5) return; if (!metal) { metal = new Material(g.world.vehicles[0].mats[0]); metal.SetTexture("_BaseMap", null); metal.SetTexture("_BumpMap", null); tint = new MaterialPropertyBlock(); } int m = Mathf.Clamp((int)(v / 2.2f), 2, 8);
            for (int i = 0; i < m; i++)
            {
                if (bits.Count < 28) { var q = GameObject.CreatePrimitive(PrimitiveType.Cube); q.name = "Piece"; q.layer = Layers.Debris; q.transform.parent = transform; var w = q.AddComponent<Rigidbody>(); w.mass = 1.5f; w.angularDamping = .4f; var e = q.GetComponent<Renderer>(); e.sharedMaterial = metal; bits.Add((w, e, 0)); bit = bits.Count - 1; } else bit = (bit + 1) % bits.Count; var (rb, r, _) = bits[bit]; bits[bit] = (rb, r, 16); bool dark = i % 3 == 1; tint.SetColor("_BaseColor", dark ? new Color(.05f, .05f, .055f) : paint); r.SetPropertyBlock(tint);
                rb.gameObject.SetActive(true); rb.transform.localScale = i == 0 && v > 7 ? new Vector3(.9f, .12f, .05f) : new Vector3(UnityEngine.Random.Range(.06f, .34f), UnityEngine.Random.Range(.012f, .03f), UnityEngine.Random.Range(.05f, .2f)); rb.position = rb.transform.position = at + UnityEngine.Random.insideUnitSphere * .25f + Vector3.up * .15f; rb.rotation = UnityEngine.Random.rotation; rb.linearVelocity = n * UnityEngine.Random.Range(.5f, 3) + UnityEngine.Random.insideUnitSphere * 2.4f + Vector3.up * UnityEngine.Random.Range(1, 3.4f); rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 9;
            }
        }
        void Tracer(Vector3 a, Vector3 b) { if ((b - a).sqrMagnitude < 9) return; LineRenderer l; if (spare.Count > 0) { l = spare.Pop(); l.enabled = true; } else { l = new GameObject("Tracer").AddComponent<LineRenderer>(); l.transform.parent = transform; l.sharedMaterial = Game.I.world.fx; l.positionCount = 2; l.startWidth = .012f; l.endWidth = .035f; l.startColor = new Color(1, .85f, .5f, .15f); l.endColor = new Color(1, .85f, .5f, .8f); l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } l.SetPosition(0, a); l.SetPosition(1, b); tracers.Add((l, .045f)); }

        readonly List<(AudioSource au, AudioLowPassFilter lp)> voices = new(); int voice;
        /// <summary>A one-off sound at a place in the street.</summary>
        public bool Heard(AudioClip c) => voices.Exists(v => v.au.isPlaying && v.au.clip == c);
        public void Sound(AudioClip c, Vector3 at, float vol, float far, int prio = 64) { if (voices.Count < 24) { var go = new GameObject("Voice"); go.transform.parent = transform; var s = go.AddComponent<AudioSource>(); s.spatialBlend = 1f; s.dopplerLevel = 0; Sounds.Rolloff(s, 5, 100, prio); var lp = go.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 22000; voices.Add((s, lp)); voice = voices.Count - 1; } else { voice = (voice + 1) % voices.Count; for (int i = 0; i < voices.Count && voices[voice].au.isPlaying && (i < voices.Count - 1 || voices[voice].au.clip == Sounds.Explosion); i++) voice = (voice + 1) % voices.Count; }   // a free one if there is one, so that shots do not cut an explosion short
            var (v, f) = voices[voice]; v.transform.position = at; v.maxDistance = far; v.priority = prio; v.pitch = UnityEngine.Random.Range(.94f, 1.06f); v.clip = c; v.volume = vol * Prefs.Effects;
            float dist = Game.I ? (at - Game.I.FocusPoint).magnitude : 0;
            f.cutoffFrequency = c == Sounds.Explosion ? Mathf.Lerp(20000f, 1600f, Mathf.InverseLerp(15f, 140f, dist)) : Mathf.Lerp(22000f, 6500f, Mathf.InverseLerp(30f, 110f, dist));
            v.Play(); }

        void Update()
        {
            if (hitstopT > 0) { hitstopT -= Time.unscaledDeltaTime; if (hitstopT <= 0 && Game.I && Game.I.Playing && !Game.I.Down) Time.timeScale = 1f; }
            float dt = Time.deltaTime; hitMark -= dt; killMark -= dt; if (flashT > 0 && (flashT -= dt) <= 0) flash.enabled = false; if (blastT > 0) { blastT -= dt; blast.intensity = 210 * Mathf.Clamp01(blastT * 2); if (blastT <= 0) blast.enabled = false; }
            for (int i = 0; i < bits.Count; i++) { var (b, r, t) = bits[i]; if (t <= 0) continue; t -= dt; bits[i] = (b, r, t); if (t <= 0) b.gameObject.SetActive(false); } for (int i = tracers.Count - 1; i >= 0; i--) { var (l, t) = tracers[i]; t -= dt; if (t <= 0) { l.enabled = false; spare.Push(l); tracers.RemoveAt(i); } else tracers[i] = (l, t); }
        }
    }

    /// <summary>The player's weapons and ammunition, and what the trigger does.</summary>
    public class Arsenal : MonoBehaviour
    {
        public Gun gun = Gun.All[0]; public readonly int[] clip = new int[Gun.Own]; float next, reload; public float Reloading => reload; public float bloom; public bool Armed => !gun.melee; bool held;
        SaveData S => Game.I.save; public int Ammo(Gun g) { int i = S.guns.IndexOf(g.id); return i < 0 ? 0 : S.ammo[i]; } void SetAmmo(Gun g, int n) { int i = S.guns.IndexOf(g.id); if (i >= 0) S.ammo[i] = n; } public bool Has(Gun g) => g.id == "Fists" || S.guns.Contains(g.id);

        public void Give(string id, int rounds) { var g = Gun.Of(id); if (!S.guns.Contains(id)) { S.guns.Add(id); S.ammo.Add(0); } SetAmmo(g, Mathf.Min(999, Ammo(g) + rounds)); if (gun.id == "Fists") Take(g); }
        public void Take(Gun g) { if (!Has(g) || g == gun) return; gun = g; reload = 0; next = Time.time + .25f; Game.I.player.rig.Hold(g.id == "Fists" ? null : Game.I.world.Gun(g.id)); Load(); Game.I.Sound(Synth.Click, .4f); }
        void Load() { int i = Gun.Index(gun.id); if (gun.melee || clip[i] > 0) return; int n = Mathf.Min(gun.clip, Ammo(gun)); clip[i] = n; SetAmmo(gun, Ammo(gun) - n); }
        /// <summary>Rounds in the weapons count as well when the game is saved.</summary>
        public void Stash(SaveData s) { for (int i = 0; i < Gun.Own; i++) { int k = s.guns.IndexOf(Gun.All[i].id); if (k >= 0) s.ammo[k] += clip[i]; } }
        /// <summary>Hands empty, weapons kept.</summary>
        public void Drop() { gun = Gun.All[0]; reload = 0; Game.I.player.rig.Hold(null); }
        /// <summary>The police keep every firearm. The bat is only a bat.</summary>
        public bool Confiscate() { bool any = false; for (int i = S.guns.Count - 1; i >= 0; i--) if (S.guns[i] != "Bat") { S.guns.RemoveAt(i); S.ammo.RemoveAt(i); any = true; } Array.Clear(clip, 0, clip.Length); Drop(); return any; }
        void Cycle(int by) { int i = Gun.Index(gun.id); for (int k = 0; k < Gun.Own; k++) { i = (i + by + Gun.Own) % Gun.Own; if (Has(Gun.All[i])) { Take(Gun.All[i]); return; } } }
        public int Clip => clip[Mathf.Min(Gun.Index(gun.id), Gun.Own - 1)];

        void Update()
        {
            var g = Game.I; var p = g.player; bloom = Mathf.MoveTowards(bloom, 0, Time.deltaTime * 5); if (p.Handling || p.stun > 0 || p.vehicle || p.Afloat) { if (p.rig.Gun != null) p.rig.Hold(null); } else if (p.rig.Gun == null && gun.id != "Fists" && !p.down) p.rig.Hold(g.world.Gun(gun.id)); if (!g.Playing || g.home.Shown || g.home.Busy || p.down || p.Handling || p.stun > 0 || p.Afloat) { p.rig.aiming = false; p.aiming = false; reload = 0; return; } var v = p.vehicle; int n = Gun.Index(gun.id);
            if (!g.jobs.garageOpen && !g.shop.open) { int d = GameInput.Digit; if (d > 0 && Has(Gun.All[d - 1])) Take(Gun.All[d - 1]); int c = GameInput.Cycle; if (c != 0) Cycle(c); }
            p.rig.reloading = reload > 0 && !v ? 1 - reload / (gun.two ? 1.7f : 1.15f) : 0; if (reload > 0) { reload -= Time.deltaTime; if (reload <= 0) { int want = Mathf.Min(gun.clip - clip[n], Ammo(gun)); clip[n] += want; SetAmmo(gun, Ammo(gun) - want); g.Sound(Synth.Click, .7f); } }
            else if (!gun.melee && ((!v && GameInput.Reload && clip[n] < gun.clip) || clip[n] == 0) && Ammo(gun) > 0) { reload = gun.two ? 1.7f : 1.15f; g.Sound(Synth.Reload, .6f); }
            bool small = gun.id is "Pistol" or "Smg", can = !v || small, fire = GameInput.Fire; p.aiming = Armed && can && (GameInput.Aim || (!v && (fire || Time.time < next + .5f && held))); p.rig.aiming = p.aiming; p.rig.aimPitch = g.cam.AimPitch;
            if (!fire) { held = held && Time.time < next + .5f; pressed = false; return; } bool first = !pressed; pressed = true; if (!gun.auto && !first && !gun.melee || Time.time < next || reload > 0 || !can) return; next = Time.time + 1 / gun.rate; held = true;
            if (gun.melee) { if (v) return; p.Turn(); if (gun.id == "Fists") { var (clip, a, hit, z, rate) = Blows[blow = (blow + UnityEngine.Random.Range(1, 3)) % Blows.Length]; next = Time.time + (hit - a) * Moves.Get(clip).Secs / rate + .22f; p.rig.Play(clip, rate, a, z, false, false, .08f); Invoke(nameof(Land), (hit - a) * Moves.Get(clip).Secs / rate); g.combat.Sound(Sounds.Any("Whoosh"), p.transform.position + Vector3.up * 1.3f, .4f, 15); return; } p.rig.swing = 1; Invoke(nameof(Land), .17f); return; }
            if (clip[n] <= 0) { g.Sound(Synth.Click, .6f); next = Time.time + .3f; return; }
            clip[n]--; var (from, dir) = g.cam.Sight(); g.combat.Shoot(gun, from, dir, p.Muzzle(dir), null, bloom * .5f + (v ? 1.2f : p.SpeedNow > 3 ? 1.5f : GameInput.Aim ? 0 : 1.1f)); bloom = Mathf.Min(5, bloom + gun.kick); g.cam.Kick(gun.kick); p.rig.Kick(gun.auto ? .55f : 1);
        }
        bool pressed; int blow; /// <summary>Clip, where it starts, where the fist lands, where it ends, and how fast.</summary>
        static readonly (string, float, float, float, float)[] Blows = { ("Jab", .3f, .53f, .95f, 1.35f), ("Hook", .14f, .39f, .95f, 1.35f), ("Cross", .33f, .54f, .85f, 1.7f) };
        void Land() { var p = Game.I.player; if (!p.vehicle && !p.down && p.stun <= 0 && !p.Handling) if (Game.I.combat.Blow(gun, p.transform.position, p.transform.forward, null)) Game.I.crowd.Scare(p.transform.position, 14); }
    }
}
