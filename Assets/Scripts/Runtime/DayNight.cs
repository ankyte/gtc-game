using UnityEngine;

namespace GheeTown
{
    /// <summary>The time of day and the monsoon. Everything that has to agree about the light reads the values set here: sky, haze, sea, puddles, lamps.</summary>
    public class DayNight : MonoBehaviour
    {
        public float hour = 8.5f, minutesPerDay = 24; public float Night { get; private set; }
        /// <summary>How hard it rains, how wet the streets are and how far the sky has closed over, each from 0 to 1.</summary>
        public float Rain { get; private set; } public float Wet { get; private set; } public float Cloud { get; private set; }
        public static readonly string[] Modes = { "Monsoon, on and off", "Clear", "Heavy rain" };
        Light sun; Light[] lamps; float lampT, spell, flash, flashAt, thunder; bool raining, first = true; float hard = 1;

        // hour: zenith, middle, horizon, glow around the sun, sunlight, its strength, light from the sky
        struct Hour { public float t, sun; public Color top, mid, low, glow, col, amb; }
        static Color C(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c.linear; }
        static Hour H(float t, string top, string mid, string low, string glow, string col, float sun, string amb) => new() { t = t, sun = sun, top = C(top), mid = C(mid), low = C(low), glow = C(glow), col = C(col), amb = C(amb) };
        static readonly Hour[] Table =
        {
            H(0, "0A0F1E", "141A2C", "3A2E2A", "000000", "8FA6D8", .30f, "262D44"), H(4.6f, "0A0F1E", "141A2C", "382E2E", "000000", "8FA6D8", .28f, "262D44"), H(5.4f, "101830", "2A2F4C", "6A4A48", "40241A", "8FA6D8", .10f, "33384E"),
            H(6.2f, "2E4672", "8A7E96", "F0A878", "FF8A48", "FF9A5C", .6f, "82849A"), H(7.2f, "3F6AA8", "A8B4C4", "F2CFA8", "FFC080", "FFC48A", 1.7f, "A0A6B4"), H(9.5f, "3E76BE", "8FB6DC", "DDDAD0", "C8BCA0", "FFE9CC", 2.1f, "A9B5C4"),
            H(13, "3672BE", "82AEDC", "D6DCDC", "B8B4A8", "FFF8EC", 2.3f, "B4C0CC"), H(16.5f, "3E6EAE", "9AB0C8", "E6D4B4", "F0D098", "FFDFAE", 2, "ADB0B4"), H(17.5f, "42639A", "B0A89E", "F6BC78", "FFAC52", "FFA95E", 1.95f, "98949A"), H(18.2f, "34508C", "A08A8E", "F6A05A", "FF8430", "FF8A40", 1.4f, "80788A"),
            H(18.8f, "25356A", "76557C", "E07048", "FF5A24", "FF7440", .55f, "545068"), H(19.5f, "17244C", "34396A", "7E4A56", "66281C", "8FA6D8", .12f, "383F60"), H(20.8f, "0A0F1E", "141A2C", "3A2E2A", "000000", "8FA6D8", .30f, "262D44"), H(24, "0A0F1E", "141A2C", "3A2E2A", "000000", "8FA6D8", .30f, "262D44")
        };
        static Hour At(float h) { int i = 1; while (Table[i].t < h && i < Table.Length - 1) i++; Hour a = Table[i - 1], b = Table[i]; float k = Mathf.InverseLerp(a.t, b.t, h); return new Hour { sun = Mathf.Lerp(a.sun, b.sun, k), top = Color.Lerp(a.top, b.top, k), mid = Color.Lerp(a.mid, b.mid, k), low = Color.Lerp(a.low, b.low, k), glow = Color.Lerp(a.glow, b.glow, k), col = Color.Lerp(a.col, b.col, k), amb = Color.Lerp(a.amb, b.amb, k) }; }

        public void Init(Light s, Material skyMat)
        {
            sun = s; RenderSettings.skybox = skyMat; lamps = new Light[12]; for (int i = 0; i < lamps.Length; i++) { var g = new GameObject("StreetLight" + i); g.transform.parent = transform; g.transform.rotation = Quaternion.Euler(90, 0, 0); var l = lamps[i] = g.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 132; l.innerSpotAngle = 50; l.range = 22; l.intensity = 300; l.color = new Color(1, .74f, .42f); l.enabled = false; }
            var air = Game.I.world.air; string[] n = { "_GtcGrain", "_GtcGrainN", "_GtcClouds", "_GtcSea", "_GtcSeaN", "_GtcWear" }; for (int i = 0; i < Mathf.Min(n.Length, air.Length); i++) Shader.SetGlobalTexture(n[i], air[i]); var wd = Game.I.world; if (wd.soil) { wd.soil.anisoLevel = 4; wd.soilN.anisoLevel = 1; Shader.SetGlobalTexture("_GtcSoil", wd.soil); Shader.SetGlobalTexture("_GtcSoilN", wd.soilN); Shader.SetGlobalTexture("_GtcStreet", wd.street); var lo = wd.mapCentre / wd.mapSize - Vector2.one * .5f; Shader.SetGlobalVector("_GtcStreetAt", new Vector4(1 / wd.mapSize, 1 / wd.mapSize, -lo.x, -lo.y)); } spell = Random.Range(90f, 200f); Weather(0); Apply();
        }

        /// <summary>Changes the weather at once, without waiting for the clouds.</summary>
        public void Skip(int mode) { Game.I.save.weather = mode; raining = mode == 2; hard = 1; Rain = raining ? 1 : 0; Wet = Rain; Cloud = Rain; Apply(); }

        /// <summary>For the tests: how much of the next seconds it rains.</summary>
        public float Forecast(float secs) { float wet = 0; for (float t = 0; t < secs; t += .5f) { Weather(.5f); if (Rain > .1f) wet += .5f; } return wet; }
        void Weather(float dt)
        {
            int mode = Game.I.save.weather; if ((spell -= dt) <= 0) { raining = !raining; spell = raining ? Random.Range(150f, 300f) : Random.Range(140f, 280f); hard = Random.Range(.45f, 1f); }   // the wet half of the year: about as much rain as dry sky
            bool on = mode == 2 || mode == 0 && raining; float to = on ? mode == 2 ? 1 : hard : 0, clouds = on ? 1 : mode == 0 ? spell < 45 ? Mathf.Lerp(1, .3f, spell / 45) : .3f : .06f; if (first) { first = false; Cloud = clouds; }
            Cloud = Mathf.MoveTowards(Cloud, clouds, dt / 26); Rain = Mathf.MoveTowards(Rain, Cloud > .8f ? to : 0, dt / 11); Wet = Mathf.MoveTowards(Wet, Rain > .05f ? 1 : 0, dt / (Rain > .05f ? 22 : 95));
            if (Rain > .6f && (thunder -= dt) <= 0) { if (flashAt <= 0) { flashAt = Time.time; thunder = Random.Range(.7f, 3.2f); } else { flashAt = 0; thunder = Random.Range(14f, 48f); if (!Game.I.quiet) Game.I.Sound(Synth.Thunder, Game.I.home.Shown ? .18f : .5f); } } else if (Rain <= .6f) { flashAt = 0; thunder = Random.Range(6f, 20f); }
            float f = flashAt > 0 ? Time.time - flashAt : 9; flash = f < .09f ? 1 : f < .16f ? .15f : f < .24f ? .8f : f < .7f ? .5f * (1 - (f - .24f) / .46f) : 0;
        }

        void Update()
        {
            if (!sun) return; if (Game.I.state == GameState.Playing) { hour = (hour + Time.deltaTime * 24 / (minutesPerDay * 60) * Pace(hour)) % 24; Weather(Time.deltaTime); } Apply(); lampT -= Time.unscaledDeltaTime; if (lampT <= 0) { lampT = .4f; Lamps(); }
        }

        /// <summary>The best light lasts longest: dawn and the hours round sunset pass slowly, noon and the dead of night quickly. A whole day still takes the same time.</summary>
        static float Pace(float h) => h is > 16.6f and < 20.2f ? .62f : h is > 5.8f and < 7.6f ? .75f : 1.175f;

        static Vector4 V(Color c, float w = 1) => new(c.r, c.g, c.b, w); static Color Grey(Color c, Color tint) { float l = c.r * .25f + c.g * .6f + c.b * .15f; return tint * l; }
        Vector3 shone = Vector3.down;
        void Apply()
        {
            var h = At(hour); Night = 1 - Mathf.Clamp01(Mathf.Min(hour - 5.7f, 19.2f - hour) / .9f); bool room = Game.I.home && Game.I.home.Shown;
            // up in the east, down over the sea in the west
            float day = Mathf.InverseLerp(5.9f, 18.95f, hour), el = Mathf.Sin(day * Mathf.PI) * 62, az = Mathf.Lerp(82, 278, day); if (hour < 5.9f) el = (hour - 5.9f) * 11; else if (hour > 18.95f) el = (18.95f - hour) * 11; Vector3 Dir(float e, float a) => new(Mathf.Cos(e * Mathf.Deg2Rad) * Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Sin(e * Mathf.Deg2Rad), Mathf.Cos(e * Mathf.Deg2Rad) * Mathf.Cos(a * Mathf.Deg2Rad)); Vector3 toSun = Dir(el, az), toMoon = Dir(47, 215);
            float cam_ = Game.I.cam ? Game.I.cam.transform.position.y : 0; bool moon = hour < 5.5f || hour > 19.4f; float c = Cloud, close = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, 1, c)); var from = moon ? toMoon : Dir(Mathf.Max(6, el), az); if (Vector3.Angle(from, shone) > .05f) { shone = from; sun.transform.rotation = Quaternion.LookRotation(-from); }   // in small steps, about five a second: a sun that turns with every picture makes the edges of all shadows crawl, and in larger steps they jump
            Color wet = new(.93f, 1, 1.08f), top = Color.Lerp(h.top, Grey(h.mid, wet) * .5f, close), mid = Color.Lerp(h.mid, Grey(h.mid, wet) * .62f, close), low = Color.Lerp(h.low, Grey(h.low, Color.Lerp(h.low / Mathf.Max(.02f, h.low.maxColorComponent), wet, .75f)) * .72f, close), glow = h.glow * (1 - close * .9f), amb = Color.Lerp(h.amb, Grey(h.amb, wet) * .86f, close); float power = h.sun * Mathf.Lerp(1, .14f, close); if (power < .5f) Prefs.Dim(true); else if (power > .7f) Prefs.Dim(false);
            amb *= 1 + Night * .75f; var a = room ? Color.Lerp(new Color(.115f, .11f, .11f), new Color(.02f, .018f, .02f), Night) : amb; Color lit = Color.Lerp(h.col * h.sun * .5f + h.amb * .35f, h.low * .5f + h.amb * .4f, Night), dark = h.amb * .5f + h.low * .22f;
            sun.color = h.col.gamma; sun.intensity = room ? 0 : power; sun.shadowStrength = Mathf.Lerp(.95f, .5f, close); RenderSettings.fogColor = low.gamma; RenderSettings.fogDensity = .0013f; float boost = 1 + flash * 1.4f * (room ? 0 : 1);
            // sunlight that the street and the opposite walls throw back fills the shade, warm from below
            float high = Mathf.Clamp01(el / 40) * (moon || room ? 0 : 1); Color back = h.col * power * new Color(1, .93f, .82f) * (.045f + .085f * high); float fill = room ? 1 : Mathf.Lerp(1.34f, 1.08f, Night); RenderSettings.ambientSkyColor = (a * 1.16f * fill * boost + back * .35f).gamma; RenderSettings.ambientEquatorColor = (a * .92f * fill * boost + back).gamma; RenderSettings.ambientGroundColor = (a * new Color(.58f, .52f, .46f) * fill * boost + back * 1.5f).gamma; RenderSettings.reflectionIntensity = 0;
            Shader.SetGlobalVector("_GtcTop", V(top)); Shader.SetGlobalVector("_GtcMid", V(mid)); Shader.SetGlobalVector("_GtcLow", V(low)); Shader.SetGlobalVector("_GtcGlow", V(glow)); Shader.SetGlobalVector("_GtcSunCol", V(h.col)); Shader.SetGlobalVector("_GtcAmb", V(a)); Shader.SetGlobalVector("_GtcCloudLit", V(lit)); Shader.SetGlobalVector("_GtcCloudDark", V(dark * Mathf.Lerp(1, .8f, close)));
            Shader.SetGlobalVector("_GtcSun", new Vector4(toSun.x, toSun.y, toSun.z, moon ? 0 : h.sun * (1 - close))); Shader.SetGlobalVector("_GtcMoon", new Vector4(toMoon.x, toMoon.y, toMoon.z, 1 - close)); Shader.SetGlobalVector("_GtcWeather", new Vector4(Wet, Rain, close, Night)); Shader.SetGlobalVector("_GtcAir", new Vector4(Mathf.Lerp(Mathf.Lerp(.0012f, .0023f, Mathf.Max(Night * .8f, Mathf.InverseLerp(38, 8, el))), .0042f, Rain) * (cam_ > 14 ? Mathf.Lerp(1, .42f, (cam_ - 14) / 45) : 1) + close * .0005f, Time.time % 3600, room ? 1 : 0, flash * (room ? 0 : .5f)));
        }

        void Lamps()
        {
            bool on = (Night > .25f || Cloud > .97f && Rain > .8f && hour > 17) && !Game.I.home.Shown; if (!on) { foreach (var l in lamps) l.enabled = false; return; }
            var p = Game.I.FocusPoint; var L = Game.I.render.lamps; var best = new (float d, int i)[lamps.Length]; for (int i = 0; i < best.Length; i++) best[i] = (1e9f, -1);
            for (int i = 0; i < L.Count; i++) { float d = (L[i] - p).sqrMagnitude; if (d >= best[^1].d) continue; int j = best.Length - 1; while (j > 0 && best[j - 1].d > d) { best[j] = best[j - 1]; j--; } best[j] = (d, i); }
            for (int i = 0; i < lamps.Length; i++) { lamps[i].enabled = best[i].i >= 0 && best[i].d < 110 * 110; if (lamps[i].enabled) lamps[i].transform.position = L[best[i].i]; }
        }
    }
}
