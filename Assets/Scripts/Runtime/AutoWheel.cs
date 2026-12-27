using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    public partial class VehicleVisual
    {
        static Mesh autoBody, autoLow;
        static VehicleModel autoBodySrc, autoLowSrc;
        static Material[] autoBodyMats, autoLowMats;
        static Material autoWindshieldMat;
        static readonly Mesh[] autoWheels = new Mesh[3]; // 0: front, 1: rear-left (-X), 2: rear-right (+X)
        static Material[] autoMats;

        static Mesh BaseBody(VehicleModel m) => m.id == "AutoRickshaw" ? AutoBody(m) : m.body;
        static Material[] BaseBodyMats(VehicleModel m) => m.id == "AutoRickshaw" ? AutoBodyMats(m) : m.mats;
        static Mesh BaseLow(VehicleModel m) => m.id == "AutoRickshaw" && m.low ? AutoLow(m) : m.low;
        static Material[] BaseLowMats(VehicleModel m) => m.id == "AutoRickshaw" && m.low ? AutoLowMats(m) : m.lowMats;

        static Material AutoGlassMat(Material[] mats)
        {
            if (autoWindshieldMat) return autoWindshieldMat;
            var basis = mats != null && mats.Length > 0 ? mats[0] : null;
            var shader = basis ? basis.shader : Shader.Find("Universal Render Pipeline/Lit");
            var glass = new Material(shader) { name = "AutoWindshield" };
            if (basis) glass.CopyPropertiesFromMaterial(basis);
            glass.SetTexture("_BaseMap", null);
            glass.SetTexture("_BumpMap", null);
            glass.SetTexture("_MetallicGlossMap", null);
            glass.SetTexture("_OcclusionMap", null);
            glass.DisableKeyword("_NORMALMAP");
            glass.DisableKeyword("_METALLICSPECGLOSSMAP");
            glass.SetColor("_BaseColor", new Color(.018f, .021f, .026f));
            glass.SetFloat("_Metallic", .14f);
            glass.SetFloat("_Smoothness", .95f);
            return autoWindshieldMat = glass;
        }

        static Material[] AutoBodyMats(VehicleModel m)
        {
            if (autoBodyMats != null && autoBodyMats.Length == m.mats.Length + 1 && autoBodyMats[^1]) return autoBodyMats;
            autoBodyMats = new Material[m.mats.Length + 1];
            System.Array.Copy(m.mats, autoBodyMats, m.mats.Length);
            autoBodyMats[^1] = AutoGlassMat(m.mats);
            return autoBodyMats;
        }

        static Material[] AutoLowMats(VehicleModel m)
        {
            if (autoLowMats != null && autoLowMats.Length == m.lowMats.Length + 1 && autoLowMats[^1]) return autoLowMats;
            autoLowMats = new Material[m.lowMats.Length + 1];
            System.Array.Copy(m.lowMats, autoLowMats, m.lowMats.Length);
            autoLowMats[^1] = AutoGlassMat(m.mats);
            return autoLowMats;
        }

        static Mesh SplitAutoMesh(Mesh src, string name, bool stripWheelShards)
        {
            var v = src.vertices;
            var dst = new Mesh
            {
                name = name,
                indexFormat = src.indexFormat,
                vertices = v,
                normals = src.normals,
                uv = src.uv
            };
            var tg = src.tangents;
            if (tg != null && tg.Length == v.Length) dst.tangents = tg;
            dst.subMeshCount = src.subMeshCount + 1;
            var kept = new List<int>();
            var glass = new List<int>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                kept.Clear();
                var tris = src.GetTriangles(s);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                    float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    float ax = Mathf.Abs(mid.x);
                    if (stripWheelShards)
                    {
                        bool frontShard = ax < .17f && mid.z > .98f && (mid.y < .31f || minY < .24f) && maxY < .365f;
                        bool rearShard = ax > .395f && ax < .68f && mid.z > -1.095f && mid.z < -.44f && (mid.y < .335f || minY < .26f) && maxY < .40f;
                        if (frontShard || rearShard) continue;
                    }
                    var fn = Vector3.Cross(b - a, c - a);
                    float fnLen = fn.magnitude;
                    float fnz = fnLen > 1e-6f ? Mathf.Abs(fn.z / fnLen) : 0f;
                    float maxX = Mathf.Max(Mathf.Abs(a.x), Mathf.Max(Mathf.Abs(b.x), Mathf.Abs(c.x)));
                    float lim = .545f - .125f * Mathf.Max(0f, (mid.y - 1.12f) / .52f);
                    bool windshield = mid.y >= 1.12f && mid.y <= 1.65f && mid.z >= .72f && mid.z <= 1.06f && fnz > .35f && minY >= 1.07f && maxY <= 1.72f && ax <= lim && maxX <= lim + .06f;
                    var target = windshield ? glass : kept;
                    target.Add(tris[i]); target.Add(tris[i + 1]); target.Add(tris[i + 2]);
                }
                dst.SetTriangles(kept, s, false);
            }
            dst.SetTriangles(glass, src.subMeshCount, false);
            dst.RecalculateBounds();
            return dst;
        }

        static Mesh AutoBody(VehicleModel m)
        {
            if (autoBody && autoBodySrc == m) return autoBody;
            autoBodySrc = m;
            return autoBody = SplitAutoMesh(m.body, "AutoBodyClean", true);
        }

        static Mesh AutoLow(VehicleModel m)
        {
            if (autoLow && autoLowSrc == m) return autoLow;
            autoLowSrc = m;
            return autoLow = SplitAutoMesh(m.low, "AutoLowClean", false);
        }

        static Material[] AutoWheelMats(VehicleModel m)
        {
            if (autoMats != null && autoMats[0]) return autoMats;
            var basis = m.mats != null && m.mats.Length > 0 ? m.mats[0] : null;
            var shader = basis ? basis.shader : Shader.Find("Universal Render Pipeline/Lit");
            Material Make(string name, Color col, float metal, float smooth)
            {
                var mat = new Material(shader) { name = name };
                if (basis) mat.CopyPropertiesFromMaterial(basis);
                mat.SetTexture("_BaseMap", null);
                mat.SetTexture("_BumpMap", null);
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetTexture("_OcclusionMap", null);
                mat.DisableKeyword("_NORMALMAP");
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_ClearCoatMask", 0);
                mat.SetColor("_BaseColor", col);
                mat.SetFloat("_Metallic", metal);
                mat.SetFloat("_Smoothness", smooth);
                return mat;
            }
            autoMats = new[]
            {
                Make("AutoRubber", new Color(.062f, .063f, .068f), 0f, .17f),
                Make("AutoRim", new Color(.50f, .52f, .54f), .45f, .46f),
                Make("AutoHub", new Color(.105f, .11f, .12f), .65f, .48f),
            };
            return autoMats;
        }

        static Mesh AutoWheelMesh(int slot, float radius, float width, int side)
        {
            if (autoWheels[slot]) return autoWheels[slot];
            const int N = 36;
            float R = radius, hw = width * .5f, rRim = R * .56f, rGroove = R - .0055f;
            var verts = new List<Vector3>(1400);
            var norms = new List<Vector3>(1400);
            var uvs = new List<Vector2>(1400);
            var subs = new[] { new List<int>(2400), new List<int>(1600), new List<int>(1200) };

            float[] cos = new float[N], sin = new float[N];
            for (int i = 0; i < N; i++)
            {
                float a = i * (Mathf.PI * 2f / N);
                cos[i] = Mathf.Cos(a);
                sin[i] = Mathf.Sin(a);
            }

            void Lathe(int sub, (float x, float r)[] prof)
            {
                int m = prof.Length;
                var segN = new Vector2[m - 1];
                for (int p = 0; p < m - 1; p++)
                {
                    float dx = prof[p + 1].x - prof[p].x, dr = prof[p + 1].r - prof[p].r;
                    float len = Mathf.Max(Mathf.Sqrt(dx * dx + dr * dr), 1e-5f);
                    segN[p] = new Vector2(-dr / len, dx / len);
                }

                int AddRing(float x, float r, Vector2 n2, float vCoord)
                {
                    int start = verts.Count;
                    for (int i = 0; i < N; i++)
                    {
                        verts.Add(new Vector3(x, r * cos[i], r * sin[i]));
                        norms.Add(new Vector3(n2.x, n2.y * cos[i], n2.y * sin[i]).normalized);
                        uvs.Add(new Vector2((float)i / N, vCoord));
                    }
                    return start;
                }

                var idx = subs[sub];
                int prevRing = -1;
                for (int p = 0; p < m - 1; p++)
                {
                    bool smoothPrev = p > 0 && Vector2.Dot(segN[p - 1], segN[p]) > .80f;
                    bool smoothNext = p + 1 < m - 1 && Vector2.Dot(segN[p], segN[p + 1]) > .80f;
                    Vector2 nStart = smoothPrev ? (segN[p - 1] + segN[p]).normalized : segN[p];
                    Vector2 nEnd = smoothNext ? (segN[p] + segN[p + 1]).normalized : segN[p];

                    int rA = smoothPrev && prevRing >= 0 ? prevRing : AddRing(prof[p].x, prof[p].r, nStart, (float)p / (m - 1));
                    int rB = AddRing(prof[p + 1].x, prof[p + 1].r, nEnd, (float)(p + 1) / (m - 1));
                    prevRing = rB;

                    for (int i = 0; i < N; i++)
                    {
                        int ni = (i + 1) % N;
                        idx.Add(rA + i); idx.Add(rA + ni); idx.Add(rB + ni);
                        idx.Add(rA + i); idx.Add(rB + ni); idx.Add(rB + i);
                    }
                }
            }

            void Cap(int sub, float x, float r, int sgn)
            {
                var idx = subs[sub];
                var n = new Vector3(sgn, 0, 0);
                int c = verts.Count;
                verts.Add(new Vector3(x, 0, 0)); norms.Add(n); uvs.Add(new Vector2(.5f, .5f));
                int ring = verts.Count;
                for (int i = 0; i < N; i++)
                {
                    verts.Add(new Vector3(x, r * cos[i], r * sin[i]));
                    norms.Add(n);
                    uvs.Add(new Vector2(.5f + .5f * cos[i], .5f + .5f * sin[i]));
                }
                for (int i = 0; i < N; i++)
                {
                    int ni = (i + 1) % N;
                    if (sgn > 0) { idx.Add(c); idx.Add(ring + i); idx.Add(ring + ni); }
                    else { idx.Add(c); idx.Add(ring + ni); idx.Add(ring + i); }
                }
            }

            void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                int k = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
                var idx = subs[sub];
                idx.Add(k); idx.Add(k + 1); idx.Add(k + 2);
                idx.Add(k); idx.Add(k + 2); idx.Add(k + 3);
            }

            void Prism(int sub, float x0, float x1, float r0, float r1, float a0, float a1)
            {
                if (x0 > x1) (x0, x1) = (x1, x0);
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                Vector3 p000 = new(x0, r0 * c0, r0 * s0), p001 = new(x0, r0 * c1, r0 * s1);
                Vector3 p010 = new(x0, r1 * c0, r1 * s0), p011 = new(x0, r1 * c1, r1 * s1);
                Vector3 p100 = new(x1, r0 * c0, r0 * s0), p101 = new(x1, r0 * c1, r0 * s1);
                Vector3 p110 = new(x1, r1 * c0, r1 * s0), p111 = new(x1, r1 * c1, r1 * s1);
                // Verified outward windings: +X, -X, outer (+r), inner (-r), a0 (-theta), a1 (+theta)
                Quad(sub, p100, p110, p111, p101);
                Quad(sub, p000, p001, p011, p010);
                Quad(sub, p010, p011, p111, p110);
                Quad(sub, p000, p100, p101, p001);
                Quad(sub, p000, p010, p110, p100);
                Quad(sub, p001, p101, p111, p011);
            }

            void HexBolt(int sub, float xBase, float xTip, float yC, float zC, float br, int sgn)
            {
                const int H = 6;
                var idx = subs[sub];
                float x0 = Mathf.Min(xBase, xTip), x1 = Mathf.Max(xBase, xTip);
                for (int i = 0; i < H; i++)
                {
                    float a0 = i * Mathf.PI * 2f / H, a1 = (i + 1) * Mathf.PI * 2f / H;
                    Vector3 b0 = new(x0, yC + br * Mathf.Cos(a0), zC + br * Mathf.Sin(a0));
                    Vector3 b1 = new(x0, yC + br * Mathf.Cos(a1), zC + br * Mathf.Sin(a1));
                    Vector3 t0 = new(x1, yC + br * Mathf.Cos(a0), zC + br * Mathf.Sin(a0));
                    Vector3 t1 = new(x1, yC + br * Mathf.Cos(a1), zC + br * Mathf.Sin(a1));
                    Quad(sub, b0, b1, t1, t0);
                }
                var n = new Vector3(sgn, 0, 0);
                int c = verts.Count;
                verts.Add(new Vector3(xTip, yC, zC)); norms.Add(n); uvs.Add(new Vector2(.5f, .5f));
                int ring = verts.Count;
                for (int i = 0; i < H; i++)
                {
                    float a = i * Mathf.PI * 2f / H;
                    verts.Add(new Vector3(xTip, yC + br * Mathf.Cos(a), zC + br * Mathf.Sin(a)));
                    norms.Add(n); uvs.Add(Vector2.zero);
                }
                for (int i = 0; i < H; i++)
                {
                    int ni = (i + 1) % H;
                    if (sgn > 0) { idx.Add(c); idx.Add(ring + i); idx.Add(ring + ni); }
                    else { idx.Add(c); idx.Add(ring + ni); idx.Add(ring + i); }
                }
            }

            // 1. Plump auto-rickshaw tire with twin circumferential rain grooves (Submesh 0)
            Lathe(0, new[]
            {
                (-hw * .74f, rRim - .003f),
                (-hw * .88f, rRim + .005f),
                (-hw * 1.02f, R * .66f),
                (-hw * 1.07f, R * .76f),
                (-hw * 1.01f, R * .87f),
                (-hw * .84f, R * .955f),
                (-hw * .66f, R),
                (-hw * .30f, R),
                (-hw * .26f, rGroove),
                (-hw * .18f, rGroove),
                (-hw * .14f, R),
                (+hw * .14f, R),
                (+hw * .18f, rGroove),
                (+hw * .26f, rGroove),
                (+hw * .30f, R),
                (+hw * .66f, R),
                (+hw * .84f, R * .955f),
                (+hw * 1.01f, R * .87f),
                (+hw * 1.07f, R * .76f),
                (+hw * 1.02f, R * .66f),
                (+hw * .88f, rRim + .005f),
                (+hw * .74f, rRim - .003f),
            });

            // 18 staggered raised tread shoulder lugs so rolling motion reads cleanly from every angle
            const int Lugs = 18;
            float lugPitch = Mathf.PI * 2f / Lugs;
            for (int i = 0; i < Lugs; i++)
            {
                float aL = i * lugPitch, aR = aL + lugPitch * .5f;
                Prism(0, -hw * .74f, -hw * .35f, R - .003f, R + .0032f, aL, aL + lugPitch * .44f);
                Prism(0, +hw * .35f, +hw * .74f, R - .003f, R + .0032f, aR, aR + lugPitch * .44f);
            }

            // 2. Stamped Bajaj RE steel rim & rotational details on each side
            foreach (int sgn in new[] { -1, 1 })
            {
                bool faceOut = side == 0 || side == sgn;
                if (faceOut)
                {
                    var p = new[]
                    {
                        (sgn * hw * .73f, rRim - .002f),
                        (sgn * hw * .83f, rRim + .007f),
                        (sgn * hw * .80f, rRim * .91f),
                        (sgn * hw * .34f, rRim * .84f),
                        (sgn * hw * .34f, rRim * .55f),
                        (sgn * hw * .50f, rRim * .48f),
                        (sgn * hw * .52f, rRim * .28f),
                        (sgn * hw * .67f, rRim * .24f),
                        (sgn * hw * .71f, rRim * .11f),
                    };
                    if (sgn < 0) System.Array.Reverse(p);
                    Lathe(1, p);
                    Cap(1, sgn * hw * .71f, rRim * .11f, sgn);

                    // Dark collar ring framing the center grease cap (Submesh 2)
                    var collar = new[]
                    {
                        (sgn * hw * .51f, rRim * .315f),
                        (sgn * (hw * .51f + .005f), rRim * .305f),
                        (sgn * (hw * .51f + .005f), rRim * .265f),
                        (sgn * hw * .51f, rRim * .255f),
                    };
                    if (sgn < 0) System.Array.Reverse(collar);
                    Lathe(2, collar);

                    // 4 high-contrast curved cooling vent slots on the dish valley (every 90 deg)
                    for (int k = 0; k < 4; k++)
                    {
                        float mid = k * Mathf.PI * .5f;
                        const int Arc = 3;
                        float halfSpan = 20f * Mathf.Deg2Rad;
                        for (int j = 0; j < Arc; j++)
                        {
                            float a0 = mid - halfSpan + halfSpan * 2f * j / Arc;
                            float a1 = mid - halfSpan + halfSpan * 2f * (j + 1) / Arc;
                            Prism(2, sgn * (hw * .335f), sgn * (hw * .34f + .0065f), rRim * .58f, rRim * .81f, a0, a1);
                        }
                    }

                    // 4 raised hex lug nuts between the cooling vents (at 45, 135, 225, 315 deg)
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                        float rBolt = rRim * .39f;
                        HexBolt(2, sgn * hw * .49f, sgn * (hw * .52f + .011f), rBolt * Mathf.Cos(a), rBolt * Mathf.Sin(a), .0085f, sgn);
                    }
                }
                else
                {
                    // Solid rim inner flange + dark brake drum backing on inner face of rear wheel
                    var rimIn = new[]
                    {
                        (sgn * hw * .73f, rRim - .002f),
                        (sgn * hw * .79f, rRim + .005f),
                        (sgn * hw * .76f, rRim * .86f),
                        (sgn * hw * .44f, rRim * .82f),
                    };
                    if (sgn < 0) System.Array.Reverse(rimIn);
                    Lathe(1, rimIn);

                    var drum = new[]
                    {
                        (sgn * hw * .44f, rRim * .82f),
                        (sgn * hw * .62f, rRim * .76f),
                        (sgn * hw * .64f, rRim * .22f),
                    };
                    if (sgn < 0) System.Array.Reverse(drum);
                    Lathe(2, drum);
                    Cap(2, sgn * hw * .64f, rRim * .22f, sgn);
                }
            }

            var mesh = new Mesh { name = "AutoWheel_" + slot };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++) mesh.SetTriangles(subs[s], s, false);
            mesh.RecalculateBounds();
            return autoWheels[slot] = mesh;
        }
    }
}
