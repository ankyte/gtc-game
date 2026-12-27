using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace GheeTown
{
    /// <summary>The start screen, the home screen with its menu, the pause menu, and the sheets for settings and controls that both of them open.</summary>
    public partial class Hud
    {
        public enum Page { Start, Home, Pause, Settings, Controls, Sure }
        class Row { public string text, note = ""; public Func<string> value; public Func<float> level; public Action<int> change; public Action<float> set; public Action pick; public Act? key; public RectTransform box, bar; public Image fill, knob; public Text label, val, less, more; public GameObject on; }
        class Tab { public string name; public List<Row> rows = new(); public RectTransform root, box; public Text label; public Image back; }
        class Sheet { public RectTransform root, mark; public Image markI; public List<Row> rows = new(); public List<Tab> tabs = new(); public int at, tab; public Text note; public Vector2 to, size; public bool fresh = true; }
        readonly Dictionary<Page, Sheet> sheets = new(); public Page page { get; private set; } bool sheetOpen; RectTransform over, homeUi; CanvasGroup homeAll; Text anyKey, card, cardS, cardP, tip, stats, statsV; Image cardBar; Vector2 mouseWas; float pageT, cut = -1; Page next; Act? listening; static readonly Color Pitch = new(.05f, .055f, .075f, .955f), Coal = new(.08f, .07f, .05f), Faint = new(1, 1, 1, .032f);
        public bool HomeShot => page != Page.Start; public bool SheetOpen => sheetOpen; Sheet Now => sheets[page]; public string Picked => Now.rows.Count > 0 ? Now.rows[Now.at].text : ""; public string TabName => Now.tabs.Count > 0 ? Now.tabs[Now.tab].name : "";

        static Sprite Fade() { var t = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int x = 0; x < 256; x++) { float k = 1 - x / 255f; t.SetPixel(x, 0, new Color(1, 1, 1, k * k * (3 - 2 * k))); } t.Apply(); return Sprite.Create(t, new Rect(0, 0, 256, 1), Vector2.one / 2); }
        static readonly string[] Tips =
        {
            "Brake before a bend, not in it", "Kites circle where the air rises. Steer your parachute there to gain height", "The police cannot see you under water", "Pull the brakes just before you touch the ground", "The parachute icon on the map marks a roof with a backpack on it", "A horn makes a cow move, in its own time", "Step out early and the car door falls shut by itself",
            "Each corner you take from a gang pays ₹300 every morning", "Rain means less grip, on two wheels most of all", "Sleep in your bed to save and wake up fit", "Come up for air before the blue bar runs out", "Raju can bring your car to you from anywhere, free", "Land inside the green ring and somebody will pay for the show"
        };
        void Shade(RectTransform on, float wide) { var sh = Rect("Shade", on, Vector2.zero, LC, Vector2.zero, new(wide, 0)); sh.anchorMax = new(0, 1); var si = Img(sh, Fade(), new Color(.03f, .035f, .05f, .95f)); si.type = Image.Type.Simple; }

        void Title()
        {
            // the start screen: the name of the game over the city
            var st = sheets[Page.Start] = new Sheet { root = Full2("Start", title) }; Img(Full2("Shade", st.root), null, new Color(.03f, .035f, .05f, .42f)); Logo(st.root, CC, CC, new(0, 128), 800);
            var tagBg = Rect("TagBg", st.root, CC, CC, new(0, -272), new(880, 56)); Img(tagBg, round, new Color(.03f, .035f, .05f, .62f)); var tag = Txt(tagBg, CC, CC, Vector2.zero, new(1200, 44), 31, Paper, TextAnchor.MiddleCenter); tag.text = "Ek bat se lekar gully ka raja, Ghee Town ki sadkon pe"; Edge(tag, .84f, 1.3f);
            var botBg = Rect("BotBg", st.root, BC, BC, new(0, 18), new(1060, 172)); Img(botBg, round, new Color(.03f, .035f, .05f, .58f));
            anyKey = Txt(st.root, BC, BC, new(0, 128), new(900, 50), 34, Marigold, TextAnchor.MiddleCenter, true); anyKey.text = "Press any key to start"; Edge(anyKey, .88f, 1.4f);
            var discSt = Txt(st.root, BC, BC, new(0, 34), new(1400, 30), 18, new Color(1, 1, 1, .86f), TextAnchor.LowerCenter); discSt.text = "Map data © OpenStreetMap contributors. Houses, shop names and most heights are invented."; Edge(discSt, .82f, 1f);
            // the home screen: the menu on the left, the hero beside the car on the right
            var hm = sheets[Page.Home] = new Sheet { root = Full2("Home", title) }; homeAll = hm.root.gameObject.AddComponent<CanvasGroup>(); Shade(hm.root, 1150); Logo(hm.root, TL, TL, new(96, -44), 400);
            bool old = Game.I.HasSave; if (old) hm.rows.Add(new Row { text = "Continue", note = "Wahin se, jahan chhoda tha", pick = () => Game.I.Begin() }); hm.rows.Add(new Row { text = "New game", note = "Sau rupaye, ek chhota ghar, poora sheher", pick = () => { if (old) Go(Page.Sure); else Game.I.Fresh(); } }); hm.rows.Add(new Row { text = "Settings", note = "Awaaz, picture, controls, mushkil", pick = () => Go(Page.Settings) }); hm.rows.Add(new Row { text = "Controls", note = "Kaunsa button kya karta hai. Apni marzi se badal", pick = () => Go(Page.Controls) }); hm.rows.Add(new Row { text = "Quit", note = "Chal phir, milte hai", pick = Application.Quit });
            Lay(hm, hm.rows, hm.root, LC, new(96, 56), 470, 38, 62); hm.note = Txt(hm.root, LC, new(0, 1), new(120, 56 - hm.rows.Count * 70 - 8), new(700, 40), 24, Dim, TextAnchor.UpperLeft); Txt(hm.root, BL, BL, new(120, 44), new(900, 30), 19, Dim, TextAnchor.LowerLeft).text = "Up, Down  choose      Enter  select      Esc  back";
            { var c = Rect("Card", hm.root, BR, BR, new(-60, 52), new(470, old ? 214 : 92)); Img(c, round, Ink); if (old) { card = Txt(c, TL, TL, new(28, -18), new(400, 46), 38, Paper, TextAnchor.UpperLeft, true); cardP = Txt(c, TR, TR, new(-28, -26), new(200, 40), 24, Marigold, TextAnchor.UpperRight, true); cardS = Txt(c, TL, TL, new(28, -68), new(420, 60), 21, Dim, TextAnchor.UpperLeft); var bb = Rect("Bar", c, BL, BL, new(28, 74), new(414, 6)); Img(bb, null, new Color(1, 1, 1, .16f)); cardBar = Img(Rect("V", bb, LC, LC, Vector2.zero, new(0, 6)), null, Marigold); } tip = Txt(c, BL, BL, new(28, 14), new(414, 50), 19, Paper, TextAnchor.MiddleLeft); tip.horizontalOverflow = HorizontalWrapMode.Wrap; }
            foreach (var x in title.GetComponentsInChildren<Text>(true)) if (!x.GetComponent<Shadow>()) { var s = x.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .68f); s.effectDistance = new Vector2(2, -2); }

            // sheets that lie over the home screen or the pause screen
            over = Full("Over"); Img(Full2("Shade", over), null, new Color(.02f, .025f, .035f, .62f));
            RectTransform Box(Page p, string head, Vector2 size) { var q = sheets[p] = new Sheet { root = Rect(head, over, CC, CC, Vector2.zero, size) }; Img(q.root, round, Pitch); Txt(q.root, TL, TL, new(60, -40), new(size.x - 120, 60), 44, Paper, TextAnchor.UpperLeft, true).text = head; q.note = Txt(q.root, BL, BL, new(62, 30), new(size.x - 120, 30), 21, Dim, TextAnchor.LowerLeft); return q.root; }
            Settings(Box(Page.Settings, "Settings", new(1080, 900))); Keyboard(Box(Page.Controls, "Controls", new(1240, 960)));
            Box(Page.Sure, "Start again?", new(860, 430)); var su = sheets[Page.Sure]; Txt(su.root, TL, TL, new(62, -124), new(740, 80), 25, Paper, TextAnchor.UpperLeft).text = "Your saved game will be replaced the next time the game saves.\nA copy of it is kept as save_old.json."; su.rows.Add(new Row { text = "No, go back", pick = Back }); su.rows.Add(new Row { text = "Yes, new game", pick = () => { sheetOpen = false; Game.I.Fresh(); } }); Lay(su, su.rows, su.root, TL, new(44, -222), 772, 31, 62);
            Show(Game.Again ? Page.Home : Page.Start); over.gameObject.SetActive(false);
        }

        static string Pc(float v) => Mathf.RoundToInt(v * 100) + "";
        Row Slide(string text, string note, Func<float> get, Action<float> set) => new() { text = text, note = note, level = get, value = () => Pc(get()), set = v => { set(v); Prefs.Apply(); } };
        Row Pick(string text, string note, string[] names, Func<int> get, Action<int> set, int count = 0) { int n = count > 0 ? count : names.Length; return new() { text = text, note = note, value = () => names[Mathf.Clamp(get(), 0, names.Length - 1)], change = d => { set(((get() >= n ? n - 1 : get()) + d + n) % n); Prefs.Apply(); } }; }
        Row Flip(string text, string note, Func<bool> get, Action<bool> set) => new() { text = text, note = note, value = () => get() ? "On" : "Off", change = _ => set(!get()) };
        void Settings(RectTransform b)
        {
            var se = sheets[Page.Settings]; Tab T(string n) { var t = new Tab { name = n }; se.tabs.Add(t); return t; }
            var a = T("Sound"); a.rows.Add(Slide("Sound", "Everything you hear", () => Prefs.Sound, v => { Prefs.Sound = v; Game.I.Volume(); })); a.rows.Add(Slide("Music", "Radio, phone and the home screen", () => Prefs.Music, v => Prefs.Music = v)); a.rows.Add(Slide("City", "Traffic, markets, birds, sea and rain", () => Prefs.City, v => Prefs.City = v)); a.rows.Add(Slide("Effects", "Doors, crashes, shots, steps and voices", () => Prefs.Effects, v => Prefs.Effects = v));
            var p = T("Picture"); p.rows.Add(Pick("Quality", "Sets the four below in one go. Lower it if the game stutters", Prefs.Presets, () => Prefs.Preset, v => Prefs.Preset = v, 4)); p.rows.Add(Pick("Sharpness", "How finely the picture is drawn", Prefs.Sharps, () => Prefs.Sharp, v => Prefs.Sharp = v)); p.rows.Add(Pick("Shadows", "How far away things still throw one", Prefs.Shades, () => Prefs.Shadows, v => Prefs.Shadows = v)); p.rows.Add(Pick("Detail", "How far away stalls, trees and wires are drawn", Prefs.Ranges, () => Prefs.Range, v => Prefs.Range = v)); p.rows.Add(Pick("People and traffic", "How full the streets are", Prefs.Folks, () => Prefs.Folk, v => Prefs.Folk = v));
            p.rows.Add(Pick("Cinematic look", "Film colours, sun rings, light shafts, dust and grain", global::GheeTown.Cinema.Levels, () => Prefs.Cinema, v => Prefs.Cinema = v)); p.rows.Add(Slide("Brightness", "Fifty is as intended", () => Prefs.Bright, v => Prefs.Bright = v)); p.rows.Add(Slide("Field of view", "How wide the camera looks", () => Prefs.View, v => Prefs.View = v)); p.rows.Add(Slide("Camera movement", "Shake, bobbing and sway. Turn it down if it makes you dizzy", () => Prefs.Motion, v => Prefs.Motion = v)); p.rows.Add(Pick("Frames a second", "Thirty saves the battery", Prefs.Rates, () => Prefs.Frames, v => Prefs.Frames = v)); p.rows.Add(new Row { text = "Full screen", note = "Or in a window", value = () => Screen.fullScreen ? "On" : "Off", change = _ => { if (Screen.fullScreen) Screen.SetResolution(1440, 900, FullScreenMode.Windowed); else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow); } });
            var m = T("Mouse"); m.rows.Add(Slide("Mouse speed", "How fast the view turns", () => Prefs.Mouse, v => Prefs.Mouse = v)); m.rows.Add(Slide("While aiming", "How fast it turns with a weapon raised", () => Prefs.AimMouse, v => Prefs.AimMouse = v)); m.rows.Add(Flip("Upside down", "Mouse up looks down", () => Prefs.Invert, v => Prefs.Invert = v)); m.rows.Add(Flip("Run by tapping", "One tap to run, no need to hold the key", () => Prefs.Latch, v => Prefs.Latch = v)); m.rows.Add(new Row { text = "Change the keys", note = "Every key can be put somewhere else", pick = () => Go(Page.Controls) });
            var g = T("Game"); g.rows.Add(Pick("Difficulty", "How much it hurts when you are hit", Prefs.Hards, () => Prefs.Hard, v => Prefs.Hard = v)); g.rows.Add(Pick("Weather", "Changes by itself, always clear, or always rain", DayNight.Modes, () => Game.I.save.weather, v => Game.I.save.weather = v)); g.rows.Add(Pick("Length of a day", "From one midnight to the next", Prefs.Days, () => Prefs.Day, v => Prefs.Day = v)); g.rows.Add(Pick("On the screen", "Map, money, health and the rest", Prefs.Screens, () => Prefs.Screen_, v => Prefs.Screen_ = v)); g.rows.Add(Flip("People talk to you", "What the street says as you walk by", () => Prefs.Talk, v => Prefs.Talk = v)); g.rows.Add(Flip("Show frame rate", "In the top corner", () => Prefs.Counter, v => Prefs.Counter = v)); g.rows.Add(new Row { text = "Put everything back", note = "All settings and keys as they were on the first day", pick = () => { Prefs.Reset(); Toast("Sab pehle jaisa"); Game.I.Sound(Synth.Blip, .5f); Paint(); } });
            // a strip of names along the top, one page under each
            float x = 44; foreach (var t in se.tabs) { t.box = Rect(t.name, b, TL, TL, new(x, -112), new(196, 52)); t.back = Img(t.box, round, Faint); t.label = Txt(t.box, CC, CC, Vector2.zero, new(190, 50), 26, Paper, TextAnchor.MiddleCenter, true); t.label.text = t.name; x += 206; } Txt(b, TR, TR, new(-52, -62), new(200, 30), 19, Dim, TextAnchor.UpperRight).text = "Q  E  to change page";
            foreach (var t in se.tabs) { t.rows.Add(new Row { text = "Back", note = "", pick = Back }); t.root = Rect("Page", b, TL, TL, Vector2.zero, new(1080, 900)); Lay(se, t.rows, t.root, TL, new(44, -190), 992, 27, t.rows.Count > 9 ? 46 : 54); } Turn(se, 0);
        }
        void Turn(Sheet s, int n) { s.tab = (n + s.tabs.Count) % s.tabs.Count; for (int i = 0; i < s.tabs.Count; i++) s.tabs[i].root.gameObject.SetActive(i == s.tab); s.rows = s.tabs[s.tab].rows; s.at = 0; s.fresh = true; }

        /// <summary>Every action and its key, in two columns. Enter, then the new key.</summary>
        void Keyboard(RectTransform b)
        {
            var co = sheets[Page.Controls]; int k = 0; foreach (var (act, says) in GameInput.Says) co.rows.Add(new Row { text = says, note = "Enter, then press the new key. Esc leaves it as it is", key = act, value = () => listening == act ? "..." : GameInput.Name(act), pick = () => { listening = act; Paint(); } });
            co.rows.Add(new Row { text = "Put the keys back", note = "All as on the first day", pick = () => { GameInput.Restore(); Game.I.Sound(Synth.Blip, .5f); Paint(); } }); co.rows.Add(new Row { text = "Back", pick = Back }); int half = (co.rows.Count + 1) / 2; Lay(co, co.rows.Take(half).ToList(), b, TL, new(44, -112), 566, 23, 46); Lay(co, co.rows.Skip(half).ToList(), b, TL, new(630, -112), 566, 23, 46);
            float y = -112 - half * 54 - 14; Txt(b, TL, TL, new(62, y), new(220, 200), 21, Marigold, TextAnchor.UpperLeft).text = "Mouse\nRight mouse\nLeft mouse\n1 to 6, wheel\nEsc"; Txt(b, TL, TL, new(250, y), new(420, 200), 21, Paper, TextAnchor.UpperLeft).text = "Look around\nAim\nShoot, punch or swing\nChoose a weapon\nPause"; Txt(b, TL, TL, new(648, y), new(560, 200), 21, Dim, TextAnchor.UpperLeft).text = "Parachute: left and right to steer, forward to go\nfaster, back to brake.\nSwimming: the dive key takes you down, then look\nwhere you want to go. The jump key brings you up.\nA game pad works everywhere too.";
        }

        void PauseMenu()
        {
            Img(Full2("Dim", pause), null, new Color(.02f, .025f, .035f, .45f)); Shade(pause, 1250); var ps = sheets[Page.Pause] = new Sheet { root = pause }; Txt(pause, TL, TL, new(118, -96), new(600, 80), 62, Paper, TextAnchor.UpperLeft, true).text = "Paused"; pauseInfo = Txt(pause, TL, TL, new(120, -176), new(700, 40), 24, Marigold, TextAnchor.UpperLeft);
            ps.rows.Add(new Row { text = "Resume", note = "Chal, kaam pe lag", pick = () => Game.I.SetState(GameState.Playing) }); ps.rows.Add(new Row { text = "Map", note = "Click it to set a waypoint", pick = () => Game.I.SetState(GameState.Map) }); ps.rows.Add(new Row { text = "Settings", note = "Awaaz, picture, controls, mushkil", pick = () => Go(Page.Settings) }); ps.rows.Add(new Row { text = "Controls", note = "Kaunsa button kya karta hai", pick = () => Go(Page.Controls) }); ps.rows.Add(new Row { text = "Home screen", note = "Saves first", pick = () => Game.I.GoHome() }); ps.rows.Add(new Row { text = "Save and quit", note = "Chal phir, milte hai", pick = () => { Game.I.Save(); Application.Quit(); } });
            Lay(ps, ps.rows, pause, LC, new(96, 190), 470, 36, 60); ps.note = Txt(pause, LC, new(0, 1), new(120, 190 - ps.rows.Count * 68 - 8), new(700, 40), 24, Dim, TextAnchor.UpperLeft); var c = Rect("Card", pause, new(1, .5f), new(1, .5f), new(-90, 0), new(560, 600)); Img(c, round, new Color(.05f, .055f, .075f, .9f)); Txt(c, TL, TL, new(38, -30), new(480, 50), 32, Paper, TextAnchor.UpperLeft, true).text = "Ab tak ka hisaab"; stats = Txt(c, TL, TL, new(38, -96), new(300, 470), 24, Dim, TextAnchor.UpperLeft); statsV = Txt(c, TR, TR, new(-38, -96), new(260, 470), 24, Paper, TextAnchor.UpperRight, true); stats.lineSpacing = statsV.lineSpacing = 1.42f;
            var discP = Txt(pause, BL, BL, new(120, 40), new(900, 30), 18, new Color(1, 1, 1, .82f), TextAnchor.LowerLeft); discP.text = "Map data © OpenStreetMap contributors, ODbL. openstreetmap.org/copyright"; Edge(discP, .8f, 1f);
        }
        /// <summary>How much of the game is behind you: missions count for half, places and gang corners for a quarter each.</summary>
        public static float Progress(SaveData s) => Mathf.Clamp01(s.story / 8f) * .5f + Mathf.Clamp01(Jobs.Found / (float)Mathf.Max(1, Game.I.world.pois.Length)) * .25f + Mathf.Clamp01(s.turfs.Count / 3f) * .25f;
        static string Clock(float hour) { int h = (int)hour; return $"{(h + 11) % 12 + 1}:{(int)(hour * 60 % 60):00} {(h < 12 ? "am" : "pm")}"; }
        void Sums()
        {
            var g = Game.I; var s = g.save; pauseInfo.text = $"{Zone ?? "Ghee Town"}    {Clock(g.day.hour)}"; int min = (int)(s.played / 60); stats.text = "Money\nMission\nPlaces found\nCorners held\nJobs done\nNights slept\nFlights\nLongest flight\nTime played\nAll in all"; statsV.text = $"{Jobs.Rs(s.money)}\n{Mathf.Min(s.story + 1, 8)} of 8\n{Jobs.Found} of {g.world.pois.Length}\n{s.turfs.Count} of 3\n{s.jobs}\n{s.nights}\n{s.flights}\n{(s.bestFlight > 0 ? $"{s.bestFlight:0} m" : "none yet")}\n{(min >= 60 ? $"{min / 60} h " : "")}{min % 60} min\n{Progress(s) * 100:0} %";
        }

        void Lay(Sheet s, List<Row> rows, RectTransform on, Vector2 corner, Vector2 from, float wide, int size, float high)
        {
            if (!s.mark) { s.mark = Rect("Mark", on, corner, new(0, 1), from, new(wide, high)); s.markI = Img(s.mark, round, Marigold); }
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; r.box = Rect(r.text, on, corner, new(0, 1), from + new Vector2(0, -i * (high + 8)), new(wide, high)); if (r.value != null) Img(Rect("Under", r.box, CC, CC, Vector2.zero, new(wide, high)), round, Faint); r.label = Txt(r.box, LC, LC, new(24, 0), new(400, high), size, Paper, TextAnchor.MiddleLeft, true); r.label.text = r.text; if (r.value == null) continue; bool arrows = r.change != null;
                r.val = Txt(r.box, new(1, .5f), new(1, .5f), new(arrows ? -58 : -24, 0), new(arrows ? 280 : 250, high), size - 3, Paper, arrows ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight, true);
                if (arrows) { r.less = Txt(r.box, new(1, .5f), new(.5f, .5f), new(-352, 0), new(40, high), size + 2, Dim, TextAnchor.MiddleCenter, true); r.more = Txt(r.box, new(1, .5f), new(.5f, .5f), new(-40, 0), new(40, high), size + 2, Dim, TextAnchor.MiddleCenter, true); r.less.text = "‹"; r.more.text = "›"; }
                if (r.level != null) { r.val.rectTransform.sizeDelta = new(80, high); r.bar = Rect("Bar", r.box, new(1, .5f), new(1, .5f), new(-112, 0), new(330, 8)); Img(r.bar, round, new Color(.5f, .5f, .5f, .4f)); r.fill = Img(Rect("Fill", r.bar, LC, LC, Vector2.zero, new(0, 8)), round, Paper); r.knob = Img(Rect("Knob", r.bar, LC, CC, Vector2.zero, new(22, 22)), disc, Paper); }
            }
        }

        // ---- moving between the pages
        void Show(Page p)
        {
            page = p; pageT = 0; listening = null; bool sheet = p > Page.Pause; sheetOpen = sheet; over.gameObject.SetActive(sheet); foreach (var (k, s) in sheets) if (k == Page.Pause) s.root.gameObject.SetActive(p == Page.Pause && Game.I.state == GameState.Paused); else if (k > Page.Pause) s.root.gameObject.SetActive(k == p); else s.root.gameObject.SetActive(!sheet && k == p); Now.fresh = true; if (p == Page.Settings) Turn(Now, 0); if (p != Page.Controls && p != Page.Settings && !keep) sheets[p].at = 0; keep = false; if (p == Page.Pause) Sums(); if (p == Page.Home) { idle = 0; tipT = 0; }
            if (p == Page.Home && card) { var s = Game.I.save; card.text = Jobs.Rs(s.money); float done = Progress(s); cardP.text = $"{done * 100:0} %"; cardBar.rectTransform.sizeDelta = new(414 * done, 6); cardS.text = $"Mission {Mathf.Min(s.story + 1, 8)} of 8      {Clock(s.hour)}\n{Jobs.Found} of {Game.I.world.pois.Length} places found"; } Paint();
        }
        bool keep;
        /// <summary>To another page: between the start and home screens the picture goes dark for a moment while the camera moves.</summary>
        public void Go(Page p) { Game.I.Sound(Synth.Blip, .4f); if (Game.I.state == GameState.Title && (p == Page.Start || page == Page.Start)) { next = p; cut = 0; } else Show(p); }
        void Back()
        {
            Game.I.Sound(Synth.Click, .4f); bool front = Game.I.state == GameState.Title; if (page == Page.Home) { Go(Page.Start); return; } var from = page; var home = front ? Page.Home : Page.Pause; var l = sheets[home].rows; int i = l.FindIndex(r => r.text == from switch { Page.Settings => "Settings", Page.Controls => "Controls", _ => "New game" }); keep = true; sheets[home].at = Mathf.Max(0, i); Show(home);
        }

        void Paint()
        {
            var s = Now; for (int i = 0; i < s.rows.Count; i++)
            {
                var r = s.rows[i]; if (!r.box) continue; bool on = i == s.at; var ink = on ? Coal : Paper; r.label.color = ink; if (r.val) { r.val.text = r.value(); r.val.color = ink; } if (r.less) r.less.color = r.more.color = on ? Coal : Dim; if (r.fill) { float v = r.level(); r.fill.rectTransform.sizeDelta = new(330 * v, 8); r.knob.rectTransform.anchoredPosition = new(330 * v, 0); r.fill.color = r.knob.color = ink; }
                if (on) { s.to = r.box.anchoredPosition; s.size = r.box.sizeDelta; if (s.mark.parent != r.box.parent) { s.mark.SetParent(r.box.parent, false); s.mark.SetAsFirstSibling(); s.fresh = true; } }
            }
            foreach (var t in s.tabs) { bool on = s.tabs[s.tab] == t; t.back.color = on ? new Color(1, .74f, .18f, .22f) : Faint; t.label.color = on ? Marigold : Dim; } if (s.note && s.rows.Count > 0) s.note.text = s.rows[s.at].note; Slip(0);
        }
        /// <summary>The marker glides to the chosen line.</summary>
        void Slip(float dt) { var s = Now; if (!s.mark) return; float k = s.fresh ? 1 : 1 - Mathf.Exp(-24 * dt); if (dt > 0 || s.fresh) { s.mark.anchoredPosition = Vector2.Lerp(s.mark.anchoredPosition, s.to, k); s.mark.sizeDelta = Vector2.Lerp(s.mark.sizeDelta, s.size, k); s.fresh = false; } s.markI.color = listening != null ? Color.Lerp(Marigold, Paper, .5f + .5f * Mathf.Sin(Time.unscaledTime * 9)) : Marigold; }

        float idle, tipT; int tipN = -1; /// <summary>Nobody has touched anything for a while: the city shows itself.</summary>
        public bool Showreel => page == Page.Home && !sheetOpen && idle > 24 && Game.I.state == GameState.Title;
        /// <summary>Keys, pad and mouse in the menus. True while a page is open that takes the input.</summary>
        public bool MenuTick()
        {
            bool front = Game.I.state == GameState.Title, paused = Game.I.state == GameState.Paused; if (!front && !paused) return false; float dt = Time.unscaledDeltaTime; pageT += dt;
            if (cut >= 0) { cut += dt / .28f; Dark(cut < 1 ? cut : 2 - cut); if (cut >= 1 && page != next) Show(next); if (cut >= 2) { cut = -1; Dark(0); } return true; }
            if (page == Page.Start) { anyKey.color = new Color(Marigold.r, Marigold.g, Marigold.b, .82f + .18f * Mathf.Sin(pageT * 3.2f)); if (GameInput.Any) Go(Page.Home); return true; }
            var s = Now; if (listening is { } act) { if (GameInput.Catch(out var k)) { if (k != UnityEngine.InputSystem.Key.Escape) { GameInput.Put(act, k); Game.I.Sound(Synth.Blip, .5f); } listening = null; Paint(); } Slip(dt); return true; }
            var m = GameInput.Pointer; bool moved = (m - mouseWas).sqrMagnitude > 1; mouseWas = m; if (page == Page.Home) { bool reel = Showreel; if (moved || GameInput.Any) { idle = 0; if (reel) return true; } else idle += dt; homeAll.alpha = Mathf.MoveTowards(homeAll.alpha, Showreel ? 0 : 1, dt * (Showreel ? .8f : 4)); if ((tipT -= dt) <= 0) { tipT = 9; int n; do n = UnityEngine.Random.Range(0, Tips.Length); while (n == tipN); tipN = n; tip.text = Tips[n]; } tip.color = new Color(Paper.r, Paper.g, Paper.b, Mathf.Clamp01(Mathf.Min(tipT, 9 - tipT) * 1.6f)); }
            if (GameInput.Back) { if (page == Page.Pause) return false; Back(); return true; } if (s.tabs.Count > 0) { int tn = GameInput.MenuTab; for (int i = 0; i < s.tabs.Count; i++) if (GameInput.Click && RectTransformUtility.RectangleContainsScreenPoint(s.tabs[i].box, m, null)) tn = i - s.tab; if (tn != 0) { Turn(s, s.tab + tn); Game.I.Sound(Synth.Click, .4f); Paint(); return true; } }
            int d = GameInput.MenuStep, x = GameInput.MenuSide; if (page == Page.Controls && x != 0) { int half = (s.rows.Count + 1) / 2; s.at = Mathf.Clamp(s.at + (s.at < half ? half : -half), 0, s.rows.Count - 1); x = 0; Game.I.Sound(Synth.Click, .25f); Paint(); } if (d != 0) { s.at = (s.at + d + s.rows.Count) % s.rows.Count; Game.I.Sound(Synth.Click, .25f); Paint(); } Slip(dt);
            for (int i = 0; i < s.rows.Count; i++)
            {
                var q = s.rows[i]; if (!RectTransformUtility.RectangleContainsScreenPoint(q.box, m, null)) continue; if (moved && s.at != i) { s.at = i; Paint(); }
                if (q.level != null && GameInput.Pressing && RectTransformUtility.ScreenPointToLocalPointInRectangle(q.bar, m, null, out var lp) && lp.x > -350) { s.at = i; float v = Mathf.Round(Mathf.Clamp01(lp.x / 330 + 1) * 100) / 100; if (Mathf.Abs(v - q.level()) > .004f) { q.set(v); Paint(); } return true; } if (!GameInput.Click) continue; s.at = i;
                if (q.change != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(q.box, m, null, out var at)) { q.change(at.x > q.box.sizeDelta.x - 200 ? 1 : at.x > q.box.sizeDelta.x - 380 ? -1 : 1); Game.I.Sound(Synth.Click, .4f); Paint(); } else Act(q); return true;
            }
            var r = s.rows[s.at]; if (x != 0 && (r.level != null || r.change != null)) { if (r.level != null) r.set(Mathf.Clamp01(Mathf.Round((r.level() + x * .1f) * 10) / 10)); else r.change(x); Game.I.Sound(Synth.Click, .4f); Paint(); } if (GameInput.Confirm) Act(r); return true;
        }
        void Act(Row r) { if (r.pick != null) { r.pick(); return; } if (r.change != null) { r.change(1); Game.I.Sound(Synth.Click, .4f); } Paint(); }
        public void TurnTest(int n) { Turn(Now, Now.tab + n); Paint(); }
        void LateMenu() { if (sheetOpen && page == Page.Settings) Paint(); }
    }
}
