using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;

namespace GodsRhythm.EditorTools
{
    // Characters: a small sculpting kit (parametric surfaces with smooth finite-difference normals:
    // lathes, swept tubes, ellipsoids, conformed face decals) and the sculpted hero, Asa (BuildPlayerV2),
    // with a rigged face for PlayerVisual: eye whites with irises, pupils and catch-lights, sliding lids,
    // brows and a set of mouth shapes. The villagers in People.cs use the same kit and face builder.
    public static partial class PrototypeSceneBuilder
    {
        private static readonly Color CharWhite = new Color(1f, 1f, 1f, 0f); // alpha 0: no wind sway

        // ================================================================== surfaces

        private static float CharSmooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float CharSPow(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);

        /// <summary>Rounded closing factor near both ends of a 0..1 parameter (a quarter circle over <paramref name="c"/>).</summary>
        private static float CharCap(float v, float c) => CharCapStart(Mathf.Min(v, 1f - v), c);

        private static float CharCapStart(float v, float c)
        {
            if (v >= c) return 1f;
            float x = 1f - Mathf.Max(0f, v) / c;
            return Mathf.Sqrt(Mathf.Max(0f, 1f - x * x));
        }

        private static float CharCapEnd(float v, float c) => CharCapStart(1f - v, c);

        private static Vector3[] CharFill(Vector3 v, int n)
        {
            var a = new Vector3[n];
            for (int i = 0; i < n; i++) a[i] = v;
            return a;
        }

        /// <summary>Uniform Catmull-Rom through the points, t in 0..1 (closed loops wrap round).</summary>
        private static Vector3 CharSpline(Vector3[] p, float t, bool closed = false)
        {
            int n = p.Length;
            if (n == 1) return p[0];
            int segs = closed ? n : n - 1;
            float f = (closed ? Mathf.Repeat(t, 1f) : Mathf.Clamp01(t)) * segs;
            int i = Mathf.Min(Mathf.FloorToInt(f), segs - 1);
            float u = f - i;
            Vector3 p0 = CharAt(p, i - 1, closed), p1 = CharAt(p, i, closed), p2 = CharAt(p, i + 1, closed), p3 = CharAt(p, i + 2, closed);
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }

        private static Vector3 CharAt(Vector3[] p, int k, bool closed)
        {
            int n = p.Length;
            return closed ? p[((k % n) + n) % n] : p[Mathf.Clamp(k, 0, n - 1)];
        }

        private static Vector3 CharLerpArray(Vector3[] a, float t, bool closed)
        {
            if (a == null || a.Length == 0) return Vector3.up;
            if (a.Length == 1) return a[0];
            int n = a.Length;
            int segs = closed ? n : n - 1;
            float f = (closed ? Mathf.Repeat(t, 1f) : Mathf.Clamp01(t)) * segs;
            int i = Mathf.Min(Mathf.FloorToInt(f), segs - 1);
            return Vector3.Lerp(a[i % n], a[(i + 1) % n], f - i).normalized;
        }

        private static Vector3 CharRawNormal(System.Func<float, float, Vector3> P, float u, float v)
        {
            const float h = 0.0015f;
            float vc = Mathf.Clamp(v, 0.004f, 0.996f);
            Vector3 du = P(u + h, vc) - P(u - h, vc);
            Vector3 dv = P(u, Mathf.Min(1f, vc + h)) - P(u, Mathf.Max(0f, vc - h));
            return Vector3.Cross(dv, du);
        }

        /// <summary>
        /// A smooth parametric surface P(u, v), u going round (must be periodic in u), v along. Normals come
        /// from finite differences of P, so any deformation shades smoothly; winding and normals are turned
        /// to face away from <paramref name="inside"/> (decided once, by a majority of samples).
        /// </summary>
        private static B CharSurface(System.Func<float, float, Vector3> P, System.Func<float, float, Vector3> inside, int nu, int nv,
            System.Func<float, float, Color> col = null)
        {
            var b = new B();
            // Which way is out? The signed volume of the surface (with the unflipped winding, measured from
            // the "inside" point) is positive when the triangles face outward. This is robust for closed and
            // nearly-closed shapes, where a handful of normal samples can vote the wrong way and turn a part
            // inside-out (it then renders as a dark outline blob).
            double vol = 0.0;
            int su = Mathf.Max(6, nu / 2), sv = Mathf.Max(4, nv / 2);
            for (int j = 0; j < sv; j++)
                for (int i = 0; i < su; i++)
                {
                    float u0 = (float)i / su, u1 = (float)(i + 1) / su, v0 = (float)j / sv, v1 = (float)(j + 1) / sv;
                    Vector3 o = inside((u0 + u1) * 0.5f, (v0 + v1) * 0.5f);
                    Vector3 pa = P(u0, v0) - o, pb = P(u1, v0) - o, pc = P(u0, v1) - o, pd = P(u1, v1) - o;
                    // Same winding as the unflipped triangles below: (a, c, b) and (b, c, d).
                    vol += Vector3.Dot(pa, Vector3.Cross(pc, pb)) + Vector3.Dot(pb, Vector3.Cross(pc, pd));
                }
            bool flip = vol < 0.0;
            for (int j = 0; j <= nv; j++)
            {
                float v = (float)j / nv;
                for (int i = 0; i <= nu; i++)
                {
                    float u = (float)i / nu;
                    Vector3 p = P(u, v);
                    Vector3 n = CharRawNormal(P, u, v);
                    if (flip) n = -n;
                    if (n.sqrMagnitude < 1e-24f) n = p - inside(u, v);
                    if (n.sqrMagnitude < 1e-24f) n = Vector3.up;
                    b.Add(p, n.normalized, col != null ? col(u, v) : CharWhite);
                }
            }
            int row = nu + 1;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * row + i, bb = a + 1, c = a + row, d = c + 1;
                    if (!flip) { b.Tri(a, c, bb); b.Tri(bb, c, d); }
                    else { b.Tri(a, bb, c); b.Tri(bb, d, c); }
                }
            return b;
        }

        /// <summary>Unit-sphere direction: u round the Y axis, v from the bottom pole (0) to the top (1).</summary>
        private static Vector3 CharSphereDir(float u, float v)
        {
            float th = u * Mathf.PI * 2f, ph = v * Mathf.PI, sp = Mathf.Sin(ph);
            return new Vector3(sp * Mathf.Cos(th), -Mathf.Cos(ph), sp * Mathf.Sin(th));
        }

        /// <summary>Ellipsoid (round &lt; 1 squares it off into a rounded box), with an optional deformation.</summary>
        private static B CharEllipsoid(Vector3 r, int nu = 24, int nv = 16, float round = 1f, System.Func<Vector3, Vector3> deform = null,
            System.Func<float, float, Color> col = null)
        {
            System.Func<float, float, Vector3> P = (u, v) =>
            {
                float th = u * Mathf.PI * 2f, ph = v * Mathf.PI;
                float sp = Mathf.Sin(ph), cp = -Mathf.Cos(ph), ct = Mathf.Cos(th), st = Mathf.Sin(th);
                Vector3 d = round == 1f
                    ? new Vector3(sp * ct, cp, sp * st)
                    : new Vector3(CharSPow(sp, round) * CharSPow(ct, round), CharSPow(cp, round), CharSPow(sp, round) * CharSPow(st, round));
                Vector3 p = Vector3.Scale(d, r);
                return deform != null ? deform(p) : p;
            };
            Vector3 c0 = deform != null ? deform(Vector3.zero) : Vector3.zero;
            return CharSurface(P, (u, v) => c0, nu, nv, col);
        }

        /// <summary>Surface of revolution through (y, radiusX, radiusZ) keys, bottom to top; optional radial
        /// multiplier (folds, ridges) and height offset (an uneven hem), both from (angle, y).</summary>
        private static B CharLathe(Vector3[] keys, int nu, int nv, System.Func<float, float, float> radial = null, System.Func<float, float, float> lift = null)
        {
            System.Func<float, float, Vector3> P = (u, v) =>
            {
                Vector3 k = CharSpline(keys, v);
                float th = u * Mathf.PI * 2f;
                float m = radial != null ? radial(th, k.x) : 1f;
                float y = k.x + (lift != null ? lift(th, k.x) : 0f);
                return new Vector3(Mathf.Cos(th) * k.y * m, y, Mathf.Sin(th) * k.z * m);
            };
            return CharSurface(P, (u, v) => new Vector3(0f, CharSpline(keys, v).x, 0f), nu, nv);
        }

        /// <summary>Tube swept along a Catmull-Rom curve. Its cross-section is an ellipse: <paramref name="width"/>
        /// across the curve in the plane of the up vector, <paramref name="thick"/> along the up vector.</summary>
        private static B CharTube(Vector3[] pts, Vector3[] ups, System.Func<float, float> width, System.Func<float, float> thick, int nv, int nu,
            bool closed = false, System.Func<float, float, Color> col = null)
        {
            System.Func<float, Vector3> C = v => CharSpline(pts, v, closed);
            System.Func<float, float, Vector3> P = (u, v) =>
            {
                Vector3 c = C(v);
                const float e = 0.003f;
                Vector3 t = closed ? C(v + e) - C(v - e) : C(Mathf.Min(1f, v + e)) - C(Mathf.Max(0f, v - e));
                if (t.sqrMagnitude < 1e-16f) t = Vector3.forward;
                t.Normalize();
                Vector3 up = CharLerpArray(ups, v, closed);
                Vector3 bn = up - Vector3.Dot(up, t) * t;
                if (bn.sqrMagnitude < 1e-8f) bn = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right);
                bn.Normalize();
                Vector3 nn = Vector3.Cross(bn, t);
                float a = u * Mathf.PI * 2f;
                float vv = Mathf.Clamp01(v);
                return c + nn * (Mathf.Cos(a) * width(vv)) + bn * (Mathf.Sin(a) * thick(vv));
            };
            return CharSurface(P, (u, v) => C(v), nu, nv, col);
        }

        /// <summary>Round tapered limb with rounded ends (r0 at the start, optional rMid, r1 at the end).</summary>
        private static B CharLimb(Vector3[] pts, float r0, float r1, Vector3 up, float cap = 0.15f, float rMid = -1f, int nv = 18, int nu = 14)
        {
            System.Func<float, float> w = v =>
            {
                float r = rMid > 0f ? (v < 0.5f ? Mathf.Lerp(r0, rMid, v * 2f) : Mathf.Lerp(rMid, r1, v * 2f - 1f)) : Mathf.Lerp(r0, r1, v);
                return r * CharCap(v, cap);
            };
            return CharTube(pts, CharFill(up, pts.Length), w, w, nv, nu);
        }

        /// <summary>A closed ring (belt, cuff, collar) round <paramref name="axis"/>: rx along the first side axis
        /// (world X for an upright ring), rz along the second (world Z); width along the axis, thick outwards.</summary>
        private static B CharRing(Vector3 c, Vector3 axis, float rx, float rz, float width, float thick, int n = 24,
            System.Func<float, float> wobble = null, System.Func<float, float> widthMul = null)
        {
            axis.Normalize();
            Vector3 e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            Vector3 e2 = Vector3.Cross(e1, axis);
            var pts = new Vector3[n];
            var ups = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float th = (float)k / n * Mathf.PI * 2f;
                float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                pts[k] = c + e1 * (cs * rx) + e2 * (sn * rz) + axis * (wobble != null ? wobble(th) : 0f);
                ups[k] = (e1 * (cs / rx) + e2 * (sn / rz)).normalized;
            }
            return CharTube(pts, ups, v => width * (widthMul != null ? widthMul(v * Mathf.PI * 2f) : 1f), v => thick, n * 3, 10, true);
        }

        /// <summary>
        /// A thin lens-shaped panel laid on another surface: the 2D outline (centre + outline(angle)) is mapped
        /// onto the surface by <paramref name="mapP"/> / <paramref name="mapN"/> and puffed to ±thick at
        /// <paramref name="off"/> above it. Used for mouths, blush, aprons and pockets.
        /// </summary>
        private static B CharPanel(System.Func<float, float, Vector3> mapP, System.Func<float, float, Vector3> mapN, Vector2 c,
            System.Func<float, Vector2> outline, float thick, float off, int nu, int nv, System.Func<float, float, Color> col = null)
        {
            System.Func<float, float, Vector3> P = (u, v) =>
            {
                float th = u * Mathf.PI * 2f, ph = Mathf.Clamp01(v) * Mathf.PI;
                Vector2 q = c + outline(th) * Mathf.Sin(ph);
                return mapP(q.x, q.y) + mapN(q.x, q.y) * (off - thick * Mathf.Cos(ph));
            };
            Vector3 centre = mapP(c.x, c.y) + mapN(c.x, c.y) * off;
            return CharSurface(P, (u, v) => centre, nu, nv, col);
        }

        private static System.Func<float, Vector2> CharEllipseOutline(float rx, float ry, float round = 1f) =>
            th => new Vector2(rx * CharSPow(Mathf.Cos(th), round), ry * CharSPow(Mathf.Sin(th), round));

        /// <summary>Numerical normal of a surface map(x, y), facing +Z-ish for a map that runs +X right, +Y up.</summary>
        private static Vector3 CharMapNormal(System.Func<float, float, Vector3> mapP, float x, float y)
        {
            const float e = 0.002f;
            Vector3 dx = mapP(x + e, y) - mapP(x - e, y);
            Vector3 dy = mapP(x, y + e) - mapP(x, y - e);
            return Vector3.Cross(dx, dy).normalized;
        }

        private static B CharMoved(B b, Vector3 pos, Quaternion rot)
        {
            var o = new B();
            o.Append(b, Matrix4x4.TRS(pos, rot, Vector3.one), Color.white);
            return o;
        }

        /// <summary>Saves the mesh and makes a non-static renderer child (local pos / rot).</summary>
        private static Transform CharObj(string name, Transform parent, B b, Material mat, Vector3 pos, Quaternion rot, bool shadows = true)
        {
            var mesh = SaveMesh(b.ToMesh(name), "Char" + name);
            var t = MeshObj(name, parent, mesh, mat, pos, rot, Vector3.one, isStatic: false);
            var r = t.GetComponent<MeshRenderer>();
            if (r != null) r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return t;
        }

        // ================================================================== heads and faces

        /// <summary>A sculpted head: an ellipsoid with a narrowing jaw, a soft chin, round cheeks and a fuller
        /// back of the skull. Everything that sits on the face is projected onto this same surface.</summary>
        private sealed class CharHead
        {
            public Vector3 C;                 // centre, in the head transform's space
            public Vector3 R = new Vector3(0.26f, 0.245f, 0.24f);
            public float Jaw = 0.2f, Chin = 0.012f, Cheek = 0.012f, CheekY = -0.32f, CheekX = 0.55f, Back = 0.025f;

            public Vector3 Surface(Vector3 dir)
            {
                Vector3 d = dir.normalized;
                float r = 1f / Mathf.Sqrt(d.x * d.x / (R.x * R.x) + d.y * d.y / (R.y * R.y) + d.z * d.z / (R.z * R.z));
                Vector3 p = d * r;
                float t = Mathf.Clamp01(-p.y / R.y);
                float t2 = t * t;
                float front = CharSmooth(-0.2f * R.z, R.z, p.z);
                p.x *= 1f - Jaw * t2;
                p.z *= 1f - Jaw * 0.45f * t2;
                p.z += Chin * t2 * front;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 cd = new Vector3(s * CheekX, CheekY, 0.78f).normalized;
                    p += d * (Cheek * Mathf.Exp(-(1f - Vector3.Dot(d, cd)) / 0.035f));
                }
                Vector3 bd = new Vector3(0f, 0.35f, -1f).normalized;
                p += d * (Back * Mathf.Exp(-(1f - Vector3.Dot(d, bd)) / 0.2f));
                return C + p;
            }

            public Vector3 Normal(Vector3 dir)
            {
                Vector3 d = dir.normalized;
                Vector3 a = Vector3.Cross(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
                Vector3 b = Vector3.Cross(d, a);
                const float e = 0.004f;
                Vector3 da = Surface(d + a * e) - Surface(d - a * e);
                Vector3 db = Surface(d + b * e) - Surface(d - b * e);
                Vector3 n = Vector3.Cross(da, db).normalized;
                return Vector3.Dot(n, d) < 0f ? -n : n;
            }

            /// <summary>Direction to the face point at (x, y) from the centre, as seen from the front.</summary>
            public Vector3 FaceDir(float x, float y)
            {
                float ex = x / R.x, ey = y / R.y;
                float z = Mathf.Sqrt(Mathf.Max(0.02f, 1f - ex * ex - ey * ey));
                return new Vector3(x, y, z * R.z).normalized;
            }

            public Vector3 On(float x, float y, float off)
            {
                Vector3 d = FaceDir(x, y);
                return Surface(d) + Normal(d) * off;
            }

            public Vector3 NormalAt(float x, float y) => Normal(FaceDir(x, y));
            public Vector3 OnDir(Vector3 dir, float off) => Surface(dir) + Normal(dir) * off;
        }

        private sealed class CharFaceStyle
        {
            public float EyeX = 0.096f, EyeY = -0.005f, EyeA = 0.052f, EyeB = 0.07f, EyeDepth = 0.012f, EyeRoll = 5f;
            public float IrisW = 0.66f, IrisH = 0.68f, IrisY = -0.05f;
            public float LashW = 0.0048f, LashFlick = 0.012f;
            public bool LowerLid = true;
            public float BrowY = 0.088f, BrowIn = 0.042f, BrowOut = 0.142f, BrowW = 0.012f, BrowArch = 0.012f, BrowThick = 0.004f;
            public float MouthY = -0.128f, MouthScale = 1f, MouthOff = 0.0035f;
            public Material White, Iris, Pupil, Shine, Lash, Brow, Mouth;
        }

        private sealed class CharFaceRig
        {
            public readonly Transform[] Whites = new Transform[2], Irises = new Transform[2], Lids = new Transform[2], Brows = new Transform[2];
            public Transform Mouth;
            public readonly Dictionary<string, GameObject> Mouths = new Dictionary<string, GameObject>();
            public float LidDrop, LidForward;
        }

        /// <summary>
        /// Builds the face on a head transform: per side an "EyeWhite" (blink pivot) holding the iris ("Eye"),
        /// its pupil and catch-lights; an upper lid line ("Lid") that slides over the eye; a lower lash; a brow
        /// ("Brow"); and a "Mouth" pivot with one child per shape ({childName, shape}). Shapes: Neutral, Smile,
        /// Frown, Wince (lines) and OpenSmile, Shout, Gasp, Talk (open mouths with teeth and tongue).
        /// </summary>
        private static CharFaceRig CharBuildFace(Transform head, CharHead hs, CharFaceStyle st, string[][] mouths)
        {
            var rig = new CharFaceRig();
            string[] sideName = { "L", "R" };
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                string L = sideName[s];
                Vector3 dir = hs.FaceDir(side * st.EyeX, st.EyeY);
                Vector3 n = hs.Normal(dir);
                Vector3 pivot = hs.Surface(dir) - n * (st.EyeDepth * 0.5f); // half sunk: the white bulges out a little
                Quaternion rot = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, side * st.EyeRoll);
                float a = st.EyeA, b = st.EyeB, d = st.EyeDepth;

                var white = CharObj("EyeWhite" + L, head, CharEllipsoid(new Vector3(a, b, d), 28, 18), st.White, pivot, rot, false);
                float ix = a * st.IrisW, iy = b * st.IrisH, id = d * 0.67f;
                var iris = CharObj("Eye" + L, white, CharEllipsoid(new Vector3(ix, iy, id), 24, 14), st.Iris,
                    new Vector3(0f, b * st.IrisY, d * 0.71f), Quaternion.identity, false);
                CharObj("Pupil" + L, iris, CharEllipsoid(new Vector3(ix * 0.52f, iy * 0.56f, id * 0.75f), 20, 12), st.Pupil,
                    new Vector3(0f, -iy * 0.04f, id * 0.55f), Quaternion.identity, false);
                // Catch-lights: a big one up on the same side in both eyes, a small one opposite.
                var shine = new B();
                shine.Append(CharEllipsoid(new Vector3(ix * 0.26f, ix * 0.26f, 0.0012f), 14, 8), Matrix4x4.Translate(new Vector3(-ix * 0.32f, iy * 0.36f, id * 1.08f)), Color.white);
                shine.Append(CharEllipsoid(new Vector3(ix * 0.12f, ix * 0.12f, 0.0012f), 10, 6), Matrix4x4.Translate(new Vector3(ix * 0.3f, -iy * 0.36f, id * 1.0f)), Color.white);
                CharObj("EyeShine" + L, iris, shine, st.Shine, Vector3.zero, Quaternion.identity, false);

                // Upper lid / lash line round the top of the white, thicker toward the outer corner with a flick.
                var lp = new List<Vector3>();
                for (int k = 0; k <= 6; k++)
                {
                    float f = k / 6f;
                    float ang = (side < 0f ? Mathf.Lerp(12f, 168f, f) : Mathf.Lerp(168f, 12f, f)) * Mathf.Deg2Rad;
                    lp.Add(new Vector3(Mathf.Cos(ang) * (a + 0.003f), Mathf.Sin(ang) * (b + 0.003f), d * 0.2f));
                }
                lp.Add(new Vector3(side * (a + st.LashFlick), b * 0.22f, d * 0.12f));
                var lidPts = lp.ToArray();
                float lw = st.LashW;
                var lid = CharTube(lidPts, CharFill(Vector3.forward, lidPts.Length),
                    v => lw * (0.55f + 0.75f * v) * CharCap(v, 0.06f), v => lw * 0.8f * CharCap(v, 0.06f), 40, 8);
                rig.Lids[s] = CharObj("Lid" + L, head, lid, st.Lash, pivot, rot, false);

                if (st.LowerLid)
                {
                    var lo = new Vector3[4];
                    for (int k = 0; k < 4; k++)
                    {
                        float f = k / 3f;
                        float ang = (side < 0f ? Mathf.Lerp(200f, 252f, f) : Mathf.Lerp(340f, 288f, f)) * Mathf.Deg2Rad;
                        lo[k] = new Vector3(Mathf.Cos(ang) * (a + 0.0015f), Mathf.Sin(ang) * (b + 0.0015f), d * 0.15f);
                    }
                    CharObj("LowerLid" + L, head, CharTube(lo, CharFill(Vector3.forward, 4), v => 0.0022f * CharCap(v, 0.35f), v => 0.0018f * CharCap(v, 0.35f), 16, 6),
                        st.Lash, pivot, rot, false);
                }

                // Brow: a tapered stroke laid on the skin, pivoting at its middle.
                var bp = new Vector3[5];
                var bu = new Vector3[5];
                Vector3 bPivot = hs.On(side * (st.BrowIn + st.BrowOut) * 0.5f, st.BrowY + st.BrowArch, 0f);
                for (int k = 0; k < 5; k++)
                {
                    float f = k / 4f;
                    float x = side * Mathf.Lerp(st.BrowIn, st.BrowOut, f);
                    float y = st.BrowY + st.BrowArch * (1f - (2f * f - 1f) * (2f * f - 1f)) - f * 0.004f;
                    bp[k] = hs.On(x, y, st.BrowThick) - bPivot;
                    bu[k] = hs.NormalAt(x, y);
                }
                float bw = st.BrowW, bt = st.BrowThick;
                rig.Brows[s] = CharObj("Brow" + L, head, CharTube(bp, bu, v => bw * Mathf.Lerp(1f, 0.55f, v) * CharCap(v, 0.12f), v => bt * CharCap(v, 0.12f), 24, 8),
                    st.Brow, bPivot, Quaternion.identity, false);

                rig.Whites[s] = white;
                rig.Irises[s] = iris;
            }
            rig.LidDrop = 0.35f * st.EyeB;
            rig.LidForward = st.EyeDepth * 1.4f;

            Vector3 mPivot = hs.On(0f, st.MouthY, 0f);
            var mouthT = new GameObject("Mouth").transform;
            mouthT.SetParent(head, false);
            mouthT.localPosition = mPivot;
            rig.Mouth = mouthT;
            foreach (var pair in mouths)
            {
                var t = CharObj(pair[0], mouthT, CharMouthMesh(hs, st, mPivot, pair[1]), st.Mouth, Vector3.zero, Quaternion.identity, false);
                rig.Mouths[pair[0]] = t.gameObject;
            }
            return rig;
        }

        private static B CharMouthMesh(CharHead hs, CharFaceStyle st, Vector3 pivot, string shape)
        {
            float my = st.MouthY, sc = st.MouthScale, off = st.MouthOff;
            System.Func<float, float, Vector3> mapP = (x, y) => hs.Surface(hs.FaceDir(x, my + y)) - pivot;
            System.Func<float, float, Vector3> mapN = (x, y) => hs.Normal(hs.FaceDir(x, my + y));
            switch (shape)
            {
                case "Smile": return CharMouthLine(mapP, mapN, sc, off, 9, 0.036f, nx => 0.013f * nx * nx - 0.006f + 0.004f * Mathf.Pow(Mathf.Abs(nx), 6f), 0.0056f);
                case "Frown": return CharMouthLine(mapP, mapN, sc, off, 7, 0.027f, nx => -0.007f * nx * nx + 0.002f, 0.0056f);
                case "Wince": return CharMouthLine(mapP, mapN, sc, off, 11, 0.034f, nx => 0.0035f * Mathf.Cos(nx * Mathf.PI * 2f) - 0.003f * nx * nx, 0.005f);
                case "OpenSmile": return CharMouthOpen(mapP, mapN, sc, off, 0.034f, 0.004f, 0.024f, 0.006f, true, true);
                case "Shout": return CharMouthOpen(mapP, mapN, sc, off, 0.03f, 0.012f, 0.034f, -0.002f, true, true);
                case "Gasp": return CharMouthOpen(mapP, mapN, sc, off, 0.014f, 0.018f, 0.02f, 0f, false, true);
                case "Talk": return CharMouthOpen(mapP, mapN, sc, off, 0.026f, 0.006f, 0.02f, 0.004f, true, true);
                default: return CharMouthLine(mapP, mapN, sc, off, 7, 0.028f, nx => 0.004f * nx * nx - 0.001f, 0.0048f);
            }
        }

        private static B CharMouthLine(System.Func<float, float, Vector3> mapP, System.Func<float, float, Vector3> mapN, float sc, float off,
            int n, float halfW, System.Func<float, float> yOf, float w0)
        {
            var pts = new Vector3[n];
            var ups = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float nx = Mathf.Lerp(-1f, 1f, k / (float)(n - 1));
                float x = nx * halfW * sc, y = yOf(nx) * sc;
                pts[k] = mapP(x, y) + mapN(x, y) * off;
                ups[k] = mapN(x, y);
            }
            var line = new Color(0.30f, 0.10f, 0.10f, 0f);
            return CharTube(pts, ups, v => w0 * sc * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * v)) * CharCap(v, 0.1f), v => 0.0025f * CharCap(v, 0.1f),
                n * 5, 8, false, (u, v) => line);
        }

        /// <summary>An open mouth: a puffy lens with a dark lip rim, teeth along the top and a tongue at the bottom.</summary>
        private static B CharMouthOpen(System.Func<float, float, Vector3> mapP, System.Func<float, float, Vector3> mapN, float sc, float off,
            float rx, float top, float bottom, float cornerLift, bool teeth, bool tongue)
        {
            System.Func<float, Vector2> outline = th =>
            {
                float sn = Mathf.Sin(th), cs = Mathf.Cos(th);
                return new Vector2(rx * cs, (sn >= 0f ? top : bottom) * sn + cornerLift * cs * cs) * sc;
            };
            var dark = new Color(0.22f, 0.06f, 0.07f, 0f);
            var lip = new Color(0.30f, 0.09f, 0.10f, 0f);
            var inner = new Color(0.42f, 0.09f, 0.12f, 0f);
            var tooth = new Color(0.98f, 0.97f, 0.93f, 0f);
            var tng = new Color(0.93f, 0.47f, 0.50f, 0f);
            System.Func<float, float, Color> col = (u, v) =>
            {
                if (v <= 0.5f) return dark;
                float th = u * Mathf.PI * 2f;
                float rho = Mathf.Sin(v * Mathf.PI);
                float ny = Mathf.Sin(th) * rho;
                if (rho > 0.88f) return lip;
                if (teeth && Mathf.Sin(th) > 0f && ny > 0.4f) return tooth;
                if (tongue && ny < -0.28f) return tng;
                return inner;
            };
            return CharPanel(mapP, mapN, Vector2.zero, outline, 0.0028f, off, 40, 18, col);
        }

        /// <summary>A soft flat patch on the face (blush, freckles).</summary>
        private static B CharFaceDecal(CharHead hs, Vector2 c, Vector2 r, float thick, float off, int nu = 20, int nv = 8)
        {
            return CharPanel((x, y) => hs.Surface(hs.FaceDir(x, y)), (x, y) => hs.Normal(hs.FaceDir(x, y)), c, CharEllipseOutline(r.x, r.y), thick, off, nu, nv);
        }

        /// <summary>
        /// A hair cap shell over the skull. The hairline height (as the direction's Y, -1..1) is
        /// <paramref name="front"/> over the forehead, <paramref name="side"/> above the ears and <paramref name="back"/>
        /// at the nape; the rim tucks into the scalp so no edge shows. Lobes add chunky volume.
        /// </summary>
        private static B CharHairCap(CharHead hs, float front, float side, float back, float thick, int lobes, float lobeAmt)
        {
            System.Func<float, float, Vector3> P = (u, v) =>
            {
                float th = u * Mathf.PI * 2f, s = Mathf.Sin(th);
                float h = side + (front - side) * Mathf.Pow(Mathf.Max(0f, s), 1.3f) + (back - side) * Mathf.Pow(Mathf.Max(0f, -s), 0.9f);
                float phEnd = Mathf.Acos(Mathf.Clamp(-h, -1f, 1f));
                float ph = Mathf.Lerp(Mathf.PI, phEnd, Mathf.Clamp01(v));
                float sp = Mathf.Sin(ph);
                var dir = new Vector3(sp * Mathf.Cos(th), -Mathf.Cos(ph), sp * s);
                float t = Mathf.Lerp(thick, -0.008f, CharSmooth(0.8f, 1f, v)) +
                          lobeAmt * Mathf.Pow(Mathf.Abs(Mathf.Sin(th * lobes * 0.5f)), 3f) * Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI);
                return hs.Surface(dir) + hs.Normal(dir) * t;
            };
            return CharSurface(P, (u, v) => hs.C, 56, 24);
        }

        /// <summary>A chunky, flat, pointed lock of hair following the scalp through the given directions
        /// (offsets lift it off the surface; the root is buried in the cap).</summary>
        private static B CharLock(CharHead hs, Vector3[] dirs, float[] offs, float w0, float t0, int nv = 16)
        {
            var pts = new Vector3[dirs.Length];
            var ups = new Vector3[dirs.Length];
            for (int i = 0; i < dirs.Length; i++)
            {
                ups[i] = hs.Normal(dirs[i]);
                pts[i] = hs.Surface(dirs[i]) + ups[i] * offs[i];
            }
            return CharTube(pts, ups, v => w0 * Mathf.Pow(1f - v, 0.75f) * CharCapStart(v, 0.12f),
                v => t0 * Mathf.Pow(1f - v, 0.6f) * CharCapStart(v, 0.12f), nv, 10);
        }

        /// <summary>Mitten hand with a thumb, centred at <paramref name="c"/>; <paramref name="inward"/> is +1/-1 toward the thumb side (x).</summary>
        private static B CharHand(Vector3 c, float inward, float size)
        {
            var b = new B();
            b.Append(CharEllipsoid(new Vector3(0.03f, 0.036f, 0.026f) * size, 18, 12, 0.75f), Matrix4x4.Translate(c + new Vector3(0f, 0.004f, 0f) * size), Color.white);
            b.Append(CharEllipsoid(new Vector3(0.031f, 0.026f, 0.029f) * size, 18, 12),
                Matrix4x4.TRS(c + new Vector3(-inward * 0.002f, -0.03f, 0.01f) * size, Quaternion.Euler(20f, 0f, 0f), Vector3.one), Color.white);
            var thumb = new[]
            {
                c + new Vector3(inward * 0.02f, 0.006f, 0.012f) * size,
                c + new Vector3(inward * 0.03f, -0.012f, 0.03f) * size,
                c + new Vector3(inward * 0.026f, -0.026f, 0.04f) * size,
            };
            b.Append(CharLimb(thumb, 0.0115f * size, 0.0105f * size, Vector3.forward, 0.3f, -1f, 12, 10), Matrix4x4.identity, Color.white);
            return b;
        }

        // ================================================================== Asa

        /// <summary>
        /// Asa, sculpted: same root, controller, components, child names and proportions as BuildPlayer, but
        /// a smooth sculpted body and a rigged face (PlayerVisual.sculpted). Limbs (SleeveL/R, ArmL/R, HandL/R,
        /// LegL/R, BootL/R) sit at their shoulder / hip pivots so PlayerVisual swings them in place; the whole
        /// head hangs off one "Head" child above y 0.88 so it nods and turns as one.
        /// </summary>
        private static GameObject BuildPlayerV2(Mats m, Vector3 pos)
        {
            var go = new GameObject("Asa");
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.25f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.63f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;

            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(go.transform, false);
            var visual = visualGo.AddComponent<PlayerVisual>();
            visual.skinMaterial = m.Skin;
            visual.tunicMaterial = m.Tunic;
            visual.hairMaterial = m.Hair;
            visual.scarfMaterial = m.Scarf;
            visual.eyeMaterial = m.Eye;
            visual.eyeWhiteMaterial = m.EyeWhite;
            visual.leatherMaterial = m.WoodDark;

            var body = new GameObject("Body").transform;
            body.SetParent(visualGo.transform, false);
            var rig = CharBuildAsa(body, m);
            visual.sculpted = true;
            visual.eyeWhiteSize = rig.eyeSize;
            visual.lidDrop = rig.face.LidDrop;
            visual.lidForward = rig.face.LidForward;
            visual.headCentre = rig.headCentre;

            // Song-staff "sword" in the right hand (same pivot, names and trail as BuildPlayer).
            var pivot = new GameObject("SwordPivot").transform;
            pivot.SetParent(visualGo.transform, false);
            pivot.localPosition = new Vector3(0.32f, 0.62f, 0.08f);
            CharBuildStaff(pivot, m);
            var tip = Prim(PrimitiveType.Sphere, "StaffTip", pivot, new Vector3(0f, 0f, 0.92f), Vector3.one * 0.12f, m.Glow);
            var trail = tip.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = m.Glow;
            trail.time = 0.14f;
            trail.minVertexDistance = 0.03f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.widthMultiplier = 0.22f;
            var tg = new Gradient();
            tg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(0.6f, 0.85f, 1f), 1f) },
                       new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = tg;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.emitting = false;

            // The Helix, floating in front of Asa when drawn out.
            var helixGo = new GameObject("Helix");
            helixGo.transform.SetParent(visualGo.transform, false);
            helixGo.transform.localPosition = new Vector3(0f, 0.95f, 0.6f);
            var hv = helixGo.AddComponent<HelixVisual>();
            hv.glowMaterial = m.Glow;

            var pc = go.AddComponent<PlayerController>();
            pc.visual = visualGo.transform;
            var sword = go.AddComponent<SwordController>();
            sword.swordVisual = pivot;
            sword.trail = trail;
            var helix = go.AddComponent<HelixController>();
            helix.visual = hv;
            return go;
        }

        private struct CharAsaRig
        {
            public CharFaceRig face;
            public Vector3 eyeSize;
            public Vector3 headCentre;
        }

        private static CharAsaRig CharBuildAsa(Transform body, Mats m)
        {
            var leather = Mats.Toon("AsaLeather", new Color(0.45f, 0.29f, 0.18f));
            var leatherLight = Mats.Toon("AsaLeatherCuff", new Color(0.64f, 0.45f, 0.28f));
            var sole = Mats.Toon("AsaSole", new Color(0.25f, 0.17f, 0.13f));
            var trousers = Mats.Toon("AsaTrousers", new Color(0.93f, 0.87f, 0.74f));
            var trim = Mats.Toon("AsaTunicTrim", new Color(0.12f, 0.33f, 0.52f));
            var brass = Mats.Toon("AsaBrass", new Color(0.98f, 0.80f, 0.36f));
            Mats.SetColor(brass, "_SpecColor", new Color(1f, 0.95f, 0.8f));
            Mats.SetFloat(brass, "_SpecSize", 0.1f);
            var blush = Mats.Toon("AsaBlush", new Color(1f, 0.64f, 0.6f), outline: false);
            Mats.SetColor(blush, "_ShadeColor", new Color(0.96f, 0.56f, 0.56f));

            // ---------------------------------------------------------- torso: tunic with a flared, folded hem
            Vector3[] tunicKeys =
            {
                new Vector3(0.36f, 0f, 0f), new Vector3(0.30f, 0.20f, 0.17f), new Vector3(0.285f, 0.235f, 0.195f), new Vector3(0.30f, 0.245f, 0.205f),
                new Vector3(0.36f, 0.215f, 0.18f), new Vector3(0.43f, 0.18f, 0.15f), new Vector3(0.50f, 0.165f, 0.135f), new Vector3(0.60f, 0.175f, 0.14f),
                new Vector3(0.69f, 0.19f, 0.145f), new Vector3(0.76f, 0.185f, 0.135f), new Vector3(0.80f, 0.135f, 0.11f), new Vector3(0.83f, 0.07f, 0.065f),
                new Vector3(0.835f, 0f, 0f),
            };
            System.Func<float, float, float> tunicFolds = (th, y) =>
            {
                float hem = CharSmooth(0.45f, 0.29f, y);
                float folds = hem * (0.055f * Mathf.Sin(th * 7f + 0.4f) + 0.03f * Mathf.Sin(th * 12f + 1.7f));
                float cinch = Mathf.Exp(-Mathf.Pow((y - 0.47f) / 0.025f, 2f)) * 0.012f * Mathf.Sin(th * 14f);
                float chest = Mathf.Exp(-Mathf.Pow((y - 0.6f) / 0.06f, 2f)) * 0.01f * Mathf.Sin(th * 5f + 0.8f);
                return 1f + folds + cinch + chest;
            };
            System.Func<float, float, float> tunicHem = (th, y) =>
            {
                float hem = CharSmooth(0.45f, 0.29f, y);
                float sn = Mathf.Sin(th);
                return hem * (-0.025f * sn * sn + 0.008f * Mathf.Sin(th * 3f));
            };
            CharObj("Torso", body, CharLathe(tunicKeys, 56, 84, tunicFolds, tunicHem), m.Tunic, Vector3.zero, Quaternion.identity);

            // Hem trim following the folds.
            {
                const int n = 40;
                var pts = new Vector3[n];
                var ups = new Vector3[n];
                for (int k = 0; k < n; k++)
                {
                    float th = (float)k / n * Mathf.PI * 2f;
                    float r = tunicFolds(th, 0.30f) * 1.012f;
                    pts[k] = new Vector3(Mathf.Cos(th) * 0.245f * r, 0.30f + tunicHem(th, 0.30f) - 0.004f, Mathf.Sin(th) * 0.205f * r);
                    ups[k] = new Vector3(Mathf.Cos(th) / 0.245f, 0f, Mathf.Sin(th) / 0.205f).normalized;
                }
                CharObj("HemTrim", body, CharTube(pts, ups, v => 0.016f, v => 0.008f, n * 3, 8, true), trim, Vector3.zero, Quaternion.identity);
            }
            // Neck under the scarf.
            CharObj("Neck", body, CharLimb(new[] { new Vector3(0f, 0.76f, 0f), new Vector3(0f, 0.84f, 0.005f), new Vector3(0f, 0.93f, 0.01f) }, 0.052f, 0.05f, Vector3.forward, 0.1f),
                m.Skin, Vector3.zero, Quaternion.identity);

            // ---------------------------------------------------------- belt, buckle, pouch
            CharObj("Belt", body, CharRing(new Vector3(0f, 0.47f, 0f), Vector3.up, 0.179f, 0.148f, 0.026f, 0.011f, 28, th => -0.006f * Mathf.Sin(th)),
                leather, Vector3.zero, Quaternion.identity);
            {
                var frame = new Vector3[16];
                for (int k = 0; k < 16; k++)
                {
                    float th = k / 16f * Mathf.PI * 2f;
                    frame[k] = new Vector3(0.026f * CharSPow(Mathf.Cos(th), 0.4f), 0.022f * CharSPow(Mathf.Sin(th), 0.4f), 0f);
                }
                var buckle = CharTube(frame, CharFill(Vector3.forward, 16), v => 0.0055f, v => 0.0045f, 48, 8, true);
                buckle.Append(CharLimb(new[] { new Vector3(-0.024f, 0f, 0f), new Vector3(0.004f, 0f, 0.002f) }, 0.0035f, 0.0035f, Vector3.forward, 0.2f, -1f, 8, 8),
                    Matrix4x4.identity, Color.white);
                CharObj("Buckle", body, buckle, brass, new Vector3(0f, 0.464f, 0.163f), Quaternion.identity);
            }
            var pouch = CharObj("BeltPouch", body, CharEllipsoid(new Vector3(0.042f, 0.048f, 0.026f), 20, 14, 0.55f), leather,
                new Vector3(-0.155f, 0.415f, 0.085f), Quaternion.LookRotation(new Vector3(-0.62f, 0f, 0.78f)));
            CharObj("PouchFlap", pouch, CharEllipsoid(new Vector3(0.045f, 0.022f, 0.012f), 18, 10, 0.6f), leatherLight,
                new Vector3(0f, 0.03f, 0.022f), Quaternion.Euler(-12f, 0f, 0f));

            // ---------------------------------------------------------- scarf, knot and two tails
            CharObj("Scarf", body, CharRing(new Vector3(0f, 0.805f, -0.005f), Vector3.up, 0.118f, 0.104f, 0.042f, 0.03f, 24,
                    th => 0.012f * Mathf.Sin(th * 2f + 0.5f), th => 1f + 0.12f * Mathf.Sin(th * 3f + 1f)),
                m.Scarf, Vector3.zero, Quaternion.identity);
            CharObj("ScarfKnot", body, CharEllipsoid(new Vector3(0.05f, 0.042f, 0.036f), 20, 14, 1f,
                    p => p * (1f + 0.12f * Mathf.Sin(p.x * 60f) * Mathf.Cos(p.y * 50f))),
                m.Scarf, new Vector3(0.07f, 0.80f, -0.105f), Quaternion.Euler(0f, 30f, 0f));
            System.Func<float, float, B> tail = (len, w) =>
            {
                var pts = new[]
                {
                    Vector3.zero, new Vector3(0.004f, -0.07f, -0.018f) * (len / 0.29f), new Vector3(0.008f, -0.15f, -0.024f) * (len / 0.29f),
                    new Vector3(0.012f, -0.23f, -0.02f) * (len / 0.29f), new Vector3(0.016f, -0.29f, -0.012f) * (len / 0.29f),
                };
                return CharTube(pts, CharFill(Vector3.back, pts.Length),
                    v => w * Mathf.Lerp(1f, 0.85f, v) * CharCapStart(v, 0.08f) * CharCapEnd(v, 0.05f),
                    v => 0.0085f * CharCapStart(v, 0.08f) * CharCapEnd(v, 0.05f), 24, 12);
            };
            CharObj("ScarfTail", body, tail(0.29f, 0.04f), m.Scarf, new Vector3(0.07f, 0.785f, -0.115f), Quaternion.identity);
            CharObj("ScarfTailB", body, tail(0.22f, 0.036f), m.Scarf, new Vector3(0.045f, 0.785f, -0.12f), Quaternion.identity);

            // ---------------------------------------------------------- arms (pivot at the shoulder) and legs (at the hip)
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                var shoulder = new Vector3(sx * 0.24f, 0.68f, 0f);
                // Puffed sleeve, closed round the arm, with a trim band.
                var sleevePts = new[] { new Vector3(sx * -0.02f, 0.05f, 0f), new Vector3(sx * 0.015f, -0.03f, 0f), new Vector3(sx * 0.035f, -0.10f, 0.005f), new Vector3(sx * 0.045f, -0.135f, 0.008f) };
                var sleeve = CharObj("Sleeve" + side, body, CharTube(sleevePts, CharFill(Vector3.forward, 4),
                    v => (v < 0.45f ? Mathf.Lerp(0.062f, 0.074f, v / 0.45f) : Mathf.Lerp(0.074f, 0.048f, (v - 0.45f) / 0.55f)) * CharCapStart(v, 0.15f) * CharCapEnd(v, 0.06f),
                    v => (v < 0.45f ? Mathf.Lerp(0.062f, 0.072f, v / 0.45f) : Mathf.Lerp(0.072f, 0.048f, (v - 0.45f) / 0.55f)) * CharCapStart(v, 0.15f) * CharCapEnd(v, 0.06f),
                    24, 16), m.Tunic, shoulder, Quaternion.identity);
                CharObj("SleeveTrim" + side, sleeve, CharRing(new Vector3(sx * 0.041f, -0.118f, 0.007f), new Vector3(sx * 0.25f, -1f, 0.05f), 0.053f, 0.053f, 0.011f, 0.007f, 20),
                    trim, Vector3.zero, Quaternion.identity);
                // Arm, with a leather bracer, and a mitten hand with a thumb.
                var arm = CharObj("Arm" + side, body, CharLimb(new[] { new Vector3(sx * 0.025f, -0.07f, 0f), new Vector3(sx * 0.045f, -0.17f, 0.008f), new Vector3(sx * 0.06f, -0.265f, 0.016f) },
                    0.037f, 0.031f, Vector3.forward, 0.12f), m.Skin, shoulder, Quaternion.identity);
                CharObj("Bracer" + side, arm, CharLimb(new[] { new Vector3(sx * 0.051f, -0.205f, 0.011f), new Vector3(sx * 0.059f, -0.255f, 0.015f) }, 0.039f, 0.036f, Vector3.forward, 0.22f),
                    leather, Vector3.zero, Quaternion.identity);
                CharObj("Hand" + side, body, CharHand(new Vector3(sx * 0.062f, -0.30f, 0.02f), -sx, 1f), m.Skin, shoulder, Quaternion.identity);

                var hip = new Vector3(sx * 0.1f, 0.34f, 0f);
                CharObj("Leg" + side, body, CharLimb(new[] { new Vector3(0f, 0.06f, 0f), new Vector3(sx * 0.004f, -0.06f, 0.006f), new Vector3(sx * 0.004f, -0.2f, 0f) },
                    0.066f, 0.052f, Vector3.forward, 0.12f, 0.058f), trousers, hip, Quaternion.identity);
                // Boot: shaft and a rounded foot with an upturned toe, a folded cuff and a sole.
                var boot = new B();
                boot.Append(CharLimb(new[] { new Vector3(0f, -0.14f, 0f), new Vector3(0f, -0.23f, 0.004f), new Vector3(0f, -0.30f, 0.008f) }, 0.056f, 0.054f, Vector3.forward, 0.1f),
                    Matrix4x4.identity, Color.white);
                System.Func<Vector3, Vector3> toe = p =>
                {
                    if (p.y < -0.028f) p.y = Mathf.Lerp(p.y, -0.034f, 0.6f);
                    p.y += 0.012f * CharSmooth(0.03f, 0.09f, p.z);
                    return p;
                };
                boot.Append(CharEllipsoid(new Vector3(0.057f, 0.042f, 0.09f), 24, 16, 0.6f, toe), Matrix4x4.Translate(new Vector3(0f, -0.296f, 0.032f)), Color.white);
                var bootT = CharObj("Boot" + side, body, boot, leather, hip, Quaternion.identity);
                CharObj("BootCuff" + side, bootT, CharRing(new Vector3(0f, -0.135f, 0f), Vector3.up, 0.064f, 0.062f, 0.024f, 0.013f, 20, th => 0.004f * Mathf.Sin(th * 2f)),
                    leatherLight, Vector3.zero, Quaternion.identity);
                System.Func<Vector3, Vector3> soleToe = p => { p.y += 0.012f * CharSmooth(0.03f, 0.09f, p.z); return p; };
                CharObj("BootSole" + side, bootT, CharEllipsoid(new Vector3(0.06f, 0.01f, 0.094f), 24, 10, 0.6f, soleToe), sole,
                    new Vector3(0f, -0.328f, 0.033f), Quaternion.identity);
            }

            // ---------------------------------------------------------- head (one pivot above y 0.88)
            var head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = new Vector3(0f, 0.90f, 0f);
            var hs = new CharHead { C = new Vector3(0f, 0.115f, 0.005f), R = new Vector3(0.262f, 0.245f, 0.238f), Jaw = 0.2f, Chin = 0.012f, Cheek = 0.012f, Back = 0.025f };
            CharObj("Face", head, CharSurface((u, v) => hs.Surface(CharSphereDir(u, v)), (u, v) => hs.C, 56, 40), m.Skin, Vector3.zero, Quaternion.identity);
            {
                Vector3 nd = hs.FaceDir(0f, -0.07f);
                CharObj("Nose", head, CharEllipsoid(new Vector3(0.028f, 0.024f, 0.026f), 18, 12), m.Skin, hs.OnDir(nd, 0.008f), Quaternion.LookRotation(hs.Normal(nd), Vector3.up));
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 ed = new Vector3(sx, -0.06f, 0.05f);
                // Ears curl back a little at the top and bottom.
                CharObj(sx < 0f ? "EarL" : "EarR", head, CharEllipsoid(new Vector3(0.03f, 0.052f, 0.04f), 18, 12, 1f,
                        p => new Vector3(p.x, p.y, p.z - 0.008f * (p.y / 0.052f) * (p.y / 0.052f))),
                    m.Skin, hs.OnDir(ed, -0.006f), Quaternion.Euler(0f, -sx * 12f, -sx * 8f));
                CharObj(sx < 0f ? "CheekL" : "CheekR", head, CharFaceDecal(hs, new Vector2(sx * 0.13f, -0.075f), new Vector2(0.032f, 0.017f), 0.0012f, 0.0016f),
                    blush, Vector3.zero, Quaternion.identity, false);
            }

            var style = new CharFaceStyle
            {
                White = m.EyeWhite, Iris = CharIrisMat("AsaIris", new Color(0.18f, 0.42f, 0.50f)), Pupil = m.Eye, Shine = CharShineMat(),
                Lash = CharLashMat("AsaLash", new Color(0.14f, 0.08f, 0.07f)), Brow = m.Hair, Mouth = CharMouthMat(),
            };
            var names = System.Enum.GetNames(typeof(PlayerVisual.FaceMouth));
            var mouths = new string[names.Length][];
            for (int i = 0; i < names.Length; i++) mouths[i] = new[] { "Mouth" + names[i], names[i] };
            var face = CharBuildFace(head, hs, style, mouths);
            foreach (var kv in face.Mouths) kv.Value.SetActive(kv.Key == "MouthNeutral");

            // ---------------------------------------------------------- hair: cap plus chunky locks
            CharObj("Hair", head, CharHairCap(hs, 0.63f, 0.08f, -0.55f, 0.03f, 8, 0.008f), m.Hair, Vector3.zero, Quaternion.identity);
            var locks = new B();
            for (int k = 0; k < 5; k++) // fringe swept to Asa's left, two shorter strands
            {
                float x0 = -0.15f + k * 0.07f;
                float tipY = 0.105f + (k % 2) * 0.014f;
                locks.Append(CharLock(hs, new[] { hs.FaceDir(x0, 0.2f), hs.FaceDir(x0 + 0.02f, 0.15f), hs.FaceDir(x0 + 0.045f, tipY) }, new[] { 0.02f, 0.02f, 0.012f }, 0.05f, 0.02f),
                    Matrix4x4.identity, Color.white);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                // Side locks in front of the ears, and two chunky temple locks.
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.92f, 0.35f, 0.3f), new Vector3(sx * 0.97f, 0.05f, 0.28f), new Vector3(sx * 0.93f, -0.22f, 0.34f) },
                    new[] { 0.02f, 0.018f, 0.012f }, 0.045f, 0.018f), Matrix4x4.identity, Color.white);
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.55f, 0.8f, 0.15f), new Vector3(sx * 0.75f, 0.62f, 0.22f), new Vector3(sx * 0.86f, 0.42f, 0.26f) },
                    new[] { 0.02f, 0.026f, 0.028f }, 0.06f, 0.022f), Matrix4x4.identity, Color.white);
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.7f, 0.65f, -0.2f), new Vector3(sx * 0.9f, 0.4f, -0.25f), new Vector3(sx * 0.98f, 0.12f, -0.2f) },
                    new[] { 0.02f, 0.026f, 0.03f }, 0.06f, 0.022f), Matrix4x4.identity, Color.white);
            }
            for (int k = 0; k < 4; k++) // nape locks flicking out
            {
                float a = Mathf.Lerp(-0.6f, 0.6f, k / 3f);
                float flick = a < 0f ? -0.05f : 0.05f;
                locks.Append(CharLock(hs, new[] { new Vector3(a * 0.8f, 0.1f, -1f), new Vector3(a * 0.9f, -0.3f, -1f), new Vector3(a + flick, -0.62f, -0.85f) },
                    new[] { 0.02f, 0.022f, 0.032f }, 0.07f, 0.022f), Matrix4x4.identity, Color.white);
            }
            for (int k = -1; k <= 1; k++) // swept-back crown spikes for the silhouette
            {
                float x = k * 0.25f;
                locks.Append(CharLock(hs, new[] { new Vector3(x, 0.85f, -0.35f), new Vector3(x * 1.2f, 0.75f, -0.65f), new Vector3(x * 1.3f, 0.45f, -0.9f) },
                    new[] { 0.02f, 0.05f, 0.078f }, 0.062f, 0.024f), Matrix4x4.identity, Color.white);
            }
            locks.Append(CharLock(hs, new[] { new Vector3(0.05f, 0.97f, 0.15f), new Vector3(0.08f, 1f, 0f), new Vector3(0.1f, 0.92f, 0.25f) },
                new[] { 0.02f, 0.07f, 0.085f }, 0.035f, 0.016f), Matrix4x4.identity, Color.white); // cowlick
            CharObj("HairLocks", head, locks, m.Hair, Vector3.zero, Quaternion.identity);

            return new CharAsaRig
            {
                face = face,
                eyeSize = new Vector3(style.EyeA, style.EyeB, style.EyeDepth),
                headCentre = head.localPosition + hs.C,
            };
        }

        /// <summary>The song-staff: a carved shaft with a spiral groove, a leather grip and a flared crown for the orb.</summary>
        private static void CharBuildStaff(Transform pivot, Mats m)
        {
            Vector3[] keys =
            {
                new Vector3(-0.005f, 0f, 0f), new Vector3(0f, 0.02f, 0.02f), new Vector3(0.03f, 0.025f, 0.025f), new Vector3(0.45f, 0.023f, 0.023f),
                new Vector3(0.8f, 0.022f, 0.022f), new Vector3(0.84f, 0.03f, 0.03f), new Vector3(0.87f, 0.036f, 0.036f), new Vector3(0.885f, 0.03f, 0.03f),
                new Vector3(0.89f, 0f, 0f),
            };
            System.Func<float, float, float> groove = (th, y) => 1f + 0.08f * CharSmooth(0.22f, 0.3f, y) * (1f - CharSmooth(0.74f, 0.8f, y)) * Mathf.Sin(th * 3f + y * 25f);
            var rot = Quaternion.Euler(90f, 0f, 0f); // the lathe runs up Y; the staff points along the pivot's Z
            CharObj("Staff", pivot, CharLathe(keys, 16, 96, groove), m.Wood, Vector3.zero, rot);
            Vector3[] grip = { new Vector3(0.055f, 0f, 0f), new Vector3(0.058f, 0.029f, 0.029f), new Vector3(0.2f, 0.029f, 0.029f), new Vector3(0.203f, 0f, 0f) };
            CharObj("StaffGrip", pivot, CharLathe(grip, 16, 24), Mats.Toon("AsaLeather", new Color(0.45f, 0.29f, 0.18f)), Vector3.zero, rot);
        }

        // ================================================================== shared face materials

        private static Material CharIrisMat(string name, Color c) => Mats.Toon(name, c, outline: false);

        private static Material CharShineMat()
        {
            var mat = Mats.Toon("CharEyeShine", Color.white, outline: false);
            Mats.SetColor(mat, "_ShadeColor", Color.white);
            Mats.SetFloat(mat, "_RimStrength", 0f);
            return mat;
        }

        private static Material CharLashMat(string name, Color c)
        {
            var mat = Mats.Toon(name, c, outline: false);
            Mats.SetColor(mat, "_ShadeColor", c * 0.8f);
            return mat;
        }

        private static Material CharMouthMat()
        {
            var mat = Mats.Toon("CharMouth", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(mat, "_ShadeColor", new Color(0.86f, 0.82f, 0.9f));
            return mat;
        }
    }
}
