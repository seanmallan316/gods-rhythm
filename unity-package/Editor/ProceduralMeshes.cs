using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Texture-free stylised meshes for the prototype scene: lumpy canopies, tapered trunks,
    /// faceted rocks, grass, flowers and roofs. Colour lives in vertex colours (the Toon shader
    /// multiplies them in when _UseVertexColor is on), with baked top-light / bottom-shade
    /// gradients so shapes read well even inside the toon shadow band.
    /// </summary>
    public static class ProceduralMeshes
    {
        // ------------------------------------------------------------------ building blocks

        public sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> T = new List<int>();

            public int Add(Vector3 v, Vector3 n, Color c) { V.Add(v); N.Add(n); C.Add(c); return V.Count - 1; }
            public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

            /// <summary>Flat-shaded triangle (own vertices, face normal).</summary>
            public void FlatTri(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                int i = Add(a, n, ca); Add(b, n, cb); Add(c, n, cc);
                Tri(i, i + 1, i + 2);
            }

            /// <summary>Appends another builder's geometry transformed by a matrix.</summary>
            public void Append(Builder o, Matrix4x4 m, Color tint)
            {
                int start = V.Count;
                var nm = m.inverse.transpose;
                for (int i = 0; i < o.V.Count; i++)
                {
                    V.Add(m.MultiplyPoint3x4(o.V[i]));
                    N.Add(nm.MultiplyVector(o.N[i]).normalized);
                    C.Add(o.C[i] * tint);
                }
                foreach (var t in o.T) T.Add(start + t);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetTriangles(T, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        private static float Noise3(Vector3 p, float seed)
        {
            float a = Mathf.PerlinNoise(p.x + seed * 1.37f, p.y + seed * 0.71f);
            float b = Mathf.PerlinNoise(p.y + seed * 2.11f, p.z - seed * 1.93f);
            float c = Mathf.PerlinNoise(p.z - seed * 0.53f, p.x + seed * 2.77f);
            return (a + b + c) / 3f * 2f - 1f;
        }

        /// <summary>Unit icosphere (radius 1), shared vertices.</summary>
        private static void Icosphere(int subdiv, out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            var vl = verts; // local copy: out parameters can't be captured by the local function
            for (int s = 0; s < subdiv; s++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    vl.Add(((vl[a] + vl[b]) * 0.5f).normalized);
                    cache[key] = vl.Count - 1;
                    return vl.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
        }

        // ------------------------------------------------------------------ foliage

        /// <summary>
        /// A soft lumpy blob (canopy clump / bush). Smooth normals pushed slightly outwards from the
        /// clump centre so the toon band wraps it like one painted mass. Gradient: light top, cool shaded base.
        /// </summary>
        public static Builder Blob(float seed, Color top, Color bottom, float lumpiness = 0.22f, int subdiv = 2)
        {
            Icosphere(subdiv, out var verts, out var tris);
            var b = new Builder();
            foreach (var v in verts)
            {
                float n = Noise3(v * 1.7f, seed) * lumpiness + Noise3(v * 4.1f, seed + 3f) * lumpiness * 0.35f;
                Vector3 p = v * (1f + n);
                p.y *= 0.82f; // slightly squat clumps read as foliage, not balls
                if (p.y < -0.35f) p.y = Mathf.Lerp(p.y, -0.35f, 0.6f); // flatter underside
                float h = Mathf.InverseLerp(-0.8f, 0.9f, p.y);
                var c = Color.Lerp(bottom, top, h * h * (3f - 2f * h));
                b.Add(p, v, c);
            }
            // The icosahedron table is already clockwise seen from outside (Unity's front-face order).
            for (int i = 0; i < tris.Count; i += 3) b.Tri(tris[i], tris[i + 1], tris[i + 2]);
            return b;
        }

        /// <summary>Tapered, slightly bent trunk from (0,0,0) up to height, with optional root flare.</summary>
        public static Builder Trunk(float height, float r0, float r1, float bend, float seed, Color c0, Color c1, int sides = 7, int rings = 5)
        {
            var b = new Builder();
            var dir = new Vector3(Mathf.Cos(seed * 3.1f), 0f, Mathf.Sin(seed * 3.1f));
            for (int j = 0; j <= rings; j++)
            {
                float t = (float)j / rings;
                float r = Mathf.Lerp(r0, r1, t) * (1f + (j == 0 ? 0.35f : 0f));
                Vector3 center = Vector3.up * (height * t) + dir * (bend * t * t);
                var col = Color.Lerp(c0, c1, t);
                col.a = t * t * 0.35f; // wind sway weight: rooted at the base, a little give near the top
                for (int i = 0; i <= sides; i++)
                {
                    float a = (float)i / sides * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float wob = 1f + 0.08f * Mathf.Sin(a * 3f + seed * 5f + t * 4f);
                    b.Add(center + n * (r * wob), n, col);
                }
            }
            int row = sides + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = j * row + i, bb = a + 1, c = a + row, d = c + 1;
                    b.Tri(a, c, bb); b.Tri(bb, c, d);
                }
            return b;
        }

        /// <summary>A cone layer for pines: drooping skirt with a jagged rim.</summary>
        public static Builder ConeTier(float radius, float height, float seed, Color top, Color rim, int sides = 9)
        {
            var b = new Builder();
            top.a = 0.35f; rim.a = 0.7f; // sway weights: the drooping rim moves most
            int apex = b.Add(Vector3.up * height, Vector3.up, top);
            var rimIdx = new int[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                float r = radius * (i % 2 == 0 ? 1f : 0.82f) * (1f + 0.08f * Mathf.Sin(seed * 7f + i));
                var p = new Vector3(Mathf.Cos(a) * r, -0.12f * radius * (i % 2 == 0 ? 1f : 0.4f), Mathf.Sin(a) * r);
                var n = new Vector3(Mathf.Cos(a) * height, radius * 0.9f, Mathf.Sin(a) * height).normalized;
                rimIdx[i] = b.Add(p, n, rim);
            }
            for (int i = 0; i < sides; i++) b.Tri(apex, rimIdx[i + 1], rimIdx[i]);
            int under = b.Add(Vector3.up * (height * 0.15f), Vector3.down, rim * 0.7f);
            for (int i = 0; i < sides; i++) b.Tri(under, rimIdx[i], rimIdx[i + 1]);
            return b;
        }

        /// <summary>A drooping palm frond strip from the origin outwards along +Z.</summary>
        public static Builder Frond(float length, float width, float droop, Color c0, Color c1, int segs = 6)
        {
            var b = new Builder();
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float w = width * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 1f, t)) * (1f - t * 0.6f);
                var p = new Vector3(0f, 0.35f * length * t - droop * t * t * length, length * t);
                var col = Color.Lerp(c0, c1, t);
                col.a = 0.3f + 0.7f * t; // sway weight: frond tips flutter most
                var n = Vector3.up;
                b.Add(p + new Vector3(-w, -w * 0.25f, 0f), n, col);
                b.Add(p + new Vector3(0f, 0.04f, 0f), n, col * 1.08f);
                b.Add(p + new Vector3(w, -w * 0.25f, 0f), n, col);
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 3;
                b.Tri(a, a + 3, a + 1); b.Tri(a + 1, a + 3, a + 4);
                b.Tri(a + 1, a + 4, a + 2); b.Tri(a + 2, a + 4, a + 5);
                // back faces so fronds are visible from below
                b.Tri(a, a + 1, a + 3); b.Tri(a + 1, a + 4, a + 3);
                b.Tri(a + 1, a + 2, a + 4); b.Tri(a + 2, a + 5, a + 4);
            }
            return b;
        }

        // ------------------------------------------------------------------ rocks and ground

        /// <summary>Faceted low-poly rock (flat shaded). Top faces lighter, like weathered stone.</summary>
        public static Builder Rock(float seed, Color light, Color dark, float roughness = 0.3f)
        {
            Icosphere(1, out var verts, out var tris);
            var p = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                float n = Noise3(v * 1.3f, seed) * roughness;
                p[i] = v * (1f + n);
                p[i].y = p[i].y > 0f ? p[i].y * 0.75f : p[i].y * 0.45f; // sits flat, sloping top
            }
            var b = new Builder();
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = p[tris[i]], c = p[tris[i + 1]], d = p[tris[i + 2]];
                var faceN = Vector3.Cross(c - a, d - a).normalized; // outward (table is clockwise from outside)
                float up = Mathf.Clamp01(faceN.y * 0.5f + 0.5f);
                var col = Color.Lerp(dark, light, up * up) * (0.94f + 0.12f * Mathf.PerlinNoise(seed + i, seed));
                b.FlatTri(a, c, d, col, col, col);
            }
            return b;
        }

        /// <summary>A tuft of grass blades (double-sided), base colour darker than the tips.</summary>
        public static Builder GrassTuft(System.Random rng, Color baseCol, Color tipCol, int blades, float height)
        {
            var b = new Builder();
            baseCol.a = 0f; tipCol.a = 1f; // sway weights: roots stay put, tips move
            for (int i = 0; i < blades; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float off = (float)rng.NextDouble() * 0.12f;
                float h = height * (0.6f + (float)rng.NextDouble() * 0.6f);
                float w = 0.045f + (float)rng.NextDouble() * 0.03f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0f, dir.x);
                Vector3 root = dir * off;
                Vector3 tip = root + Vector3.up * h + dir * (h * (0.25f + (float)rng.NextDouble() * 0.35f));
                // Normals point up so the blades shade like the ground under them (no black slivers).
                int i0 = b.Add(root - side * w, Vector3.up, baseCol);
                int i1 = b.Add(root + side * w, Vector3.up, baseCol);
                int i2 = b.Add(tip, Vector3.up, tipCol);
                b.Tri(i0, i2, i1); b.Tri(i0, i1, i2);
            }
            return b;
        }

        /// <summary>Simple five-petal flower on a short stem.</summary>
        public static Builder Flower(Color petal, Color centre, Color stem, float size)
        {
            var b = new Builder();
            float h = size * 2.2f;
            petal.a = 1f; centre.a = 1f;
            var root = stem; root.a = 0f; stem.a = 1f; // sway weights
            // stem
            int s0 = b.Add(new Vector3(-0.012f, 0f, 0f), Vector3.up, root);
            int s1 = b.Add(new Vector3(0.012f, 0f, 0f), Vector3.up, root);
            int s2 = b.Add(new Vector3(0f, h, 0f), Vector3.up, stem);
            b.Tri(s0, s2, s1); b.Tri(s0, s1, s2);
            // petals: a flat star around the head
            int c = b.Add(new Vector3(0f, h + 0.01f, 0f), Vector3.up, centre);
            for (int i = 0; i < 5; i++)
            {
                float a0 = i / 5f * Mathf.PI * 2f, a1 = (i + 0.5f) / 5f * Mathf.PI * 2f, a2 = (i + 1f) / 5f * Mathf.PI * 2f;
                int p0 = b.Add(new Vector3(Mathf.Cos(a0) * size * 0.35f, h, Mathf.Sin(a0) * size * 0.35f), Vector3.up, petal);
                int p1 = b.Add(new Vector3(Mathf.Cos(a1) * size, h + size * 0.15f, Mathf.Sin(a1) * size), Vector3.up, petal);
                int p2 = b.Add(new Vector3(Mathf.Cos(a2) * size * 0.35f, h, Mathf.Sin(a2) * size * 0.35f), Vector3.up, petal);
                b.Tri(p0, p1, p2); b.Tri(p0, p2, p1);
                b.Tri(c, p0, p2); b.Tri(c, p2, p0);
            }
            return b;
        }

        // ------------------------------------------------------------------ boat

        /// <summary>
        /// Open boat hull lofted along local Z (bow at +Z): an outer shell with a painted stripe and
        /// dark keel band, an inner wooden shell, a gunwale rim joining them, a transom and a floor.
        /// </summary>
        public static Builder Hull(float length, float beam, Color paint, Color stripe, Color keel, Color woodIn, Color rim)
        {
            const int Sections = 16, K = 12;
            float half = length * 0.5f;
            var outer = new Vector3[Sections + 1, K + 1];
            var inner = new Vector3[Sections + 1, K + 1];
            for (int s = 0; s <= Sections; s++)
            {
                float t = (float)s / Sections;              // 0 = stern, 1 = bow tip
                float z = Mathf.Lerp(-half, half + 0.35f, t);
                // Plan shape: full at midships, a little narrower at the transom, pointed bow.
                float w = beam * 0.5f * (t < 0.55f ? Mathf.Lerp(0.8f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.55f))
                                                     : Mathf.Pow(Mathf.Cos((t - 0.55f) / 0.45f * Mathf.PI * 0.5f), 0.8f));
                w = Mathf.Max(w, 0.01f);
                float sheer = 0.55f + 0.22f * Mathf.Pow(t, 3f) + 0.05f * (1f - t); // gunwale rises at the bow
                float keelY = -0.32f + 0.26f * Mathf.Pow(t, 2.5f);                  // keel lifts towards the bow
                for (int k = 0; k <= K; k++)
                {
                    // 0 = port gunwale, pi = starboard gunwale; spaced densely near the gunwales so the
                    // painted band under the rim gets its own thin row of faces.
                    float a = Mathf.PI * (0.5f - 0.5f * Mathf.Cos(Mathf.PI * k / K));
                    float x = -w * Mathf.Cos(a);
                    float y = sheer - (sheer - keelY) * Mathf.Pow(Mathf.Sin(a), 0.65f);
                    outer[s, k] = new Vector3(x, y, z);
                    float wi = Mathf.Max(w - 0.07f, 0.005f);
                    inner[s, k] = new Vector3(-wi * Mathf.Cos(a), sheer - 0.03f - (sheer - keelY - 0.08f) * Mathf.Pow(Mathf.Sin(a), 0.65f), z - 0.02f * t);
                }
            }
            var b = new Builder();
            Color OuterCol(Vector3 p, float sheerY)
            {
                if (p.y > sheerY - 0.12f) return stripe;          // painted band under the gunwale
                if (p.y < 0.02f) return keel;                     // dark bottom below the waterline
                return paint;
            }
            for (int s = 0; s < Sections; s++)
                for (int k = 0; k < K; k++)
                {
                    Vector3 a = outer[s, k], bb = outer[s + 1, k], c = outer[s + 1, k + 1], d = outer[s, k + 1];
                    float sy = Mathf.Max(outer[s, 0].y, outer[s + 1, 0].y);
                    var col = OuterCol((a + bb + c + d) * 0.25f, sy);
                    // Winding: k runs port -> keel -> starboard, s runs stern -> bow, so (a, c, bb) faces outwards.
                    b.FlatTri(a, c, bb, col, col, col); b.FlatTri(a, d, c, col, col, col);
                    Vector3 ia = inner[s, k], ib = inner[s + 1, k], ic = inner[s + 1, k + 1], id = inner[s, k + 1];
                    var wc = woodIn * ((s % 2 == 0) ? 1f : 0.9f); wc.a = 1f; // plank strakes
                    b.FlatTri(ia, ib, ic, wc, wc, wc); b.FlatTri(ia, ic, id, wc, wc, wc); // faces into the boat
                }
            // Gunwale rim along both sides, joining outer and inner top edges.
            for (int s = 0; s < Sections; s++)
                foreach (int k in new[] { 0, K })
                {
                    Vector3 o0 = outer[s, k] + Vector3.up * 0.03f, o1 = outer[s + 1, k] + Vector3.up * 0.03f;
                    Vector3 i0 = inner[s, k] + Vector3.up * 0.06f, i1 = inner[s + 1, k] + Vector3.up * 0.06f;
                    if (k == 0) { b.FlatTri(o0, i1, i0, rim, rim, rim); b.FlatTri(o0, o1, i1, rim, rim, rim); }
                    else { b.FlatTri(o0, i0, i1, rim, rim, rim); b.FlatTri(o0, i1, o1, rim, rim, rim); }
                }
            // Transom (stern board): outer face and inner face.
            Vector3 sc = new Vector3(0f, (outer[0, 0].y + outer[0, K / 2].y) * 0.5f, outer[0, 0].z);
            for (int k = 0; k < K; k++)
            {
                b.FlatTri(sc, outer[0, k + 1], outer[0, k], paint, paint, paint);
                b.FlatTri(sc + Vector3.forward * 0.06f, inner[0, k], inner[0, k + 1], woodIn, woodIn, woodIn);
            }
            // Floorboards.
            float fy = -0.05f;
            Vector3 f0 = new Vector3(-beam * 0.3f, fy, -half + 0.25f), f1 = new Vector3(beam * 0.3f, fy, -half + 0.25f);
            Vector3 f2 = new Vector3(beam * 0.22f, fy, half - 0.3f), f3 = new Vector3(-beam * 0.22f, fy, half - 0.3f);
            var floor = woodIn * 1.1f; floor.a = 1f;
            b.FlatTri(f0, f3, f2, floor, floor, floor); b.FlatTri(f0, f2, f1, floor, floor, floor);
            return b;
        }

        /// <summary>
        /// A billowing four-sided sail in the local YZ plane (bulging towards +X), double-sided, with
        /// music-stave lines across it. Corners: tack/clew at the foot (y=0), throat/peak at the head.
        /// </summary>
        public static Builder Sail(Vector3 tack, Vector3 clew, Vector3 peak, Vector3 throat, float billow, Color cloth, Color lines, int staves = 5)
        {
            const int U = 10, V = 12;
            var b = new Builder();
            Vector3 P(float u, float v)
            {
                // u: luff (mast edge) -> leech, v: foot -> head
                Vector3 foot = Vector3.Lerp(tack, clew, u), head = Vector3.Lerp(throat, peak, u);
                Vector3 p = Vector3.Lerp(foot, head, v);
                p.x += billow * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * (0.15f + 0.85f * v));
                return p;
            }
            for (int side = 0; side < 2; side++)
            {
                float off = side == 0 ? 0.004f : -0.004f;
                for (int i = 0; i < U; i++)
                    for (int j = 0; j < V; j++)
                    {
                        Vector3 a = P(i / (float)U, j / (float)V), bb = P((i + 1) / (float)U, j / (float)V);
                        Vector3 c = P((i + 1) / (float)U, (j + 1) / (float)V), d = P(i / (float)U, (j + 1) / (float)V);
                        a.x += off; bb.x += off; c.x += off; d.x += off;
                        var col = cloth * (0.96f + 0.04f * Mathf.Sin(j * 1.7f)); col.a = 1f; // faint panel seams
                        // u runs towards -Z (aft), v up, so (a, c, d) faces +X: side 0 faces +X, side 1 faces -X.
                        if (side == 0) { b.FlatTri(a, c, d, col, col, col); b.FlatTri(a, bb, c, col, col, col); }
                        else { b.FlatTri(a, d, c, col, col, col); b.FlatTri(a, c, bb, col, col, col); }
                    }
                // Stave lines, drawn just off the cloth on this side.
                for (int l = 0; l < staves; l++)
                {
                    float v = 0.3f + l * 0.09f;
                    float lw = 0.012f;
                    for (int i = 0; i < U; i++)
                    {
                        float u0 = Mathf.Lerp(0.08f, 0.92f, i / (float)U), u1 = Mathf.Lerp(0.08f, 0.92f, (i + 1) / (float)U);
                        Vector3 a = P(u0, v - lw), bb = P(u1, v - lw), c = P(u1, v + lw), d = P(u0, v + lw);
                        float o2 = off * 2.5f;
                        a.x += o2; bb.x += o2; c.x += o2; d.x += o2;
                        if (side == 0) { b.FlatTri(a, c, d, lines, lines, lines); b.FlatTri(a, bb, c, lines, lines, lines); }
                        else { b.FlatTri(a, d, c, lines, lines, lines); b.FlatTri(a, c, bb, lines, lines, lines); }
                    }
                }
            }
            return b;
        }

        /// <summary>Small pointed spike (back ridges, horns): a cone with a few sides.</summary>
        public static Builder Spike(float radius, float height, Color baseCol, Color tipCol, int sides = 5)
        {
            var b = new Builder();
            Vector3 tip = Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                b.FlatTri(p0, tip, p1, baseCol, tipCol, baseCol);
            }
            return b;
        }

        // ------------------------------------------------------------------ architecture

        /// <summary>Gable roof: two sloped slabs with overhang and thickness, ridge along local Z.</summary>
        public static Builder GableRoof(float width, float depth, float rise, float thick, Color top, Color edge)
        {
            var b = new Builder();
            float hw = width * 0.5f, hd = depth * 0.5f;
            void Slab(float sx)
            {
                // outer surface from eave (x = sx*hw, y=0) to ridge (0, rise)
                Vector3 e0 = new Vector3(sx * hw, 0f, -hd), e1 = new Vector3(sx * hw, 0f, hd);
                Vector3 r0 = new Vector3(0f, rise, -hd), r1 = new Vector3(0f, rise, hd);
                Vector3 down = Vector3.down * thick;
                var light = top; var shade = top * 0.92f; shade.a = 1f;
                if (sx > 0) { b.FlatTri(e0, r0, r1, light, shade, shade); b.FlatTri(e0, r1, e1, light, shade, light); }
                else { b.FlatTri(e0, r1, r0, light, shade, shade); b.FlatTri(e0, e1, r1, light, light, shade); }
                // underside
                if (sx > 0) { b.FlatTri(e0 + down, r1 + down, r0 + down, edge, edge, edge); b.FlatTri(e0 + down, e1 + down, r1 + down, edge, edge, edge); }
                else { b.FlatTri(e0 + down, r0 + down, r1 + down, edge, edge, edge); b.FlatTri(e0 + down, r1 + down, e1 + down, edge, edge, edge); }
                // eave edge
                if (sx > 0) { b.FlatTri(e0, e1, e1 + down, edge, edge, edge); b.FlatTri(e0, e1 + down, e0 + down, edge, edge, edge); }
                else { b.FlatTri(e0, e0 + down, e1 + down, edge, edge, edge); b.FlatTri(e0, e1 + down, e1, edge, edge, edge); }
                // gable ends
                foreach (float z in new[] { -hd, hd })
                {
                    Vector3 a = new Vector3(sx * hw, 0f, z), r = new Vector3(0f, rise, z);
                    bool front = z < 0f;
                    if ((sx > 0) == front) { b.FlatTri(a, a + down, r + down, edge, edge, edge); b.FlatTri(a, r + down, r, edge, edge, edge); }
                    else { b.FlatTri(a, r + down, a + down, edge, edge, edge); b.FlatTri(a, r, r + down, edge, edge, edge); }
                }
            }
            Slab(1f); Slab(-1f);
            return b;
        }

        /// <summary>Triangular gable wall filling the roof end (local XY, facing -Z).</summary>
        public static Builder GableWall(float width, float rise, float depth, Color c)
        {
            var b = new Builder();
            float hw = width * 0.5f, hd = depth * 0.5f;
            Vector3 l = new Vector3(-hw, 0f, -hd), r = new Vector3(hw, 0f, -hd), t = new Vector3(0f, rise, -hd);
            b.FlatTri(l, t, r, c, c, c);
            Vector3 l2 = new Vector3(-hw, 0f, hd), r2 = new Vector3(hw, 0f, hd), t2 = new Vector3(0f, rise, hd);
            b.FlatTri(l2, r2, t2, c, c, c);
            return b;
        }

        /// <summary>Axis-aligned box with per-face flat normals and a vertical colour gradient.</summary>
        public static Builder Box(Vector3 size, Color top, Color bottom)
        {
            var b = new Builder();
            Vector3 h = size * 0.5f;
            Vector3[] c =
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
            };
            Color Col(Vector3 p) => Color.Lerp(bottom, top, Mathf.InverseLerp(-h.y, h.y, p.y));
            void Quad(int a, int bb, int cc, int d)
            {
                b.FlatTri(c[a], c[bb], c[cc], Col(c[a]), Col(c[bb]), Col(c[cc]));
                b.FlatTri(c[a], c[cc], c[d], Col(c[a]), Col(c[cc]), Col(c[d]));
            }
            Quad(0, 3, 2, 1); Quad(4, 5, 6, 7); Quad(0, 4, 7, 3); Quad(1, 2, 6, 5); Quad(3, 7, 6, 2); Quad(0, 1, 5, 4);
            return b;
        }
    }
}
