using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>The eight jobs that make up the story. One is open at a time; the giver waits at a marked place.</summary>
    public class Story : MonoBehaviour
    {
        public class Mission { public string name, giver, look, place; public int pay; public Func<IEnumerator> run; }
        public Mission[] all; public Mission now; public string goal = ""; public Vector3? target; public string foes; Walker giver; int giverFor = -1; GameObject mark; readonly List<Vehicle> mine = new(); TrafficCar runner; public float clock = -1;
        public Vector3 Giver => giver ? giver.transform.position : Vector3.one * 1e5f; /// <summary>Enemies are shown on the small map, without a column of light around them.</summary>
        public bool Fighting; public int Next => Game.I.save.story; public Mission Open => now == null && Next < all.Length ? all[Next] : null; Poi At(string n) => Array.Find(Game.I.world.pois, p => p.name == n); public Vector3 Place(Mission m) => At(m.place).stop; Game G => Game.I;

        void Start()
        {
            mark = Jobs.Beacon(new Color(1, .86f, .1f, .34f), .9f, 9); all = new[]
            {
                new Mission { name = "Chai and Trouble", giver = "Mausi", look = "Saree", place = "Baba's Tapri", pay = 300, run = Chai }, new Mission { name = "Tools of the Trade", giver = "Mausi", look = "Saree", place = "Baba's Tapri", pay = 500, run = Tools },
                new Mission { name = "Borrowed Wheels", giver = "Raju", look = "Polo", place = "Raju's Garage", pay = 800, run = Wheels }, new Mission { name = "The Cash Box", giver = "Mausi", look = "Saree", place = "Baba's Tapri", pay = 1000, run = CashBox },
                new Mission { name = "Khaki Paint", giver = "Raju", look = "Polo", place = "Raju's Garage", pay = 1500, run = Khaki }, new Mission { name = "Night Truck", giver = "Seth", look = "Suit", place = "Biryani House", pay = 2000, run = Truck },
                new Mission { name = "Three Cards Down", giver = "Seth", look = "Suit", place = "Biryani House", pay = 2500, run = Cards }, new Mission { name = "King of Ghee Town", giver = "Mausi", look = "Saree", place = "Baba's Tapri", pay = 6000, run = King },
            };
        }

        void Update()
        {
            if (!G.Playing) return; var o = Open; bool show = o != null && !G.home.Inside; mark.SetActive(show); if (o == null) { if (giver) { Destroy(giver.gameObject); giver = null; giverFor = -1; } } else
            {
                var p = Place(o); mark.transform.position = p; if ((p - G.player.Pos).magnitude < 3.2f) mark.SetActive(false); if (giverFor != Next && giver) { Destroy(giver.gameObject); giver = null; } if (!giver && (p - G.player.Pos).magnitude < 95) { giverFor = Next; giver = Walker.Create(transform, G.world.Person(o.look)); giver.scripted = true; var at = G.gangs.Stand(p, 1.6f, 3); giver.transform.position = at; giver.Ground(); at.y = giver.y; giver.transform.position = at; }
                if (giver) giver.Look(G.player.Pos - giver.transform.position, Time.deltaTime);
            }
            if (clock > 0 && (clock -= Time.deltaTime) <= 0) Fail("Time nikal gaya");
        }

        public (string, Action)? Offer(Vector3 p) { var o = Open; if (o == null || (Place(o) - p).magnitude > 4 || G.wanted.stars > 0) return null; return ($"{o.giver} se baat kar:  {o.name}", () => Begin(o)); }
        public void Begin(Mission m)
        {
            if (now != null) return; if (G.jobs.job != null) { G.hud.Toast("Pehle haath ka kaam nipta, ya X daba"); return; } now = m; G.hud.Hush(); G.jobs.duty = false; G.jobs.waypoint = null; G.Sound(Synth.Blip); G.hud.Wide(4); G.hud.Banner(m.name, m.giver + " ka kaam hai"); StartCoroutine(Run(m));
        }
        IEnumerator Run(Mission m)
        {
            yield return m.run(); G.save.story++; G.Earn(m.pay); G.Sound(Synth.Fanfare, .8f); G.hud.Big(Slang.Passed, $"{m.name}    +{Jobs.Rs(m.pay)}", new Color(1, .8f, .2f)); Clean(); if (G.save.story == all.Length) { yield return new WaitForSeconds(5); G.hud.Banner("Ghee Town apna hai", "Story khatam, raasta khula. Ab ghoom, bhidu."); } G.Save();
        }
        public void Fail(string why) { if (now == null) return; StopAllCoroutines(); var n = now.name; Clean(); G.hud.Banner(Slang.Failed, $"{why}. Wapas ja, {n} phir se try kar."); G.Sound(Synth.Sting, .6f); }
        void Clean() { now = null; Fighting = false; goal = ""; target = null; clock = -1; if (foes != null) foreach (var f in Fighter.All.ToArray()) if (f.group == foes && !f.dead) Destroy(f.gameObject); foes = null; foreach (var v in mine) if (v && !v.driven) v.owned = false; mine.Clear(); if (runner) runner.runner = false; runner = null; G.places.Sweep("ledger"); }
        public void Lost() { } public void Fell(Fighter f) { }

        // ---- the steps missions are made of
        void Say(string who, string s) => G.hud.Say(who, s);
        IEnumerator Go(Vector3 p, float r, string what) { goal = what; target = p; while ((G.player.Pos - p).magnitude > r) yield return null; target = null; }
        IEnumerator Grab(Vehicle v, string what) { goal = what; while (G.player.vehicle != v) { if (!v || v.wreck) { Fail("Gaadi hi khallas ho gayi"); yield break; } target = v.transform.position; yield return null; } }
        IEnumerator Bring(Vehicle v, Vector3 p, string what)
        {
            while (true) { if (!v || v.wreck) { Fail("Gaadi hi khallas ho gayi"); yield break; } bool in_ = G.player.vehicle == v; goal = !in_ ? "Gaadi mein wapas baith" : G.wanted.stars > 0 ? "Pehle mama log ko taal" : what; target = in_ ? p : v.transform.position; if (in_ && G.wanted.stars == 0 && (v.transform.position - p).magnitude < 8 && v.rb.linearVelocity.magnitude < 2) break; yield return null; }
            target = null; G.player.Exit(); v.owned = false; yield return new WaitForSeconds(.6f);
        }
        IEnumerator Beat(string what) { Fighting = true; while (true) { int left = 0; float b = 1e9f; foreach (var f in Fighter.All) if (f.group == foes && !f.dead) { left++; float d = (f.transform.position - G.player.Pos).magnitude; if (d < b) { b = d; target = f.transform.position; } } if (left == 0) break; goal = $"{what}   {left} baaki"; yield return null; } target = null; Fighting = false; yield return new WaitForSeconds(.8f); }
        IEnumerator Shake() { while (G.wanted.stars > 0) { goal = "Mama log ko taal"; target = null; yield return null; } }
        void Crew(Vector3 at, int n, float hp, string[] looks, params string[] guns)
        {
            foes = "mission"; var pool = (string[])looks.Clone(); for (int k = pool.Length - 1; k > 0; k--) { int j = UnityEngine.Random.Range(0, k + 1); (pool[k], pool[j]) = (pool[j], pool[k]); }
            for (int i = 0; i < n; i++) G.gangs.Man(pool[i % pool.Length], G.gangs.Stand(at, 1.2f, 4 + n * .7f), guns[i % guns.Length], hp, foes, at);
        }
        IEnumerator Until(Func<bool> f) { while (!f()) yield return null; } bool Close(float r) => target.HasValue && (G.player.Pos - target.Value).magnitude < r;
        void Stir() { foreach (var f in Fighter.All) if (f.group == foes) f.Enrage(); }
        /// <summary>A place on the road some way off, the same one every time a mission is tried.</summary>
        Vector3 Along(Vector3 p, float far, float turn) { var q = p + Quaternion.Euler(0, turn, 0) * Vector3.forward * far; for (int k = 0; k < 12; k++) { if (G.world.Inside(q.XZ()) && G.roads.Nearest(q.XZ(), false, out int e, out var on) && G.world.edges[e].width >= 4.6f && !G.world.pois.Any(o => o.kind is PoiKind.Temple or PoiKind.Mosque && (o.stop - on.X0Z()).magnitude < 60)) return on.X0Z(.05f); q = p + Quaternion.Euler(0, turn + k * 30, 0) * Vector3.forward * far; } return p; }
        Vehicle Park(string id, Vector3 p) { G.roads.Nearest(p.XZ(), false, out int e, out var on); var ed = G.world.edges[e]; var d = (G.roads.P(ed.b) - G.roads.P(ed.a)).normalized; var side = new Vector2(-d.y, d.x) * Mathf.Max(0, ed.width / 2 - 1.5f); var v = Vehicle.Spawn(id, (on + side).X0Z(.05f), Quaternion.LookRotation(d.X0Z())); v.owned = true; mine.Add(v); return v; }

        // ---- the missions
        static readonly string[] Boys = { "Tshirt", "Pattern", "Hoodie", "Polo", "Striped", "Kurta" }, Hard = { "Hoodie", "Striped", "Tshirt", "LongKurta", "Jersey", "Pattern", "Suit", "Dad" };
        IEnumerator Chai()
        {
            Say("Mausi", "Teen tapori ne meri cutting ke glass phode, aur hase bhi! Ye bat le, thodi tameez sikha ke aa."); G.arms.Give("Bat", 0); G.arms.Take(Gun.Of("Bat")); var at = Along(Place(now), 70, 200); Crew(at, 3, 45, Boys, "Fists"); yield return Go(at, 13, "Taporiyon ko dhoond"); Say("Loafer", "Mausi ne bheja? Bat leke? Gully cricket khelega kya, chikne?"); Stir(); yield return Beat("Taporiyon ko dho daal"); Say("Mausi", "Shabash mere sher! Aaj se teri cutting free. Aate rehna, kaam aur bhi hai.");
        }
        IEnumerator Tools()
        {
            Say("Mausi", "Bat bachchon ka khel hai. Bhangaar ki dukaan pe ja, mera ek ehsaan baaki hai uspe."); var arms = At("Bhangaar & Sons").stop; yield return Go(arms, 6, "Bhangaar & Sons pe ja"); Say("Bhangaar", "Mausi ke liye? Ye le ghoda. Aur peeche dekh, bhidu!"); G.arms.Give("Pistol", 48); G.arms.Take(Gun.Of("Pistol")); Crew(Along(arms, 26, 120), 3, 50, Boys, "Pistol", "Bat", "Pistol"); Stir(); yield return Beat("Gun walon ko nipta"); yield return Shake(); Say("Mausi", "Nishaana solid hai tera. Garage wala Raju tere jaisa hi banda dhoond raha hai.");
        }
        IEnumerator Wheels()
        {
            var raju = Place(now); Say("Raju", "Ek safed gaadi khadi hai, seth ne paisa dabaya mera. Utha ke la, aur ek scratch bhi nahi mangta!"); var v = Park("Sonata", Along(raju, 330, 95)); yield return Grab(v, "Gaadi utha"); Say("Raju", "Abey, alarm baj gaya! Pehle mama log ko taal, phir garage aa."); G.wanted.last = "Car alarm"; G.wanted.Set(Mathf.Max(1, G.wanted.heat)); yield return Bring(v, raju, "Gaadi garage le ja"); Say("Raju", "Kya maal hai! Shaam tak teen colour maar deta hoon.");
        }
        IEnumerator CashBox()
        {
            Say("Mausi", "Aye! Bike wala chhokra mera galla leke bhaaga! Kaise bhi rok usko!"); runner = G.traffic.Runner("Motorbike", Along(G.player.Pos, 60, 30)); if (!runner) { Fail("Saala nikal gaya"); yield break; } goal = "Bike wale ko rok"; Vector3 last = runner.transform.position;
            while (runner && runner.gameObject.activeSelf && runner.runner) { last = runner.transform.position; target = last; if ((last - G.player.Pos).magnitude > 260) { Fail("Saala nikal gaya"); yield break; } yield return null; }
            G.places.Drop(last + Vector3.right, "ledger", 1); goal = "Galla utha"; while (G.places.Nearest("ledger") is { } c) { target = c; yield return null; } yield return Shake(); yield return Go(Place(now), 6, "Galla Mausi ko de"); Say("Mausi", "Poora paisa hai. Do baar gina maine. Imaandaar nikla tu.");
        }
        IEnumerator Khaki()
        {
            var raju = Place(now); Say("Raju", "Ek police gaadi mangta hai. Asli wali, seedha thane se. Kyun, woh mat poochh."); G.wanted.Clear(); goal = "Thane se police gaadi uda"; while (!(G.player.vehicle && G.player.vehicle.id == "PoliceCar")) { target = G.world.station.At("Gate"); yield return null; } var v = G.player.vehicle; v.owned = true; mine.Add(v); Say("Raju", "Utha li kya?! Ab naye doston se peecha chhuda!"); yield return Bring(v, raju, "Police gaadi garage le ja"); Say("Raju", "Ek haath peela paint, kisiko pata nahi chalega. Matlab... lagbhag kisiko.");
        }
        IEnumerator Truck()
        {
            Say("Seth", "Rocket Boys ne mera maal ka truck chhupaya hai. Bhangaar tak le aa, phir apun dono partner."); var yard = Along(Place(now), 300, 130); var v = Park("Truck", yard); Crew(yard, 6, 65, Hard, "Pistol", "Smg", "Bat", "Pistol", "Shotgun"); yield return Go(yard, 34, "Truck dhoond"); Stir(); Say("Rocket Boy", "Seth ka chamcha aaya hai! Fielding laga iski!"); yield return Beat("Pehredaaron ko saaf kar"); yield return Grab(v, "Truck utha"); G.wanted.last = "Shootout reported"; G.wanted.Set(Mathf.Max(2, G.wanted.heat)); yield return Bring(v, At("Bhangaar & Sons").stop, "Truck Bhangaar & Sons le ja"); G.arms.Give("Smg", 120); Say("Seth", "Toh partner, haath mila. SMG bonus samajh.");
        }
        IEnumerator Cards()
        {
            Say("Seth", "Tin Patti gang aaj ek hi jagah baithi hai. Jaake table palat de."); var den = G.gangs.turfs[1].centre; if (G.gangs.Mine(G.gangs.turfs[1])) den = Along(den, 40, 0); Crew(den, 8, 70, Hard, "Smg", "Pistol", "Shotgun", "Pistol", "Rifle"); yield return Go(den, 36, "Patte ke adde pe ja"); Stir(); Say("Teen Ekka", "Mere uthne se pehle koi nahi uthega!"); yield return Beat("Gang ko tod daal"); yield return Shake(); Say("Seth", "Teeno patte khallas. Mausi bula rahi hai, bada matter hai.");
        }
        IEnumerator King()
        {
            Say("Mausi", "Das saal se Kaala Kobra hafta khaata hai. Aaj raat woh khule mein hai. Khel khatam kar."); var lair = Along(G.gangs.turfs[0].centre, 45, 90); Crew(lair, 9, 75, Hard, "Rifle", "Smg", "Shotgun", "Smg", "Pistol"); var boss = G.gangs.Man("Gangster", G.gangs.Stand(lair, 1, 4), "Rifle", 320, foes, lair); boss.loot = 1200; yield return Go(lair, 42, "Kaala Kobra ko dhoond"); Stir(); Say("Kaala Kobra", "Mausi ab bachche bhejne lagi kya?"); yield return Beat("Kaala Kobra aur gang ko nipta"); G.wanted.last = "Gang war"; G.wanted.Set(4); Say("Mausi", "Poora thana nikal pada hai! Bhaag beta, bhaag!"); yield return Shake(); yield return Go(Place(now), 6, "Mausi ke paas wapas ja"); Say("Mausi", "Ab hafta khatam. Baith idhar. Aaj ki chai apun ki taraf se.");
        }
    }
}
