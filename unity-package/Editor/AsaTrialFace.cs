using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The playable Asa's face rig, in the layout PlayerVisual drives (EyeWhiteL/R with EyeL/R irises inside,
    /// LidL/R, BrowL/R, Mouth with seven shapes). Layering, from the skin outward:
    ///   eye white (follows the skin) -> iris disc -> upper lid -> "face mask" (a skin patch with two almond
    ///   holes, textured with the head atlas so it is invisible) -> brows.
    /// The mask is what gives the eyes their almond shape: whites, irises and lids are simple shapes that move
    /// behind it, so glances, blinks and squints never spill onto the skin and no alpha or stencil is needed.
    /// All meshes are authored in front-picture pixels like the rest of the model.
    /// </summary>
    internal static class AsaFace
    {
        // Eye opening (picture pixels): slightly larger than the picture's, as in the approved stylised look.
        public const float EyeHW = 23f;         // half-width
        public const float EyeUp = 9.6f;          // opening above the eye centre
        public const float EyeDown = 8.2f;        // opening below it (lower lid raised a touch: friendly)
        public const float IrisR = 9.6f;
        public const float LidHalfH = 29f;        // the lid is tall and squashes to 35 % as it closes (PlayerVisual)
        public const float LidDropPx = 39.5f;       // how far it slides down to close
        private const float LiftWhite = 0.8f, LiftMouth = 1.2f;
        // set by Prepare: the iris plane clears the white everywhere it can slide; lid, mask and brows stack above it
        private static float LiftIris = 4.6f, LiftLid = 6.2f, LiftMask = 7.4f, LiftBrow = 8.2f;

        /// <summary>Depth (picture z) of the eye white on the column at picture x: the highest skin inside the opening there.</summary>
        private static float WhiteZ(AsaHead head, Vector2 c, float wx)
        {
            float top = Almond(Mathf.Clamp((wx - c.x) / EyeHW, -1f, 1f), true) + 1f, zmax = float.MinValue;
            for (int q = -4; q <= 4; q++) zmax = Mathf.Max(zmax, head.FrontPoint(wx, c.y + q / 4f * top, LiftWhite).z);
            return zmax;
        }

        /// <summary>Works out the layer heights for this head. Call once before building the face parts.</summary>
        public static void Prepare(AsaHead head)
        {
            float need = 0f;
            for (int side = 0; side < 2; side++)
            {
                Vector2 c = EyeCentre(side);
                Vector2 huv = head.FrontUV(c.x, c.y);
                Vector3 n = AsaImg.SurfNormal(head.P, head.Centre, huv.x, huv.y, true);
                if (n.z < 0.3f) n = new Vector3(0f, 0f, 1f);
                float zc = head.FrontPoint(c.x, c.y, 0f).z;
                float reachX = Mathf.Min(EyeHW, IrisR + EyeHW * 0.34f);
                for (int i = -8; i <= 8; i++)
                    for (int j = -4; j <= 4; j++)
                    {
                        float dx = i / 8f * reachX, dy = j / 4f * IrisR;
                        float plane = zc - (n.x * dx + n.y * dy) / n.z;
                        need = Mathf.Max(need, WhiteZ(head, c, c.x + dx) - plane);
                    }
            }
            LiftIris = need + 0.8f;
            LiftLid = LiftIris + 2f;
            LiftMask = LiftLid + 4f;
            LiftBrow = LiftMask + 0.8f;
        }

        public static Vector2 EyeCentre(int side) { return side == 0 ? AsaHead.EyeL : AsaHead.EyeR; } // 0 = his left

        /// <summary>Half-height of the almond opening at ex in [-1, 1] across the eye (up = true for the upper edge).</summary>
        private static float Almond(float ex, bool up)
        {
            float k = Mathf.Pow(Mathf.Max(0f, 1f - ex * ex), 0.55f);
            return (up ? EyeUp : EyeDown) * k;
        }

        private static Vector3 Local(AsaHead head, float x, float y, float lift, Vector3 pivot)
        {
            return AsaRig.W(head.FrontPoint(x, y, lift)) - pivot;
        }

        /// <summary>World-space (model metres) point on the face at a picture pixel: used for the rig parts' pivots.</summary>
        public static Vector3 Point(AsaHead head, float x, float y, float lift) { return AsaRig.W(head.FrontPoint(x, y, lift)); }

        // ------------------------------------------------------------------ mask

        /// <summary>
        /// Skin patch round both eyes with almond holes, UV-mapped onto the head atlas (so it shows exactly the skin
        /// underneath) and lifted a few millimetres; it fades back onto the skin at its outer edge.
        /// </summary>
        public static Mesh BuildMask(AsaHead head, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            const int around = 40, rings = 6;
            for (int side = 0; side < 2; side++)
            {
                Vector2 c = EyeCentre(side);
                // outer boundary: a rounded box that covers the resting lids above the eye
                float left = -EyeHW - 6f, right = EyeHW + 6f, top = -(EyeUp + 2f * LidHalfH + 6f), bottom = EyeDown + 9f;
                int b0 = vs.Count;
                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    float lift = Mathf.Lerp(LiftMask, 0.25f, AsaImg.Smooth(0.72f, 1f, t)); // full height over the lids, sinking onto the skin only at the rim
                    for (int k = 0; k <= around; k++)
                    {
                        float ang = k / (float)around * 6.2831853f;
                        float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                        // inner point: on the almond
                        float ex = ca;
                        Vector2 inner = new Vector2(ex * EyeHW, sa < 0f ? -Almond(ex, true) : Almond(ex, false));
                        // outer point: where the same ray leaves the box (super-ellipse = rounded corners)
                        float hw = ca < 0f ? -left : right, hh = sa < 0f ? -top : bottom;
                        float sup = Mathf.Pow(Mathf.Pow(Mathf.Abs(ca), 4f) + Mathf.Pow(Mathf.Abs(sa), 4f), 0.25f);
                        Vector2 outer = new Vector2(ca / sup * hw, sa / sup * hh);
                        Vector2 q = Vector2.Lerp(inner, outer, t);
                        Vector2 huv = head.FrontUV(c.x + q.x, c.y + q.y);
                        vs.Add(Local(head, c.x + q.x, c.y + q.y, lift, pivot));
                        ns.Add(AsaRig.WN(AsaImg.SurfNormal(head.P, head.Centre, huv.x, huv.y, true))); // the head's own normal: lights exactly like the skin under it
                        uv.Add(huv);
                    }
                }
                for (int r = 0; r < rings; r++)
                    for (int k = 0; k < around; k++)
                    {
                        int a = b0 + r * (around + 1) + k;
                        AsaRig.Quad(tris, vs, ns, a, a + 1, a + around + 2, a + around + 1);
                    }
            }
            var mesh = AsaRig.ListMesh("AsaFaceMask", vs, ns, uv, tris);
            return mesh;
        }

        // ------------------------------------------------------------------ eyes

        /// <summary>The eye white: a soft-cornered patch following the skin, a little larger than the opening. Pivot = eye centre.</summary>
        public static Mesh BuildWhite(AsaHead head, int side, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            Vector2 c = EyeCentre(side);
            EyeBasis(head, side, out Vector3 bt1, out Vector3 bt2, out Vector3 bn);
            const int nx = 12, ny = 8;
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float ex = i / (float)nx * 2f - 1f, ey = j / (float)ny * 2f - 1f;
                    // a rounded patch (no corners to poke out from under the mask), a little larger than the opening
                    float hh = (EyeUp + 3f) * Mathf.Sqrt(1f - 0.75f * ex * ex * ex * ex);
                    // every column sits at the depth of the eye's mid-line: PlayerVisual squashes the white flat to blink, and
                    // a patch that followed the socket would then leave its raised rim showing through the lid
                    float wx = c.x + ex * (EyeHW + 2.5f);
                    Vector3 wp = head.FrontPoint(wx, c.y + ey * hh, 0f);
                    // (the highest skin inside the opening on that column, so the skin never pokes through the white)
                    wp.z = WhiteZ(head, c, wx);
                    Vector3 mv = AsaRig.W(wp) - pivot;                                   // model space, then into the eye frame
                    vs.Add(new Vector3(Vector3.Dot(mv, bt1), Vector3.Dot(mv, bt2), Vector3.Dot(mv, bn)));
                    ns.Add(new Vector3(-ex * 0.2f, -ey * 0.15f, 1f).normalized);
                    uv.Add(new Vector2(ex * 0.5f + 0.5f, 0.5f - ey * 0.5f));
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i;
                    AsaRig.Quad(tris, vs, ns, a, a + 1, a + nx + 2, a + nx + 1);
                }
            return AsaRig.ListMesh(side == 0 ? "AsaEyeWhiteL" : "AsaEyeWhiteR", vs, ns, uv, tris);
        }

        /// <summary>
        /// The eye's own frame (model space): n = out of the face at the eye centre, t1 = across the eye, t2 = up it.
        /// The eye white's transform is turned to this frame, so the iris (its child) slides in the plane of the face
        /// when PlayerVisual moves it for a glance, instead of sinking into the curved white.
        /// </summary>
        public static void EyeBasis(AsaHead head, int side, out Vector3 t1, out Vector3 t2, out Vector3 n)
        {
            Vector2 ec = EyeCentre(side);
            Vector2 huv = head.FrontUV(ec.x, ec.y);
            n = AsaRig.WN(AsaImg.SurfNormal(head.P, head.Centre, huv.x, huv.y, true)).normalized;
            if (n.z < 0.3f) n = new Vector3(0f, 0f, 1f);
            t1 = Vector3.Cross(new Vector3(0f, 1f, 0f), n).normalized;
            t2 = Vector3.Cross(n, t1).normalized;
        }

        /// <summary>The iris: a flat disc in the eye frame's XY plane, pivot at its centre, UV 0..1 across it.</summary>
        public static Mesh BuildIris()
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            const int seg = 28;
            float r = IrisR * AsaRig.S;
            Vector3 fwd = new Vector3(0f, 0f, 1f);
            vs.Add(new Vector3(0f, 0f, 0f)); ns.Add(fwd); uv.Add(new Vector2(0.5f, 0.5f));
            for (int k = 0; k <= seg; k++)
            {
                float a = k / (float)seg * 6.2831853f;
                // +X is his left (the picture's left), so the texture's u runs against it to read the right way round
                vs.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f)); ns.Add(fwd);
                uv.Add(new Vector2(0.5f - 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a)));
            }
            for (int k = 0; k < seg; k++)
            {
                tris.Add(0); tris.Add(1 + k); tris.Add(2 + k);
                Vector3 nn = Vector3.Cross(vs[1 + k] - vs[0], vs[2 + k] - vs[0]);
                if (nn.z < 0f) { int last = tris.Count - 1; int tmp = tris[last]; tris[last] = tris[last - 1]; tris[last - 1] = tmp; }
            }
            return AsaRig.ListMesh("AsaIris", vs, ns, uv, tris);
        }
        /// <summary>How far in front of the white's pivot the iris sits (model metres).</summary>
        public static float IrisForward(AsaHead head, int side)
        {
            Vector2 c = EyeCentre(side);
            EyeBasis(head, side, out Vector3 t1, out Vector3 t2, out Vector3 n);
            return LiftIris * AsaRig.S * n.z; // LiftIris is measured along picture z; the iris moves along the eye normal
        }

        /// <summary>Painted iris: soft blue gradient (lighter below), soft darker rim, soft-edged pupil, two catchlights.</summary>
        public static Color32[] IrisTexture(Color iris, int size)
        {
            var o = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = ((x + 0.5f) / size * 2f - 1f) * IrisR, py = -((y + 0.5f) / size * 2f - 1f) * IrisR; // py > 0 = down
                    float ir = Mathf.Sqrt(px * px + py * py);
                    float k = Mathf.Lerp(0.7f, 1.25f, AsaImg.Smooth(-IrisR, IrisR, py));
                    Vector3 ic = new Vector3(iris.r, iris.g, iris.b) * k;
                    ic = Vector3.Lerp(ic, ic * 0.5f, AsaImg.Smooth(IrisR - 2.2f, IrisR, ir));
                    ic = Vector3.Lerp(new Vector3(0.06f, 0.06f, 0.1f), ic, AsaImg.Smooth(2.9f, 3.9f, ir));
                    float c1 = Mathf.Sqrt((px + 2.8f) * (px + 2.8f) + (py + 3.1f) * (py + 3.1f));
                    float c2 = Mathf.Sqrt((px - 2.9f) * (px - 2.9f) + (py - 2.8f) * (py - 2.8f));
                    ic = Vector3.Lerp(ic, new Vector3(1f, 1f, 1f), 1f - AsaImg.Smooth(1.6f, 2.2f, c1));
                    ic = Vector3.Lerp(ic, new Vector3(0.9f, 0.96f, 1f), (1f - AsaImg.Smooth(0.8f, 1.3f, c2)) * 0.8f);
                    o[y * size + x] = new Color32((byte)Mathf.Clamp(ic.x * 255f, 0f, 255f), (byte)Mathf.Clamp(ic.y * 255f, 0f, 255f), (byte)Mathf.Clamp(ic.z * 255f, 0f, 255f), 255);
                }
            return o;
        }

        /// <summary>
        /// Upper lid (sub-mesh 0 skin, sub-mesh 1 lash line). It is shaped for the CLOSED position (so it fits the
        /// eye socket when shut) but stretched to its resting height; PlayerVisual squashes it to 35 % as it slides
        /// down. The pivot is its centre at rest, which is hidden behind the mask above the eye.
        /// </summary>
        public static Mesh BuildLid(AsaHead head, int side, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>();
            var skin = new List<int>(); var lash = new List<int>();
            Vector2 c = EyeCentre(side);
            const int nx = 12, ny = 10;
            const float closedHalf = LidHalfH * 0.35f;                      // half-height when shut
            float restY = c.y - (EyeUp + 1.5f) - LidHalfH;                   // rest centre (picture y): bottom edge just above the opening
            float closedY = restY + LidDropPx;                               // closed centre
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float ex = i / (float)nx * 2f - 1f, ey = j / (float)ny * 2f - 1f; // ey +1 = bottom edge
                    float x = c.x + ex * (EyeHW + 3f);
                    // depth of the socket where this lid point lands when shut
                    Vector3 shut = head.FrontPoint(x, closedY + ey * closedHalf, LiftLid);
                    // ...but never proud of the mask where it waits at rest (near the nose the brow is shallower than the eye)
                    float underMask = head.FrontPoint(x, restY + ey * LidHalfH, LiftMask - 1f).z;
                    Vector3 rest = new Vector3(x, restY + ey * LidHalfH, Mathf.Max(Mathf.Min(shut.z, underMask), shut.z - (LiftLid - LiftIris - 0.4f)));
                    vs.Add(AsaRig.W(rest) - pivot);
                    ns.Add(new Vector3(-ex * 0.2f, 0.25f, 1f).normalized);
                    uv.Add(new Vector2(ex * 0.5f + 0.5f, 0.5f - ey * 0.5f));
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i;
                    AsaRig.Quad(j == ny - 1 ? lash : skin, vs, ns, a, a + 1, a + nx + 2, a + nx + 1);
                }
            return AsaRig.ListMesh(side == 0 ? "AsaLidL" : "AsaLidR", vs, ns, uv, skin, lash);
        }

        /// <summary>A lid's pivot (model metres): its centre at rest, at the depth of the shut eye.</summary>
        public static Vector3 LidPivot(AsaHead head, int side)
        {
            Vector2 c = EyeCentre(side);
            float restY = c.y - (EyeUp + 1.5f) - LidHalfH;
            return AsaRig.W(new Vector3(c.x, restY, head.FrontPoint(c.x, restY + LidDropPx, LiftLid).z));
        }

        // ------------------------------------------------------------------ brows

        public static Vector2 BrowCentre(int side) { return side == 0 ? new Vector2(543f, 114.5f) : new Vector2(475f, 114.5f); }

        /// <summary>One solid tapered brow, pivot at its middle (PlayerVisual raises it and tilts it about that point).</summary>
        public static Mesh BuildBrow(AsaHead head, int side, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var line = side == 0
                ? new[] { new Vector2(519f, 115f), new Vector2(530f, 113f), new Vector2(543f, 112.5f), new Vector2(556f, 115f), new Vector2(567f, 121.5f) }
                : new[] { new Vector2(451f, 120f), new Vector2(464f, 114.5f), new Vector2(477f, 112.5f), new Vector2(489f, 113f), new Vector2(499f, 115f) };
            const int steps = 12;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float f = t * (line.Length - 1);
                int i = Mathf.Min((int)f, line.Length - 2);
                Vector2 q = Vector2.Lerp(line[i], line[i + 1], f - i);
                float inner = side == 0 ? 1f - t : t; // 1 at the nose end
                float half = 0.4f + 3.4f * Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.08f + inner * 0.8f)));
                vs.Add(Local(head, q.x, q.y - half, LiftBrow, pivot));
                vs.Add(Local(head, q.x, q.y + half, LiftBrow, pivot));
                ns.Add(new Vector3(0f, 0.2f, 1f).normalized); ns.Add(new Vector3(0f, -0.2f, 1f).normalized);
                uv.Add(new Vector2(t, 1f)); uv.Add(new Vector2(t, 0f));
            }
            for (int s = 0; s < steps; s++)
            {
                int a = s * 2;
                AsaRig.Quad(tris, vs, ns, a, a + 1, a + 3, a + 2);
            }
            return AsaRig.ListMesh(side == 0 ? "AsaBrowL" : "AsaBrowR", vs, ns, uv, tris);
        }

        // ------------------------------------------------------------------ mouth

        public static readonly Vector2 MouthCentre = new Vector2(AsaHead.CXH, AsaHead.MouthY);

        /// <summary>The seven mouth shapes PlayerVisual switches between, in its enum order.</summary>
        public static readonly string[] MouthNames = { "Neutral", "Smile", "OpenSmile", "Shout", "Frown", "Wince", "Gasp" };

        // per shape: half-width, bend (centre lower than the corners = smile), opening up, opening down, teeth (0 none, 1 top row, 2 clenched)
        private static readonly float[] MouthSpec =
        {
            23f, 1.8f, 0.55f, 0.55f, 0f,     // Neutral: the picture's slight smile
            27f, 4.2f, 0.6f, 0.6f, 0f,       // Smile
            26f, 3.2f, 0.5f, 10.5f, 1f,      // OpenSmile
            17f, 0f, 6.5f, 10.5f, 1f,        // Shout
            21f, -2.8f, 0.55f, 0.55f, 0f,    // Frown
            21f, -1f, 3f, 3f, 2f,            // Wince (gritted teeth)
            10f, 0f, 7f, 8f, 0f,             // Gasp
        };

        /// <summary>
        /// One painted mouth shape lying on the lips. Sub-meshes: 0 lips, 1 the dark inside (or the closed mouth
        /// line), 2 teeth. Pivot = the mouth centre on the skin (PlayerVisual pops the whole mouth about it).
        /// </summary>
        public static Mesh BuildMouth(AsaHead head, int shape, Vector3 pivot)
        {
            float w = MouthSpec[shape * 5], bend = MouthSpec[shape * 5 + 1], up = MouthSpec[shape * 5 + 2], down = MouthSpec[shape * 5 + 3];
            int teeth = (int)MouthSpec[shape * 5 + 4];
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>();
            var lips = new List<int>(); var dark = new List<int>(); var white = new List<int>();
            const int nx = 16;
            Vector2 c = MouthCentre;
            // curves across the mouth (picture y offsets, + = down), all pinched to the corners
            Func<float, float> k1 = t => 1f - t * t;
            Func<float, float> centre = t => bend * k1(t) - bend * 0.5f;              // centre lower (bend > 0) than the corners
            Func<float, float> top = t => centre(t) - up * Mathf.Pow(k1(t), 0.6f);
            Func<float, float> bot = t => centre(t) + down * Mathf.Pow(k1(t), 0.6f);
            float lipScale = up + down < 2f ? 0.7f : 1f; // closed mouths: thinner lips
            Func<float, float> lipTop = t => top(t) - 3.4f * lipScale * Mathf.Pow(k1(t), 0.7f);
            Func<float, float> lipBot = t => bot(t) + 4.4f * lipScale * Mathf.Pow(k1(t), 0.7f);

            Action<List<int>, Func<float, float>, Func<float, float>, float> band = (list, f0, f1, lift) =>
            {
                int b0 = vs.Count;
                for (int i = 0; i <= nx; i++)
                {
                    float t = i / (float)nx * 2f - 1f;
                    float x = c.x + t * w;
                    vs.Add(Local(head, x, c.y + f0(t), lift, pivot));
                    vs.Add(Local(head, x, c.y + f1(t), lift, pivot));
                    ns.Add(new Vector3(-t * 0.25f, 0.15f, 1f).normalized); ns.Add(new Vector3(-t * 0.25f, -0.15f, 1f).normalized);
                    uv.Add(new Vector2(t * 0.5f + 0.5f, 1f)); uv.Add(new Vector2(t * 0.5f + 0.5f, 0f));
                }
                for (int i = 0; i < nx; i++)
                {
                    int a = b0 + i * 2;
                    AsaRig.Quad(list, vs, ns, a, a + 1, a + 3, a + 2);
                }
            };
            band(lips, lipTop, top, LiftMouth);
            band(lips, bot, lipBot, LiftMouth);
            band(dark, top, bot, LiftMouth + 0.15f);
            if (teeth == 1) band(white, top, t => top(t) + Mathf.Min(3.2f, (bot(t) - top(t)) * 0.45f), LiftMouth + 0.35f);
            else if (teeth == 2) band(white, t => top(t) + 0.5f * k1(t), t => bot(t) - 0.5f * k1(t), LiftMouth + 0.35f);
            return AsaRig.ListMesh("AsaMouth" + MouthNames[shape], vs, ns, uv, lips, dark, white);
        }
    }
}
