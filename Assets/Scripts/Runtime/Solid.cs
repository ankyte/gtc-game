using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Keeps bodies apart: people from each other, from carts and from cars, and cars from cars.</summary>
    public static class Solid
    {
        static readonly Collider[] near = new Collider[16]; static CapsuleCollider probe;
        /// <summary>How far to move someone standing at p so that nothing on these layers overlaps them. Flat, and never through a wall.</summary>
        public static Vector3 Out(Vector3 p, float r, int mask, out Rigidbody by)
        {
            by = null; int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * (.32f + r), p + Vector3.up * 1.45f, r, near, mask, QueryTriggerInteraction.Ignore); if (n == 0) return Vector3.zero;
            if (!probe) { var g = new GameObject("SolidProbe") { layer = Layers.Debris }; g.transform.position = Vector3.down * 900; probe = g.AddComponent<CapsuleCollider>(); probe.isTrigger = true; probe.center = new Vector3(0, .95f, 0); probe.height = 1.3f; } probe.radius = r; var push = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var c = near[i]; if (!Physics.ComputePenetration(probe, p + push, Quaternion.identity, c, c.transform.position, c.transform.rotation, out var d, out float m)) continue; if (c.attachedRigidbody) by = c.attachedRigidbody; d.y = 0;
                if (d.sqrMagnitude < .2f) { d = p - c.bounds.center; d.y = 0; if (d.sqrMagnitude < .001f) d = Vector3.right; }   // caught under a sloping face: out sideways
                push += d.normalized * Mathf.Min(m + .005f, .8f);
            }
            if (push != Vector3.zero && Physics.CheckSphere(p + push + Vector3.up * .95f, r * .8f, Layers.WorldMask)) { push = Vector3.zero; } return push;
        }

        /// <summary>How deep two boxes on the ground sit in each other. Zero or less when they are apart.</summary>
        public static float Depth(Vector2 a, Vector2 af, float ah, float al, Vector2 b, Vector2 bf, float bh, float bl)
        {
            var d = b - a; Vector2 ar = new(af.y, -af.x), br = new(bf.y, -bf.x); float c = Mathf.Abs(Vector2.Dot(af, bf)), s = Mathf.Abs(Vector2.Dot(af, br));
            float m = al + bl * c + bh * s - Mathf.Abs(Vector2.Dot(d, af)); m = Mathf.Min(m, ah + bl * s + bh * c - Mathf.Abs(Vector2.Dot(d, ar))); if (m <= 0) return m; m = Mathf.Min(m, bl + al * c + ah * s - Mathf.Abs(Vector2.Dot(d, bf))); return Mathf.Min(m, bh + al * s + ah * c - Mathf.Abs(Vector2.Dot(d, br)));
        }
        public static Vector2 Flat(Vector3 f) { var v = new Vector2(f.x, f.z); float m = v.magnitude; return m > .001f ? v / m : Vector2.up; }

        // everybody's place this frame, so that the crowd can walk around each other
        public static readonly List<(Vector2 p, Component who)> Feet = new(400);
        public static void Gather(List<Walker> people) { Feet.Clear(); foreach (var w in people) if (!w.outcold && !w.Flying) Feet.Add((w.transform.position.XZ(), w)); foreach (var f in Fighter.All) if (!f.dead) Feet.Add((f.transform.position.XZ(), f)); Sort(); }

        // the same places sorted into squares of 1.5 m, so that nobody has to be compared with the whole town
        const float Square = 1.5f; static readonly int[] head = new int[1024]; static int[] link = new int[400]; static Vector2Int[] square = new Vector2Int[400]; static readonly List<int> close = new(16);
        static Vector2Int In(Vector2 p) => new(Mathf.FloorToInt(p.x / Square), Mathf.FloorToInt(p.y / Square)); static int Slot(int x, int y) => (x * 73856093 ^ y * 19349663) & 1023;
        static void Sort() { System.Array.Fill(head, -1); int n = Feet.Count; if (link.Length < n) { link = new int[n * 2]; square = new Vector2Int[n * 2]; } for (int i = 0; i < n; i++) { var q = square[i] = In(Feet[i].p); int h = Slot(q.x, q.y); link[i] = head[h]; head[h] = i; } }
        /// <summary>Who stands less than 1.45 m from p, as places in Feet. The list is used again by the next call.</summary>
        public static List<int> Around(Vector2 p) { close.Clear(); var c = In(p); for (int y = c.y - 1; y <= c.y + 1; y++) for (int x = c.x - 1; x <= c.x + 1; x++) for (int i = head[Slot(x, y)]; i >= 0; i = link[i]) if (square[i].x == x && square[i].y == y && (Feet[i].p - p).sqrMagnitude <= 2.1f) close.Add(i); return close; }
    }
}
