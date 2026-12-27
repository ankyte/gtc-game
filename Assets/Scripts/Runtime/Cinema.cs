using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GheeTown
{
    /// <summary>What makes the picture look filmed: colour that follows the hour, the rings and streaks a lens makes of the sun, light that streams past the roofs, dust in the air.</summary>
    public class Cinema : MonoBehaviour
    {
        // hour: warmth, tint of the shadows and of the lights, contrast, saturation, exposure, vignette, bloom
        struct Key { public float t, warm, con, sat, exp, vig, bloom; public Color dark, light; }
        static Color C(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static Key K(float t, float warm, string dark, string light, float con, float sat, float exp, float vig, float bloom) => new() { t = t, warm = warm, dark = C(dark), light = C(light), con = con, sat = sat, exp = exp, vig = vig, bloom = bloom };
        static readonly Key[] Table =
        {
            K(0, -6, "5C7590", "95847A", 12, 12, .62f, .30f, .38f), K(5, -7, "5A7090", "94857E", 12, 10, .56f, .30f, .38f), K(6.3f, 8, "5E7688", "A88C6E", 13, 10, .24f, .29f, .36f), K(7.6f, 10, "647A84", "A08C70", 12, 7, .18f, .26f, .32f), K(10, 4, "6A7B82", "948A7A", 11, 3, .14f, .23f, .28f), K(13.5f, 3, "6A7A82", "90887C", 11, 2, .12f, .23f, .26f),
            K(16, 8, "647A84", "9C8A70", 13, 6, .16f, .25f, .30f), K(17.3f, 15, "567884", "B08A5C", 15, 11, .20f, .30f, .35f), K(18.3f, 14, "4F7088", "B4845C", 15, 13, .24f, .32f, .38f), K(19.1f, 2, "4E688E", "A8807A", 12, 14, .48f, .31f, .40f), K(20.2f, -6, "5C7590", "95847A", 12, 12, .62f, .30f, .38f), K(24, -6, "5C7590", "95847A", 12, 12, .62f, .30f, .38f)
        };
        static Key At(float h) { int i = 1; while (Table[i].t < h && i < Table.Length - 1) i++; Key a = Table[i - 1], b = Table[i]; float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a.t, b.t, h)); float L(float x, float y) => Mathf.Lerp(x, y, k); return new Key { warm = L(a.warm, b.warm), con = L(a.con, b.con), sat = L(a.sat, b.sat), exp = L(a.exp, b.exp), vig = L(a.vig, b.vig), bloom = L(a.bloom, b.bloom), dark = Color.Lerp(a.dark, b.dark, k), light = Color.Lerp(a.light, b.light, k) }; }

        /// <summary>The same hue at middle brightness, so that a tint colours the shadows without blacking them out.</summary>
        static Color Even(Color c) { float m = (c.r + c.g + c.b) / 3 / .505f; return new Color(c.r / m, c.g / m, c.b / m); }

        Tonemapping tone; Bloom bloom; ColorAdjustments grade; WhiteBalance white; SplitToning split; Vignette vig; FilmGrain grain; ChromaticAberration fringe; ScreenSpaceLensFlare streak; DepthOfField blur; ScreenSpaceAmbientOcclusionVolumeOverride corners; LensFlareComponentSRP flare; Material shaft; Shafts pass; Mesh motes; RenderParams dust; float hurt, was = 100, grey; bool wired;
        /// <summary>0 off, 1 soft, 2 full.</summary>
        public static readonly string[] Levels = { "Off", "Soft", "Full" }; static float Power => Prefs.Cinema switch { 0 => 0, 1 => .5f, _ => 1 };

        public void Init(WorldData w, Light sun)
        {
            var v = gameObject.AddComponent<Volume>(); v.isGlobal = true; var p = v.profile; tone = p.Add<Tonemapping>(); bloom = p.Add<Bloom>(); grade = p.Add<ColorAdjustments>(); white = p.Add<WhiteBalance>(); split = p.Add<SplitToning>(); vig = p.Add<Vignette>(); grain = p.Add<FilmGrain>(); fringe = p.Add<ChromaticAberration>(); streak = p.Add<ScreenSpaceLensFlare>(); blur = p.Add<DepthOfField>(); corners = p.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(); corners.intensity = 0;
            bloom.threshold.Override(1.38f); bloom.scatter.Override(.56f); bloom.clamp.Override(4.5f); vig.smoothness.Override(.55f); grain.type.Override(FilmGrainLookup.Thin1); grain.response.Override(.88f); split.balance.Override(-8);
            streak.firstFlareIntensity.Override(0); streak.secondaryFlareIntensity.Override(0); streak.warpedFlareIntensity.Override(0); streak.streaksIntensity.Override(1); streak.streaksLength.Override(.55f); streak.streaksThreshold.Override(.62f); streak.streaksOrientation.Override(0); streak.bloomMip.Override(1); streak.resolution.Override(ScreenSpaceLensFlareResolution.Quarter); streak.tintColor.Override(new Color(.62f, .8f, 1));
            blur.mode.Override(DepthOfFieldMode.Off); shaft = w.shafts ? new Material(w.shafts) : null; if (shaft) pass = new Shafts(shaft); flare = sun.gameObject.AddComponent<LensFlareComponentSRP>(); flare.lensFlareData = Rings(); flare.useOcclusion = true; flare.occlusionRadius = .35f; flare.sampleCount = 24; flare.allowOffScreen = false; flare.attenuationByLightShape = false; flare.intensity = 0;
            motes = Motes(); if (w.dust) dust = new RenderParams(w.dust) { shadowCastingMode = ShadowCastingMode.Off, worldBounds = new Bounds(Vector3.zero, Vector3.one * 9000) }; RenderPipelineManager.beginCameraRendering += Begin; wired = true;
        }
        void OnDestroy() { if (wired) RenderPipelineManager.beginCameraRendering -= Begin; if (shaft) Destroy(shaft); if (motes) Destroy(motes); }

        /// <summary>Rings and ghosts, strung along the line from the sun through the middle of the picture.</summary>
        static LensFlareDataSRP Rings()
        {
            var d = ScriptableObject.CreateInstance<LensFlareDataSRP>(); var l = new List<LensFlareDataElementSRP>();
            LensFlareDataElementSRP E(SRPLensFlareType t, float pos, float size, string col, float k) { var e = new LensFlareDataElementSRP { flareType = t, position = pos, uniformScale = size, sizeXY = Vector2.one, tint = C(col), localIntensity = k, blendMode = SRPLensFlareBlendMode.Additive, modulateByLightColor = true, visible = true, preserveAspectRatio = true, count = 1, fallOff = .5f, edgeOffset = 1 }; l.Add(e); return e; }
            void Ring(float pos, float size, float thick, string col, float k) { var e = E(SRPLensFlareType.Ring, pos, size, col, k); e.ringThickness = thick; e.edgeOffset = .3f; e.fallOff = .6f; }
            void Poly(float pos, float size, string col, float k) { var e = E(SRPLensFlareType.Polygon, pos, size, col, k); e.sideCount = 7; e.sdfRoundness = .22f; e.edgeOffset = .75f; e.fallOff = 1.4f; e.rotation = 14; }
            E(SRPLensFlareType.Circle, 0, 14, "FFC08A", .30f); E(SRPLensFlareType.Circle, 0, 4.5f, "FFF0D8", .6f); Ring(0, 8.4f, .05f, "FF9C5A", .10f); Ring(0, 8.9f, .05f, "FFE0A0", .07f); Ring(0, 9.4f, .05f, "78B8FF", .07f); Ring(0, 15, .035f, "FFA070", .05f);
            var ray = E(SRPLensFlareType.Circle, 0, 1, "FFD9A8", .30f); ray.sizeXY = new Vector2(24, .22f); ray.preserveAspectRatio = false; ray.fallOff = .45f;
            Poly(.55f, .9f, "FF8A4A", .07f); Poly(.8f, .45f, "FFD07A", .1f); Poly(1.25f, 1.5f, "58C8B8", .045f); Ring(1.55f, 2.4f, .12f, "8FD0FF", .06f); Poly(1.8f, .8f, "FFB05A", .07f); Poly(2.2f, 2.8f, "FF7A50", .035f); Ring(2.45f, 5.2f, .07f, "FFC080", .05f);
            d.elements = l.ToArray(); return d;
        }
        static Mesh Motes()
        {
            const int N = 420; var r = new System.Random(3); float R() => (float)r.NextDouble(); var v = new Vector3[N * 4]; var uv = new Vector4[N * 4]; var t = new int[N * 6]; for (int i = 0; i < N; i++) { var q = new Vector3(R(), R(), R()); float a = R() * R(), b = R(); for (int k = 0; k < 4; k++) { v[i * 4 + k] = q; uv[i * 4 + k] = new Vector4(k is 1 or 2 ? 1 : 0, k > 1 ? 1 : 0, a, b); } int j = i * 6, s = i * 4; t[j] = s; t[j + 1] = s + 1; t[j + 2] = s + 2; t[j + 3] = s; t[j + 4] = s + 2; t[j + 5] = s + 3; }
            var m = new Mesh { name = "Motes" }; m.vertices = v; m.SetUVs(0, uv); m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); return m;
        }

        void LateUpdate()
        {
            var g = Game.I; if (!g || !g.day || !g.cam || !tone) return; float w = Power, dt = Time.unscaledDeltaTime; var d = g.day; bool room = g.home && g.home.Shown, home = g.state == GameState.Title; float over = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, 1, d.Cloud)); var k = At(d.hour); k.dark = Even(k.dark); k.light = Even(k.light); if (room) k = K(0, 6, "6E7880", "988876", 11, 4, .16f, .28f, .4f);
            // rain takes the warmth and the colour out of the day
            k.warm = Mathf.Lerp(k.warm, -5, over * (1 - d.Night) * .9f); k.sat = Mathf.Lerp(k.sat, -10, over * (1 - d.Night)); k.con = Mathf.Lerp(k.con, 9, over * .6f); k.light = Color.Lerp(k.light, C("868A90"), over * (1 - d.Night) * .9f);
            var me = g.player; if (me && g.Playing) { if (me.hp < was - 2) hurt = Mathf.Min(1, hurt + (was - me.hp) / 40); was = me.hp; } hurt = Mathf.MoveTowards(hurt, 0, dt * 1.1f); float weak = me && g.Playing ? Mathf.InverseLerp(34, 8, me.hp) * (.75f + .25f * Mathf.Sin(Time.unscaledTime * 5)) : 0, red = Mathf.Max(hurt, weak * .7f); grey = Mathf.MoveTowards(grey, g.Down ? 1 : 0, dt * 1.6f);
            bool sub = SeaBed.Under > .5f;
            tone.mode.Override(w > 0 ? TonemappingMode.ACES : TonemappingMode.Neutral); float plain = Mathf.Lerp(.12f, .34f, d.Night) + over * .10f;
            grade.postExposure.Override((w > 0 ? k.exp + .36f + over * .14f : plain) - (sub ? .14f : 0) + (Prefs.Bright - .5f) * 1.7f);
            grade.contrast.Override(w > 0 ? k.con * w * .5f - 12 : 8);
            grade.saturation.Override(Mathf.Lerp(w > 0 ? k.sat * w * .7f - 8 : -4, -88, grey) - (sub ? 12 : 0));
            white.temperature.Override(sub ? -28f : k.warm * w); white.tint.Override(sub ? -14f : w * (d.Night > .5f ? 3 : 0));
            var mid = new Color(.5f, .5f, .5f); split.shadows.Override(sub ? Even(C("2A6672")) : Color.Lerp(mid, k.dark, w)); split.highlights.Override(sub ? Even(C("6CA8A6")) : Color.Lerp(mid, k.light, w));
            bloom.intensity.Override(sub ? .24f : (w > 0 ? Mathf.Lerp(.24f, k.bloom, w) : .24f)); bloom.tint.Override(sub ? new Color(.65f, .95f, .95f) : Color.Lerp(Color.white, d.Night > .5f ? new Color(1, .94f, .96f) : new Color(1, .92f, .82f), w));
            vig.intensity.Override(Mathf.Max(sub ? .36f : (w > 0 ? k.vig * Mathf.Lerp(.6f, .85f, w) : .2f), red * .46f)); vig.color.Override(Color.Lerp(sub ? new Color(.01f, .10f, .12f) : Color.black, new Color(.42f, .02f, .01f), red));
            grain.intensity.Override(w * Mathf.Lerp(.06f, .13f, Mathf.Max(d.Night, over * .6f))); float fast = me && me.vehicle ? Mathf.InverseLerp(14, 34, me.vehicle.rb.linearVelocity.magnitude) : 0; fringe.intensity.Override(w * .04f + fast * .08f * w + hurt * .28f);
            corners.parameters[2].overrideState = Prefs.Shadows < 2;   // the shade in corners means drawing the whole city twice: the two light settings do without it
            streak.intensity.Override(sub || room ? 0 : w * Mathf.Lerp(.04f, .22f, d.Night));
            // the reference is a lens on a long stop: behind the hero on the home screen the street goes soft
            blur.mode.Override(home && g.hud.HomeShot && w > 0 ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Off); blur.gaussianStart.Override(9); blur.gaussianEnd.Override(46); blur.gaussianMaxRadius.Override(.9f);
            var s = Shader.GetGlobalVector("_GtcSun"); float low = Mathf.InverseLerp(.80f, .16f, s.y), up = Mathf.InverseLerp(-.02f, .05f, s.y), sunny = room || sub ? 0 : Mathf.Clamp01(s.w / 1.2f) * up; if (flare) { flare.intensity = w * sunny * Mathf.Lerp(.25f, .65f, low); flare.enabled = flare.intensity > .01f; }
            power = w * sunny * Mathf.Lerp(.08f, .42f, low); Shader.SetGlobalVector("_GtcShaft", new Vector4(power, 0, 0, 0)); float motesOn = sub ? .78f : w * (room ? .25f * (1 - d.Night) : sunny * Mathf.Lerp(.35f, 1.3f, low) * (1 - d.Rain)); Shader.SetGlobalFloat("_GtcDust", motesOn); if (motesOn > .02f && dust.material) Graphics.RenderMesh(dust, motes, 0, Matrix4x4.identity);
        }
        float power;
        void Begin(ScriptableRenderContext _, Camera c)
        {
            if (pass == null || power < .02f || c.cameraType != CameraType.Game || !Game.I || c != Game.I.cam.cam) return; var s = Shader.GetGlobalVector("_GtcSun"); if (Vector3.Dot(c.transform.forward, s) < .25f) return; c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        class Shafts : ScriptableRenderPass
        {
            readonly Material m; class Data { public Material m; public TextureHandle src; public int pass; }
            public Shafts(Material mat) { m = mat; renderPassEvent = RenderPassEvent.AfterRenderingTransparents; ConfigureInput(ScriptableRenderPassInput.Depth); }
            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); var d = frame.Get<UniversalCameraData>().cameraTargetDescriptor; d.msaaSamples = 1; d.depthStencilFormat = GraphicsFormat.None; d.graphicsFormat = GraphicsFormat.B10G11R11_UFloatPack32; d.width = Mathf.Max(8, d.width / 4); d.height = Mathf.Max(8, d.height / 4);
                var a = UniversalRenderer.CreateRenderGraphTexture(rg, d, "_GtcShaftA", false, FilterMode.Bilinear); var b = UniversalRenderer.CreateRenderGraphTexture(rg, d, "_GtcShaftB", false, FilterMode.Bilinear); if (!res.cameraDepthTexture.IsValid()) return;
                Draw(rg, "Sun mask", TextureHandle.nullHandle, a, 0, res.cameraDepthTexture); Draw(rg, "Sun smear 1", a, b, 1); Draw(rg, "Sun smear 2", b, a, 2); Draw(rg, "Sun shafts", a, res.activeColorTexture, 3);
            }
            void Draw(RenderGraph rg, string name, TextureHandle src, TextureHandle to, int n, TextureHandle also = default)
            {
                using var bld = rg.AddRasterRenderPass<Data>(name, out var q); q.m = m; q.src = src; q.pass = n; if (src.IsValid()) bld.UseTexture(src); if (also.IsValid()) bld.UseTexture(also); bld.SetRenderAttachment(to, 0); bld.AllowGlobalStateModification(false);
                bld.SetRenderFunc(static (Data x, RasterGraphContext c) => { if (x.src.IsValid()) Blitter.BlitTexture(c.cmd, x.src, new Vector4(1, 1, 0, 0), x.m, x.pass); else Blitter.BlitTexture(c.cmd, new Vector4(1, 1, 0, 0), x.m, x.pass); });
            }
        }
    }
}
