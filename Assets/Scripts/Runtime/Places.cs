using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Things to pick up from the street, and what the E key does at food stalls and at the police desk.</summary>
    public class Places : MonoBehaviour
    {
        class Pickup { public GameObject g; public string kind; public int n; public float t; public Walker body; public bool told; } readonly List<Pickup> all = new(); Material note; public int Lying => all.Count; /// <summary>How long the money of somebody who went down waits beside them.</summary>
        public const float Stay = 150; public IEnumerable<Vector3> Cash => all.Where(p => p.kind == "cash").Select(p => p.g.transform.position); public Vector3? Nearest(string kind) => all.Where(p => p.kind == kind).Select(p => (Vector3?)p.g.transform.position).FirstOrDefault();

        public void Drop(Vector3 p, string kind, int n, Walker body = null)
        {
            var g = new GameObject("Pickup_" + kind); g.transform.parent = transform; if (Physics.Raycast(p + Vector3.up * 1.4f, Vector3.down, out var h, 4, Layers.WorldMask)) p.y = h.point.y; g.transform.position = p + Vector3.up * .55f; var gun = Game.I.world.Gun(kind);
            if (gun != null) { var q = new GameObject("Mesh"); q.transform.SetParent(g.transform, false); q.transform.localPosition = -gun.mesh.bounds.center * 1.2f; q.transform.localScale = Vector3.one * 1.2f; q.AddComponent<MeshFilter>().sharedMesh = gun.mesh; q.AddComponent<MeshRenderer>().sharedMaterials = gun.mats; }
            else { if (!note) { note = new Material(Game.I.world.vehicles[0].mats[0]); note.SetTexture("_BaseMap", null); note.SetTexture("_BumpMap", null); note.SetColor("_BaseColor", new Color(.42f, .3f, .55f)); } for (int i = 0; i < 3; i++) { var q = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(g.transform, false); q.transform.localScale = new Vector3(.26f, .035f, .12f); q.transform.localPosition = new Vector3(0, i * .04f, 0); q.transform.localRotation = Quaternion.Euler(0, i * 17, 0); q.GetComponent<Renderer>().sharedMaterial = note; } }
            var b = Jobs.Beacon(gun != null ? new Color(.35f, .75f, 1, .4f) : new Color(.35f, 1, .42f, .5f), gun != null ? .34f : .72f, gun != null ? .5f : 1.5f); b.transform.SetParent(g.transform, false); b.transform.localPosition = Vector3.down * .55f; all.Add(new Pickup { g = g, kind = kind, n = n, t = kind == "ledger" ? 1e6f : kind == "cash" ? Stay : 75, body = body }); if (all.Count > 40) { if (all[0].body) all[0].body.purse = false; Destroy(all[0].g); all.RemoveAt(0); }
        }
        public void Sweep(string kind) { foreach (var p in all.Where(p => p.kind == kind).ToArray()) { Destroy(p.g); all.Remove(p); } }

        void Update()
        {
            var g = Game.I; if (!g.Playing) return; var me = g.player.Pos; for (int i = all.Count - 1; i >= 0; i--)
            {
                var p = all[i]; p.t -= Time.deltaTime; p.g.transform.Rotate(0, 80 * Time.deltaTime, 0); if (p.body) { if (p.body.outcold) { var to = p.body.transform.position; to.y = p.body.Flying ? to.y : p.body.y; p.g.transform.position = to + Vector3.up * .8f; } else p.body = null; }   // the marker stays with the body until it lies still
                var ride = g.player.vehicle; float off = (p.g.transform.position - me - Vector3.up * .5f).sqrMagnitude; bool got = !g.player.down && (!ride || p.kind == "ledger") && !(p.body && p.body.Flying) && off < (ride ? 5.5f : 1.9f);   // nobody empties a pocket from behind the wheel
                if (ride && !p.told && off < 30 && ride.rb.linearVelocity.sqrMagnitude < 20) { p.told = true; g.hud.Toast(p.kind == "cash" ? "Gaadi se utar, phir maal utha" : "Gaadi se utar ke utha"); } if (!got && p.t > 0) continue; all.RemoveAt(i); Destroy(p.g); if (p.body) p.body.purse = false; if (!got) continue;
                if (p.kind == "cash") { g.Earn(p.n); g.Sound(Synth.Cash, .4f); g.hud.Toast("Maal mila: " + Jobs.Rs(p.n)); } else if (p.kind == "ledger") { g.Sound(Synth.Cash); g.hud.Toast("Galla mil gaya!"); } else { bool had = g.arms.Has(Gun.Of(p.kind)); g.arms.Give(p.kind, p.n); g.Sound(Synth.Reload, .4f); g.hud.Toast(had ? $"{Gun.Of(p.kind).label} rounds +{p.n}" : "You have a " + Gun.Of(p.kind).label.ToLower()); }
            }
        }

        static readonly Dictionary<string, (string, int, int)> Menu = new() { ["Vada Pav Centre"] = ("Vada pav kha", 20, 60), ["Baba's Tapri"] = ("Ek cutting maar", 10, 35), ["Biryani House"] = ("Biryani plate utha", 80, 100) };
        /// <summary>What the E key offers here, if anything.</summary>
        public (string text, Action act)? Use(Vector3 p, bool close)
        {
            var g = Game.I; if ((!close || (g.story.Giver - p).XZ().magnitude < 2.2f) && g.story.Offer(p) is var (say, act)) return (say, act); if (close) return Desk(p); var near = g.jobs.nearPoi; if (near != null && g.player.hp < 100 && Menu.TryGetValue(near.name, out var m) && (near.stop - p).magnitude < 6) return ($"{m.Item1}   {Jobs.Rs(m.Item2)}", () => { if (!g.Spend(m.Item2)) return; g.player.hp = Mathf.Min(100, g.player.hp + m.Item3); g.Sound(Synth.Blip); g.hud.Toast("Aaah! Jaan mein jaan aayi"); });
            return null;
        }
        (string text, Action act)? Desk(Vector3 p)
        {
            var g = Game.I; if ((g.world.station.At("Desk") - p).magnitude < 2.6f && g.wanted.stars is > 0 and < 4) { int f = g.wanted.Fine; return ($"Setting kar: {Jobs.Rs(f)} de aur nikal", () => { if (!g.Spend(f)) return; g.wanted.Clear(); g.Sound(Synth.Cash); g.hud.Banner("Matter close", "Inspector ne file phaad di. Chai-paani samajh ke rakh liya"); }); }
            if ((g.world.hospital.At("Desk") - p).magnitude < 2.8f && g.player.hp < 100) return ($"See a doctor   {Jobs.Rs(60)}", () => { if (!g.Spend(60)) return; g.player.hp = 100; g.Sound(Synth.Blip); g.hud.Toast("Tanke lag gaye, ekdum naya maal"); });
            return null;
        }
    }

    /// <summary>Bhangaar and Sons: weapons, rounds and a vest, over the counter.</summary>
    public class Shop : MonoBehaviour
    {
        public bool open; Walker dealer; public static readonly string[] Stock = { "Bat", "Pistol", "Smg", "Shotgun", "Rifle" }; public const int Vest = 400;
        void Update()
        {
            var g = Game.I; if (!g.Playing) return; bool here = g.home.InShop; if (here && !dealer) { dealer = Walker.Create(transform, g.world.Person("Striped")); dealer.scripted = true; dealer.transform.position = g.home.ShopMark("Dealer"); dealer.rig.pose = Pose.Move; Rack(g); } if (dealer) { dealer.gameObject.SetActive(here); if (here) dealer.Look(g.player.Pos - dealer.transform.position, Time.deltaTime); }
            Near = here && (g.home.ShopMark("Desk") - g.player.Pos).XZ().magnitude < 2.1f; if (!Near || g.player.down) { open = false; return; } if (GameInput.Accept) { open = !open; g.Sound(Synth.Blip); return; } if (open && GameInput.Digit is > 0 and var k) Buy(k);
        }
        public bool Near { get; private set; }
        /// <summary>One of each weapon laid out on the counter.</summary>
        void Rack(Game g)
        {
            Vector3 d = g.home.ShopMark("Desk"), m = g.home.ShopMark("Dealer"), to = (m - d).XZ().X0Z().normalized, side = Vector3.Cross(Vector3.up, to), mid = Vector3.Lerp(d, m, .5f); for (int i = 0; i < Stock.Length; i++) { var gun = g.world.Gun(Stock[i]); var at = mid + side * ((i - 2) * .42f); if (!Physics.Raycast(new Vector3(at.x, d.y + 1.6f, at.z), Vector3.down, out var h, 1.4f, Layers.WorldMask) || h.point.y < d.y + .5f) continue; var q = new GameObject("Display_" + gun.id); q.transform.parent = transform; q.transform.position = h.point + Vector3.up * .025f; q.transform.rotation = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(0, 24, 90); q.AddComponent<MeshFilter>().sharedMesh = gun.mesh; q.AddComponent<MeshRenderer>().sharedMaterials = gun.mats; }
        }
        public (string label, int price, bool rounds) Item(int k) { if (k == 6) return ("Bulletproof vest", Vest, false); var q = Gun.Of(Stock[k - 1]); bool own = Game.I.arms.Has(q); return own && !q.melee ? ($"{q.label}, {q.pack} rounds", q.packPrice, true) : (q.label, own ? -1 : q.price, false); }
        public bool Buy(int k)
        {
            var g = Game.I; var (label, price, _) = Item(k); if (k == 6 && g.save.armour >= 100) { g.hud.Toast("Vest abhi chalega, tension nahi"); return false; } if (price < 0) { g.hud.Toast("Woh toh tere paas hai na, bhidu"); return false; } if (!g.Spend(price)) return false;
            if (k == 6) g.save.armour = 100; else { var q = Gun.Of(Stock[k - 1]); g.arms.Give(q.id, q.melee ? 0 : q.pack); g.arms.Take(q); } g.Sound(Synth.Cash); g.hud.Toast("Le liya: " + label); g.Save(); return true;
        }
    }

    public class Turf { public string id, name, boss, bossLook, line; public Color color; public string[] looks; public Vector3 centre; public float radius = 62; public readonly List<Fighter> men = new(); public int wave; public float cool; public bool greeted; }

    /// <summary>Three gangs and their corners. Draw a weapon there and they fight; beat both waves and the corner is yours.</summary>
    public class Gangs : MonoBehaviour
    {
        public readonly List<Turf> turfs = new(); readonly System.Random rnd = new(); float t, shown;
        void Start()
        {
            var g = Game.I; void Add(string id, string name, string boss, string bossLook, string line, Color c, Vector2 near, params string[] looks)
            {
                float best = 1e9f; Vector3 at = near.X0Z(); foreach (int e in g.roads.driveEdges) { var ed = g.world.edges[e]; var m = ((g.roads.P(ed.a) + g.roads.P(ed.b)) / 2).X0Z(.05f); if (g.world.pois.Any(p => p.kind is PoiKind.Temple or PoiKind.Mosque && (p.stop - m).magnitude < 105 || p.kind == PoiKind.Police && (p.stop - m).magnitude < 190) || (m - g.home.Door).magnitude < 160 || turfs.Any(q => (q.centre - m).magnitude < 260)) continue; float d = (m.XZ() - near).magnitude; if (d < best) { best = d; at = m; } }
                turfs.Add(new Turf { id = id, name = name, boss = boss, bossLook = bossLook, line = line, color = c, centre = at, looks = looks });
            }
            Add("naag", "Kaala Naag", "Kaala Kobra", "Gangster", "Kaale naag. South side inka raaj hai.", new Color(.62f, .32f, .95f), new Vector2(-60, -420), "Hoodie", "Tshirt", "LongKurta", "Dad", "Striped", "Polo");
            Add("patti", "Tin Patti Gang", "Teen Ekka", "Suit", "Patte tez, dimaag garam.", new Color(.95f, .28f, .4f), new Vector2(-420, 40), "Pattern", "Kurta", "Polo", "PinkKurta", "Tshirt", "Neta");
            Add("rocket", "Rocket Boys", "Rocket Raja", "Alex", "Bike tez, haath usse bhi tez.", new Color(.98f, .52f, .15f), new Vector2(470, 300), "Jersey", "Hoodie", "Striped", "Tshirt", "Pattern", "Farmer");
            Debug.Log("turfs: " + string.Join("; ", turfs.Select(q => $"{q.name} {q.centre.x:0},{q.centre.z:0}")));
        }
        public bool Mine(Turf q) => Game.I.save.turfs.Contains(q.id); public Turf InTurf(Vector3 p) => turfs.FirstOrDefault(q => !Mine(q) && (q.centre - p).sqrMagnitude < q.radius * q.radius);

        /// <summary>A free spot to stand near a point, on open ground.</summary>
        public Vector3 Stand(Vector3 c, float lo, float hi, bool hidden = false)
        {
            for (int k = 0; k < 60; k++) { float a = (float)rnd.NextDouble() * 6.283f, r = lo + (hi - lo) * (float)rnd.NextDouble(); var p = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); if (!Game.I.world.Inside(p.XZ()) || Physics.CheckCapsule(p + Vector3.up * .5f, p + Vector3.up * 1.6f, .4f, Layers.SolidMask) || Physics.Raycast(p + Vector3.up * 30, Vector3.down, out var h, 40, Layers.WorldMask) && h.point.y > .5f) continue; if (Physics.Linecast(c + Vector3.up, p + Vector3.up, Layers.WorldMask) && k < 45) continue; if (hidden && k < 40 && Game.I.InView(p, 2)) continue; return p; }
            return Game.I.roads.Nearest(c.XZ(), true, out _, out var on) ? on.X0Z(.05f) : c;
        }
        public Fighter Man(string look, Vector3 p, string gun, float hp, string group, Vector3 lookAt) { var d = (lookAt - p).XZ().X0Z(); var f = Fighter.Spawn(Side.Gang, Game.I.world.Person(look), p, Quaternion.LookRotation(d.sqrMagnitude > .1f ? d : Vector3.forward), gun, hp); f.group = group; return f; }

        void Update()
        {
            var g = Game.I; if (!g.Playing) return; shown -= Time.deltaTime; if ((t -= Time.deltaTime) > 0) return; t = .5f; var p = g.player.Pos; foreach (var q in turfs)
            {
                q.men.RemoveAll(f => !f || f.dead); float d = (q.centre - p).magnitude; if (Mine(q)) continue; if (d < 115 && q.men.Count == 0 && q.wave == 0 && Time.time > q.cool) { q.wave = 1; Fill(q, 6, false); }
                if (d > 150 && q.wave > 0) { foreach (var f in q.men) Destroy(f.gameObject); q.men.Clear(); q.wave = 0; q.greeted = false; q.cool = Time.time + 20; }
                if (d < q.radius && !q.greeted) { q.greeted = true; g.hud.Banner(q.name + " ka area", q.line); } if (d < q.radius + 15 && g.player.aiming && q.men.Any(f => f.sees && (f.transform.position - p).magnitude < 32)) Anger(q);
            }
        }
        void Fill(Turf q, int n, bool angry)
        {
            var pool = (string[])q.looks.Clone(); for (int k = pool.Length - 1; k > 0; k--) { int j = rnd.Next(k + 1); (pool[k], pool[j]) = (pool[j], pool[k]); }
            int pi = 0;
            for (int i = 0; i < n; i++) { bool boss = angry && i == 0; var c = q.centre; if (!angry) { float a = i / 2 * 2.1f + 1; c += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (i < 2 ? 3 : 14); } var at = Stand(angry ? q.centre : c, angry ? 14 : .8f, angry ? 38 : 3.5f, angry); string gun = boss ? "Rifle" : angry ? i % 3 == 0 ? "Shotgun" : i % 2 == 0 ? "Smg" : "Pistol" : i switch { 0 => "Pistol", 1 => "Bat", 2 => "Pistol", 3 => "Smg", 4 => "Bat", _ => "Pistol" }; string look = boss ? q.bossLook : pool[pi++ % pool.Length]; var f = Man(look, at, gun, boss ? 190 : 65, q.id, c); if (boss) f.loot = 600; if (angry) f.Enrage(); q.men.Add(f); }
        }
        void Anger(Turf q) { bool first = false; foreach (var f in q.men) if (!f.angry) { first = true; f.Enrage(); } if (first && shown <= 0) { shown = 10; Game.I.hud.Say(q.name, Slang.Pick(q.wave > 1 ? Slang.Finish : Slang.Gang)); } }
        public void Provoked(Fighter f) { foreach (var q in turfs) if (q.id == f.group) Anger(q); if (f.group != null) foreach (var o in Fighter.All) if (o.group == f.group) o.Enrage(); }
        public void Fell(Fighter f, bool mine)
        {
            var q = turfs.FirstOrDefault(x => x.id == f.group); if (q == null || q.wave == 0) return; q.men.Remove(f); if (q.men.Any(m => m && !m.dead)) return; var g = Game.I; if (q.wave == 1) { q.wave = 2; Fill(q, 5, true); g.hud.Banner(q.boss + " aa gaya", "Bache-kuche ko bhi nipta, naka tera"); return; }
            q.wave = 0; g.save.turfs.Add(q.id); g.Earn(1500); g.Sound(Synth.Fanfare); g.hud.Banner(q.name + " ka naka ab apna", $"+{Jobs.Rs(1500)}, aur roz subah {Jobs.Rs(300)} hafta"); g.Save();
        }
        public int Rent => Game.I.save.turfs.Count * 300;
    }
}
