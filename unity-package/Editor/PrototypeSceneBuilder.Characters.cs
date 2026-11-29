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
            CharAsaStaff(pivot, m); // the Helix staff from the concept sheet (CharBuildStaff is the old carved one)
            // StaffTip glows at the heart of the staff's crystal cage and carries the swing trail.
            var tip = Prim(PrimitiveType.Sphere, "StaffTip", pivot, new Vector3(0f, 0f, 0.92f), Vector3.one * 0.075f, m.Glow);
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
            hv.bronzeMaterial = SongKeysBronzeMaterial();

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

        /// <summary>
        /// Asa as on the concept sheet: curly chestnut-auburn hair, blue eyes, iridescent scale markings on the
        /// cheekbones and down the jaw, a blue short-sleeved tunic with Celtic knot bands, a blue hood bunched on
        /// the shoulders with a bronze knot brooch, a fringed plaid cloak over the left shoulder (its two trailing
        /// corners are ScarfTail / ScarfTailB), crossed straps with buckles, a belt with pouches and a glowing
        /// double-helix emblem, bracers, cream trousers and tall buckled boots.
        /// </summary>
        private static CharAsaRig CharBuildAsa(Transform body, Mats m)
        {
            // ---------------------------------------------------------- materials (Asa's own palette)
            var tunicMat = Mats.Toon("AsaTunic", new Color(0.34f, 0.54f, 0.73f));
            Mats.Paint(tunicMat, 0.1f, 2.4f);
            var hoodMat = Mats.Toon("AsaHood", new Color(0.18f, 0.35f, 0.60f));
            Mats.Paint(hoodMat, 0.14f, 2f);
            var trimMat = Mats.Toon("AsaKnotTrim", Color.white, vertexColor: true);
            Mats.SetColor(trimMat, "_ShadeColor", new Color(0.72f, 0.70f, 0.82f));
            var plaidMat = Mats.Toon("AsaPlaid", Color.white, vertexColor: true);
            Mats.SetColor(plaidMat, "_ShadeColor", new Color(0.66f, 0.66f, 0.82f));
            Mats.SetFloat(plaidMat, "_WindAmount", 0.06f); // sways by vertex alpha: 0 at the shoulder, 1 at the hem
            Mats.SetFloat(plaidMat, "_WindSpeed", 2.6f);
            Mats.Paint(plaidMat, 0.08f, 2.6f);
            var leather = Mats.Toon("AsaLeather", new Color(0.45f, 0.29f, 0.18f));
            Mats.Paint(leather, 0.12f, 1.8f);
            var leatherLight = Mats.Toon("AsaLeatherCuff", new Color(0.60f, 0.42f, 0.26f));
            var strapMat = Mats.Toon("AsaStrap", new Color(0.36f, 0.22f, 0.13f));
            Mats.Paint(strapMat, 0.1f, 2f);
            var bootMat = Mats.Toon("AsaBoot", new Color(0.42f, 0.28f, 0.18f));
            Mats.Paint(bootMat, 0.14f, 1.6f);
            var sole = Mats.Toon("AsaSole", new Color(0.25f, 0.17f, 0.13f));
            var trousers = Mats.Toon("AsaTrousers", new Color(0.93f, 0.87f, 0.74f));
            Mats.Paint(trousers, 0.08f, 2.4f);
            var bronze = Mats.Toon("AsaBronze", new Color(0.82f, 0.60f, 0.32f));
            Mats.SetColor(bronze, "_SpecColor", new Color(1f, 0.92f, 0.75f));
            Mats.SetFloat(bronze, "_SpecSize", 0.1f);
            var bronzeDark = Mats.Toon("AsaBronzeDark", new Color(0.60f, 0.42f, 0.22f));
            var hairMat = Mats.Toon("AsaHair", new Color(0.56f, 0.29f, 0.15f));
            Mats.SetColor(hairMat, "_ShadeColor", new Color(0.36f, 0.17f, 0.12f));
            Mats.SetFloat(hairMat, "_OutlineWidth", 0.9f);
            var scaleMat = Mats.Toon("AsaScales", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(scaleMat, "_ShadeColor", new Color(0.78f, 0.80f, 0.95f));
            Mats.SetColor(scaleMat, "_EmissionColor", new Color(0.06f, 0.14f, 0.18f));
            Mats.SetColor(scaleMat, "_SpecColor", new Color(0.9f, 1f, 1f));
            Mats.SetFloat(scaleMat, "_SpecSize", 0.12f);
            Mats.SetFloat(scaleMat, "_RimStrength", 0.6f);
            var glow = CharAsaGlowMat();
            var cream = new Color(0.86f, 0.77f, 0.56f, 0f);
            var knotLine = new Color(0.36f, 0.26f, 0.17f, 0f);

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
            CharObj("Torso", body, CharLathe(tunicKeys, 56, 84, tunicFolds, tunicHem), tunicMat, Vector3.zero, Quaternion.identity);

            // Celtic knot band round the hem, following the folds.
            {
                const int n = 48;
                var pts = new Vector3[n];
                var ups = new Vector3[n];
                for (int k = 0; k < n; k++)
                {
                    float th = (float)k / n * Mathf.PI * 2f;
                    float r = tunicFolds(th, 0.30f) * 1.016f;
                    pts[k] = new Vector3(Mathf.Cos(th) * 0.245f * r, 0.302f + tunicHem(th, 0.30f), Mathf.Sin(th) * 0.205f * r);
                    ups[k] = new Vector3(Mathf.Cos(th) / 0.245f, 0f, Mathf.Sin(th) / 0.205f).normalized;
                }
                CharObj("HemTrim", body, CharKnotBand(pts, ups, 0.019f, 0.007f, 0.046f, cream, knotLine), trimMat, Vector3.zero, Quaternion.identity);
            }
            CharObj("Neck", body, CharLimb(new[] { new Vector3(0f, 0.76f, 0f), new Vector3(0f, 0.84f, 0.005f), new Vector3(0f, 0.93f, 0.01f) }, 0.052f, 0.05f, Vector3.forward, 0.1f),
                m.Skin, Vector3.zero, Quaternion.identity);

            // ---------------------------------------------------------- crossed straps with buckles (an X front and back)
            for (int si = 0; si < 2; si++)
            {
                float slope = si == 0 ? -0.85f : 0.85f; // strap A: left shoulder to right hip; strap B mirrored
                const int n = 56;
                var pts = new Vector3[n];
                var ups = new Vector3[n];
                for (int k = 0; k < n; k++)
                {
                    float th = (float)k / n * Mathf.PI * 2f;
                    pts[k] = CharAsaStrapPoint(tunicKeys, th, slope, 0.013f);
                    Vector2 r = CharAsaTorsoR(tunicKeys, pts[k].y);
                    ups[k] = new Vector3(Mathf.Cos(th) / r.x, 0f, Mathf.Sin(th) / r.y).normalized;
                }
                string tag = si == 0 ? "A" : "B";
                CharObj("Strap" + tag, body, CharTube(pts, ups, v => 0.013f, v => 0.0045f, n * 3, 8, true), strapMat, Vector3.zero, Quaternion.identity);
                // A buckle on the front of each strap, just below where they cross.
                float bth = (si == 0 ? 68f : 112f) * Mathf.Deg2Rad;
                Vector3 bp = CharAsaStrapPoint(tunicKeys, bth, slope, 0.019f);
                Vector3 tan = (CharAsaStrapPoint(tunicKeys, bth + 0.03f, slope, 0.019f) - CharAsaStrapPoint(tunicKeys, bth - 0.03f, slope, 0.019f)).normalized;
                Vector2 br = CharAsaTorsoR(tunicKeys, bp.y);
                Vector3 bn = new Vector3(Mathf.Cos(bth) / br.x, 0f, Mathf.Sin(bth) / br.y).normalized;
                CharObj("StrapBuckle" + tag, body, CharAsaBuckleFrame(0.019f, 0.015f), bronze, bp, Quaternion.LookRotation(bn, tan));
            }

            // ---------------------------------------------------------- belt, round buckle, glowing helix emblem, pouches
            CharObj("Belt", body, CharRing(new Vector3(0f, 0.47f, 0f), Vector3.up, 0.179f, 0.148f, 0.028f, 0.011f, 28, th => -0.006f * Mathf.Sin(th)),
                leather, Vector3.zero, Quaternion.identity);
            CharObj("Buckle", body, CharRing(Vector3.zero, Vector3.forward, 0.024f, 0.024f, 0.006f, 0.0055f, 20), bronze,
                new Vector3(0f, 0.466f, 0.166f), Quaternion.identity);
            {
                Vector2 rb = CharAsaTorsoR(tunicKeys, 0.335f);
                var a0 = new Vector3(0f, 0.448f, 0.178f);
                var a1 = new Vector3(0f, 0.335f, rb.y * 1.09f + 0.02f);
                CharObj("HelixEmblem", body, CharAsaHelix(a0, a1, Vector3.right, 0.017f, 2.25f, 0.0048f, 8, CharAsaHelixColour), glow,
                    Vector3.zero, Quaternion.identity, false);
            }
            CharAsaPouch(body, tunicKeys, "BeltPouch", 132f, 0.415f, new Vector3(0.04f, 0.048f, 0.024f), leather, leatherLight, bronze);
            CharAsaPouch(body, tunicKeys, "BeltPouchR", 50f, 0.42f, new Vector3(0.034f, 0.04f, 0.022f), leather, leatherLight, bronze);
            CharAsaPouch(body, tunicKeys, "Satchel", -38f, 0.405f, new Vector3(0.056f, 0.06f, 0.03f), leather, leatherLight, bronze);

            // ---------------------------------------------------------- hood: bunched on the shoulders, a collar roll, the folded hood behind
            System.Func<float, float, Vector3> capeMid = (u, s) =>
            {
                float th = u * Mathf.PI * 2f;
                float sn = Mathf.Sin(th);
                float yHem = 0.712f - 0.022f * Mathf.Max(0f, sn) + 0.008f * Mathf.Sin(th * 3f + 1f);
                float y = Mathf.Lerp(0.81f, yHem, s * s);
                float sp = Mathf.Pow(Mathf.Max(0f, s), 0.7f);
                float fold = 1f + s * (0.035f * Mathf.Sin(th * 8f + 0.3f) + 0.018f * Mathf.Sin(th * 13f + 1.1f));
                return new Vector3(Mathf.Cos(th) * Mathf.Lerp(0.13f, 0.32f, sp) * fold, y, sn * Mathf.Lerp(0.125f, 0.205f, sp) * fold);
            };
            CharObj("Hood", body, CharClothSheet(capeMid, (u, s) => new Vector3(0f, capeMid(u, s).y - 0.06f, 0f), 80, 22, 0.012f, null, false, true),
                hoodMat, Vector3.zero, Quaternion.identity);
            CharObj("Scarf", body, CharRing(new Vector3(0f, 0.81f, -0.004f), Vector3.up, 0.13f, 0.124f, 0.032f, 0.026f, 24,
                    th => 0.01f * Mathf.Sin(th * 2f + 0.5f), th => 1f + 0.15f * Mathf.Sin(th * 3f + 1f)),
                hoodMat, Vector3.zero, Quaternion.identity);
            CharObj("HoodBack", body, CharEllipsoid(new Vector3(0.15f, 0.06f, 0.07f), 24, 16, 1f,
                    p => p * (1f + 0.1f * Mathf.Sin(p.x * 55f) * Mathf.Cos(p.y * 40f))),
                hoodMat, new Vector3(0f, 0.795f, -0.165f), Quaternion.Euler(-20f, 0f, 0f));
            CharObj("HoodFold", body, CharEllipsoid(new Vector3(0.11f, 0.04f, 0.05f), 20, 12, 1f,
                    p => p * (1f + 0.08f * Mathf.Sin(p.x * 70f + 1f))),
                hoodMat, new Vector3(0f, 0.752f, -0.2f), Quaternion.Euler(-30f, 0f, 0f));
            {
                // Round bronze brooch with a knot, on Asa's right breast.
                float bu = 62f / 360f, bs = 0.78f;
                Vector3 bp = capeMid(bu, bs);
                Vector3 du = capeMid(bu + 0.003f, bs) - capeMid(bu - 0.003f, bs);
                Vector3 dv = capeMid(bu, bs + 0.01f) - capeMid(bu, bs - 0.01f);
                Vector3 bn = Vector3.Cross(dv, du).normalized;
                if (Vector3.Dot(bn, new Vector3(bp.x, 0f, bp.z)) < 0f) bn = -bn;
                bp += bn * 0.013f;
                var brooch = CharObj("Brooch", body, CharEllipsoid(new Vector3(0.031f, 0.031f, 0.007f), 22, 12), bronze, bp, Quaternion.LookRotation(bn, Vector3.up));
                CharObj("BroochRim", brooch, CharRing(Vector3.zero, Vector3.forward, 0.03f, 0.03f, 0.0045f, 0.0045f, 24), bronze, Vector3.zero, Quaternion.identity);
                CharObj("BroochKnot", brooch, CharAsaTrefoil(0.0072f, 0.0028f), bronzeDark, new Vector3(0f, 0f, 0.0065f), Quaternion.identity);
            }

            // ---------------------------------------------------------- plaid cloak over the left shoulder, fringed, swaying in the wind
            var cloakPivot = new Vector3(0f, 0.725f, -0.1f);
            System.Func<float, float, Vector3> cloakAt = (s, t) =>
            {
                float y = Mathf.Lerp(0.725f, 0.25f - 0.035f * s, t);
                float th = Mathf.Lerp(-62f - 6f * t, -150f - 16f * t, s) * Mathf.Deg2Rad;
                float tt = Mathf.Pow(t, 1.2f);
                float fold = 1f + tt * (0.05f * Mathf.Sin(th * 11f + 0.5f) + 0.025f * Mathf.Sin(th * 19f + 2f));
                return new Vector3(Mathf.Cos(th) * Mathf.Lerp(0.215f, 0.29f, t) * fold, y, Mathf.Sin(th) * Mathf.Lerp(0.185f, 0.25f, t) * fold);
            };
            var cloakB = CharClothSheet((s, t) => cloakAt(s, t) - cloakPivot, (s, t) => new Vector3(0f, cloakAt(s, t).y, 0f) - cloakPivot, 88, 80, 0.008f,
                (s, t) => CharAsaCloakColour(s * 0.44f, t * 0.48f, s, Mathf.Pow(t, 1.5f)), true, true);
            for (int k = 0; k < 46; k++) // fringe along the hem
            {
                float s = (k + 0.5f) / 46f;
                Vector3 hemP = cloakAt(s, 1f);
                Vector3 outD = new Vector3(hemP.x, 0f, hemP.z).normalized;
                Vector3 b0 = hemP - cloakPivot;
                float len = 0.032f + 0.018f * CharHash(k, 3.1f);
                Vector3 side = Vector3.Cross(Vector3.up, outD) * ((CharHash(k, 7.7f) - 0.5f) * 0.012f);
                var fp = new[] { b0 + Vector3.up * 0.006f, b0 + Vector3.down * (len * 0.5f) + outD * 0.003f, b0 + Vector3.down * len + outD * 0.006f + side };
                Color fc = CharAsaPlaid(s * 0.44f, 0.47f);
                fc.a = 1f;
                cloakB.Append(CharRecolor(CharLimb(fp, 0.0034f, 0.0016f, outD, 0.25f, -1f, 8, 6), fc), Matrix4x4.identity, Color.white);
            }
            var cloak = CharObj("Cloak", body, cloakB, plaidMat, cloakPivot, Quaternion.identity);
            {
                // The bronze medallion pinning the plaid at the upper back, with a glowing helix.
                Vector3 mp = cloakAt(0.3f, 0.2f);
                Vector3 mn = (new Vector3(mp.x, 0f, mp.z).normalized + Vector3.up * 0.15f).normalized;
                var med = CharObj("BackMedallion", cloak, CharEllipsoid(new Vector3(0.04f, 0.04f, 0.008f), 24, 12), bronze,
                    mp - cloakPivot + mn * 0.016f, Quaternion.LookRotation(mn, Vector3.up));
                var rim = CharRing(Vector3.zero, Vector3.forward, 0.04f, 0.04f, 0.0055f, 0.0055f, 28);
                for (int k = 0; k < 4; k++)
                {
                    float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                    rim.Append(CharEllipsoid(Vector3.one * 0.0065f, 10, 8), Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * 0.046f, Mathf.Sin(a) * 0.046f, 0.002f)), Color.white);
                }
                CharObj("BackMedallionRim", med, rim, bronzeDark, Vector3.zero, Quaternion.identity);
                CharObj("BackHelix", med, CharAsaHelix(new Vector3(0f, -0.026f, 0.009f), new Vector3(0f, 0.026f, 0.009f), Vector3.right, 0.011f, 1.5f, 0.0035f, 4,
                    CharAsaHelixColour), glow, Vector3.zero, Quaternion.identity, false);
            }
            // The cloak's two trailing corners: PlayerVisual / BoatController stream them back like the old scarf tails.
            CharAsaCloakTail(body, plaidMat, "ScarfTail", cloakAt, 0.8f, 0.5f, 0.27f, 0.032f, 11);
            CharAsaCloakTail(body, plaidMat, "ScarfTailB", cloakAt, 0.18f, 0.55f, 0.22f, 0.028f, 23);

            // ---------------------------------------------------------- arms (pivot at the shoulder) and legs (at the hip)
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                var shoulder = new Vector3(sx * 0.24f, 0.68f, 0f);
                // Short puffed sleeve, closed round the arm, with a knot band.
                var sleevePts = new[] { new Vector3(sx * -0.02f, 0.05f, 0f), new Vector3(sx * 0.015f, -0.03f, 0f), new Vector3(sx * 0.035f, -0.10f, 0.005f), new Vector3(sx * 0.045f, -0.135f, 0.008f) };
                var sleeve = CharObj("Sleeve" + side, body, CharTube(sleevePts, CharFill(Vector3.forward, 4),
                    v => (v < 0.45f ? Mathf.Lerp(0.062f, 0.074f, v / 0.45f) : Mathf.Lerp(0.074f, 0.048f, (v - 0.45f) / 0.55f)) * CharCapStart(v, 0.15f) * CharCapEnd(v, 0.06f),
                    v => (v < 0.45f ? Mathf.Lerp(0.062f, 0.072f, v / 0.45f) : Mathf.Lerp(0.072f, 0.048f, (v - 0.45f) / 0.55f)) * CharCapStart(v, 0.15f) * CharCapEnd(v, 0.06f),
                    24, 16), tunicMat, shoulder, Quaternion.identity);
                CharRingPts(new Vector3(sx * 0.041f, -0.118f, 0.007f), new Vector3(sx * 0.25f, -1f, 0.05f), 0.054f, 0.054f, 28, null, out var sPts, out var sUps);
                CharObj("SleeveTrim" + side, sleeve, CharKnotBand(sPts, sUps, 0.013f, 0.0065f, 0.03f, cream, knotLine), trimMat, Vector3.zero, Quaternion.identity);
                // Arm with a laced leather bracer, and a mitten hand with a thumb.
                var arm = CharObj("Arm" + side, body, CharLimb(new[] { new Vector3(sx * 0.025f, -0.07f, 0f), new Vector3(sx * 0.045f, -0.17f, 0.008f), new Vector3(sx * 0.06f, -0.265f, 0.016f) },
                    0.037f, 0.031f, Vector3.forward, 0.12f), m.Skin, shoulder, Quaternion.identity);
                var bA = new Vector3(sx * 0.048f, -0.19f, 0.0095f);
                var bB = new Vector3(sx * 0.06f, -0.268f, 0.016f);
                CharObj("Bracer" + side, arm, CharLimb(new[] { bA, bB }, 0.041f, 0.037f, Vector3.forward, 0.2f), leather, Vector3.zero, Quaternion.identity);
                Vector3 adir = (bB - bA).normalized;
                var laces = new B();
                foreach (float f in new[] { 0.3f, 0.7f })
                {
                    float rr = Mathf.Lerp(0.041f, 0.037f, f) + 0.0015f;
                    laces.Append(CharRing(Vector3.Lerp(bA, bB, f), adir, rr, rr, 0.005f, 0.004f, 20), Matrix4x4.identity, Color.white);
                }
                CharObj("BracerStraps" + side, arm, laces, strapMat, Vector3.zero, Quaternion.identity);
                CharObj("BracerStud" + side, arm, CharEllipsoid(new Vector3(0.009f, 0.009f, 0.004f), 12, 8), bronze,
                    Vector3.Lerp(bA, bB, 0.5f) + new Vector3(sx * 0.041f, 0f, 0.004f), Quaternion.LookRotation(new Vector3(sx, 0f, 0.1f), Vector3.up));
                CharObj("Hand" + side, body, CharHand(new Vector3(sx * 0.062f, -0.30f, 0.02f), -sx, 1f), m.Skin, shoulder, Quaternion.identity);

                // Baggy cream trousers, bloused above tall boots.
                var hip = new Vector3(sx * 0.1f, 0.34f, 0f);
                CharObj("Leg" + side, body, CharLimb(new[] { new Vector3(0f, 0.06f, 0f), new Vector3(sx * 0.008f, -0.05f, 0.008f), new Vector3(sx * 0.006f, -0.15f, 0.004f) },
                    0.07f, 0.064f, Vector3.forward, 0.12f, 0.082f), trousers, hip, Quaternion.identity);
                var boot = new B();
                boot.Append(CharLimb(new[] { new Vector3(0f, -0.16f, 0f), new Vector3(0f, -0.235f, 0.004f), new Vector3(0f, -0.30f, 0.008f) }, 0.06f, 0.056f, Vector3.forward, 0.1f),
                    Matrix4x4.identity, Color.white);
                System.Func<Vector3, Vector3> toe = p =>
                {
                    if (p.y < -0.028f) p.y = Mathf.Lerp(p.y, -0.034f, 0.6f);
                    p.y += 0.012f * CharSmooth(0.03f, 0.09f, p.z);
                    return p;
                };
                boot.Append(CharEllipsoid(new Vector3(0.057f, 0.042f, 0.09f), 24, 16, 0.6f, toe), Matrix4x4.Translate(new Vector3(0f, -0.296f, 0.032f)), Color.white);
                var bootT = CharObj("Boot" + side, body, boot, bootMat, hip, Quaternion.identity);
                CharObj("BootCuff" + side, bootT, CharRing(new Vector3(0f, -0.163f, 0f), Vector3.up, 0.067f, 0.065f, 0.02f, 0.013f, 20, th => 0.005f * Mathf.Sin(th * 2f)),
                    leatherLight, Vector3.zero, Quaternion.identity);
                // Two buckled straps round the shaft and one over the instep.
                var bStraps = new B();
                var bBuckles = new B();
                for (int k = 0; k < 2; k++)
                {
                    float y = -0.205f - k * 0.045f;
                    bStraps.Append(CharRing(new Vector3(0f, y, 0.003f), Vector3.up, 0.0615f, 0.0595f, 0.0075f, 0.005f, 22), Matrix4x4.identity, Color.white);
                    bBuckles.Append(CharAsaBuckleFrame(0.011f, 0.009f),
                        Matrix4x4.TRS(new Vector3(sx * 0.066f, y, 0.008f), Quaternion.LookRotation(new Vector3(sx, 0f, 0.15f), Vector3.up), Vector3.one), Color.white);
                }
                bStraps.Append(CharRing(new Vector3(0f, -0.288f, 0.068f), new Vector3(0f, 0.45f, 1f), 0.06f, 0.045f, 0.008f, 0.005f, 22), Matrix4x4.identity, Color.white);
                bBuckles.Append(CharAsaBuckleFrame(0.01f, 0.008f),
                    Matrix4x4.TRS(new Vector3(sx * 0.062f, -0.29f, 0.07f), Quaternion.LookRotation(new Vector3(sx, 0f, 0f), new Vector3(0f, 0.9f, -0.4f)), Vector3.one), Color.white);
                CharObj("BootStraps" + side, bootT, bStraps, strapMat, Vector3.zero, Quaternion.identity);
                CharObj("BootBuckles" + side, bootT, bBuckles, bronze, Vector3.zero, Quaternion.identity);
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
                CharObj(sx < 0f ? "EarL" : "EarR", head, CharEllipsoid(new Vector3(0.03f, 0.052f, 0.04f), 18, 12, 1f,
                        p => new Vector3(p.x, p.y, p.z - 0.008f * (p.y / 0.052f) * (p.y / 0.052f))),
                    m.Skin, hs.OnDir(ed, -0.006f), Quaternion.Euler(0f, -sx * 12f, -sx * 8f));
            }

            var style = new CharFaceStyle
            {
                White = m.EyeWhite, Iris = CharIrisMat("AsaIris", new Color(0.24f, 0.48f, 0.80f)), Pupil = m.Eye, Shine = CharShineMat(),
                Lash = CharLashMat("AsaLash", new Color(0.16f, 0.08f, 0.06f)), Brow = CharLashMat("AsaBrow", new Color(0.40f, 0.19f, 0.10f)), Mouth = CharMouthMat(),
            };
            var names = System.Enum.GetNames(typeof(PlayerVisual.FaceMouth));
            var mouths = new string[names.Length][];
            for (int i = 0; i < names.Length; i++) mouths[i] = new[] { "Mouth" + names[i], names[i] };
            var face = CharBuildFace(head, hs, style, mouths);
            foreach (var kv in face.Mouths) kv.Value.SetActive(kv.Key == "MouthNeutral");

            // ---------------------------------------------------------- iridescent scale markings: cheekbones, temples, down the jaw
            {
                var scales = new B();
                int idx = 0;
                foreach (float sx in new[] { -1f, 1f })
                {
                    // Cheekbone patches (a ragged hex grid, smaller toward the edges).
                    for (int r = -3; r <= 3; r++)
                        for (int c = -4; c <= 4; c++)
                        {
                            float x = 0.155f + c * 0.0118f + ((r & 1) != 0 ? 0.0059f : 0f);
                            float y = -0.1f + r * 0.0098f;
                            float ex = (x - 0.155f) / 0.05f, ey = (y + 0.1f) / 0.03f;
                            float e = ex * ex + ey * ey;
                            float hsh = CharHash(idx++, 5.3f);
                            if (e > 1f - 0.35f * hsh) continue;
                            float hue = Mathf.Repeat(x * 7f + y * 9f + hsh * 0.25f, 1f);
                            scales.Append(CharAsaScale(hs, hs.FaceDir(sx * x, y), 0.0056f * (1f - 0.35f * e), hue, 0.0011f + 0.0003f * (r + 3)), Matrix4x4.identity, Color.white);
                        }
                    // A few at the temples, outside the brows.
                    for (int r = 0; r < 3; r++)
                        for (int c = 0; c < 3; c++)
                        {
                            float x = 0.172f + c * 0.0112f + ((r & 1) != 0 ? 0.0056f : 0f);
                            float y = 0.04f + r * 0.0095f;
                            float hsh = CharHash(idx++, 2.9f);
                            if (hsh < 0.25f) continue;
                            scales.Append(CharAsaScale(hs, hs.FaceDir(sx * x, y), 0.0042f, Mathf.Repeat(0.3f + x * 6f + hsh * 0.2f, 1f), 0.0011f), Matrix4x4.identity, Color.white);
                        }
                    // A trail from the cheek down the side of the jaw toward the neck.
                    Vector3[] trail =
                    {
                        new Vector3(sx * 0.78f, -0.33f, 0.52f), new Vector3(sx * 0.84f, -0.42f, 0.36f), new Vector3(sx * 0.86f, -0.52f, 0.2f), new Vector3(sx * 0.82f, -0.62f, 0.05f),
                        new Vector3(sx * 0.74f, -0.72f, -0.06f),
                    };
                    for (int k = 0; k < 14; k++)
                    {
                        float f = k / 13f;
                        Vector3 d = CharSpline(trail, f).normalized;
                        Vector3 nrm = hs.Normal(d);
                        Vector3 t1 = Vector3.Cross(Vector3.up, nrm).normalized;
                        float off = ((k & 1) != 0 ? 1f : -1f) * 0.009f;
                        Vector3 d2 = (hs.Surface(d) - hs.C + t1 * off);
                        scales.Append(CharAsaScale(hs, d2, 0.0052f * (1f - 0.3f * f), Mathf.Repeat(0.1f + f * 0.9f, 1f), 0.0011f), Matrix4x4.identity, Color.white);
                    }
                }
                CharObj("Scales", head, scales, scaleMat, Vector3.zero, Quaternion.identity, false);
            }

            // ---------------------------------------------------------- hair: a cap covered in chunky curls
            CharObj("Hair", head, CharHairCap(hs, 0.62f, 0.06f, -0.55f, 0.038f, 12, 0.012f), hairMat, Vector3.zero, Quaternion.identity);
            {
                var curls = new B();
                const int fib = 230;
                float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
                for (int i = 0; i < fib; i++)
                {
                    float yy = 1f - (i + 0.5f) / fib * 2f;
                    float rr = Mathf.Sqrt(Mathf.Max(0f, 1f - yy * yy));
                    float ang = i * golden;
                    var d = new Vector3(Mathf.Cos(ang) * rr, yy, Mathf.Sin(ang) * rr);
                    // Same hairline as the cap: forehead, above the ears, the nape.
                    float sn = rr > 1e-4f ? d.z / rr : 0f;
                    float hl = 0.06f + (0.62f - 0.06f) * Mathf.Pow(Mathf.Max(0f, sn), 1.3f) + (-0.55f - 0.06f) * Mathf.Pow(Mathf.Max(0f, -sn), 0.9f);
                    if (d.y < hl + 0.07f) continue;
                    curls.Append(CharAsaCurlAt(hs, d, i, 1f, false), Matrix4x4.identity, Color.white);
                }
                for (int k = 0; k < 7; k++) // fringe curls tumbling over the forehead
                {
                    float x = -0.165f + k * 0.055f;
                    curls.Append(CharAsaCurlAt(hs, hs.FaceDir(x, 0.18f + 0.012f * (k % 2)), 500 + k, 1.1f, true), Matrix4x4.identity, Color.white);
                }
                foreach (float sx in new[] { -1f, 1f }) // and in front of the ears
                    curls.Append(CharAsaCurlAt(hs, new Vector3(sx * 0.9f, 0.12f, 0.36f), sx < 0f ? 520 : 521, 0.9f, true), Matrix4x4.identity, Color.white);
                CharObj("HairCurls", head, curls, hairMat, Vector3.zero, Quaternion.identity);
            }

            return new CharAsaRig
            {
                face = face,
                eyeSize = new Vector3(style.EyeA, style.EyeB, style.EyeDepth),
                headCentre = head.localPosition + hs.C,
            };
        }

        // ================================================================== Asa's parts

        /// <summary>Tunic radius (x, z) at body height <paramref name="y"/> (outer surface, above the rolled hem).</summary>
        private static Vector2 CharAsaTorsoR(Vector3[] keys, float y)
        {
            Vector3 prev = CharSpline(keys, 0.25f);
            if (y <= prev.x) return new Vector2(prev.y, prev.z);
            for (int i = 1; i <= 240; i++)
            {
                Vector3 k = CharSpline(keys, Mathf.Lerp(0.25f, 1f, i / 240f));
                if ((prev.x - y) * (k.x - y) <= 0f && Mathf.Abs(k.x - prev.x) > 1e-6f)
                {
                    float f = (y - prev.x) / (k.x - prev.x);
                    return new Vector2(Mathf.Lerp(prev.y, k.y, f), Mathf.Lerp(prev.z, k.z, f));
                }
                prev = k;
            }
            return new Vector2(Mathf.Max(0.02f, prev.y), Mathf.Max(0.02f, prev.z));
        }

        /// <summary>A point of a strap lying on the tunic in the tilted plane y = 0.62 + slope * x.</summary>
        private static Vector3 CharAsaStrapPoint(Vector3[] keys, float th, float slope, float lift)
        {
            float y = 0.62f;
            for (int it = 0; it < 16; it++)
            {
                Vector2 r0 = CharAsaTorsoR(keys, y);
                y = Mathf.Lerp(y, 0.62f + slope * Mathf.Cos(th) * r0.x, 0.6f);
            }
            Vector2 r = CharAsaTorsoR(keys, y);
            return new Vector3(Mathf.Cos(th) * (r.x + lift), y, Mathf.Sin(th) * (r.y + lift));
        }

        private static void CharAsaPouch(Transform body, Vector3[] keys, string name, float thDeg, float y, Vector3 size, Material leather, Material flap, Material stud)
        {
            float th = thDeg * Mathf.Deg2Rad;
            Vector2 r = CharAsaTorsoR(keys, y);
            Vector3 outN = new Vector3(Mathf.Cos(th) / r.x, 0f, Mathf.Sin(th) / r.y).normalized;
            Vector3 p = new Vector3(Mathf.Cos(th) * r.x * 1.08f, y, Mathf.Sin(th) * r.y * 1.08f) + outN * (size.z + 0.004f);
            var t = CharObj(name, body, CharEllipsoid(size, 20, 14, 0.55f), leather, p, Quaternion.LookRotation(outN, Vector3.up));
            CharObj(name + "Flap", t, CharEllipsoid(new Vector3(size.x * 1.07f, size.y * 0.48f, size.z * 0.45f), 18, 10, 0.6f), flap,
                new Vector3(0f, size.y * 0.6f, size.z * 0.82f), Quaternion.Euler(-12f, 0f, 0f));
            CharObj(name + "Stud", t, CharEllipsoid(Vector3.one * 0.0065f, 10, 8), stud, new Vector3(0f, size.y * 0.32f, size.z * 1.2f), Quaternion.identity);
        }

        /// <summary>A rectangular-ish buckle frame (in the XY plane, facing +Z) with a tongue along Y.</summary>
        private static B CharAsaBuckleFrame(float hx, float hy)
        {
            var frame = new Vector3[16];
            for (int k = 0; k < 16; k++)
            {
                float th = k / 16f * Mathf.PI * 2f;
                frame[k] = new Vector3(hx * CharSPow(Mathf.Cos(th), 0.4f), hy * CharSPow(Mathf.Sin(th), 0.4f), 0f);
            }
            float wire = hx * 0.2f;
            var b = CharTube(frame, CharFill(Vector3.forward, 16), v => wire, v => wire * 0.8f, 48, 8, true);
            b.Append(CharLimb(new[] { new Vector3(0f, -hy * 0.95f, 0.001f), new Vector3(0f, hy * 0.3f, 0.003f) }, wire * 0.7f, wire * 0.7f, Vector3.forward, 0.2f, -1f, 8, 8),
                Matrix4x4.identity, Color.white);
            return b;
        }

        /// <summary>A trefoil knot (the brooch's Celtic knot), in the XY plane.</summary>
        private static B CharAsaTrefoil(float scale, float tubeR)
        {
            const int n = 72;
            var pts = new Vector3[n];
            var ups = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n * Mathf.PI * 2f;
                pts[i] = new Vector3(Mathf.Sin(t) + 2f * Mathf.Sin(2f * t), Mathf.Cos(t) - 2f * Mathf.Cos(2f * t), -Mathf.Sin(3f * t) * 0.6f) * scale;
                ups[i] = Vector3.forward;
            }
            return CharTube(pts, ups, v => tubeR, v => tubeR, n * 3, 8, true);
        }

        private static Color CharAsaHelixColour(float f)
        {
            var a = new Color(0.45f, 1f, 0.62f, 1f);
            var b = new Color(0.40f, 0.82f, 1f, 1f);
            var c = new Color(0.78f, 0.55f, 1f, 1f);
            return f < 0.5f ? Color.Lerp(a, b, f * 2f) : Color.Lerp(b, c, f * 2f - 1f);
        }

        /// <summary>Teal - blue - violet, round and round (alpha 0: no wind sway).</summary>
        private static Color CharAsaIridescent(float h)
        {
            h = Mathf.Repeat(h, 1f) * 3f;
            var teal = new Color(0.32f, 0.88f, 0.84f, 0f);
            var blue = new Color(0.36f, 0.58f, 1f, 0f);
            var violet = new Color(0.68f, 0.50f, 1f, 0f);
            if (h < 1f) return Color.Lerp(teal, blue, h);
            if (h < 2f) return Color.Lerp(blue, violet, h - 1f);
            return Color.Lerp(violet, teal, h - 2f);
        }

        /// <summary>One small fish-scale laid on the head at direction <paramref name="dir"/> (from the head centre).</summary>
        private static B CharAsaScale(CharHead hs, Vector3 dir, float size, float hue, float off)
        {
            Vector3 d = dir.normalized;
            Vector3 s0 = hs.Surface(d) - hs.C;
            Vector3 n = hs.Normal(d);
            Vector3 t1 = Vector3.Cross(Vector3.up, n);
            if (t1.sqrMagnitude < 1e-6f) t1 = Vector3.right;
            t1.Normalize();
            Vector3 t2 = Vector3.Cross(n, t1);
            System.Func<float, float, Vector3> mp = (x, y) => hs.Surface(s0 + t1 * x + t2 * y);
            System.Func<float, float, Vector3> mn = (x, y) => hs.Normal(s0 + t1 * x + t2 * y);
            Color mid = CharAsaIridescent(hue);
            Color rim = Color.Lerp(mid, new Color(0.10f, 0.25f, 0.45f, 0f), 0.45f);
            System.Func<float, Vector2> outline = th =>
            {
                float sn = Mathf.Sin(th);
                return new Vector2(Mathf.Cos(th) * size, sn * size * (sn < 0f ? 1f : 0.78f));
            };
            return CharPanel(mp, mn, Vector2.zero, outline, 0.0007f, off, 12, 4, (u, v) => Mathf.Sin(v * Mathf.PI) > 0.85f ? rim : mid);
        }

        /// <summary>A chunky curl rooted on the hair cap at direction <paramref name="d"/>; fringe curls fall straight down.</summary>
        private static B CharAsaCurlAt(CharHead hs, Vector3 d, int seed, float scale, bool fringe)
        {
            d.Normalize();
            Vector3 n = hs.Normal(d);
            Vector3 root = hs.Surface(d) + n * (fringe ? 0.02f : 0.026f);
            Vector3 g = fringe ? Vector3.down : new Vector3(0.25f * d.x, -1f, d.z > 0.35f ? 0.3f : -0.3f);
            Vector3 flow = g - n * Vector3.Dot(g, n);
            if (flow.sqrMagnitude < 1e-4f) flow = Vector3.Cross(n, Vector3.right);
            float h1 = CharHash(seed, 1.3f), h2 = CharHash(seed, 2.7f), h3 = CharHash(seed, 4.1f), h4 = CharHash(seed, 6.6f);
            float len = (fringe ? 0.04f : 0.045f + 0.025f * h2) * scale;
            return CharCurl(root, n, flow, (0.016f + 0.008f * h1) * scale, len, 1.05f + 0.6f * h3, (0.0145f + 0.005f * h4) * scale, h1 * 6.28f + h3 * 3f);
        }

        private static Color CharAsaPlaid(float a, float d)
        {
            float fa = Mathf.Repeat(a / 0.11f, 1f), fd = Mathf.Repeat(d / 0.11f, 1f);
            var navy = new Color(0.11f, 0.20f, 0.44f, 0f);
            var green = new Color(0.12f, 0.36f, 0.30f, 0f);
            var gold = new Color(0.88f, 0.72f, 0.30f, 0f);
            var red = new Color(0.66f, 0.22f, 0.18f, 0f);
            bool ga = Mathf.Abs(fa - 0.5f) < 0.17f, gd = Mathf.Abs(fd - 0.5f) < 0.17f;
            Color c = navy;
            if (ga && gd) c = new Color(0.08f, 0.27f, 0.30f, 0f);
            else if (ga || gd) c = Color.Lerp(navy, green, 0.8f);
            if (Mathf.Abs(fa - 0.08f) < 0.035f || Mathf.Abs(fd - 0.08f) < 0.035f) c = gold;
            else if (Mathf.Abs(fa - 0.5f) < 0.025f || Mathf.Abs(fd - 0.5f) < 0.025f) c = Color.Lerp(c, red, 0.7f);
            return c;
        }

        /// <summary>Plaid with a knot-trim border on the side edges; alpha is the wind sway weight.</summary>
        private static Color CharAsaCloakColour(float a, float d, float s, float sway)
        {
            Color c;
            if (s < 0.035f || s > 0.965f)
                c = Mathf.Repeat(d / 0.025f, 1f) < 0.35f ? new Color(0.36f, 0.26f, 0.17f, 0f) : new Color(0.82f, 0.72f, 0.48f, 0f);
            else c = CharAsaPlaid(a, d);
            c.a = Mathf.Clamp01(sway);
            return c;
        }

        /// <summary>A trailing plaid corner hanging over the cloak, built in body axes so its rest rotation is identity.</summary>
        private static Transform CharAsaCloakTail(Transform body, Material mat, string name, System.Func<float, float, Vector3> cloakAt, float s0, float t0, float len, float halfW, int seed)
        {
            Vector3 p0 = cloakAt(s0, t0);
            Vector3 n = new Vector3(p0.x, 0f, p0.z).normalized;
            Vector3 across = cloakAt(Mathf.Min(1f, s0 + 0.01f), t0) - cloakAt(Mathf.Max(0f, s0 - 0.01f), t0);
            across.y = 0f;
            across = across.sqrMagnitude > 1e-10f ? across.normalized : Vector3.Cross(Vector3.up, n);
            Vector3 pivot = p0 + n * 0.012f;
            System.Func<float, float, Vector3> P = (s, t) =>
            {
                float w = Mathf.Lerp(-halfW, halfW, s) * (1f - 0.2f * t);
                float wave = 0.006f * Mathf.Sin(s * Mathf.PI * 3f + t * 4f);
                return across * w + Vector3.down * (t * len) + n * (0.004f + 0.05f * t + wave * t);
            };
            float aOff = seed * 0.013f;
            var b = CharClothSheet(P, (s, t) => P(s, t) - n * 0.05f, 14, 30, 0.007f, (s, t) =>
            {
                Color c = s < 0.09f || s > 0.91f
                    ? (Mathf.Repeat(t * len / 0.025f, 1f) < 0.35f ? new Color(0.36f, 0.26f, 0.17f, 0f) : new Color(0.82f, 0.72f, 0.48f, 0f))
                    : CharAsaPlaid(0.2f + aOff + s * halfW * 2f, 0.1f + t * len);
                c.a = t;
                return c;
            }, true, true);
            for (int k = 0; k < 8; k++)
            {
                float s = (k + 0.5f) / 8f;
                Vector3 bp = P(s, 1f);
                float fl = 0.03f + 0.015f * CharHash(seed * 31 + k, 1.9f);
                var fp = new[] { bp + Vector3.up * 0.005f, bp + Vector3.down * (fl * 0.5f) + n * 0.003f, bp + Vector3.down * fl + n * 0.006f };
                Color fc = CharAsaPlaid(0.2f + aOff + s * halfW * 2f, 0.1f + len);
                fc.a = 1f;
                b.Append(CharRecolor(CharLimb(fp, 0.0032f, 0.0015f, n, 0.25f, -1f, 8, 6), fc), Matrix4x4.identity, Color.white);
            }
            return CharObj(name, body, b, mat, pivot, Quaternion.identity);
        }

        /// <summary>Asa's own additive glow (vertex colours tint it; they need alpha 1).</summary>
        private static Material CharAsaGlowMat()
        {
            var g = Mats.Make("AsaGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(g, "_Intensity", 1.7f);
            Mats.SetFloat(g, "_PulseAmount", 0.22f);
            Mats.SetFloat(g, "_PulseSpeed", 3f);
            Mats.SetFloat(g, "_FresnelStrength", 0.7f);
            return g;
        }

        /// <summary>
        /// The Helix staff from the sheet, along the pivot's +Z: three driftwood strands twisting round a core
        /// with a glowing vein in one groove, a leather-wound grip, and at the top the strands parting into a
        /// cage round a glowing blue crystal before curling out again; a few small leaves sprout near the top.
        /// </summary>
        private static void CharAsaStaff(Transform pivot, Mats m)
        {
            var wood = Mats.Toon("AsaDriftwood", new Color(0.66f, 0.48f, 0.30f));
            Mats.Paint(wood, 0.16f, 3f);
            var leather = Mats.Toon("AsaLeather", new Color(0.45f, 0.29f, 0.18f));
            Mats.Paint(leather, 0.12f, 1.8f);
            var crystal = Mats.Toon("AsaCrystal", new Color(0.62f, 0.92f, 1f), outline: false);
            Mats.SetColor(crystal, "_ShadeColor", new Color(0.30f, 0.58f, 0.95f));
            Mats.SetColor(crystal, "_EmissionColor", new Color(0.35f, 0.95f, 1.4f));
            Mats.SetColor(crystal, "_SpecColor", Color.white);
            Mats.SetFloat(crystal, "_SpecSize", 0.12f);
            var leafMat = Mats.Toon("AsaStaffLeaf", new Color(0.50f, 0.78f, 0.30f), outline: false);
            Mats.SetColor(leafMat, "_ShadeColor", new Color(0.26f, 0.48f, 0.28f));
            var glow = CharAsaGlowMat();

            // z0: a short butt behind the hand (a longer one pokes into the sleeve at rest).
            const float z0 = -0.06f, zCage = 0.80f, cageLen = 0.24f, turns = 5.5f, strandR = 0.0105f;
            System.Func<int, float, Vector3> strandAt = (k, z) =>
            {
                float zs = Mathf.Min(z, zCage);
                float ang = k * Mathf.PI * 2f / 3f + (zs - z0) / (zCage - z0) * turns * Mathf.PI * 2f;
                float r = strandR + 0.0015f * Mathf.Sin(zs * 37f + k * 2.1f);
                if (z > zCage)
                {
                    float q = (z - zCage) / cageLen;
                    ang += q * 1.1f;
                    r += 0.041f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(q / 0.8f)) + 0.02f * CharSmooth(0.8f, 1f, q);
                }
                return new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, z);
            };

            var staff = new B();
            staff.Append(CharLimb(new[] { new Vector3(0f, 0f, z0 + 0.005f), new Vector3(0f, 0f, 0.33f), new Vector3(0f, 0f, zCage + 0.01f) }, 0.0125f, 0.011f, Vector3.up, 0.03f, -1f, 30, 10),
                Matrix4x4.identity, Color.white);
            const int nS = 64, nC = 16;
            float vc = (nS - 1f) / (nS + nC - 1f);
            System.Func<float, float> strandW = v => (v < vc ? 0.0118f : Mathf.Lerp(0.0118f, 0.0052f, (v - vc) / (1f - vc))) * CharCapStart(v, 0.015f) * CharCapEnd(v, 0.03f);
            for (int k = 0; k < 3; k++)
            {
                var pts = new Vector3[nS + nC];
                var ups = new Vector3[nS + nC];
                for (int i = 0; i < nS; i++) pts[i] = strandAt(k, Mathf.Lerp(z0, zCage, i / (float)nS));
                for (int i = 0; i < nC; i++) pts[nS + i] = strandAt(k, zCage + cageLen * (i + 1) / nC);
                for (int i = 0; i < pts.Length; i++)
                {
                    var radial = new Vector3(pts[i].x, pts[i].y, 0f);
                    ups[i] = radial.sqrMagnitude > 1e-10f ? radial.normalized : Vector3.up;
                }
                staff.Append(CharTube(pts, ups, strandW, strandW, 300, 9), Matrix4x4.identity, Color.white);
            }
            CharObj("Staff", pivot, staff, wood, Vector3.zero, Quaternion.identity);

            // The glowing vein spiralling up one groove.
            {
                const int n = 90;
                var pts = new Vector3[n];
                var ups = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float z = Mathf.Lerp(0f, zCage - 0.01f, i / (n - 1f));
                    float ang = Mathf.PI / 3f + (z - z0) / (zCage - z0) * turns * Mathf.PI * 2f;
                    ups[i] = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    pts[i] = ups[i] * 0.0172f + new Vector3(0f, 0f, z);
                }
                var veinCol = new Color(0.45f, 0.9f, 1f, 1f);
                CharObj("StaffVein", pivot, CharTube(pts, ups, v => 0.0026f * CharCap(v, 0.03f), v => 0.0026f * CharCap(v, 0.03f), 360, 6, false, (u, v) => veinCol),
                    glow, Vector3.zero, Quaternion.identity, false);
            }

            // Leather thong wound round the grip, with a ring at each end.
            {
                const int n = 80;
                var pts = new Vector3[n];
                var ups = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f);
                    float ang = f * 6f * Mathf.PI * 2f;
                    ups[i] = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    pts[i] = ups[i] * 0.025f + new Vector3(0f, 0f, Mathf.Lerp(0.06f, 0.2f, f));
                }
                var grip = CharTube(pts, ups, v => 0.0045f * CharCap(v, 0.01f), v => 0.0025f * CharCap(v, 0.01f), 320, 6);
                grip.Append(CharRing(new Vector3(0f, 0f, 0.055f), Vector3.forward, 0.0245f, 0.0245f, 0.006f, 0.004f, 18), Matrix4x4.identity, Color.white);
                grip.Append(CharRing(new Vector3(0f, 0f, 0.205f), Vector3.forward, 0.0245f, 0.0245f, 0.006f, 0.004f, 18), Matrix4x4.identity, Color.white);
                CharObj("StaffGrip", pivot, grip, leather, Vector3.zero, Quaternion.identity);
            }

            // The crystal in its cage (StaffTip glows at its heart), with an additive halo.
            var rotY2Z = Quaternion.Euler(90f, 0f, 0f);
            CharObj("StaffCrystal", pivot, CharEllipsoid(new Vector3(0.024f, 0.05f, 0.024f), 20, 18, 1.45f), crystal, new Vector3(0f, 0f, 0.9f), rotY2Z, false);
            CharObj("StaffCrystalGlow", pivot, CharRecolor(CharEllipsoid(new Vector3(0.036f, 0.068f, 0.036f), 18, 14, 1.2f), new Color(0.4f, 0.85f, 1f, 1f)), glow,
                new Vector3(0f, 0f, 0.9f), rotY2Z, false);

            // A few small leaves sprouting from the strands near the top.
            {
                var leaves = new B();
                int[] leafStrand = { 0, 1, 2, 0, 1 };
                float[] leafZ = { 0.86f, 0.93f, 0.84f, 1.0f, 0.72f };
                float[] leafSize = { 1f, 0.85f, 0.9f, 0.75f, 0.8f };
                for (int i = 0; i < leafZ.Length; i++)
                {
                    Vector3 b0 = strandAt(leafStrand[i], leafZ[i]);
                    var radial = new Vector3(b0.x, b0.y, 0f);
                    radial = radial.sqrMagnitude > 1e-10f ? radial.normalized : Vector3.right;
                    Vector3 dir = (radial * 0.8f + Vector3.forward * 0.6f).normalized;
                    Vector3 side = Vector3.Cross(dir, radial).normalized;
                    leaves.Append(CharLimb(new[] { b0, b0 + dir * 0.006f + radial * 0.002f, b0 + dir * 0.013f }, 0.0022f, 0.0017f, side, 0.2f, -1f, 8, 6),
                        Matrix4x4.identity, Color.white);
                    float sz = leafSize[i];
                    float rz = 0.02f * sz;
                    System.Func<Vector3, Vector3> shape = p =>
                    {
                        p.x *= Mathf.Lerp(1f, 0.3f, CharSmooth(-0.3f * rz, rz, p.z));
                        p.y += 6f * p.x * p.x + 0.6f * (p.z + rz) * (p.z + rz); // cupped, tip curling up a little
                        p.z += rz;
                        return p;
                    };
                    leaves.Append(CharEllipsoid(new Vector3(0.011f * sz, 0.0022f * sz, rz), 14, 10, 1f, shape),
                        Matrix4x4.TRS(b0 + dir * 0.012f, Quaternion.LookRotation(dir, radial), Vector3.one), Color.white);
                }
                CharObj("StaffLeaves", pivot, leaves, leafMat, Vector3.zero, Quaternion.identity);
            }
        }

        // ================================================================== kit additions: cloth, curls, knotwork, helix

        /// <summary>Pseudo-random 0..1 from an index (deterministic, so the model rebuilds the same).</summary>
        private static float CharHash(int i, float salt)
        {
            float x = Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.5453f;
            return x - Mathf.Floor(x);
        }

        /// <summary>A copy of the mesh with every vertex set to one colour. Glow meshes need alpha 1 (the kit's
        /// default vertex colour has alpha 0, which the additive glow reads as invisible).</summary>
        private static B CharRecolor(B src, Color c)
        {
            var o = new B();
            for (int i = 0; i < src.V.Count; i++) o.Add(src.V[i], src.N[i], c);
            o.T.AddRange(src.T);
            return o;
        }

        /// <summary>Points and outward up vectors of a closed ring, as <see cref="CharRing"/> lays them out.</summary>
        private static void CharRingPts(Vector3 c, Vector3 axis, float rx, float rz, int n, System.Func<float, float> wobble, out Vector3[] pts, out Vector3[] ups)
        {
            axis.Normalize();
            Vector3 e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            Vector3 e2 = Vector3.Cross(e1, axis);
            pts = new Vector3[n];
            ups = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float th = (float)k / n * Mathf.PI * 2f;
                float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                pts[k] = c + e1 * (cs * rx) + e2 * (sn * rz) + axis * (wobble != null ? wobble(th) : 0f);
                ups[k] = (e1 * (cs / rx) + e2 * (sn / rz)).normalized;
            }
        }

        /// <summary>
        /// A closed band (hem, cuff) through <paramref name="pts"/> with a Celtic interlace painted in vertex
        /// colours: two strands weaving between border lines, a whole number of repeats of about
        /// <paramref name="period"/> metres. Use with a vertex-colour toon material.
        /// </summary>
        private static B CharKnotBand(Vector3[] pts, Vector3[] ups, float width, float thick, float period, Color baseC, Color lineC, int nu = 20)
        {
            float perim = 0f;
            for (int i = 0; i < pts.Length; i++) perim += Vector3.Distance(pts[i], pts[(i + 1) % pts.Length]);
            int reps = Mathf.Max(1, Mathf.RoundToInt(perim / Mathf.Max(period, 1e-3f)));
            int nv = Mathf.Clamp(reps * 12, pts.Length * 3, 600);
            System.Func<float, float, Color> col = (u, v) =>
            {
                float x = Mathf.Cos(u * Mathf.PI * 2f); // across the band
                float s = Mathf.Sin(v * reps * Mathf.PI * 2f);
                bool line = Mathf.Abs(x) > 0.8f || Mathf.Abs(x - 0.52f * s) < 0.15f || Mathf.Abs(x + 0.52f * s) < 0.15f;
                return line ? lineC : baseC;
            };
            return CharTube(pts, ups, v => width, v => thick, nv, nu, true, col);
        }

        /// <summary>
        /// A thin two-sided cloth sheet P(s, t) (s across, t down, both 0..1) with smooth normals; the front layer
        /// faces away from inside(s, t). Optional rims close the edges (rimS: the s = 0 / 1 sides, rimT: t = 0 / 1).
        /// Vertex alpha from <paramref name="col"/> drives the toon shader's wind sway.
        /// </summary>
        private static B CharClothSheet(System.Func<float, float, Vector3> P, System.Func<float, float, Vector3> inside, int ns, int nt, float thick,
            System.Func<float, float, Color> col = null, bool rimS = true, bool rimT = true)
        {
            int row = ns + 1, count = row * (nt + 1);
            var pos = new Vector3[count];
            var nrm = new Vector3[count];
            var fb = new Vector3[count];
            var cols = new Color[count];
            const float h = 0.0015f;
            double vote = 0.0;
            for (int j = 0; j <= nt; j++)
                for (int i = 0; i <= ns; i++)
                {
                    float s = (float)i / ns, t = (float)j / nt;
                    int k = j * row + i;
                    pos[k] = P(s, t);
                    Vector3 ds = P(Mathf.Min(1f, s + h), t) - P(Mathf.Max(0f, s - h), t);
                    Vector3 dt = P(s, Mathf.Min(1f, t + h)) - P(s, Mathf.Max(0f, t - h));
                    nrm[k] = Vector3.Cross(dt, ds);
                    fb[k] = pos[k] - inside(s, t);
                    vote += Vector3.Dot(nrm[k], fb[k]);
                    cols[k] = col != null ? col(s, t) : CharWhite;
                }
            bool flip = vote < 0.0;
            for (int k = 0; k < count; k++)
            {
                Vector3 n = flip ? -nrm[k] : nrm[k];
                if (n.sqrMagnitude < 1e-20f) n = fb[k];
                if (n.sqrMagnitude < 1e-20f) n = Vector3.up;
                nrm[k] = n.normalized;
            }
            var b = new B();
            float half = thick * 0.5f;
            for (int k = 0; k < count; k++) b.Add(pos[k] + nrm[k] * half, nrm[k], cols[k]);
            for (int k = 0; k < count; k++) b.Add(pos[k] - nrm[k] * half, -nrm[k], cols[k]);
            for (int j = 0; j < nt; j++)
                for (int i = 0; i < ns; i++)
                {
                    int a = j * row + i, bb = a + 1, c = a + row, d = c + 1;
                    int A = a + count, BB = bb + count, C = c + count, D = d + count;
                    if (!flip) { b.Tri(a, c, bb); b.Tri(bb, c, d); b.Tri(A, BB, C); b.Tri(BB, D, C); }
                    else { b.Tri(a, bb, c); b.Tri(bb, d, c); b.Tri(A, C, BB); b.Tri(BB, C, D); }
                }

            System.Action<int, int, Vector3> rim = (k0, k1, outDir) =>
            {
                Vector3 o = outDir.sqrMagnitude > 1e-14f ? outDir.normalized : nrm[k0];
                Vector3 f0 = pos[k0] + nrm[k0] * half, f1 = pos[k1] + nrm[k1] * half;
                Vector3 b0 = pos[k0] - nrm[k0] * half, b1 = pos[k1] - nrm[k1] * half;
                int i0 = b.Add(f0, o, cols[k0]), i1 = b.Add(f1, o, cols[k1]), i2 = b.Add(b1, o, cols[k1]), i3 = b.Add(b0, o, cols[k0]);
                if (Vector3.Dot(Vector3.Cross(f1 - f0, b0 - f0), o) >= 0f) { b.Tri(i0, i1, i3); b.Tri(i1, i2, i3); }
                else { b.Tri(i0, i3, i1); b.Tri(i1, i3, i2); }
            };
            if (rimT)
                for (int i = 0; i < ns; i++)
                {
                    int t0 = i, t1 = i + 1;                       // top edge (t = 0)
                    rim(t0, t1, (pos[t0] - pos[t0 + row]) + (pos[t1] - pos[t1 + row]));
                    int b0 = nt * row + i, b1 = b0 + 1;           // bottom edge (t = 1)
                    rim(b0, b1, (pos[b0] - pos[b0 - row]) + (pos[b1] - pos[b1 - row]));
                }
            if (rimS)
                for (int j = 0; j < nt; j++)
                {
                    int l0 = j * row, l1 = l0 + row;              // s = 0 side
                    rim(l0, l1, (pos[l0] - pos[l0 + 1]) + (pos[l1] - pos[l1 + 1]));
                    int r0 = j * row + ns, r1 = r0 + row;         // s = 1 side
                    rim(r0, r1, (pos[r0] - pos[r0 - 1]) + (pos[r1] - pos[r1 - 1]));
                }
            return b;
        }

        /// <summary>
        /// A chunky corkscrew curl: a tapering tube that leaves <paramref name="root"/> along the scalp
        /// (<paramref name="flow"/>, lifted off the normal <paramref name="n"/>) while coiling
        /// <paramref name="turns"/> times at <paramref name="radius"/>.
        /// </summary>
        private static B CharCurl(Vector3 root, Vector3 n, Vector3 flow, float radius, float length, float turns, float thick, float phase, int nv = 30, int nu = 9)
        {
            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
            Vector3 fl = flow.sqrMagnitude > 1e-12f ? flow.normalized : Vector3.Cross(n, Vector3.right);
            Vector3 axis = (fl * 0.75f + n * 0.45f).normalized;
            Vector3 e1 = Vector3.Cross(axis, n);
            if (e1.sqrMagnitude < 1e-8f) e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right);
            e1.Normalize();
            Vector3 e2 = Vector3.Cross(axis, e1);
            int K = Mathf.Max(6, Mathf.CeilToInt(turns * 9f) + 2);
            var pts = new Vector3[K];
            for (int k = 0; k < K; k++)
            {
                float f = k / (K - 1f);
                float a = phase + f * turns * Mathf.PI * 2f;
                float r = radius * Mathf.Lerp(1f, 0.55f, f) * CharSmooth(0f, 0.3f, f);
                pts[k] = root + axis * (f * length) + (e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a)) * r;
            }
            // Up = e1: never parallel to the tangent, which always moves along the axis.
            System.Func<float, float> w = v => thick * Mathf.Lerp(1f, 0.4f, v) * CharCapStart(v, 0.12f) * CharCapEnd(v, 0.1f);
            return CharTube(pts, CharFill(e1, K), w, w, nv, nu);
        }

        /// <summary>
        /// A double helix from <paramref name="a0"/> to <paramref name="a1"/>: two strands and
        /// <paramref name="rungs"/> base-pair rungs, coloured along its length by <paramref name="colAt"/> (give
        /// alpha 1 for the additive glow).
        /// </summary>
        private static B CharAsaHelix(Vector3 a0, Vector3 a1, Vector3 perp, float radius, float turns, float strandR, int rungs, System.Func<float, Color> colAt)
        {
            var b = new B();
            Vector3 axis = a1 - a0;
            Vector3 ax = axis.normalized;
            Vector3 e1 = perp - ax * Vector3.Dot(perp, ax);
            e1 = e1.sqrMagnitude > 1e-10f ? e1.normalized : Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 e2 = Vector3.Cross(ax, e1);
            int n = Mathf.Max(8, Mathf.CeilToInt(turns * 12f) + 2);
            for (int s = 0; s < 2; s++)
            {
                var pts = new Vector3[n];
                var ups = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f);
                    float a = f * turns * Mathf.PI * 2f + s * Mathf.PI;
                    ups[i] = e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a);
                    pts[i] = a0 + axis * f + ups[i] * radius;
                }
                b.Append(CharTube(pts, ups, v => strandR * CharCap(v, 0.04f), v => strandR * CharCap(v, 0.04f), n * 4, 8, false, (u, v) => colAt(v)),
                    Matrix4x4.identity, Color.white);
            }
            for (int r = 0; r < rungs; r++)
            {
                float f = (r + 0.5f) / rungs;
                float a = f * turns * Mathf.PI * 2f;
                Vector3 c = a0 + axis * f, dir = e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a);
                Vector3 p0 = c + dir * radius, p1 = c - dir * radius;
                var rung = CharLimb(new[] { p0, c, p1 }, strandR * 0.55f, strandR * 0.55f, ax, 0.2f, -1f, 8, 6);
                b.Append(CharRecolor(rung, colAt(f)), Matrix4x4.identity, Color.white);
            }
            return b;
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
