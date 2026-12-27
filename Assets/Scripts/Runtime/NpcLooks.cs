using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>How one person looks: 32 bits of colour choices for the shader, and the build. The same seed always gives the same look.</summary>
    public struct Look { public uint bits; public Vector3 size; public float head; public int seed; public static readonly Look Plain = new() { size = Vector3.one, head = 1 }; public int Skin => (int)(bits >> 1 & 7); public int Top => (int)(bits >> 7 & 15); public int Bottom => (int)(bits >> 11 & 15); public int Shoe => (int)(bits >> 15 & 3); public int Hair => (int)(bits >> 17 & 7); public bool Set => bits != 0; }

    /// <summary>Hands out looks from Resources/NpcLooks.json, the one place for all palettes, shares and sizes. Colours travel as one number per renderer, so everybody keeps sharing the same few materials.</summary>
    public static class NpcLooks
    {
        [Serializable] public class Tone { public string name, hex; public float weight; } [Serializable] public class Span { public float min, max; } [Serializable] public class Build { public string name; public float min, max, weight; } [Serializable] public class Wear { public string c; public float w; [NonSerialized] public int i; } [Serializable] public class Wardrobe { public string name; public string[] models; public bool match; public float contrast; public Wear[] tops, bottoms; }
        [Serializable] public class Config { public float shadeSpread, greyBoostForOlder; public int greyFrom, history; public Tone[] skin, tops, bottoms, shoes, hair; public Wardrobe[] wardrobes; public string[] older, keepClothes, keepSkin, keepHair; public Span height, head; public Build[] builds; }
        static Config c; static Color[] cloth, low; static readonly Queue<int> past = new(); static System.Random any = new(4); public static Config Settings { get { Load(); return c; } }

        public static void Load()
        {
            if (c != null) return; c = JsonUtility.FromJson<Config>(Resources.Load<TextAsset>("NpcLooks").text); Color Hex(Tone t) { ColorUtility.TryParseHtmlString(t.hex, out var q); return q; }
            cloth = c.tops.Take(16).Select(Hex).ToArray(); low = c.bottoms.Take(16).Select(Hex).ToArray(); foreach (var q in c.wardrobes) { foreach (var x in q.tops) x.i = Array.FindIndex(c.tops, t => t.name == x.c); foreach (var x in q.bottoms) x.i = Array.FindIndex(c.bottoms, t => t.name == x.c); } void Send(string n, IEnumerable<Color> l, int size) { var v = l.Take(size).Select(q => (Vector4)q.linear).ToList(); while (v.Count < size) v.Add(v[^1]); Shader.SetGlobalVectorArray(n, v); }
            Send("_GtcSkin", c.skin.Select(Hex), 8); Send("_GtcCloth", cloth, 16); Send("_GtcLegs", low, 16); Send("_GtcShoe", c.shoes.Select(Hex), 4); Send("_GtcHair", c.hair.Select(Hex), 8); Shader.SetGlobalFloat("_GtcShade", c.shadeSpread);
        }
        static int Pick(System.Random r, int n, Func<int, float> w) { float sum = 0; for (int i = 0; i < n; i++) sum += w(i); double q = r.NextDouble() * sum; for (int i = 0; i < n; i++) if ((q -= w(i)) <= 0) return i; return n - 1; }
        static float Mix(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();

        public static Look Next(PersonModel m) => For(m, any.Next());
        /// <summary>A look for this model from a seed. Seeds that would repeat someone made a moment ago are passed over; the seed that was used is kept in the look.</summary>
        public static Look For(PersonModel m, int seed)
        {
            Load(); Look l = default; for (int k = 0; k < 12; k++) { l = Make(m, seed + k * 7919); int outfit = l.Top << 4 | l.Bottom, who = m.id.GetHashCode() * 31 + (l.Skin << 8 | outfit); if (!past.Contains(who) && !past.Contains(-outfit - 1)) break; }
            past.Enqueue(m.id.GetHashCode() * 31 + (l.Skin << 8 | l.Top << 4 | l.Bottom)); past.Enqueue(-(l.Top << 4 | l.Bottom) - 1); while (past.Count > c.history * 2) past.Dequeue(); return l;
        }
        public static Look Make(PersonModel m, int seed)
        {
            Load(); var r = new System.Random(seed); var wear = Array.Find(c.wardrobes, q => Array.IndexOf(q.models, m.id) >= 0) ?? c.wardrobes[0];
            int Low() => wear.bottoms[Pick(r, wear.bottoms.Length, i => wear.bottoms[i].w)].i; int skin = Pick(r, c.skin.Length, i => c.skin[i].weight), top = wear.tops[Pick(r, wear.tops.Length, i => wear.tops[i].w)].i, bottom = Low();
            float Apart(int i) => Mathf.Abs(cloth[top].r - low[i].r) + Mathf.Abs(cloth[top].g - low[i].g) + Mathf.Abs(cloth[top].b - low[i].b); if (wear.match) bottom = wear.bottoms.OrderBy(q => Apart(q.i)).First().i; else for (int k = 0; k < 8 && Mathf.Abs(cloth[top].grayscale - low[bottom].grayscale) < wear.contrast; k++) bottom = Low(); bool old = c.older.Contains(m.id); int hair = Pick(r, c.hair.Length, i => c.hair[i].weight * (i < c.greyFrom ? 1 : old ? c.greyBoostForOlder : m.Young ? 0 : 1)), shoe = Pick(r, c.shoes.Length, i => c.shoes[i].weight);
            uint bits = 1u | (uint)skin << 1 | (uint)r.Next(8) << 4 | (uint)top << 7 | (uint)bottom << 11 | (uint)shoe << 15 | (uint)hair << 17 | (uint)r.Next(8) << 20 | (uint)r.Next(8) << 23; if (!c.keepSkin.Contains(m.id)) bits |= 1u << 26; if (!c.keepClothes.Contains(m.id)) bits |= 1u << 27; if (!c.keepHair.Contains(m.id)) bits |= 1u << 28;
            var b = c.builds[Pick(r, c.builds.Length, i => c.builds[i].weight)]; float h = Mix(r, c.height.min, c.height.max), w = Mix(r, b.min, b.max); return new Look { bits = bits, size = new Vector3(w, h, w), head = Mix(r, c.head.min, c.head.max), seed = seed };
        }
    }
}
