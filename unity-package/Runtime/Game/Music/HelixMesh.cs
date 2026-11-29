using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Procedural meshes for the Helix relic and the Song Keys, built from the concept art
    /// (docs/concept-art/props/helix_* and song_keys_*). Usable at runtime (HelixVisual) and from the
    /// editor builder (which saves the Song Key mesh as an asset).
    ///
    /// Every mesh has white vertex colours with alpha 1 (the HelixGlow shader multiplies by vertex alpha),
    /// normals are always normalised with a safe fallback (no NaNs), and triangle winding is fixed up from
    /// the intended normal, so faces always point outward.
    ///
    /// Submesh conventions (the materials a renderer needs, in order):
    ///   <see cref="Rung"/>: 0 crystal (glow), 1 bronze collars.
    ///   <see cref="Cap"/>: 0 bronze, 1 engraved notes (glow), 2 core crystal (glow).
    ///   <see cref="Key"/>: 0 crystal slab (glow), 1 bronze base and frame, 2 engraved note (glow).
    ///   <see cref="SongKey"/>: 0 bronze, 1 crystal shaft, teeth and bow gem (glow), 2 treble clefs (glow).
    /// </summary>
    public static class HelixMesh
    {
        // =====================================================================
        // Builder
        // =====================================================================

        public sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            private readonly List<List<int>> _subs = new List<List<int>>();

            public Builder(int submeshes)
            {
                for (int i = 0; i < Mathf.Max(1, submeshes); i++) _subs.Add(new List<int>());
            }

            public int Count => V.Count;

            public int Vert(Vector3 p, Vector3 n, Vector2 uv)
            {
                V.Add(Finite(p) ? p : Vector3.zero);
                N.Add(SafeNormal(n, Vector3.up));
                UV.Add(uv);
                return V.Count - 1;
            }

            /// <summary>A triangle facing <paramref name="outward"/> (the winding is swapped if needed).</summary>
            public void Tri(int sub, int a, int b, int c, Vector3 outward)
            {
                var list = _subs[Mathf.Clamp(sub, 0, _subs.Count - 1)];
                Vector3 face = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(face, outward) < 0f) { int t = b; b = c; c = t; }
                list.Add(a); list.Add(b); list.Add(c);
            }

            /// <summary>Two triangles a-b-c, a-c-d, facing the way their vertex normals point.</summary>
            public void Quad(int sub, int a, int b, int c, int d)
            {
                Vector3 n = N[a] + N[b] + N[c] + N[d];
                Tri(sub, a, b, c, n);
                Tri(sub, a, c, d, n);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(V);
                m.SetNormals(N);
                m.SetUVs(0, UV);
                var cols = new Color[V.Count];
                for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; // alpha 1: HelixGlow multiplies by it
                m.colors = cols;
                m.subMeshCount = _subs.Count;
                for (int i = 0; i < _subs.Count; i++) m.SetTriangles(_subs[i], i, false);
                m.RecalculateBounds();
                return m;
            }
        }

        // =====================================================================
        // Primitives
        // =====================================================================

        private static bool Finite(Vector3 p) =>
            !(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z));

        public static Vector3 SafeNormal(Vector3 n, Vector3 fallback)
        {
            if (!Finite(n)) return fallback;
            float m = n.magnitude;
            return m > 1e-6f ? n / m : fallback;
        }

        /// <summary>An ellipsoid (radii in local axes of <paramref name="rot"/>).</summary>
        public static void Sphere(Builder b, int sub, Vector3 centre, Vector3 radii, Quaternion rot, int seg = 12, int rings = 8)
        {
            seg = Mathf.Max(3, seg); rings = Mathf.Max(2, rings);
            int start = b.Count;
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                for (int s = 0; s <= seg; s++)
                {
                    float th = Mathf.PI * 2f * s / seg;
                    var u = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    Vector3 p = centre + rot * Vector3.Scale(u, radii);
                    Vector3 n = rot * new Vector3(u.x / Mathf.Max(1e-5f, radii.x), u.y / Mathf.Max(1e-5f, radii.y), u.z / Mathf.Max(1e-5f, radii.z));
                    b.Vert(p, SafeNormal(n, rot * u), new Vector2(s / (float)seg, r / (float)rings));
                }
            }
            int row = seg + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = start + r * row + s;
                    b.Quad(sub, a, a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>
        /// A surface of revolution round local +Y. The profile is (radius, height) pairs from bottom to top;
        /// repeat a point to make a hard crease there.
        /// </summary>
        public static void Lathe(Builder b, int sub, IList<Vector2> profile, int seg, Matrix4x4 xf)
        {
            int n = profile.Count;
            if (n < 2) return;
            seg = Mathf.Max(3, seg);
            int start = b.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = profile[i];
                Vector2 prev = i > 0 && profile[i - 1] != p ? profile[i - 1] : p;
                Vector2 next = i < n - 1 && profile[i + 1] != p ? profile[i + 1] : p;
                Vector2 t = next - prev;
                if (t.sqrMagnitude < 1e-12f) t = Vector2.up;
                Vector2 n2 = new Vector2(t.y, -t.x).normalized; // outward for a bottom-to-top profile
                for (int s = 0; s <= seg; s++)
                {
                    float th = Mathf.PI * 2f * s / seg;
                    var dir = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
                    Vector3 pos = xf.MultiplyPoint3x4(new Vector3(dir.x * p.x, p.y, dir.z * p.x));
                    Vector3 nrm = xf.MultiplyVector(dir * n2.x + Vector3.up * n2.y);
                    b.Vert(pos, SafeNormal(nrm, xf.MultiplyVector(Vector3.up)), new Vector2(s / (float)seg, i / (float)(n - 1)));
                }
            }
            int row = seg + 1;
            for (int i = 0; i < n - 1; i++)
            {
                if (profile[i] == profile[i + 1]) continue;          // crease: no faces between the copies
                if (profile[i].x <= 0f && profile[i + 1].x <= 0f) continue;
                for (int s = 0; s < seg; s++)
                {
                    int a = start + i * row + s;
                    b.Quad(sub, a, a + 1, a + row + 1, a + row);
                }
            }
        }

        /// <summary>A box (flat faces).</summary>
        public static void Box(Builder b, int sub, Vector3 centre, Vector3 size, Quaternion rot)
        {
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                int axis = f / 2;
                float sign = (f & 1) == 0 ? 1f : -1f;
                Vector3 n = Vector3.zero; n[axis] = sign;
                Vector3 u = Vector3.zero; u[(axis + 1) % 3] = 1f;
                Vector3 v = Vector3.zero; v[(axis + 2) % 3] = 1f;
                Vector3 c = Vector3.Scale(n, h);
                Vector3 du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                Vector3 wn = rot * n;
                int a = b.Vert(centre + rot * (c - du - dv), wn, new Vector2(0f, 0f));
                int bb = b.Vert(centre + rot * (c + du - dv), wn, new Vector2(1f, 0f));
                int cc = b.Vert(centre + rot * (c + du + dv), wn, new Vector2(1f, 1f));
                int d = b.Vert(centre + rot * (c - du + dv), wn, new Vector2(0f, 1f));
                b.Quad(sub, a, bb, cc, d);
            }
        }

        /// <summary>A torus round local +Y of <paramref name="rot"/>.</summary>
        public static void Torus(Builder b, int sub, Vector3 centre, Quaternion rot, float major, float minor, int segU = 20, int segV = 8)
        {
            segU = Mathf.Max(3, segU); segV = Mathf.Max(3, segV);
            int start = b.Count;
            for (int i = 0; i <= segU; i++)
            {
                float u = Mathf.PI * 2f * i / segU;
                var dir = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                for (int j = 0; j <= segV; j++)
                {
                    float v = Mathf.PI * 2f * j / segV;
                    Vector3 n = dir * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v);
                    b.Vert(centre + rot * (dir * major + n * minor), rot * n, new Vector2(i / (float)segU, j / (float)segV));
                }
            }
            int row = segV + 1;
            for (int i = 0; i < segU; i++)
                for (int j = 0; j < segV; j++)
                {
                    int a = start + i * row + j;
                    b.Quad(sub, a, a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>A round tube along a polyline (parallel-transport frames), with flat end caps.</summary>
        public static void Tube(Builder b, int sub, IList<Vector3> pts, float radius, int seg = 6, bool capEnds = true)
        {
            int n = pts.Count;
            if (n < 2) return;
            seg = Mathf.Max(3, seg);
            var tangents = new Vector3[n];
            Vector3 lastT = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                Vector3 d = pts[Mathf.Min(n - 1, i + 1)] - pts[Mathf.Max(0, i - 1)];
                lastT = d.sqrMagnitude > 1e-12f ? d.normalized : lastT;
                tangents[i] = lastT;
            }
            Vector3 nrm = Vector3.Cross(tangents[0], Mathf.Abs(tangents[0].y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            int start = b.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = tangents[i];
                Vector3 proj = nrm - t * Vector3.Dot(nrm, t);
                nrm = proj.sqrMagnitude > 1e-10f ? proj.normalized : Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 bin = Vector3.Cross(t, nrm);
                for (int s = 0; s <= seg; s++)
                {
                    float a = Mathf.PI * 2f * s / seg;
                    Vector3 dir = nrm * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    b.Vert(pts[i] + dir * radius, dir, new Vector2(s / (float)seg, i / (float)(n - 1)));
                }
            }
            int row = seg + 1;
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < seg; s++)
                {
                    int a = start + i * row + s;
                    b.Quad(sub, a, a + 1, a + row + 1, a + row);
                }
            if (!capEnds) return;
            for (int e = 0; e < 2; e++)
            {
                int ring = e == 0 ? 0 : n - 1;
                Vector3 outN = e == 0 ? -tangents[0] : tangents[n - 1];
                int c = b.Vert(pts[ring], outN, new Vector2(0.5f, 0.5f));
                int first = b.Count;
                for (int s = 0; s <= seg; s++) b.Vert(b.V[start + ring * row + s], outN, Vector2.zero);
                for (int s = 0; s < seg; s++) b.Tri(sub, c, first + s, first + s + 1, outN);
            }
        }

        /// <summary>A double-pointed gem (bipyramid) along local +Y.</summary>
        public static void Gem(Builder b, int sub, Vector3 centre, Quaternion rot, float radius, float halfHeight, int sides = 6)
        {
            var prof = new[]
            {
                new Vector2(0f, -halfHeight), new Vector2(radius, 0f), new Vector2(radius, 0f), new Vector2(0f, halfHeight),
            };
            Lathe(b, sub, prof, sides, Matrix4x4.TRS(centre, rot, Vector3.one));
        }

        /// <summary>Catmull-Rom smoothing of a 2D control polygon, mapped onto a plane in 3D.</summary>
        private static List<Vector3> Curve(Vector2[] ctrl, int samplesPerSeg, Vector3 origin, Vector3 right, Vector3 up, float scale)
        {
            var outPts = new List<Vector3>();
            int n = ctrl.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 p0 = ctrl[Mathf.Max(0, i - 1)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Mathf.Min(n - 1, i + 2)];
                for (int k = 0; k < samplesPerSeg; k++)
                {
                    float t = k / (float)samplesPerSeg;
                    float t2 = t * t, t3 = t2 * t;
                    Vector2 q = 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    outPts.Add(origin + (right * q.x + up * q.y) * scale);
                }
            }
            Vector2 last = ctrl[n - 1];
            outPts.Add(origin + (right * last.x + up * last.y) * scale);
            return outPts;
        }

        /// <summary>
        /// A raised music-note glyph on a surface: <paramref name="normal"/> points out of the surface,
        /// <paramref name="up"/> is the note's up. <paramref name="size"/> is its height.
        /// </summary>
        public static void Note(Builder b, int sub, Vector3 origin, Vector3 right, Vector3 up, Vector3 normal, float size, bool beamed)
        {
            right = SafeNormal(right, Vector3.right); up = SafeNormal(up, Vector3.up); normal = SafeNormal(normal, Vector3.forward);
            Quaternion q = Quaternion.LookRotation(normal, up);
            float depth = size * 0.07f;
            Vector3 P(float x, float y) => origin + (right * x + up * y) * size;
            if (beamed)
            {
                Vector2 h1 = new Vector2(-0.26f, -0.36f), h2 = new Vector2(0.22f, -0.28f);
                Sphere(b, sub, P(h1.x, h1.y), new Vector3(0.17f * size, 0.12f * size, depth), q * Quaternion.Euler(0f, 0f, 20f), 10, 6);
                Sphere(b, sub, P(h2.x, h2.y), new Vector3(0.17f * size, 0.12f * size, depth), q * Quaternion.Euler(0f, 0f, 20f), 10, 6);
                float x1 = h1.x + 0.14f, x2 = h2.x + 0.14f;
                float top1 = 0.42f, top2 = 0.5f;
                Box(b, sub, P(x1, (h1.y + top1) * 0.5f), new Vector3(0.055f * size, (top1 - h1.y) * size, depth * 1.4f), q);
                Box(b, sub, P(x2, (h2.y + top2) * 0.5f), new Vector3(0.055f * size, (top2 - h2.y) * size, depth * 1.4f), q);
                // The beam joins the two stem tops: its local X runs along them, its local Z out of the surface.
                Vector3 a = P(x1, top1 - 0.05f), c = P(x2, top2 - 0.05f);
                Vector3 along = SafeNormal(c - a, right);
                Quaternion beamRot = Quaternion.LookRotation(normal, SafeNormal(Vector3.Cross(normal, along), up));
                Box(b, sub, (a + c) * 0.5f, new Vector3((c - a).magnitude + 0.06f * size, 0.13f * size, depth * 1.4f), beamRot);
            }
            else
            {
                Vector2 h = new Vector2(-0.1f, -0.36f);
                Sphere(b, sub, P(h.x, h.y), new Vector3(0.18f * size, 0.13f * size, depth), q * Quaternion.Euler(0f, 0f, 20f), 10, 6);
                float x = h.x + 0.15f;
                Box(b, sub, P(x, (h.y + 0.46f) * 0.5f), new Vector3(0.055f * size, (0.46f - h.y) * size, depth * 1.4f), q);
                var flag = Curve(new[] { new Vector2(x, 0.46f), new Vector2(x + 0.12f, 0.32f), new Vector2(x + 0.2f, 0.16f), new Vector2(x + 0.14f, -0.02f) }, 4, origin, right, up, size);
                Tube(b, sub, flag, 0.03f * size, 5);
            }
        }

        private static readonly Vector2[] ClefPoints =
        {
            new Vector2(-0.22f, -0.82f), new Vector2(-0.05f, -0.98f), new Vector2(0.12f, -0.86f), new Vector2(0.1f, -0.4f),
            new Vector2(0.03f, 0.3f), new Vector2(-0.04f, 0.88f), new Vector2(0.06f, 1.24f), new Vector2(0.22f, 1.04f),
            new Vector2(0.1f, 0.62f), new Vector2(-0.28f, 0.22f), new Vector2(-0.34f, -0.14f), new Vector2(-0.1f, -0.4f),
            new Vector2(0.24f, -0.34f), new Vector2(0.31f, -0.04f), new Vector2(0.1f, 0.12f), new Vector2(-0.08f, 0.0f),
            new Vector2(-0.05f, -0.16f),
        };

        /// <summary>A raised treble clef (a tube along the clef's stroke), <paramref name="size"/> tall.</summary>
        public static void TrebleClef(Builder b, int sub, Vector3 origin, Vector3 right, Vector3 up, Vector3 normal, float size)
        {
            right = SafeNormal(right, Vector3.right); up = SafeNormal(up, Vector3.up); normal = SafeNormal(normal, Vector3.forward);
            float k = size / 2.25f;
            Vector3 o = origin + normal * (size * 0.02f) - up * (0.13f * k);
            var pts = Curve(ClefPoints, 5, o, right, up, k);
            Tube(b, sub, pts, size * 0.035f, 5);
            Sphere(b, sub, o + (right * -0.22f + up * -0.82f) * k, Vector3.one * size * 0.06f, Quaternion.identity, 8, 5);
        }

        /// <summary>An infinity-shaped bronze scroll (two small rings) on a face.</summary>
        private static void Scroll(Builder b, int sub, Vector3 centre, Vector3 right, Vector3 normal, float size)
        {
            Quaternion ring = Quaternion.FromToRotation(Vector3.up, normal);
            Torus(b, sub, centre - right * size, ring, size * 0.8f, size * 0.22f, 14, 5);
            Torus(b, sub, centre + right * size, ring, size * 0.8f, size * 0.22f, 14, 5);
        }

        // =====================================================================
        // The Helix parts
        // =====================================================================

        /// <summary>A unit bead (radius 1): the template HelixVisual stamps along its strands each frame.</summary>
        public static Mesh Bead()
        {
            var b = new Builder(1);
            Sphere(b, 0, Vector3.zero, Vector3.one, Quaternion.identity, 10, 7);
            return b.ToMesh("HelixBead");
        }

        /// <summary>A rung: a six-sided glowing crystal bar along local X with a bronze collar at each end.</summary>
        public static Mesh Rung(float length, float radius)
        {
            var b = new Builder(2);
            float h = length * 0.5f;
            var toX = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f)); // local +Y -> +X
            var crystal = new[]
            {
                new Vector2(0f, -h), new Vector2(radius * 0.7f, -h), new Vector2(radius * 0.7f, -h), new Vector2(radius, -h + radius * 0.5f),
                new Vector2(radius, -h + radius * 0.5f), new Vector2(radius, h - radius * 0.5f), new Vector2(radius, h - radius * 0.5f),
                new Vector2(radius * 0.7f, h), new Vector2(radius * 0.7f, h), new Vector2(0f, h),
            };
            Lathe(b, 0, crystal, 6, toX);
            float rc = radius * 1.5f, w = Mathf.Min(length * 0.14f, radius * 2.2f);
            for (int e = -1; e <= 1; e += 2)
            {
                float outer = e * (h + radius * 0.2f), inner = e * (h - w);
                float lo = Mathf.Min(outer, inner), hi = Mathf.Max(outer, inner);
                var collar = new[]
                {
                    new Vector2(0f, lo), new Vector2(rc * 0.8f, lo), new Vector2(rc * 0.8f, lo), new Vector2(rc, lo + w * 0.15f),
                    new Vector2(rc, lo + w * 0.15f), new Vector2(rc, hi - w * 0.15f), new Vector2(rc, hi - w * 0.15f),
                    new Vector2(rc * 0.8f, hi), new Vector2(rc * 0.8f, hi), new Vector2(0f, hi),
                };
                Lathe(b, 1, collar, 10, toX);
                Torus(b, 1, new Vector3((lo + hi) * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f), rc, radius * 0.28f, 12, 5);
            }
            return b.ToMesh("HelixRung");
        }

        /// <summary>
        /// An end cap: bronze, cup-shaped, with a band of raised music notes and a core crystal in its mouth.
        /// y = 0 is the inner face (where the strands enter); the cap extends along +Y.
        /// </summary>
        public static Mesh Cap(float radius, float height)
        {
            var b = new Builder(3);
            float R = radius, H = height;
            var prof = new List<Vector2>
            {
                new Vector2(0f, 0.12f * H), new Vector2(R * 0.6f, 0.12f * H), new Vector2(R * 0.6f, 0.12f * H),
                new Vector2(R * 0.64f, 0f), new Vector2(R * 0.64f, 0f), new Vector2(R, 0f), new Vector2(R, 0f),
                new Vector2(R * 1.05f, 0.09f * H), new Vector2(R * 1.05f, 0.09f * H), new Vector2(R * 0.94f, 0.14f * H),
                new Vector2(R * 0.94f, 0.14f * H), new Vector2(R * 0.94f, 0.62f * H), new Vector2(R * 0.94f, 0.62f * H),
                new Vector2(R * 1.06f, 0.66f * H), new Vector2(R * 1.06f, 0.66f * H), new Vector2(R * 1.06f, 0.75f * H),
                new Vector2(R * 1.06f, 0.75f * H), new Vector2(R * 0.82f, 0.8f * H), new Vector2(R * 0.6f, 0.9f * H),
                new Vector2(R * 0.36f, 1.0f * H), new Vector2(R * 0.36f, 1.0f * H), new Vector2(R * 0.22f, 1.04f * H),
                new Vector2(R * 0.27f, 1.14f * H), new Vector2(R * 0.14f, 1.27f * H), new Vector2(0f, 1.33f * H),
            };
            Lathe(b, 0, prof, 24, Matrix4x4.identity);
            // Thin raised rings framing the note band.
            Torus(b, 0, new Vector3(0f, 0.16f * H, 0f), Quaternion.identity, R * 0.95f, R * 0.025f, 24, 4);
            Torus(b, 0, new Vector3(0f, 0.6f * H, 0f), Quaternion.identity, R * 0.95f, R * 0.025f, 24, 4);
            // The engraved notes round the band.
            const int notes = 6;
            for (int i = 0; i < notes; i++)
            {
                float a = (i + 0.5f) / notes * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var right = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Note(b, 1, n * (R * 0.95f) + Vector3.up * (0.39f * H), right, Vector3.up, n, 0.36f * H, i % 2 == 0);
            }
            // Core crystal in the cap's mouth, pointing at the strands.
            Gem(b, 2, new Vector3(0f, 0.02f * H, 0f), Quaternion.identity, R * 0.3f, 0.32f * H, 6);
            return b.ToMesh("HelixCap");
        }

        /// <summary>
        /// One keyboard key: a glowing crystal slab (centred, w x h x d) on a bronze base with corner caps and
        /// a front scroll plate (front = -Z, towards Asa), and an engraved note on its top.
        /// </summary>
        public static Mesh Key(float w, float h, float d)
        {
            var b = new Builder(3);
            Box(b, 0, Vector3.zero, new Vector3(w, h, d), Quaternion.identity);
            Box(b, 0, new Vector3(0f, h * 0.5f + 0.004f, 0f), new Vector3(w - 0.022f, 0.008f, d - 0.022f), Quaternion.identity);
            // Bronze base, corners and front plate.
            Box(b, 1, new Vector3(0f, -h * 0.5f - 0.011f, 0f), new Vector3(w + 0.018f, 0.022f, d + 0.018f), Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                Box(b, 1, new Vector3(sx * (w * 0.5f - 0.006f), 0.002f, sz * (d * 0.5f - 0.006f)), new Vector3(0.026f, h + 0.01f, 0.026f), Quaternion.identity);
            }
            Box(b, 1, new Vector3(0f, -h * 0.12f, -d * 0.5f - 0.004f), new Vector3(w * 0.86f, h * 0.72f, 0.008f), Quaternion.identity);
            Scroll(b, 1, new Vector3(0f, -h * 0.12f, -d * 0.5f - 0.009f), Vector3.right, Vector3.back, h * 0.22f);
            // The engraved note on top (up the key = +Z, away from Asa).
            Note(b, 2, new Vector3(0f, h * 0.5f + 0.009f, 0.01f), Vector3.right, Vector3.forward, Vector3.up, d * 0.36f, true);
            return b.ToMesh("HelixKey");
        }

        // =====================================================================
        // Song Key
        // =====================================================================

        /// <summary>
        /// A Song Key, about 1 m tall along +Y (tip at y = 0): a bronze tip, collars, a spiral wrap round a
        /// glowing crystal shaft, crystal bit teeth, a shield plate with a treble clef on both faces, and a
        /// ring bow with spikes round a glowing gem.
        /// </summary>
        public static Mesh SongKey()
        {
            var b = new Builder(3);
            // Bronze tip.
            Lathe(b, 0, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.042f, 0.07f), new Vector2(0.042f, 0.07f), new Vector2(0.052f, 0.08f),
                new Vector2(0.052f, 0.08f), new Vector2(0.052f, 0.13f), new Vector2(0.052f, 0.13f), new Vector2(0f, 0.13f),
            }, 12, Matrix4x4.identity);
            // Crystal shaft.
            Lathe(b, 1, new[]
            {
                new Vector2(0f, 0.12f), new Vector2(0.034f, 0.12f), new Vector2(0.034f, 0.12f),
                new Vector2(0.034f, 0.63f), new Vector2(0.034f, 0.63f), new Vector2(0f, 0.63f),
            }, 6, Matrix4x4.identity);
            // Collars.
            foreach (var (y0, y1, r) in new[] { (0.3f, 0.34f, 0.046f), (0.6f, 0.67f, 0.05f) })
                Lathe(b, 0, new[]
                {
                    new Vector2(0f, y0), new Vector2(r * 0.85f, y0), new Vector2(r * 0.85f, y0), new Vector2(r, y0 + 0.008f),
                    new Vector2(r, y0 + 0.008f), new Vector2(r, y1 - 0.008f), new Vector2(r, y1 - 0.008f),
                    new Vector2(r * 0.85f, y1), new Vector2(r * 0.85f, y1), new Vector2(0f, y1),
                }, 12, Matrix4x4.identity);
            Torus(b, 0, new Vector3(0f, 0.32f, 0f), Quaternion.identity, 0.048f, 0.008f, 16, 5);
            // Spiral wrap round the upper shaft.
            var spiral = new List<Vector3>();
            for (int i = 0; i <= 60; i++)
            {
                float u = i / 60f;
                float a = u * Mathf.PI * 2f * 2.5f;
                spiral.Add(new Vector3(Mathf.Cos(a) * 0.041f, Mathf.Lerp(0.36f, 0.59f, u), Mathf.Sin(a) * 0.041f));
            }
            Tube(b, 0, spiral, 0.008f, 6);
            // The bit: crystal teeth ("E") off the lower shaft, with a bronze spine.
            Box(b, 1, new Vector3(0.068f, 0.215f, 0f), new Vector3(0.05f, 0.16f, 0.03f), Quaternion.identity);
            Box(b, 1, new Vector3(0.122f, 0.155f, 0f), new Vector3(0.06f, 0.036f, 0.03f), Quaternion.identity);
            Box(b, 1, new Vector3(0.122f, 0.275f, 0f), new Vector3(0.06f, 0.036f, 0.03f), Quaternion.identity);
            Box(b, 1, new Vector3(0.11f, 0.215f, 0f), new Vector3(0.036f, 0.03f, 0.03f), Quaternion.identity);
            Box(b, 0, new Vector3(0.044f, 0.215f, 0f), new Vector3(0.012f, 0.18f, 0.036f), Quaternion.identity);
            // Shield plate with side scrolls and a treble clef on each face.
            Box(b, 0, new Vector3(0f, 0.725f, 0f), new Vector3(0.12f, 0.11f, 0.032f), Quaternion.identity);
            Gem(b, 0, new Vector3(0f, 0.665f, 0f), Quaternion.Euler(180f, 0f, 0f), 0.03f, 0.03f, 4);
            foreach (float s in new[] { -1f, 1f })
            {
                Torus(b, 0, new Vector3(s * 0.072f, 0.735f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.02f, 0.006f, 14, 5);
                TrebleClef(b, 2, new Vector3(0f, 0.725f, s * 0.017f), Vector3.right * -s, Vector3.up, new Vector3(0f, 0f, s), 0.085f);
            }
            // The bow: a bronze ring round a glowing gem, an inner ring, and spikes.
            Torus(b, 0, new Vector3(0f, 0.885f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.11f, 0.017f, 28, 7);
            Torus(b, 0, new Vector3(0f, 0.885f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.084f, 0.006f, 24, 5);
            Sphere(b, 1, new Vector3(0f, 0.885f, 0f), Vector3.one * 0.046f, Quaternion.identity, 12, 8);
            Gem(b, 0, new Vector3(0f, 1.01f, 0f), Quaternion.identity, 0.02f, 0.032f, 4);
            Gem(b, 0, new Vector3(0.128f, 0.885f, 0f), Quaternion.Euler(0f, 0f, -90f), 0.017f, 0.026f, 4);
            Gem(b, 0, new Vector3(-0.128f, 0.885f, 0f), Quaternion.Euler(0f, 0f, 90f), 0.017f, 0.026f, 4);
            // Struts joining the bow to the plate.
            foreach (float s in new[] { -1f, 1f })
                Tube(b, 0, new List<Vector3> { new Vector3(s * 0.03f, 0.78f, 0f), new Vector3(s * 0.05f, 0.79f, 0f), new Vector3(s * 0.07f, 0.8f, 0f) }, 0.008f, 5);
            return b.ToMesh("SongKey");
        }
    }
}
