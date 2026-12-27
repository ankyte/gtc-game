using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>The recorded sounds: street noise that follows the scene, engine loops and the radio. Tools/sounds.sh cuts them from ../sounds.</summary>
    public class Sounds : MonoBehaviour
    {
        AudioSource market, birds; AudioClip roof; public AudioSource street, radio, rain; AudioLowPassFilter streetLow, radioLow, rainLow; AudioClip[] songs; int song = -1; public bool radioOn = true, homeOn; float scan, traffic, voices, wide, at, duck, duckHold; bool live; public float StreetLevel { get; private set; }
        static readonly AnimationCurve LogCurve = new(
            new Keyframe(0f, 1f, 0f, 0f),
            new Keyframe(.06f, 1f, 0f, -2.5f),
            new Keyframe(.18f, .52f, -3.2f, -2.1f),
            new Keyframe(.40f, .22f, -1.0f, -.75f),
            new Keyframe(.70f, .06f, -.35f, -.25f),
            new Keyframe(1f, 0f, -.12f, 0f)
        );
        /// <summary>Logarithmic-style 3D distance rolloff that cleanly reaches zero at maxDistance.</summary>
        public static void Rolloff(AudioSource a, float min, float max, int prio = 96) { a.minDistance = min; a.maxDistance = max; a.priority = prio; a.rolloffMode = AudioRolloffMode.Custom; a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, LogCurve); }
        /// <summary>Briefly ducks music and city ambience so explosions, sirens and close gunfire sit cleanly on top.</summary>
        public void Duck(float amount, float hold = .45f) { duck = Mathf.Max(duck, Mathf.Clamp01(amount)); duckHold = Mathf.Max(duckHold, hold); }
        static AudioClip Clip(string n) => Resources.Load<AudioClip>("Audio/" + n);
        static readonly Dictionary<string, AudioClip[]> sets = new(); static int turn;
        /// <summary>One of several takes of the same sound, never the same one twice running.</summary>
        internal static AudioClip Take(string n) { if (!sets.TryGetValue(n, out var l)) { var q = new List<AudioClip>(); if (Clip(n) is { } one) q.Add(one); for (int i = 0; Clip(n + i) is { } c; i++) q.Add(c); sets[n] = l = q.ToArray(); foreach (var c in l) c.LoadAudioData(); } if (l.Length == 0) return null; return l[(turn += Random.Range(1, Mathf.Max(2, l.Length))) % l.Length]; }
        public static void Ready() { foreach (var n in new[] { "ShotPistol", "ShotSmg", "ShotShotgun", "ShotRifle", "StepRoad", "StepFloor", "StepSand", "StepWet", "SirenWail", "SirenYelp", "SirenFast", "TrainRun", "TrainHorn", "Explosion", "HornCar", "HornHold", "Bhopu", "CarHandle", "CarDoorOpen", "CarDoorClose", "TruckDoorClose", "Skid", "CrashBig", "Crash", "Scrape", "Glass", "BodyFall", "BodyHit", "Punch", "Whoosh", "Cloth", "Grunt", "ScreamMan", "ScreamWoman", "Ricochet", "Reload", "DoorOpen", "DoorClose", "Thump", "EngineStart", "Splash", "Stroke", "Bubbles", "Gasp", "Flap", "BikeFall", "WoodBreak", "Hood", "Cash", "Cat", "Cow", "Crow", "Debris", "Dog", "FireLoop", "Gull", "Handbrake", "ScreamCrowd", "Thunder" }) Take(n); }
        /// <summary>One take of a set by name, from Assets/Resources/Audio.</summary>
        public static AudioClip Any(string set) { var c = Take(set); return c ? c : Synth.Punch; } public static AudioClip Fall => Any("BodyFall");
        public static AudioClip Shot(string gun) => Take("Shot" + gun); public static AudioClip Explosion => Take("Explosion"); public static AudioClip TrainRun => Take("TrainRun"); public static AudioClip TrainHorn => Take("TrainHorn");
        /// <summary>Autos squeeze a bhopu, everything else has the car horn: deep on a bus or truck, high on a scooter.</summary>
        public static bool Bhopu(string id) => id == "AutoRickshaw"; public static AudioClip Toot(string id) => Take(Bhopu(id) ? "Bhopu" : "HornCar"); public static AudioClip HornHeld(string id) => Bhopu(id) ? Clip("Bhopu0") : Take("HornHold");
        public static float HornPitch(string id) => id switch { "Bus" or "Truck" => .72f, "Jcb" => .78f, "MiniTruck" or "PoliceVan" or "Fortuner" or "Thar" => .92f, "Scooter" or "Motorbike" => 1.2f, "Ola" or "Vespa" => 1.34f, "Alto" or "Nano" or "Maruti800" or "Taxi" => 1.07f, _ => 1 };
        /// <summary>Vans yelp, cars take turns between the long wail and the fast one, so that two of them never sound the same.</summary>
        public static AudioClip Siren(bool van, int k) => Take(van ? "SirenYelp" : k % 2 == 0 ? "SirenWail" : "SirenFast");
        /// <summary>A footstep that suits the ground: floors, wet streets, paved roads, or the sand and dust of the lanes and open plots.</summary>
        public static string Ground(Vector3 p)
        {
            var g = Game.I; if (g.home.Inside || p.y > .45f) return "Floor"; if (g.day.Wet > .35f && !Physics.Raycast(p + Vector3.up * 1.9f, Vector3.up, 9, Layers.WorldMask)) return "Wet"; if (p.y > .085f) return "Road";
            return g.roads.Nearest(p.XZ(), false, out int e, out var on) && (on - p.XZ()).magnitude < g.world.edges[e].width / 2 + 2.2f ? "Road" : "Sand";
        }
        public static AudioClip Step(Vector3 p) => Take("Step" + Ground(p));
        public bool HomeMusic => homeOn; public bool RadioPlaying => radio.isPlaying; public string Song => song >= 0 ? songs[song].name : ""; public int SongCount => songs.Length; public AudioClip[] Songs => songs;

        void Awake()
        {
            AudioSource S(string n, out AudioLowPassFilter f) { var g = new GameObject(n); g.transform.parent = transform; var s = g.AddComponent<AudioSource>(); s.spatialBlend = 0; s.volume = 0; s.playOnAwake = false; s.priority = 0; f = g.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = 22000; return s; }
            street = S("Street", out streetLow); street.clip = Clip("Street"); street.loop = true; street.time = Random.Range(0, street.clip.length * .9f); street.Play(); market = S("Market", out _); market.clip = Clip("Market"); birds = S("Birds", out _); birds.clip = Clip("Birds"); foreach (var q in new[] { market, birds }) if (q.clip) { q.loop = true; q.time = Random.Range(0, q.clip.length * .9f); q.Play(); } roof = Clip("RainRoof"); rain = S("Rain", out rainLow); rain.clip = Synth.Rain; rain.loop = true; radio = S("Radio", out radioLow); songs = Resources.LoadAll<AudioClip>("Audio/Radio").OrderBy(c => c.name).ToArray();
        }

        /// <summary>How loud the city should be here, from 0 to 1: wide busy roads by day are loud, gullies and nights are quiet, walls and windows muffle it.</summary>
        void Update()
        {
            var g = Game.I; float dt = Time.unscaledDeltaTime; var v = g.player ? g.player.vehicle : null; bool inside = g.home.Shown; var p = g.FocusPoint.XZ();
            if ((scan -= dt) <= 0)
            {
                scan = .4f; float near = 1e9f; foreach (int i in g.roads.driveEdges) { var e = g.world.edges[i]; if (e.width < WorldData.Wide) continue; var a = g.roads.P(e.a); var d = g.roads.P(e.b) - a; near = Mathf.Min(near, (a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude) - p).sqrMagnitude); }
                wide = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(7, 75, Mathf.Sqrt(near))); int n = 0; foreach (var c in g.traffic.cars) if ((c.pos.XZ() - p).sqrMagnitude < 45 * 45) n++; traffic = Mathf.Clamp01(n / 20f); n = 0; foreach (var q in g.crowd.people) if ((q.transform.position.XZ() - p).sqrMagnitude < 22 * 22) n++; voices = Mathf.Clamp01(n / 22f);
            }
            float hour = g.day.hour, rush = hour is > 8 and < 11 or > 17 and < 21 ? 1.12f : 1, want = Mathf.Lerp(.2f, .78f, wide) * Mathf.Lerp(.75f, 1.15f, traffic) * Mathf.Lerp(1, .42f, g.day.Night) * rush, cut = 22000; bool closed = v && !v.spec.showRider, music = radio.isPlaying;
            if (inside) { want *= .13f; cut = 650; } else if (closed) { want *= .5f; cut = 2200; } if (v && music) want *= .6f; if (g.state == GameState.Title) want *= .7f;
            if (g.phone && g.phone.Playing) { want *= .42f; cut = Mathf.Min(cut, 3200); }   // headphones on
            if (duckHold > 0) duckHold -= dt; else duck = Mathf.MoveTowards(duck, 0, dt * .85f);
            float duckMul = 1 - duck * .65f;
            float k = 1 - Mathf.Exp(-dt * 2.2f); StreetLevel = Mathf.Lerp(StreetLevel, Mathf.Clamp01(want), k); street.volume = StreetLevel * Prefs.City * duckMul * (1 - .85f * SeaBed.Under) * (g.player && g.player.Gliding ? Mathf.Clamp01(1 - g.player.Height / 90) * .7f + .3f : 1); streetLow.cutoffFrequency = Mathf.Lerp(streetLow.cutoffFrequency, cut, inside ? 1 : k * 2);
            // voices of a market in the lanes by day, birds at dawn, both only in the open
            float open = inside ? 0 : closed ? .25f : 1; if (g.phone && g.phone.Playing) open *= .4f; float day = 1 - g.day.Night, folk = voices; market.volume = Mathf.Lerp(market.volume, open * folk * Mathf.Lerp(.2f, 1, day) * .34f * (1 - g.day.Rain * .6f) * Prefs.City * duckMul * (1 - SeaBed.Under), k); birds.volume = Mathf.Lerp(birds.volume, open * (hour is > 5 and < 9 ? .3f : .10f * day) * (1 - g.day.Rain) * (1 - wide * .6f) * Prefs.City * duckMul * (1 - SeaBed.Under), k);
            var drops = closed && roof ? roof : Synth.Rain; if (rain.clip != drops) { bool on = rain.isPlaying; rain.clip = drops; if (on) rain.Play(); }
            float fall = g.day.Rain, drum = fall * (inside ? .16f : closed ? .5f : .42f); rain.volume = Mathf.MoveTowards(rain.volume, drum * Prefs.City, dt * .6f); rainLow.cutoffFrequency = inside ? 900 : closed ? 2600 : 12000; if (rain.volume > .003f && !rain.isPlaying) rain.Play(); else if (rain.volume <= .003f && rain.isPlaying) rain.Stop();
            Radio(g, v, g.home.AtHome && inside, dt);
        }

        // ---- radio
        void Radio(Game g, Vehicle v, bool inside, float dt)
        {
            bool place = inside || (v && !v.spec.twoWheel); if (GameInput.Radio && g.Playing && place && !g.home.Busy) NextSong(); bool menu = g.state == GameState.Title && !g.hud.SplashUp, play = songs.Length > 0 && (menu || g.state != GameState.Title && !(g.phone && g.phone.Playing) && (inside ? homeOn : place && radioOn));
            float to = !play ? 0 : menu ? .36f : inside ? .42f * Mathf.Lerp(1, .55f, Mathf.InverseLerp(1.5f, 8, (g.home.Music - g.player.Pos).XZ().magnitude)) : v.spec.showRider ? .4f : .5f; to *= (Prefs.Music / .8f) * (1 - duck * .52f); radio.volume = Mathf.MoveTowards(radio.volume, to, dt * (menu ? .3f : 2.8f)); radioLow.cutoffFrequency = inside ? 6500 : 20000;
            if (play)
            {
                if (song < 0) Tune(Random.Range(0, songs.Length)); else if (!live) { radio.Stop(); radio.mute = false; radio.time = Mathf.Min(at, radio.clip.length - .5f); radio.Play(); live = true; }
                else if (radio.isPlaying) at = radio.time; else if (at > radio.clip.length - 1.5f) Tune((song + 1) % songs.Length); else live = false;
            }
            else if (live && radio.volume <= .001f) { at = radio.time; radio.Stop(); radio.mute = true; live = false; }   // stopped outright and silenced, and it picks the song up again from here
        }
        void Tune(int i) { song = i; live = true; at = 0; radio.Stop(); radio.mute = false; radio.clip = songs[i]; radio.time = 0; radio.Play(); if (Game.I.state == GameState.Title) return; var n = songs[i].name.Split(" - "); Game.I.hud.Toast(n.Length > 1 ? $"Radio:  {n[0]}, {n[1]}" : "Radio:  " + n[0]); }
        /// <summary>Steps through the songs, then off, then the first song again.</summary>
        public void NextSong()
        {
            bool inside = Game.I.home.AtHome, on = inside ? homeOn : radioOn; if (songs.Length == 0) return; if (!on) { if (inside) homeOn = true; else radioOn = true; Tune(0); }
            else if (song == songs.Length - 1) { if (inside) homeOn = false; else radioOn = false; Game.I.hud.Toast("Radio off"); } else Tune(song + 1);
        }

        // ---- engines: one recording ticking over, one pulling, mixed by effort
        public class Engine
        {
            readonly float own; readonly AudioSource idle, run; readonly Spec spec; readonly float gain; float rev;
            public Engine(GameObject g, Spec s, float blend, float far, float volume)
            {
                spec = s; gain = volume; AudioSource A(string n) { var a = g.AddComponent<AudioSource>(); a.clip = Clip(n); a.loop = true; a.playOnAwake = false; a.volume = 0; a.spatialBlend = blend; a.dopplerLevel = .3f; if (blend > .9f) Sounds.Rolloff(a, 4, far, 160); else { a.minDistance = 4; a.maxDistance = far; a.rolloffMode = AudioRolloffMode.Logarithmic; a.priority = 32; } return a; }
                string k = s.engine == 0 ? "Auto" : s.engine == 2 ? "Truck" : s.twoWheel ? "Bike" : "Car"; own = k is "Truck" ? 1.35f : k is "Bike" ? .8f : 1; if (!Clip(k + "Idle") || !Clip(k + "Run")) { k = "Car"; own = 1; } idle = A(k + "Idle"); run = A(k + "Run");
            }
            public bool On => run.isPlaying; public float Level => run.volume + idle.volume; public float Pitch => run.pitch;
            public void Play() { if (On) return; idle.time = Random.Range(0, idle.clip.length * .9f); run.time = Random.Range(0, run.clip.length * .9f); idle.Play(); run.Play(); }
            public void Stop() { idle.Stop(); run.Stop(); rev = 0; }
            /// <summary>For cars with a gearbox: revs from 0 to 1.</summary>
            public void Rev(float rpm, float effort, float loud, float dt)
            {
                float to = spec.engine == 0 ? .62f + .62f * rpm : .46f + .92f * rpm; rev = Mathf.Lerp(rev, to, 1 - Mathf.Exp(-13 * dt)); run.pitch = spec.pitch * own * rev; idle.pitch = spec.pitch * own * (.92f + .3f * rpm); float pull = Mathf.Clamp01((rpm - .15f) * 3.2f + effort * .5f); run.volume = Mathf.Lerp(run.volume, gain * loud * Prefs.Effects * pull * (.40f + .60f * Mathf.Max(effort, rpm * .45f)), 1 - Mathf.Exp(-9 * dt)); idle.volume = Mathf.Lerp(idle.volume, gain * loud * Prefs.Effects * .6f * (1 - pull * .85f), 1 - Mathf.Exp(-7 * dt));
            }
            /// <summary>speed is 0 to 1 of the top speed, effort is how far the throttle is pressed.</summary>
            public void Set(float speed, float effort, float loud, float dt)
            {
                float gear = speed < .02f ? 0 : Mathf.Repeat(speed * 3.2f, 1), to = spec.engine == 0 ? .74f + .26f * gear + .18f * speed + .12f * effort : .56f + .42f * gear + .3f * speed + .16f * effort; rev = Mathf.Lerp(rev, to, dt * 6); run.pitch = spec.pitch * own * rev; idle.pitch = spec.pitch * own * (.95f + .25f * rev);
                float pull = Mathf.Clamp01(speed * 5 + effort * .75f); run.volume = Mathf.Lerp(run.volume, gain * loud * Prefs.Effects * pull * (.42f + .58f * Mathf.Max(effort, speed * .6f)), dt * 6); idle.volume = Mathf.Lerp(idle.volume, gain * loud * Prefs.Effects * .6f * (1 - pull * .85f), dt * 6);
            }
        }
    }
}
