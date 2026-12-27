using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    public enum GameState { Loading, Title, Playing, Paused, Map }
    [Serializable] public class SaveData { public int money = 100, jobs, engine, tyres, brakes, paint; public float rating = 4.5f, hour = 8.5f, sensitivity = 1; public int nights; public List<string> found = new(); public int story, weather; public float armour; public List<string> guns = new(), turfs = new(); public List<int> ammo = new(); public int flights; public float bestFlight, played; }

    /// <summary>How long scripts and physics keep the main thread busy in every picture. Waiting for the screen or the graphics chip is not in it. See <see cref="Game.Balance"/>.</summary>
    [DefaultExecutionOrder(-32000)]
    public class Clock : MonoBehaviour
    {
        /// <summary>Milliseconds in the last picture.</summary>
        public static double Busy { get; private set; } static long from; static void Begin() { if (from == 0) from = System.Diagnostics.Stopwatch.GetTimestamp(); } void FixedUpdate() => Begin(); void Update() => Begin();
        /// <summary>Called by the last script of a picture.</summary>
        public static void Stop() { if (from == 0) return; Busy = (System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; from = 0; }
    }

    /// <summary>Builds every runtime system from the baked world and owns the game state.</summary>
    [DefaultExecutionOrder(-100)]
    public class Game : MonoBehaviour
    {
        public static Game I; public WorldData world; public GameObject room, shopRoom; [NonSerialized] public Home home; [NonSerialized] public Sounds sound; [NonSerialized] public GameState state = GameState.Loading; [NonSerialized] public RoadGraph roads; [NonSerialized] public WorldRenderer render; [NonSerialized] public Player player; [NonSerialized] public CameraRig cam; [NonSerialized] public Traffic traffic; [NonSerialized] public Crowd crowd; [NonSerialized] public Jobs jobs; [NonSerialized] public Hud hud; [NonSerialized] public DayNight day; [NonSerialized] public SaveData save = new(); [NonSerialized] public PhysicsMaterial slick; [NonSerialized] public Vehicle car, auto; [NonSerialized] public Combat combat; [NonSerialized] public Arsenal arms; [NonSerialized] public Wanted wanted; [NonSerialized] public Gangs gangs; [NonSerialized] public Story story; [NonSerialized] public Places places; [NonSerialized] public Rail rail; [NonSerialized] public Animals animals; [NonSerialized] public Phone phone; [NonSerialized] public Shop shop; [NonSerialized] public Roofs roofs; Vector3 kerb; Quaternion kerbRot; [NonSerialized] public float lastHour = 99; [NonSerialized] public Vector3 titleFocus; AudioSource sfx; float saveT, cleanT; bool noSave;
        public static readonly Color[] Paints = { new(.735f, .11f, .1f), new(.95f, .62f, .08f), new(.06f, .3f, .55f), new(.1f, .36f, .26f), new(.86f, .85f, .82f), new(.09f, .09f, .1f) };
        public bool Playing => state == GameState.Playing; public bool testing { get; private set; } public bool HasSave { get; private set; } /// <summary>The city has been loaded again to show the home screen.</summary>
        public Bazaar bazaar; public static bool Again; HumanRig pose; public Vector3 FocusPoint => state is GameState.Title or GameState.Loading || !player ? titleFocus : player.Pos; static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } string SavePath => Arg("-savefile") ?? Path.Combine(Application.persistentDataPath, "save.json");

        void Awake()
        {
            I = this; gameObject.AddComponent<Clock>(); Application.targetFrameRate = -1; QualitySettings.vSyncCount = 1; Time.fixedDeltaTime = 1 / 60f;   /* the bikes are tuned to this: with 50 steps a second a speed breaker throws them 1.5 m into the air */ Time.maximumDeltaTime = .1f; Physics.IgnoreLayerCollision(Layers.Vehicle, Layers.People); foreach (int l in new[] { Layers.Vehicle, Layers.Prop, Layers.Debris }) Physics.IgnoreLayerCollision(Layers.Heap, l); Physics.IgnoreLayerCollision(Layers.Prop, Layers.People); Physics.IgnoreLayerCollision(Layers.People, Layers.People);   // the crowd keeps itself apart, see Solid.cs
            foreach (int l in new[] { Layers.Vehicle, Layers.People }) Physics.IgnoreLayerCollision(Layers.Fighter, l); foreach (int l in new[] { Layers.Vehicle, Layers.People, Layers.Player, Layers.Fighter }) Physics.IgnoreLayerCollision(Layers.Debris, l); Physics.defaultSolverIterations = 8;
            slick = new PhysicsMaterial { dynamicFriction = .25f, staticFriction = .25f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum }; testing = Arg("-autotest") != null; Time.timeScale = 1; noSave = testing && Arg("-savefile") == null;
            try { if (!noSave && File.Exists(SavePath)) save = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)) ?? new SaveData(); HasSave = !noSave && File.Exists(SavePath); } catch (Exception e) { Debug.LogWarning("save ignored: " + e.Message); }
            var edge = GameObject.Find("DistrictEdge"); if (edge) foreach (Transform q in edge.transform) q.gameObject.layer = Layers.Edge;   // stops feet and wheels, but not a view, a bullet or a paraglider
            roads = new RoadGraph(world); render = gameObject.AddComponent<WorldRenderer>(); render.Init(world); var sw = System.Diagnostics.Stopwatch.StartNew(); int cleared = roads.Scan(render); Debug.Log($"Road scan: {roads.blocked.Count(b => b)} streets shut, {cleared} props cleared, {sw.ElapsedMilliseconds} ms"); FindStart(out var p, out var rot); titleFocus = p; Physics.SyncTransforms();
            var d = new GameObject("DayNight"); day = d.AddComponent<DayNight>(); day.hour = save.hour; day.Init(RenderSettings.sun, world.sky); new GameObject("Cinema").AddComponent<Cinema>().Init(world, RenderSettings.sun);
            home = new GameObject("Home").AddComponent<Home>(); home.Init(world.home, room); home.InitShop(world.shop, shopRoom); car = Vehicle.Spawn("Alto", p, rot); car.owned = true; car.visual.Number(0); Repaint(); kerb = p; kerbRot = rot; auto = Vehicle.Spawn("AutoRickshaw", p - rot * Vector3.forward * 4.6f, rot); auto.owned = true; auto.visual.Number(0);
            var wake = home.Wake; player = Player.Create(wake.pos, wake.rot); home.Place(); cam = CameraRig.Create(); cam.yaw = wake.rot.eulerAngles.y; cam.pitch = 8;
            traffic = new GameObject("Traffic").AddComponent<Traffic>(); crowd = new GameObject("Crowd").AddComponent<Crowd>(); jobs = new GameObject("Jobs").AddComponent<Jobs>(); var c = new GameObject("Crime"); combat = c.AddComponent<Combat>(); arms = c.AddComponent<Arsenal>(); wanted = c.AddComponent<Wanted>(); gangs = c.AddComponent<Gangs>(); story = c.AddComponent<Story>(); places = c.AddComponent<Places>(); shop = c.AddComponent<Shop>(); rail = new GameObject("Rail").AddComponent<Rail>(); animals = new GameObject("Animals").AddComponent<Animals>(); phone = c.AddComponent<Phone>(); roofs = new GameObject("Roofs").AddComponent<Roofs>(); new GameObject("SeaBed").AddComponent<SeaBed>(); hud = new GameObject("HUD").AddComponent<Hud>(); hud.Build();
            var cg = cam.cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cg.renderPostProcessing = true; cg.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
            sfx = gameObject.AddComponent<AudioSource>(); sound = new GameObject("Sounds").AddComponent<Sounds>(); bazaar = new GameObject("Bazaar").AddComponent<Bazaar>(); bazaar.Init(world); state = GameState.Title; Stage(); Volume(); Prefs.Apply(); if (testing && !kept) { var at = new GameObject("AutoTest"); DontDestroyOnLoad(at); at.AddComponent<AutoTest>(); }
        }

        /// <summary>A free kerbside spot near the front door, long enough for the car with the auto behind it.</summary>
        void FindStart(out Vector3 pos, out Quaternion rot)
        {
            Physics.SyncTransforms(); float best = 1e9f; pos = Vector3.zero; rot = Quaternion.identity; var door = world.home.door.XZ(); foreach (int e in roads.driveEdges)
            {
                var ed = world.edges[e]; Vector2 a = roads.P(ed.a), b = roads.P(ed.b), d = (b - a).normalized; float L = (a - b).magnitude; if (L < 14 || ed.width < 4.6f) continue; var r = Quaternion.LookRotation(d.X0Z()); for (float t = 9; t < L - 3; t += 1.5f)
                {
                    var m = a + d * t + new Vector2(-d.y, d.x) * (ed.width / 2 - 1.05f); float s = (m - d * 2 - door).magnitude; if (s >= best || Physics.CheckBox(m.X0Z(1) - r * Vector3.forward * 2.3f, new Vector3(.95f, .6f, 5), r, Layers.SolidMask)) continue; best = s; pos = m.X0Z(.05f); rot = r;
                }
            }
            if (best > 1e8f) { int e = roads.driveEdges[0]; var ed = world.edges[e]; pos = ((roads.P(ed.a) + roads.P(ed.b)) / 2).X0Z(.05f); rot = Quaternion.LookRotation((roads.P(ed.b) - roads.P(ed.a)).X0Z()); }
        }

        /// <summary>The scene behind the home screen: the hero alone in an empty street, in the light of late afternoon. He stands in front of where the car is parked, see <see cref="Alone"/>.</summary>
        void Stage()
        {
            day.hour = 17.35f; var c = car.transform; pose = HumanRig.Create(world.people[world.player], transform, "HomeHero"); pose.transform.SetPositionAndRotation(c.position.XZ().X0Z(.03f) + c.forward * 2.75f + c.right * .1f, Quaternion.LookRotation(c.forward + c.right * .35f));
        }
        /// <summary>Where the camera stands for the home screen: low on the road, the hero to the right of the menu.</summary>
        public (Vector3 eye, Quaternion look) HomeView(float t) { if (reel >= 0 && views != null) { var v = views[reel % views.Count]; float k = reelT / 10; var e = Vector3.Lerp(v.a, v.b, k); return (e, Quaternion.LookRotation(v.at - e)); } var c = car.transform; var hero = pose ? pose.transform.position : c.position; var eye = hero + c.forward * 3.5f + c.right * (.95f + .16f * Mathf.Sin(t * .23f)) + Vector3.up * (1.32f + .05f * Mathf.Sin(t * .31f)); return (eye, Quaternion.LookRotation(hero + Vector3.up * 1.02f - eye) * Quaternion.Euler(0, -15, 0)); }
        /// <summary>Nobody but the hero is in the street while the home screen shows him: no people, no traffic, no animals, no parked vehicles. The start screen and the shots of the city have them all back.</summary>
        void Alone(bool on)
        {
            if (on == alone) return; alone = on; foreach (var o in new Component[] { crowd, traffic, animals }) o.gameObject.SetActive(!on); foreach (var v in new[] { car, auto }) if (v) v.visual.gameObject.SetActive(!on);
            if (on) { parked = render.Parked(heroSpot, 140); foreach (int i in parked) render.Hide(i); } else foreach (int i in parked) render.Restore(i);
        }
        bool alone; List<int> parked; int fills; public bool StreetEmpty => alone;
        // ---- when nobody touches the home screen, the city shows itself: one slow shot after another, at different hours
        List<(Vector3 a, Vector3 b, Vector3 at, float hour)> views; int reel = -1; float reelT, dimT, habitT; Vector3 heroSpot; bool dimming;
        void Views()
        {
            views = new(); void Add(Vector3 a, Vector3 b, Vector3 at, float hour) => views.Add((a, b, at, hour)); foreach (var it in world.items) if (WorldData.Kind(world.kitNames[it.asset]) == "SeaLamp") { Shore.Dist(it.pos.XZ(), out var on, out var o2); var o = o2.X0Z(); var s = Vector3.Cross(Vector3.up, o); var p = on.X0Z(); if (views.Count == 0) Add(p + o * 14 + s * 12 + Vector3.up * 3.2f, p + o * 11 - s * 10 + Vector3.up * 2.6f, p - o * 6 - s * 22 + Vector3.up * 5, 17.8f); if (it.pos.z > 0 && views.Count == 1) { Add(p - o * 5 + s * 3 + Vector3.up * 1.7f, p - o * 4 - s * 5 + Vector3.up * 2.2f, p + o * 60 - s * 20 + Vector3.up * 6, 18.35f); break; } }
            foreach (var s in roofs.spots.Take(2)) { var d = (s.target - s.roof).XZ().X0Z().normalized; Add(s.roof + Vector3.up * 5 - d * 3, s.roof + Vector3.up * 9 + d * 10, s.roof + d * 120 + Vector3.up * -4, views.Count % 2 == 0 ? 7.1f : 21.4f); } foreach (var (s, h) in new[] { (world.station, 21.2f), (world.rail, 17.4f), (world.hospital, 8.2f) }) { if (Array.IndexOf(s.marks, "Gate") < 0) continue; var g0 = s.At("Gate"); var f = s.Rot * Vector3.forward; var r = s.Rot * Vector3.right; Add(g0 + f * 13 + r * 9 + Vector3.up * 3, g0 + f * 11 - r * 6 + Vector3.up * 4.4f, s.pos + Vector3.up * 3.5f, h); }
        }
        void Reel()
        {
            float dt = Time.unscaledDeltaTime; if (!pose) return; if (heroSpot == default) heroSpot = pose.transform.position; if (fills < 4) { fills++; if (hud.HomeShot) { hud.Dark(1); dimming = true; dimT = 1; } return; }   // the city fills up in its first pictures. Straight on the home screen nobody sees that
            bool on = hud.Showreel; if (on && views == null) Views();
            if (dimming) { dimT += dt / .55f; hud.Dark(dimT < 1 ? dimT : 2 - dimT); if (dimT >= 1 && dimT - dt / .55f < 1) { reel = on ? reel + 1 : -1; reelT = 0; bool shot = reel >= 0; day.hour = shot ? views[reel % views.Count].hour : 17.35f; titleFocus = shot ? views[reel % views.Count].at.XZ().X0Z() : heroSpot; cam.Snap(); } if (dimT >= 2) { dimming = false; hud.Dark(0); } } else if (on && (reel < 0 || reelT > 9.4f) || !on && reel >= 0) { dimming = true; dimT = 0; }
            Alone(hud.HomeShot && reel < 0); if (reel >= 0) { reelT = Mathf.Min(10, reelT + dt); return; }
            // the hero shifts about
            if ((habitT -= dt) <= 0) { habitT = UnityEngine.Random.Range(7f, 13f); pose.Stand(new[] { "Idle", "LookAround", "LookBehind", "Idle" }[UnityEngine.Random.Range(0, 4)]); }
        }
        /// <summary>Starts from nothing. The game that was saved before stays beside the new one as save_old.json.</summary>
        public void Fresh() { if (!noSave && File.Exists(SavePath)) try { File.Copy(SavePath, Path.Combine(Path.GetDirectoryName(SavePath), "save_old.json"), true); } catch (Exception e) { Debug.LogWarning("no copy of the old save: " + e.Message); } save = new SaveData { weather = save.weather }; Repaint(); Begin(); }
        /// <summary>Saves, and loads the city again behind the home screen.</summary>
        public void GoHome() { Save(); Again = true; Time.timeScale = 1; UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex); }
        static bool kept; /// <summary>For the test: it lives on while the city is loaded again.</summary>
        public static void Keep(AutoTest t) => kept = t;
        public void Volume() => AudioListener.volume = quiet ? 0 : (state is GameState.Paused or GameState.Map ? .25f : 1) * Prefs.Sound;
        public void Begin() { Alone(false); if (heroSpot != default) titleFocus = heroSpot; reel = -1; dimming = false; if (pose) Destroy(pose.gameObject); hud.Dark(0); day.hour = save.hour; lastHour = save.hour; SetState(GameState.Playing); cam.Snap(); hud.Wide(4); hud.Banner("Bhidu Naka, Ghee Town", save.story == 0 ? "Bahar nikal, bhidu. Map pe yellow M dhoond: Mausi ke paas kaam hai." : "Apna ghar, apna raaj. Bed pe jaake game save kar."); }
        public void SetState(GameState s) { state = s; ease = 5; Time.timeScale = s is GameState.Paused or GameState.Map ? 0 : 1; bool free = s != GameState.Playing; Cursor.lockState = free || GameInput.Bot ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free; hud.Refresh(); Volume(); } [NonSerialized] public bool quiet;

        void Update()
        {
            switch (state)
            {
                case GameState.Title: if (hud.SplashUp) { if (GameInput.Any) hud.SkipSplash(); } else hud.MenuTick(); break;
                case GameState.Playing: if (GameInput.Pause) SetState(GameState.Paused); else if (GameInput.Map) SetState(GameState.Map); break;
                case GameState.Paused: if (hud.MenuTick()) break; if (GameInput.Pause) SetState(GameState.Playing); break;
                case GameState.Map: if (GameInput.Map || GameInput.Pause) SetState(GameState.Playing); break;
            }
            if (state == GameState.Title) Reel(); if (!Playing) return; save.played += Time.deltaTime; Balance(); if (lastHour < 7 && day.hour >= 7) Rent(); lastHour = day.hour; if ((saveT += Time.deltaTime) > 20) { saveT = 0; Save(true); } if ((cleanT += Time.deltaTime) > 2) { cleanT = 0; for (int i = Vehicle.All.Count - 1; i >= 0; i--) { var v = Vehicle.All[i]; if (!v.driven && !v.ai && !v.owned && (v.transform.position - player.Pos).sqrMagnitude > 170 * 170) { if (v.propIndex >= 0) render.Restore(v.propIndex); Destroy(v.gameObject); } } }
        }

        /// <summary>Turns a parked prop into a real vehicle.</summary>
        public Vehicle Promote(PropRef r) { if (!r.gameObject.activeSelf) return null; render.Hide(r.index); var m = render.Placement(r.index); var v = Vehicle.Spawn(r.asset, m.GetPosition(), r.transform.rotation * Quaternion.Euler(0, 90, 0)); v.propIndex = r.index; var look = world.looks[world.items[r.index].asset]; if (v.model.paints.Length > 1) v.visual.Tint(look.paint); v.visual.Number(look.plate); return v; }
        public void Repaint() => car.visual.Tint(Paints[save.paint % Paints.Length]);
        [NonSerialized] public bool balance = true; [NonSerialized] public float patience = 20; float full = 1, balT, calm, ease; int pictures, late; double busy; public float Full => full; /// <summary>The last look: the share of late pictures, and how much of the time for one picture went into scripts and physics.</summary>
        public (float late, float main) Health { get; private set; }
        /// <summary>Keeps the pictures coming in time. When the graphics chip is what holds them up, the picture is drawn a little coarser; when it is the processor, crowd and traffic thin out. Both come back when there is room again.
        /// It only acts on pictures that really came late. How busy the chip says it is means little, since it slows itself down whenever it can to save power; but when scripts and physics alone fill most of the time, it is not the chip.</summary>
        void Balance()
        {
            if (!balance) return; float dt = Time.unscaledDeltaTime, beat = Prefs.BeatTime; if (dt > .5f) ease = 3; if ((ease -= Mathf.Min(dt, .1f)) > 0) { balT = 0; pictures = late = 0; busy = 0; return; }   // the first seconds after a start or a pause say nothing. macOS also stops a game whose window is covered
            pictures++; busy += Clock.Busy; if (dt > beat * 1.4f) late++;
            if ((balT += dt) < 1.5f) return; float share = late / (float)pictures, main = (float)(busy / pictures) / (beat * 1000); Health = (share, main); balT = 0; pictures = late = 0; busy = 0; if (share > .05f)
            {
                if (calm < 6) patience = Mathf.Min(240, patience * 1.6f); calm = 0; bool people = full > .55f; if (Prefs.Auto > .71f && (main < .6f || !people)) Prefs.Auto -= .1f; else if (people) { full = Mathf.Max(.55f, full - .08f); Refill(); }   // back again at once: wait longer before the next try
            }
            else if (share < .035f && (calm += share > 0 ? .75f : 1.5f) > patience) { calm = 0; if (Prefs.Auto < .99f) Prefs.Auto += .1f; else if (full < 1) { full = Mathf.Min(1, full + .06f); Refill(); } }
        }
        /// <summary>How many people and vehicles there should be: what the player asked for, and what the computer can manage.</summary>
        public void Refill() { crowd.target = Mathf.RoundToInt(Crowd.Most * full * Prefs.CrowdShare); traffic.target = Mathf.RoundToInt(Traffic.Most * full * Prefs.CrowdShare); traffic.Thin(); crowd.Thin(); }
        /// <summary>The corners taken from the gangs pay every morning.</summary>
        public void Rent() { int r = gangs.Rent; if (r <= 0) return; Earn(r); Sound(Synth.Cash, .5f); hud.Toast($"Hafta aa gaya: {Jobs.Rs(r)}"); }
        /// <summary>After a night, or a bad day, the car and the auto stand in front of the house again if they were wrecked.</summary>
        public void Repair() { if (car.wreck || car.hp < 60) { bool gone = car.wreck; car.Restore(); if (gone) { car.transform.rotation = car.rb.rotation = kerbRot; BringCar(kerb); } } if (!auto || auto.wreck) { if (auto) Destroy(auto.gameObject); auto = Vehicle.Spawn("AutoRickshaw", kerb - kerbRot * Vector3.forward * 4.6f, kerbRot); auto.owned = true; } else auto.Restore(); }

        bool ending; public bool Down { get; private set; } public void Wasted() { if (!ending) StartCoroutine(End(false)); } public void Busted() { if (!ending) StartCoroutine(End(true)); }
        /// <summary>Out cold, or under arrest: the screen says so, and the player starts again outside the hospital or the police station.</summary>
        IEnumerator End(bool arrest)
        {
            ending = true; Down = !arrest; wanted.busted = arrest; player.Fall(); arms.Drop(); jobs.Drop(); story.Fail(arrest ? "Mama log le gaye" : "Tera hi game baj gaya"); Sound(Synth.Sting, .9f); hud.Big(arrest ? Slang.Busted : Slang.Wasted, arrest ? "Chal beta, andar. Chai milegi, bail nahi" : "Kisi ne game set kar diya tera, bhidu", arrest ? new Color(.35f, .62f, 1) : new Color(.9f, .2f, .16f)); if (!arrest) Time.timeScale = .4f; for (float t = 0; t < 3.2f; t += Time.unscaledDeltaTime) { while (!Playing) yield return null; if (!arrest) Time.timeScale = .4f; hud.Dark((t - 2.4f) / .8f); yield return null; }
            Time.timeScale = 1; hud.Dark(1); Down = false; wanted.Wipe(); foreach (var q in Fighter.All) q.Calm(); player.Rise(); int cost = Mathf.Min(save.money, arrest ? 250 : Mathf.Clamp(save.money / 10, 0, 1500)); save.money -= cost; wanted.busted = false; string lost = "";
            if (arrest) { var s = world.station; lost = arms.Confiscate() ? ", aur saamaan bhi jabt" : ""; player.Teleport(s.At("Release") + Vector3.up * .1f); var look = s.Rot * Vector3.forward; player.Face(look); cam.yaw = Quaternion.LookRotation(look).eulerAngles.y; } else { var s = world.hospital; player.Teleport(s.At("Wake") + Vector3.up * .1f); var look = s.Rot * Vector3.forward; player.Face(look); cam.yaw = Quaternion.LookRotation(look).eulerAngles.y; } cam.pitch = 8; cam.Snap(); Repair(); { var s = arrest ? world.station : world.hospital; cam.Reveal(s.At(arrest ? "Release" : "Wake") + s.Rot * (arrest ? new Vector3(0, 8.8f, -6) : new Vector3(-1.45f, 3.8f, -2.9f)), arrest ? 9 : 7); hud.Wide(5); hud.Moved(); } yield return new WaitForSecondsRealtime(.4f);
            hud.Banner(arrest ? "Maamu Naka Thana" : "Ghee Town General Hospital", arrest ? $"Bail pe bahar. Setting ho gayi: {Jobs.Rs(cost)}{lost}" : $"Discharge mil gaya. {Jobs.Rs(cost)} kaat liye"); for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / .5f) { hud.Dark(t); yield return null; } hud.Dark(0); ending = false; Save();
        }
        public void BringCar(Vector3 p) { car.Restore(); car.transform.position = p + Vector3.up * .2f; car.rb.position = car.transform.position; car.Unstick(); }

        public void Earn(int v) => save.money += v;
        public bool Spend(int v) { if (save.money < v) { hud.Toast("Paisa kam hai, bhidu"); return false; } save.money -= v; return true; }
        public void Sound(AudioClip c, float v = .6f) => sfx.PlayOneShot(c, v * Prefs.Effects);
        public void Crash(Vehicle v, float speed, Vector3 at) { if (!v.driven) return; if (speed > 2.5f) { float hard = Mathf.Clamp01(speed / 20); cam.Shake(hard * .5f); var dir = (v.transform.position - at).XZ().X0Z(); if (dir.sqrMagnitude > .01f) cam.Impulse(dir.normalized, Mathf.Clamp01((speed - 3f) / 14f)); } jobs.Bump(speed); }
        public void PedestrianHit(Vector3 p, float speed) { int fine = Mathf.Min(save.money, 60); save.money -= fine; save.rating = Mathf.Max(1, save.rating - .15f); Sound(Synth.Step, 1); crowd.Scare(p, 22); hud.Toast($"“{Slang.Pick(Slang.Knocked)}”   Fine {Jobs.Rs(fine)}"); }
        readonly Plane[] planes = new Plane[6];
        public bool InView(Vector3 p, float r) { GeometryUtility.CalculateFrustumPlanes(cam.cam, planes); return GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up, Vector3.one * r)); }

        /// <summary>later: the file is written beside the game, so that the picture never waits for the disk.</summary>
        public bool Save(bool later = false)
        {
            if (state == GameState.Title) return false; save.hour = day.hour; if (noSave) return true; try { var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)); arms.Stash(copy); string text = JsonUtility.ToJson(copy), path = SavePath; int no = ++saves; if (later) System.Threading.Tasks.Task.Run(() => { try { Write(path, text, no); } catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); } }); else Write(path, text, no); return true; } catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); return false; }
        }
        static int saves, saved; static readonly object gate = new(); static void Write(string path, string text, int no) { lock (gate) { if (no < saved) return; saved = no; File.WriteAllText(path + ".new", text); if (File.Exists(path)) File.Replace(path + ".new", path, null); else File.Move(path + ".new", path); } }   // whole or not at all, and never an old one over a newer one
        void OnApplicationQuit() { if (player && state != GameState.Title) Save(); }
        void OnApplicationFocus(bool f) { if (!f && state == GameState.Playing && !GameInput.Bot && !testing) SetState(GameState.Paused); }
    }
}
