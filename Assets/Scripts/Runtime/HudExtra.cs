using UnityEngine;
using UnityEngine.UI;

namespace GheeTown
{
    /// <summary>Breath while swimming, the flying instruments, the frame counter, and how much of all this is shown.</summary>
    public partial class Hud
    {
        RectTransform airBox, flyBox; Image airBar, needle; Text flyT, flyV, fps; float fpsT; int fpsN; CanvasGroup rest;
        void More()
        {
            airBox = Rect("Air", play, BC, BC, new(0, 296), new(360, 12)); Img(airBox, round, Ink); airBar = Img(Rect("V", airBox, LC, LC, Vector2.zero, new(360, 12)), round, Sky); var breathT = Txt(airBox, new(.5f, 1), new(.5f, 0), new(0, 6), new(300, 26), 19, Paper, TextAnchor.LowerCenter, true); breathT.text = "Breath"; Edge(breathT, .84f, 1.1f); airBox.gameObject.SetActive(false);
            flyBox = Rect("Fly", play, BR, BR, new(-40, 164), new(230, 128)); Img(flyBox, round, Ink); flyT = Txt(flyBox, TL, TL, new(24, -16), new(130, 90), 22, Dim, TextAnchor.UpperLeft); flyV = Txt(flyBox, TR, TR, new(-46, -16), new(130, 90), 22, Paper, TextAnchor.UpperRight, true); flyT.lineSpacing = flyV.lineSpacing = 1.35f; var bar = Rect("Vario", flyBox, new(1, .5f), new(1, .5f), new(-18, 0), new(6, 96)); Img(bar, null, new(1, 1, 1, .16f)); needle = Img(Rect("N", bar, CC, CC, Vector2.zero, new(18, 5)), null, Marigold); flyBox.gameObject.SetActive(false);
            fps = Txt(root, TR, TR, new(-14, -8), new(120, 26), 18, new Color(1, 1, 1, .88f), TextAnchor.UpperRight, true); rest = play.gameObject.AddComponent<CanvasGroup>(); Edge(fps, .85f, 1f);
        }
        void Counter() { bool on = Prefs.Counter; if (fps.enabled != on) fps.enabled = on; if (!on) return; fpsN++; fpsT += Time.unscaledDeltaTime; if (fpsT < .5f) return; fps.text = $"{fpsN / fpsT:0} fps"; fpsN = 0; fpsT = 0; }
        void Extra(Game g, float dt)
        {
            var p = g.player; bool swim = p.Swimming && (p.Below || p.Breath < .98f); if (airBox.gameObject.activeSelf != swim) airBox.gameObject.SetActive(swim); if (swim) { airBar.rectTransform.sizeDelta = new(360 * p.Breath, 12); airBar.color = p.Breath > .3f ? Sky : Time.time * 3 % 1 < .5f ? Foe : Orange; }
            Closer(dt); bool fly = p.Gliding; if (flyBox.gameObject.activeSelf != fly) flyBox.gameObject.SetActive(fly); if (fly) { var from = p.roofs.from; float d = from != null ? (from.target - p.Pos).XZ().magnitude : 0; flyT.text = "Height\nClimb" + (from != null ? "\nRing" : ""); flyV.text = $"{p.Height:0} m\n{(p.Climb >= 0 ? "+" : "")}{p.Climb:0.0}" + (from != null ? $"\n{d:0} m" : ""); needle.rectTransform.anchoredPosition = new(0, Mathf.Clamp(p.Climb / 4, -1, 1) * 46); needle.color = p.Climb > .1f ? Green : Marigold; }
            // how much is shown: everything, only what matters at this moment, or nothing at all
            int show = Prefs.Screen_; bool busy = p.hp < 99 || g.wanted.stars > 0 || g.jobs.job != null || g.story.now != null || p.aiming || p.vehicle || fly; float to = show == 0 ? 1 : show == 2 ? 0 : 1; rest.alpha = to; bool map_ = show == 0 || show == 1 && busy; mini.gameObject.SetActive(map_); me.gameObject.SetActive(map_); miniRing.SetActive(map_); hpBar.transform.parent.gameObject.SetActive(map_); armBar.transform.parent.gameObject.SetActive(map_); money.transform.parent.gameObject.SetActive(show == 0 || show == 1 && shown != g.save.money);
        }
        // ---- the big map under the hands: the wheel, two fingers or + and - make it larger where the pointer is, dragging moves it, a click without a drag sets the waypoint
        RectTransform window; Text zoomT; float zoom = 1; Vector2 pressAt, dragFrom; bool pressed, dragged; readonly System.Collections.Generic.List<(RectTransform r, Vector3 at, Vector2 off)> pinned = new(); public float MapZoom => zoom; public Vector2 MapShift => full.anchoredPosition;
        void Zoom(float z) { zoom = Mathf.Clamp(z, 1, 7); full.sizeDelta = Vector2.one * FULL * zoom; Shift(full.anchoredPosition); zoomT.text = zoom > 1.01f ? $"Zoom {zoom:0.0}x" : ""; }
        void Shift(Vector2 p) { float m = FULL * (zoom - 1) / 2; full.anchoredPosition = new(Mathf.Clamp(p.x, -m, m), Mathf.Clamp(p.y, -m, m)); }
        /// <summary>Larger or smaller, with the point at this place of the window staying where it is.</summary>
        public void ZoomAt(float times, Vector2 at) { var on = (at - full.anchoredPosition) / zoom; Zoom(zoom * times); Shift(at - on * zoom); DrawFull(); }
        public void PickAt(Vector2 at) { var g = Game.I; var q = (at - full.anchoredPosition) / (FULL * zoom) * g.world.mapSize + g.world.mapCentre; if (g.world.Inside(q) && g.roads.Nearest(q, false, out _, out var on)) { g.jobs.waypoint = on.X0Z(.05f); g.roads.Route(g.player.Pos.XZ(), on, !g.player.vehicle, g.jobs.route); g.Sound(Synth.Blip); DrawFull(); } }
        void Chart(Game g)
        {
            float dt = Time.unscaledDeltaTime; bool over = RectTransformUtility.ScreenPointToLocalPointInRectangle(window, GameInput.Pointer, null, out var at) && Mathf.Abs(at.x) < FULL / 2 && Mathf.Abs(at.y) < FULL / 2; float wheel = Mathf.Clamp(GameInput.Scroll, -4, 4), key = GameInput.ZoomKey; if (wheel != 0) ZoomAt(Mathf.Exp(wheel * .11f), over ? at : Vector2.zero); if (key != 0) ZoomAt(Mathf.Exp(key * dt * 1.8f), over && GameInput.Pointer != Vector2.zero ? at : Vector2.zero);
            var go = GameInput.Move; if (go != Vector2.zero && zoom > 1) { Shift(full.anchoredPosition - go * (900 * dt)); DrawFull(); }
            if (GameInput.Click && over) { pressed = true; dragged = false; pressAt = at; dragFrom = full.anchoredPosition; } if (!pressed) return; if ((at - pressAt).magnitude > 7) dragged = true; if (GameInput.Pressing) { if (dragged && zoom > 1) { Shift(dragFrom + at - pressAt); DrawFull(); } } else { pressed = false; if (!dragged) PickAt(at); }
        }
        /// <summary>The small map shows more or less of the city: the same two keys.</summary>
        float near_ = 1; float PPM => 1.05f * near_; void Closer(float dt) { float k = GameInput.ZoomKey; if (k != 0) near_ = Mathf.Clamp(near_ * Mathf.Exp(k * dt * 1.6f), .55f, 2.6f); }
        GameObject miniRing;
        /// <summary>What the small map adds in the air and near the roofs.</summary>
        void Skies(Game g, System.Func<Vector3, Vector2> M, System.Func<Vector2, Vector2> Clamp, float R)
        {
            if (!g.roofs) return; if (g.player.Gliding) { foreach (var t in g.roofs.thermals) { var m = M(t); if (m.magnitude < R + 40) Icon(miniRot, disc, new Color(1, .6f, .2f, .26f), 92 * PPM, m); } if (g.roofs.from != null) Icon(miniRot, disc, Green, 18, Clamp(M(g.roofs.from.target))); } else foreach (var s in g.roofs.spots) { var m = M(s.street); if (m.magnitude < R + 2) Icon(miniRot, chute, Chutes, 34, m, -g.cam.transform.eulerAngles.y); }
        }
    }
}
