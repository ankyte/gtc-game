using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>The player's house: the game starts here, and the bed saves it. The room sits far below the street, right under the house.</summary>
    public class Home : MonoBehaviour
    {
        /// <summary>0 in the street, 1 at home, 2 in the gun shop.</summary>
        public int Where { get; private set; } public bool Inside => Where > 0; public bool AtHome => Where == 1; public bool InShop => Where == 2; public bool Busy { get; private set; } public bool Shown => Inside && Game.I.state is not (GameState.Title or GameState.Loading);
        HomeData h; Vector3 room; Light[] lamps, windows; Light outLight; Material pane, outPane; public Vector3 Bed => At("Bed"); public Vector3 Exit => At("Door"); public Vector3 Music => At("Music"); public Vector3 Door => h.door; public Vector3 Facing => h.facing;
        HomeData sh; Vector3 shopAt; Light[] shopLamps = new Light[0]; public Vector3 ShopMark(string n) => shopAt + sh.Mark(n); public Vector3 ShopDoor => sh.door;
        Vector3 At(string n) => room + h.Mark(n);
        Mesh openRoomMesh, inDoorMesh;

        public void Init(HomeData data, GameObject mesh)
        {
            h = data; room = mesh.transform.position; var wd = Game.I.world;
            if (wd.homeLeaf)
            {
                leaf = new GameObject("FrontDoor").transform; leaf.parent = transform; hung = Quaternion.LookRotation(-h.facing); leaf.SetPositionAndRotation(h.pos + hung * wd.homeHinge, hung); leaf.gameObject.AddComponent<MeshFilter>().sharedMesh = wd.homeLeaf; leaf.gameObject.AddComponent<MeshRenderer>().sharedMaterials = wd.homeLeafMats;
                // dark recessed doorway alcove behind the exterior front door so it swings inward cleanly
                var al = new GameObject("FrontAlcove").transform; al.SetParent(transform, false); al.SetPositionAndRotation(h.pos + hung * wd.homeHinge, hung);
                var dm = new Material(wd.homeLeafMats[0]) { name = "FrontAlcoveDark" }; dm.SetTexture("_BaseMap", null); dm.SetTexture("_BumpMap", null); dm.DisableKeyword("_NORMALMAP"); dm.SetColor("_BaseColor", new Color(.018f, .016f, .015f)); dm.SetFloat("_Smoothness", .05f);
                void AB(Vector3 p, Vector3 s) { var q = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(al, false); q.transform.localPosition = p; q.transform.localScale = s; var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = dm; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                AB(new Vector3(.65f, 1.25f, 1.38f), new Vector3(1.5f, 2.55f, .08f)); AB(new Vector3(-.04f, 1.25f, .70f), new Vector3(.08f, 2.55f, 1.4f)); AB(new Vector3(1.34f, 1.25f, .70f), new Vector3(.08f, 2.55f, 1.4f)); AB(new Vector3(.65f, 2.50f, .70f), new Vector3(1.5f, .08f, 1.4f)); AB(new Vector3(.65f, .02f, .70f), new Vector3(1.5f, .06f, 1.4f));
            }
            Light L(Vector3 p, Color c, float range) { var g = new GameObject("HomeLight"); g.transform.parent = transform; g.transform.position = p; var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.shadows = LightShadows.Soft; l.shadowStrength = .75f; return l; }
            lamps = new Light[4]; for (int i = 0; i < 4; i++) lamps[i] = L(At("Lamp" + i) + Vector3.down * .06f, new Color(1, .8f, .55f), 7); windows = new[] { L(room + new Vector3(3.2f, 1.7f, -3), new Color(.8f, .9f, 1), 6), L(room + new Vector3(-1.9f, 1.7f, 4.4f), new Color(.8f, .9f, 1), 6) }; foreach (var w in windows) w.shadows = LightShadows.None;
            var r = mesh.GetComponent<MeshRenderer>(); var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i].name.EndsWith("Pane")) ms[i] = pane = new Material(ms[i]); r.sharedMaterials = ms;
            SplitInteriorDoor(mesh, ms);
            Lights();
        }

        /// <summary>Cuts the baked interior door slab out of HomeInside so it hinges and swings wide open when leaving the house.</summary>
        void SplitInteriorDoor(GameObject meshObj, Material[] ms)
        {
            var mf = meshObj.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return;
            var src = mf.sharedMesh; var v = src.vertices; var n = src.normals; var uv = src.uv; var tg = src.tangents; bool hasTan = tg.Length == v.Length;
            var t0 = src.GetTriangles(0); var keep = new List<int>(t0.Length); var doorIdx = new List<int>(1600);
            static bool InLeaf(Vector3 p) => p.x >= 3.982f && p.x <= 4.062f && p.y >= .06f && p.y <= 2.245f && p.z >= -.370f && p.z <= .655f;
            for (int i = 0; i < t0.Length; i += 3)
            {
                int a = t0[i], b = t0[i + 1], c = t0[i + 2];
                if (InLeaf(v[a]) && InLeaf(v[b]) && InLeaf(v[c])) { doorIdx.Add(a); doorIdx.Add(b); doorIdx.Add(c); }
                else { keep.Add(a); keep.Add(b); keep.Add(c); }
            }
            if (doorIdx.Count < 12) return;
            openRoomMesh = Instantiate(src); openRoomMesh.name = "HomeInside_Open"; openRoomMesh.SetTriangles(keep, 0); mf.sharedMesh = openRoomMesh;
            if (meshObj.TryGetComponent<MeshCollider>(out var mc)) mc.sharedMesh = openRoomMesh;

            inHinge = new Vector3(4.022f, 0f, .649f);
            var map = new Dictionary<int, int>(); var dv = new List<Vector3>(); var dn = new List<Vector3>(); var du = new List<Vector2>(); var dt = new List<Vector4>(); var df = new int[doorIdx.Count];
            for (int i = 0; i < doorIdx.Count; i++)
            {
                int o = doorIdx[i]; if (!map.TryGetValue(o, out int k)) { map[o] = k = dv.Count; dv.Add(v[o] - inHinge); dn.Add(n[o]); du.Add(uv.Length > o ? uv[o] : default); if (hasTan) dt.Add(tg[o]); } df[i] = k;
            }
            inDoorMesh = new Mesh { name = "HomeInsideDoor" }; inDoorMesh.SetVertices(dv); inDoorMesh.SetNormals(dn); inDoorMesh.SetUVs(0, du); if (hasTan) inDoorMesh.SetTangents(dt); inDoorMesh.SetTriangles(df, 0); inDoorMesh.RecalculateBounds();
            var go = new GameObject("InsideDoor") { layer = Layers.World }; inLeaf = go.transform; inLeaf.SetParent(transform, false); inLeaf.position = room + inHinge;
            go.AddComponent<MeshFilter>().sharedMesh = inDoorMesh; go.AddComponent<MeshRenderer>().sharedMaterials = new[] { ms[0] };
            var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 1.15f, -.505f); bc.size = new Vector3(.08f, 2.16f, 1.01f);

            // brass handle on the latch side of the interior door so the hand visibly grabs it
            var kn = GameObject.CreatePrimitive(PrimitiveType.Cube); kn.name = "Knob"; Destroy(kn.GetComponent<Collider>()); kn.transform.SetParent(inLeaf, false); kn.transform.localPosition = new Vector3(-.042f, 1.00f, -.88f); kn.transform.localScale = new Vector3(.055f, .15f, .04f);
            var km = new Material(ms.Length > 1 ? ms[1] : ms[0]) { name = "InsideKnob" }; km.SetTexture("_BaseMap", null); km.SetTexture("_BumpMap", null); km.DisableKeyword("_NORMALMAP"); km.SetColor("_BaseColor", new Color(.80f, .62f, .28f)); km.SetFloat("_Metallic", .9f); km.SetFloat("_Smoothness", .68f); kn.GetComponent<MeshRenderer>().sharedMaterial = km;

            // recessed doorway vestibule outside x = 4.06 so swinging the door open reveals sunlit/nightlit street depth instead of void
            var vest = new GameObject("DoorVestibule").transform; vest.SetParent(transform, false); vest.position = room;
            var vm = new Material(ms[0]) { name = "VestibuleWall" }; vm.SetTexture("_BaseMap", null); vm.SetTexture("_BumpMap", null); vm.DisableKeyword("_NORMALMAP"); vm.SetColor("_BaseColor", new Color(.14f, .13f, .12f)); vm.SetFloat("_Smoothness", .12f);
            void VB(string nm, Vector3 p, Vector3 s, Material mat) { var q = GameObject.CreatePrimitive(PrimitiveType.Cube); q.name = nm; Destroy(q.GetComponent<Collider>()); q.transform.SetParent(vest, false); q.transform.localPosition = p; q.transform.localScale = s; var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            VB("Floor", new Vector3(4.78f, .04f, .14f), new Vector3(1.52f, .06f, 1.45f), vm);
            VB("Ceil", new Vector3(4.78f, 2.34f, .14f), new Vector3(1.52f, .12f, 1.45f), vm);
            VB("SideL", new Vector3(4.78f, 1.20f, .82f), new Vector3(1.52f, 2.4f, .10f), vm);
            VB("SideR", new Vector3(4.78f, 1.20f, -.54f), new Vector3(1.52f, 2.4f, .10f), vm);
            outPane = new Material(pane ? pane : vm) { name = "DoorDaylight" }; outPane.EnableKeyword("_EMISSION");
            VB("Outside", new Vector3(5.48f, 1.20f, .14f), new Vector3(.08f, 2.4f, 1.45f), outPane);
            var ol = new GameObject("DoorLight"); ol.transform.SetParent(vest, false); ol.transform.localPosition = new Vector3(4.75f, 1.65f, .14f); outLight = ol.AddComponent<Light>(); outLight.type = LightType.Point; outLight.range = 6; outLight.shadows = LightShadows.None;
        }

        void OnDestroy() { if (openRoomMesh) Destroy(openRoomMesh); if (inDoorMesh) Destroy(inDoorMesh); }

        public void InitShop(HomeData data, GameObject mesh)
        {
            sh = data; shopAt = mesh.transform.position; var b = mesh.GetComponent<Renderer>().bounds; shopLamps = new Light[4]; for (int i = 0; i < 4; i++) { var g = new GameObject("ShopLight"); g.transform.parent = transform; var l = shopLamps[i] = g.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1, .84f, .62f); l.range = 9; l.intensity = 6; l.enabled = false; l.shadows = i < 2 ? LightShadows.Soft : LightShadows.None; l.shadowStrength = .7f; var a = i switch { 0 => ShopMark("Enter"), 1 => ShopMark("Desk"), 2 => ShopMark("Dealer"), _ => Vector3.Lerp(ShopMark("Enter"), ShopMark("Desk"), .5f) }; g.transform.position = new Vector3(a.x, Mathf.Min(shopAt.y + 2.35f, b.max.y - .35f), a.z); }
        }
        void Lights()
        {
            foreach (var l in shopLamps) l.enabled = InShop; float day = 1 - Game.I.day.Night;
            foreach (var l in lamps) { l.enabled = AtHome; l.intensity = Mathf.Lerp(5.5f, 3, day); }
            foreach (var w in windows) { w.enabled = AtHome && day > .05f; w.intensity = 5 * day; }
            if (pane) pane.SetColor("_EmissionColor", Color.Lerp(new Color(.03f, .04f, .08f), new Color(1.3f, 1.4f, 1.5f), day));
            if (outPane) { outPane.SetColor("_BaseColor", Color.Lerp(new Color(.05f, .06f, .09f), new Color(.95f, .90f, .78f), day)); outPane.SetColor("_EmissionColor", Color.Lerp(new Color(.05f, .045f, .06f), new Color(1.05f, .98f, .84f), day)); }
            if (outLight) { outLight.enabled = AtHome; outLight.color = Color.Lerp(new Color(1, .78f, .48f), new Color(1, .95f, .84f), day); outLight.intensity = Mathf.Lerp(1.2f, 4.5f, day); }
        }
        void Update() { if (Inside) Lights(); }

        public (Vector3 pos, Quaternion rot) Wake => (Bed + Vector3.up * .05f, Quaternion.LookRotation(At("BedLook") - Bed));

        /// <summary>What the E key would do here, if anything.</summary>
        public (string text, Action act)? Use(Vector3 p)
        {
            if (Busy || Game.I.player.Handling || Game.I.player.Afloat) return null; if (InShop) { float o = (p - ShopMark("Exit")).XZ().magnitude, k = (p - ShopMark("Desk")).XZ().magnitude; return k < 1.8f && !Game.I.shop.open ? ("Talk to the dealer", () => Game.I.shop.open = true) : o < 1.5f ? ("Go outside", Leave) : null; }
            bool arms = (p - sh.door).sqrMagnitude < 2.2f * 2.2f; if (!Inside) return !arms && (p - h.door).sqrMagnitude > 1.8f * 1.8f ? null : Game.I.wanted.stars > 0 && Game.I.wanted.spotted ? ("Go inside", () => Game.I.hud.Toast("Mama log dekh rahe hai, abhi nahi")) : arms ? ("Enter Bhangaar & Sons", () => Push(sh.door - sh.facing * .35f, -sh.facing, 2, null)) : ("Go inside", Enter);
            float b = (p - Bed).magnitude, d = (p - Exit).magnitude, m = (p - Music).XZ().magnitude; if (d < 1.3f) return ("Go outside", Leave); if (b < 1.9f) return ("Sleep and save", Sleep); return m < 1.7f ? (Game.I.sound.HomeMusic ? "Next song" : "Play music", Game.I.sound.NextSong) : null;
        }

        public void Enter() => Push(Knob, -h.facing, 1, Swing);
        public void Leave() { var p = Game.I.player; var to = InShop ? ShopMark("Exit") : Exit; if (InShop) Push(to + p.transform.forward * .5f, p.transform.forward, 0, null); else Push(InKnob, Vector3.right, 0, SwingIn); }
        /// <summary>Hand on the knob, door swung wide open ahead of the body, and smoothly through.</summary>
        void Push(Vector3 knob, Vector3 into, int to, Action<float> swing) => Game.I.player.Through(knob, into, swing, () => StartCoroutine(Fade(() => { Go(to); swing?.Invoke(0); Game.I.Sound(Sounds.Any("DoorClose"), .7f); })));
        Transform leaf, inLeaf; Vector3 inHinge; Quaternion hung;
        Vector3 Knob => leaf ? h.pos + hung * (Game.I.world.homeHinge + new Vector3(1.08f, 1.14f, -.06f)) : h.door - h.facing * .7f + Vector3.up;
        Vector3 InKnob => inLeaf ? room + new Vector3(3.99f, 1.00f, -.22f) : Exit + Vector3.right * .55f;
        void Swing(float k) { if (leaf) leaf.localRotation = hung * Quaternion.Euler(0, -92f * k, 0); }
        void SwingIn(float k) { if (inLeaf) inLeaf.localRotation = Quaternion.Euler(0, -92f * k, 0); }
        /// <summary>Moves the player through the front door at once.</summary>
        public void Go(bool inside) => Go(inside ? 1 : 0);
        public void Go(int to)
        {
            var g = Game.I; bool shop = to == 2 || to == 0 && Where == 2, inside = to > 0; Where = to; g.shop.open = false; if (shop) { var face = inside ? (ShopMark("Desk") - ShopMark("Enter")).XZ().X0Z().normalized : sh.facing; g.player.Teleport(inside ? ShopMark("Enter") + Vector3.up * .05f : sh.door + sh.facing * .5f + Vector3.up * .25f); g.player.Face(face); g.cam.yaw = Quaternion.LookRotation(face).eulerAngles.y; g.cam.pitch = 8; g.cam.Snap(); Lights(); return; }
            var look = inside ? Vector3.left : h.facing; g.player.Teleport(inside ? Exit + look * 1.1f + Vector3.up * .05f : h.door + look * 1.3f + Vector3.up * .25f); /* a step clear of the wall, so the camera fits behind */ g.player.Face(look); g.cam.yaw = Quaternion.LookRotation(look).eulerAngles.y; g.cam.pitch = 8; g.cam.Snap(); Lights(); if (inside && g.save.nights == 0) g.hud.Toast("Bed pe jaake game save kar");
        }
        public void Place() { Where = 1; Lights(); }
        /// <summary>Puts the player next to the bed.</summary>
        public void WakeUp() { var g = Game.I; var w = Wake; Where = 1; Lights(); g.player.Teleport(w.pos); g.player.Face(w.rot * Vector3.forward); g.cam.yaw = w.rot.eulerAngles.y; }

        public void Sleep()
        {
            var g = Game.I; if (g.story.now != null) { g.hud.Toast("Pehle mission nipta"); return; } if (g.jobs.job != null) { g.hud.Toast("Pehle haath ka kaam nipta, ya X daba"); return; }
            StartCoroutine(Fade(() => { g.day.hour = 7; g.save.nights++; WakeUp(); g.lastHour = 7; g.Repair(); g.player.hp = 100; g.Rent(); bool ok = g.Save(); g.cam.pitch = 8; g.cam.Snap(); g.hud.Banner(ok ? "Good morning" : "Not saved", ok ? "Game saved" : "The save file could not be written"); g.Sound(Synth.Blip); }, 1.1f));
        }

        public IEnumerator Fade(Action middle, float hold = .15f)
        {
            Busy = true; var hud = Game.I.hud; for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .28f) { hud.Dark(t); yield return null; } hud.Dark(1); middle(); yield return new WaitForSecondsRealtime(hold); for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / .35f) { hud.Dark(t); yield return null; } hud.Dark(0); Busy = false;
        }
    }
}
