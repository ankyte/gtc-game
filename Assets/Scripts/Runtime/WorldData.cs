using System;
using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    [Serializable] public struct WorldItem { public int asset; public Vector3 pos; public float yaw; public float scale; }

    [Serializable] public class WorldCell
    {
        public string name; public Bounds bounds;
        public Mesh ground, near, far;
        public Material[] groundMats;
        public int itemStart, itemCount;
    }

    /// <summary>What is under the wheels: good asphalt, broken asphalt, cast concrete, beaten earth, or the sandy side of the road.</summary>
    public enum Surface : byte { Asphalt, Broken, Concrete, Earth, Verge }
    [Serializable] public struct RoadNode { public Vector2 p; public bool main; }
    [Serializable] public struct RoadEdge { public int a, b; public float width, z; public int name; public bool oneway, foot; public Surface kind; }

    public enum PoiKind { Temple, Mosque, Workshop, Food, Garage, Police, Arms, Hospital, Rail }
    [Serializable] public class Poi { public string name, area; public PoiKind kind; public Vector3 pos, stop; }

    [Serializable] public class WheelModel { public Mesh mesh; public Material[] mats; public Vector3 pos; public float radius; public bool front; }
    [Serializable] public class VehicleModel
    {
        public string id, label; public Mesh body; public Material[] mats; public WheelModel[] wheels; public Mesh low; public Material[] lowMats; public Color[] paints = new Color[0]; public Mesh plates; public Material[] plateMat; public bool goods;   // goods: a yellow number plate, for everything that earns its living
        public Bounds bounds; public float scale = 1;
    }

    /// <summary>One person: two detail levels over the shared 13-bone rig, with their own joint positions.</summary>
    [Serializable] public class PersonModel { public string id; public Mesh near, far; public Material[] nearMats, farMats; public Vector3[] joints; public Vector2 toes; public bool female, moves; public bool Uniform => id is "Police" or "Guard" or "Officer"; /// <summary>The school-age looking models. Nothing in the game can hurt them.</summary>
        public bool Young => id is "Teen" or "Student" or "Shorts"; /// <summary>Well-known faces who only stroll through: nothing can harm or rob them, they never drive, ride or speak, and there is never a second one about.</summary>
        public bool Cameo => id is "Nawaz" or "ModiA" or "ModiB" or "Acp"; public bool Safe => Young || Cameo; }
    /// <summary>Materials of a kit mesh and the lighter version drawn beyond the swap distance.</summary>
    [Serializable] public class KitLook { public Material[] mats; public Mesh low; public Material[] lowMats; public float swap; public Color paint; public int plate; }

    /// <summary>The sheet of number plates, see Tools/plates.js: 36 white ones, then yellow ones, then the same yellow numbers on two short lines.</summary>
    public static class Plates
    {
        public const int White = 36, Yellow = 16; public static int Any(bool goods) => UnityEngine.Random.Range(1, goods ? Yellow : White);   // the first is the hero's
        public static Vector2 UV(Vector2 q, bool two, bool goods, int n) { int c = two ? n % 8 : n % 4, r = two ? 14 + n / 8 : (goods ? 9 : 0) + n / 4; return new Vector2((c + q.x) / (two ? 8 : 4), 1 - (r + 1 - q.y) / 16); }
        static readonly Dictionary<(VehicleModel, int), Mesh> made = new();
        /// <summary>The plates of one vehicle with this number on them. In the baked mesh the first channel is the place on the plate, the second says if it has two lines.</summary>
        public static Mesh For(VehicleModel m, int n)
        {
            if (made.TryGetValue((m, n), out var k) && k) return k; k = UnityEngine.Object.Instantiate(m.plates); k.name = $"{m.id} plate {n}"; var a = m.plates.uv; var b = m.plates.uv2; for (int i = 0; i < a.Length; i++) a[i] = UV(a[i], b[i].x > .5f, m.goods, n); k.uv = a; return made[(m, n)] = k;
        }
    }

    /// <summary>The player's house: the door on the street, and the furnished room far below it.</summary>
    [Serializable] public class HomeData { public Vector3 pos, door, facing; public Mesh mesh; public Material[] mats; public string[] marks; public Vector3[] places; public Vector3 Mark(string n) => places[Array.IndexOf(marks, n)]; }

    /// <summary>A building of its own on a cleared plot: the police station and the arms dealer. It faces its local +Z.</summary>
    [Serializable] public class Site { public string name; public Vector3 pos; public float yaw; public Mesh mesh, low; public Material[] mats, lowMats; public string[] marks; public Vector3[] places; public Quaternion Rot => Quaternion.Euler(0, yaw, 0); public Vector3 At(string n) => pos + Rot * places[Array.IndexOf(marks, n)]; }
    /// <summary>One of the forty named parts of Ghee Town.</summary>
    [Serializable] public class District { public string id, name, hi, zone; public float x, y; public Vector2 At => new(x, y); }
    /// <summary>A road that crosses the railway on the level. rail is the direction of the line, yaw that of the road, both counter-clockwise from east in radians.</summary>
    [Serializable] public class Crossing { public float x, y, yaw, rail, width; public Vector2 At => new(x, y); }
    /// <summary>An animal as a set of still poses that are shown in turn, each with a lighter version for the distance.</summary>
    [Serializable] public class AnimalModel { public string id, label; public Mesh[] stand, walk, eat, fly, sit, sitFar, standFar, walkFar, eatFar, flyFar; public Mesh glide, glideFar; public Material[] mats; public float stride; public Vector3 size; }
    /// <summary>A weapon as held in the hand. The barrel points along +Z.</summary>
    [Serializable] public class GunModel { public string id, label; public Mesh mesh; public Material[] mats; public Vector3 grip, muzzle, fore; }

    /// <summary>Everything the baker extracts from Map/export. Unity axes: x east, y up, z north.</summary>
    public class WorldData : ScriptableObject
    {
        public Material atlas;
        public Mesh[] kit; public string[] kitNames; public KitLook[] looks;
        public WorldCell[] cells; public WorldItem[] items; /// <summary>The front door of the player's house, hung on its left edge, measured from the middle of the house.</summary>
        public Mesh homeLeaf; public Material[] homeLeafMats; public Vector3 homeHinge;
        public RoadNode[] nodes; public RoadEdge[] edges; public string[] roadNames;
        public Poi[] pois; public HomeData home; public const float RoomY = -60, Wide = 5.3f;
        public VehicleModel[] vehicles; public Site station, arms, hospital, rail, coach, loco; public Vector2[] railPath; public Crossing[] crossings; public District[] districts; public AnimalModel[] animals; public GunModel phone, headphones; public HomeData shop; public GunModel[] guns; public Mesh sea, rainMesh; public Material seaMat, rain; public Texture2D[] air; public Material fx, smoke, sirenRed, sirenBlue, neon, halo, dust; public Material[] tarps; public Shader shafts; public GunModel Gun(string id) => Array.Find(guns, g => g.id == id);
        public PersonModel[] people; public int player;
        /// <summary>Anyone but the player. Riders must be able to bend their arms, which two scanned models cannot.</summary>
        public PersonModel Passerby(System.Random r, bool rider = false) { while (true) { int i = r.Next(people.Length); var p = people[i]; if (i == player || p.Uniform || rider && (!p.moves || p.Cameo)) continue; if (p.Cameo && (r.Next(5) > 0 || Game.I && Game.I.crowd && Game.I.crowd.people.Exists(w => w.rig.Model.Cameo && (w.rig.Model == p || w.rig.Model.id[..2] == p.id[..2])))) continue; return p; } }
        public PersonModel Person(string id) => Array.Find(people, p => p.id == id);
        static readonly System.Random drivers = new(17);
        public PersonModel Driver() { while (true) { var p = Passerby(drivers, true); if (!p.female && !p.Young) return p; } }
        /// <summary>Someone for the seat behind a rider.</summary>
        public PersonModel Pillion() { while (true) { var p = Passerby(drivers, true); if (p.id is not ("Farmer" or "Suit" or "Saree" or "SouthSaree" or "Neta" or "LongKurta" or "PinkKurta" or "SouthKurta" or "Coat") && !p.Young) return p; } }
        /// <summary>The five ground scans and asphalt as layers, and the map that says where each lies: distance to the road's edge, how good the asphalt is, concrete, and how near the middle. surface: the same on a coarse grid for tyres and feet.</summary>
        public Texture2DArray soil, soilN; public Texture2D street; public byte[] surface; public Surface Under(Vector3 p) { if (surface == null || surface.Length == 0) return Surface.Asphalt; int n = Mathf.RoundToInt(Mathf.Sqrt(surface.Length)); var q = (p.XZ() - mapCentre) / mapSize + Vector2.one * .5f; int x = (int)(q.x * n), y = (int)(q.y * n); return x < 0 || y < 0 || x >= n || y >= n ? Surface.Asphalt : (Surface)surface[y * n + x]; }
        public Texture2D map; public Vector2 mapCentre; public float mapSize;
        public Vector2[] region;
        public Mesh skyline;
        public Material beacon, sky, glow; public Mesh lampHead;

        /// <summary>Colour variants are named like Alto~2.</summary>
        public static string Kind(string n) { int i = n.IndexOf('~'); return i < 0 ? n : n[..i]; }
        public District DistrictAt(Vector2 p) { District b = null; float d = 1e9f; foreach (var q in districts) { float m = (q.At - p).sqrMagnitude; if (m < d) { d = m; b = q; } } return b; }
        public AnimalModel Animal(string id) => Array.Find(animals, a => a.id == id);
        public int KitIndex(string n) => Array.IndexOf(kitNames, n);
        public VehicleModel Vehicle(string id) => Array.Find(vehicles, v => v.id == id);

        public bool Inside(Vector2 p) => Inside(region, p);
        public static bool Inside(Vector2[] r, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
                if ((r[i].y > p.y) != (r[j].y > p.y) && p.x < (r[j].x - r[i].x) * (p.y - r[i].y) / (r[j].y - r[i].y) + r[i].x) c = !c;
            return c;
        }
    }

    public static class Layers
    {
        public const int World = 0, Vehicle = 8, People = 9, Player = 10, Prop = 11, Debris = 12, Fighter = 13, Edge = 14, Heap = 15;   // heaps of sand and gravel: feet climb them, wheels sink in
        public const int SolidMask = 1 << World | 1 << Vehicle | 1 << Prop;
        public const int WorldMask = 1 << World;
        public const int GroundMask = 1 << World | 1 << Heap;
    }

    public static class V
    {
        public static Vector2 XZ(this Vector3 v) => new(v.x, v.z);
        public static Vector3 X0Z(this Vector2 v, float y = 0) => new(v.x, y, v.y);
    }
}
