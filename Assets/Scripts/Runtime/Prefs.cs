using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GheeTown
{
    /// <summary>The player's own settings. They belong to the computer, not to a saved game.</summary>
    public static class Prefs
    {
        static readonly Dictionary<string, float> here = new(); static bool Test => Game.I && Game.I.testing;
        // A test never touches the player's own settings: it gets the defaults, or, when it tests saving, settings under names of its own.
        static readonly bool Saves = Array.IndexOf(Environment.GetCommandLineArgs(), "-savefile") >= 0; static bool Keeps => !Test || Saves; static string N(string n) => Test ? "test_" + n : n;
        static readonly string[] Names = { "sound", "music", "city", "effects", "cinema", "bright", "fov", "motion", "sharp", "shadows", "range", "folk", "frames", "counter", "mouse", "aimmouse", "invert", "latch", "hard", "day", "hud", "talk" };
        static float Get(string n, float d) => here.TryGetValue(n, out float v) ? v : here[n] = Keeps ? PlayerPrefs.GetFloat(N(n), d) : d; static void Set(string n, float v) { here[n] = v; if (!Keeps) return; PlayerPrefs.SetFloat(N(n), v); PlayerPrefs.Save(); }
        static int I(string n, int d) => Mathf.RoundToInt(Get(n, d));
        // sound
        public static float Sound { get => Get("sound", 1); set => Set("sound", Mathf.Clamp01(value)); } public static float Music { get => Get("music", .8f); set => Set("music", Mathf.Clamp01(value)); } public static float City { get => Get("city", 1); set => Set("city", Mathf.Clamp01(value)); } public static float Effects { get => Get("effects", 1); set => Set("effects", Mathf.Clamp01(value)); }
        // picture
        public static int Cinema { get => I("cinema", 2); set => Set("cinema", value); } public static float Bright { get => Get("bright", .5f); set => Set("bright", Mathf.Clamp01(value)); } public static float View { get => Get("fov", .5f); set => Set("fov", Mathf.Clamp01(value)); } public static float Motion { get => Get("motion", 1); set => Set("motion", Mathf.Clamp01(value)); }
        public static int Sharp { get => I("sharp", 3); set => Set("sharp", value); } public static int Shadows { get => I("shadows", 2); set => Set("shadows", value); } public static int Range { get => I("range", 1); set => Set("range", value); } public static int Folk { get => I("folk", 2); set => Set("folk", value); } public static int Frames { get => I("frames", 1); set => Set("frames", value); } public static bool Counter { get => I("counter", 0) > 0; set => Set("counter", value ? 1 : 0); }
        // controls
        public static float Mouse { get => Get("mouse", .4f); set => Set("mouse", Mathf.Clamp01(value)); } public static float AimMouse { get => Get("aimmouse", .5f); set => Set("aimmouse", Mathf.Clamp01(value)); } public static bool Invert { get => I("invert", 0) > 0; set => Set("invert", value ? 1 : 0); } public static bool Latch { get => I("latch", 0) > 0; set => Set("latch", value ? 1 : 0); }
        // the game
        public static int Hard { get => I("hard", 1); set => Set("hard", value); } public static int Day { get => I("day", 1); set => Set("day", value); } public static int Screen_ { get => I("hud", 0); set => Set("hud", value); } public static bool Talk { get => I("talk", 1) > 0; set => Set("talk", value ? 1 : 0); }
        public static int Key(Act a, int d) => I("key" + a, d); public static void Key(Act a, UnityEngine.InputSystem.Key k) => Set("key" + a, (int)k);

        public static readonly string[] Presets = { "Battery saver", "Balanced", "High", "Best", "Your own" }, Sharps = { "60 %", "75 %", "88 %", "100 %" }, Shades = { "Near only", "Medium", "Far", "Very far" }, Ranges = { "Short", "Normal", "Far" }, Folks = { "Quiet", "Normal", "Full" }, Rates = { "30", "60", "No limit" }, Hards = { "Easy", "Normal", "Hard" }, Days = { "12 minutes", "24 minutes", "48 minutes" }, Screens = { "Everything", "Only what matters", "Nothing" };
        static readonly (int sharp, int shade, int range, int folk)[] Sets = { (1, 0, 0, 0), (2, 1, 1, 1), (3, 2, 1, 2), (3, 3, 2, 2) };
        public static int Preset { get { for (int i = 0; i < Sets.Length; i++) if (Sets[i] == (Sharp, Shadows, Range, Folk)) return i; return 4; } set { var s = Sets[Mathf.Clamp(value, 0, 3)]; Sharp = s.sharp; Shadows = s.shade; Range = s.range; Folk = s.folk; Apply(); } }

        /// <summary>The slider runs from a quarter of the normal speed to about two and a half times.</summary>
        public static float Look => Mathf.Pow(2, (Mouse - .4f) * 2.6f) * (Mouse < .4f ? Mathf.Lerp(.45f, 1, Mouse / .4f) : 1); public static float AimLook => Mathf.Lerp(.2f, .9f, AimMouse);
        public static float Fov => Mathf.Lerp(50, 74, View); public static float CrowdShare => Folk switch { 0 => .45f, 1 => .75f, _ => 1 }; public static float DamageShare => Hard switch { 0 => .55f, 2 => 1.45f, _ => 1 }; public static float DayMinutes => Day switch { 0 => 12, 2 => 48, _ => 24 };

        static bool copied; /// <summary>Hands the picture settings to the renderer.</summary>
        public static void Apply()
        {
            var g = Game.I; if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a) { a.renderScale = Mathf.Max(.5f, (Sharp switch { 0 => .6f, 1 => .75f, 2 => .88f, _ => 1 }) * auto); Shade(a); a.msaaSampleCount = Sharp == 0 ? 2 : 4; }
            if (!Application.isEditor && !Test) Beat();
            if (!g) return; if (g.render) g.render.detailDistance = Range switch { 0 => 85, 2 => 170, _ => 125 }; if (g.day) g.day.minutesPerDay = DayMinutes; if (g.crowd) g.Refill();
        }
        static float auto = 1; /// <summary>How much of the sharpness that the player asked for the graphics chip can manage at the moment, see Game.Balance.</summary>
        public static float Auto { get => auto; set { value = Mathf.Clamp(value, .7f, 1); if (Mathf.Approximately(value, auto)) return; auto = value; Apply(); } }
        /// <summary>How long one picture stands when all goes well, in seconds.</summary>
        public static float BeatTime { get { float hz = (float)Screen.currentResolution.refreshRateRatio.value; return Mathf.Max(1, QualitySettings.vSyncCount) / (hz < 40 ? 60 : hz); } }
        static bool dim; static void Shade(UniversalRenderPipelineAsset a) { float far = Shadows switch { 0 => 38, 1 => 70, 2 => 110, _ => 170 }; a.shadowDistance = dim ? Mathf.Min(far, 64) : far; a.shadowCascadeCount = Shadows > 1 && !dim ? 3 : 2; }
        /// <summary>By moonlight and under storm clouds nobody sees a shadow 60 m away: two finer shadow maps do instead of three.</summary>
        public static void Dim(bool on) { if (on == dim) return; dim = on; if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a) Shade(a); }
        /// <summary>The screen gives the beat: every picture stays for the same number of its refreshes. A timer of our own would drift against it and let some pictures stand twice as long as others.</summary>
        public static void Beat() { float hz = (float)Screen.currentResolution.refreshRateRatio.value; if (hz < 40) hz = 60; QualitySettings.vSyncCount = Frames == 2 ? 1 : Mathf.Clamp(Mathf.RoundToInt(hz / (Frames == 0 ? 30 : 60)), 1, 4); Application.targetFrameRate = -1; }
        /// <summary>Everything as it was on the first day.</summary>
        public static void Reset() { here.Clear(); if (Keeps) { foreach (var n in Names) PlayerPrefs.DeleteKey(N(n)); foreach (Act a in Enum.GetValues(typeof(Act))) PlayerPrefs.DeleteKey(N("key" + a)); PlayerPrefs.Save(); } GameInput.Load(); Apply(); Game.I.Volume(); }
    }
}
